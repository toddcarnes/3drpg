namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Engine.Server;
using MessagePack;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class SaveManagerTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameContent content;

    public SaveManagerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-saves-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        var contentRoot = Path.Combine(directory!.FullName, "Content");
        this.content = new JsonContentLoader(contentRoot).LoadAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(this.tempDirectory))
            {
                Directory.Delete(this.tempDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    private GameState CreateState(long clockSeconds = 100, ulong rngSeed = 42, bool withLongsword = false)
    {
        var character = new Character
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            OwnerId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Name = "Aria",
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = AbilityScores.StandardArray,
            Progression = ProgressionInputs.LevelOne("fighter") with { HitPointGains = new[] { 10 } },
            CurrentHp = 11,
            MaxHp = 11,
        };
        if (withLongsword)
        {
            character = character with { Inventory = InventoryRules.AddItem(character.Inventory, this.content.Items, "longsword").Inventory };
        }

        var member = new PartyMember(character.Id, character.OwnerId);
        return new GameState(
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [character.Id] = character },
            new GameClock(clockSeconds),
            new RngState(rngSeed, 5),
            "collapsed-watchtower");
    }

    private static SaveMetadata Metadata(string saveId, string displayName, long updatedSeconds = 0)
        => new(
            saveId,
            displayName,
            new DateTime(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc).AddSeconds(updatedSeconds),
            updatedSeconds,
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            "collapsed-watchtower",
            "Aria",
            "fp-1",
            SaveCodec.CurrentSchemaVersion);

    [Fact]
    public async Task SaveAndLoad_RoundTripsSnapshotMetadataUsesWalAndListsDeletes()
    {
        var manager = new SaveManager(this.tempDirectory, this.content);
        var state = this.CreateState(clockSeconds: 123, withLongsword: true);
        var metadata = Metadata("slot-one", "My Campaign", 10);
        var save = await manager.SaveSlotAsync(state, metadata);

        Assert.True(save.Success, save.Error);
        var path = Path.Combine(this.tempDirectory, "slot-one.db");
        Assert.True(File.Exists(path));
        await using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode";
            var mode = (await command.ExecuteScalarAsync())?.ToString();
            Assert.Equal("wal", mode, ignoreCase: true);
        }

        var load = await manager.LoadAsync("slot-one");
        Assert.True(load.Success, load.Error);
        Assert.NotNull(load.State);
        Assert.Equal(123, load.State!.Clock.ElapsedSeconds);
        Assert.Equal(state.Rng, load.State.Rng);
        Assert.Equal("Aria", load.State.Characters[state.Party.Active[0].CharacterId].Name);
        Assert.Contains("longsword", load.State.Characters[state.Party.Active[0].CharacterId].Inventory.Items.Select(i => i.ItemId));
        Assert.Equal("My Campaign", load.Metadata!.DisplayName);
        Assert.Equal("fp-1", load.Metadata.ContentFingerprint);
        Assert.False(load.Recovered);
        Assert.Equal(SaveCodec.CurrentSchemaVersion, load.Metadata.SchemaVersion);

        var saves = await manager.ListSavesAsync();
        var listed = Assert.Single(saves);
        Assert.Equal("slot-one", listed.SaveId);
        Assert.False(listed.Corrupt);
        Assert.Equal("Aria", listed.PartySummary);

        Assert.True(await manager.DeleteSaveAsync("slot-one"));
        Assert.Empty(await manager.ListSavesAsync());
        Assert.Equal(SaveErrorCode.NotFound, (await manager.LoadAsync("slot-one")).Code);
        Assert.False(await manager.DeleteSaveAsync("slot-one"));
    }

    [Fact]
    public async Task Load_LegacyStartingKitItems_ExpandsIntoIndividualItemsWithWarning()
    {
        var manager = new SaveManager(this.tempDirectory, this.content);
        var state = this.CreateState(clockSeconds: 150);
        var characterId = state.Party.Active[0].CharacterId;
        var character = state.Characters[characterId];
        character = character with
        {
            Inventory = InventoryRules.AddItem(character.Inventory, this.content.Items, "burglars-pack").Inventory,
        };
        state = state with
        {
            Characters = new Dictionary<Guid, Character>(state.Characters) { [characterId] = character },
        };
        Assert.True((await manager.SaveSlotAsync(state, Metadata("legacy-kit-slot", "Legacy Kit"))).Success);

        var loaded = await manager.LoadAsync("legacy-kit-slot");
        Assert.True(loaded.Success, loaded.Error);
        var migratedInventory = loaded.State!.Characters[characterId].Inventory.Items;
        Assert.DoesNotContain(migratedInventory, item => item.ItemId == "burglars-pack");
        Assert.Contains(migratedInventory, item => item.ItemId == "backpack");
        Assert.Contains(migratedInventory, item => item.ItemId == "candle" && item.Quantity == 10);
        Assert.Contains(loaded.Warnings!, line => line.Contains("Expanded legacy starting kit", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CorruptLatestGeneration_RecoversFromBackupAndReportsWarning()
    {
        var manager = new SaveManager(this.tempDirectory, this.content, backupRetention: 1);
        await manager.SaveSlotAsync(this.CreateState(clockSeconds: 100), Metadata("recover-slot", "Campaign", 1));
        await manager.SaveSlotAsync(this.CreateState(clockSeconds: 200), Metadata("recover-slot", "Campaign", 2));

        var path = Path.Combine(this.tempDirectory, "recover-slot.db");
        await using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE snapshots SET envelope = X'00' WHERE generation = (SELECT MAX(generation) FROM snapshots)";
            await command.ExecuteNonQueryAsync();
        }

        var recovered = await manager.LoadAsync("recover-slot");
        Assert.True(recovered.Success, recovered.Error);
        Assert.True(recovered.Recovered);
        Assert.Equal(100, recovered.State!.Clock.ElapsedSeconds);
        Assert.Equal(SaveErrorCode.None, recovered.Code);
        Assert.Contains(recovered.Warnings!, w => w.Contains("backup", StringComparison.OrdinalIgnoreCase));

        var list = await manager.ListSavesAsync();
        Assert.True(Assert.Single(list).Corrupt);

        var explicitBackup = await manager.LoadBackupAsync("recover-slot");
        Assert.True(explicitBackup.Success, explicitBackup.Error);
        Assert.True(explicitBackup.Recovered);
        Assert.Equal(100, explicitBackup.State!.Clock.ElapsedSeconds);
    }

    [Fact]
    public async Task AllGenerationsCorrupt_ReturnsCorruptErrorAndListFlagsSlot()
    {
        var manager = new SaveManager(this.tempDirectory, this.content, backupRetention: 0);
        await manager.SaveSlotAsync(this.CreateState(clockSeconds: 100), Metadata("corrupt-slot", "Campaign", 1));
        var path = Path.Combine(this.tempDirectory, "corrupt-slot.db");
        await using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE snapshots SET envelope = X'0102'";
            await command.ExecuteNonQueryAsync();
        }

        var load = await manager.LoadAsync("corrupt-slot");
        Assert.False(load.Success);
        Assert.Equal(SaveErrorCode.Corrupt, load.Code);
        Assert.NotNull(load.Error);
        var listed = Assert.Single(await manager.ListSavesAsync());
        Assert.True(listed.Corrupt);
    }

    [Fact]
    public async Task ContentValidation_RefusesMissingItemReferencesOnSaveAndLoad()
    {
        var missingItems = this.content with
        {
            Items = this.content.Items.Where(kvp => kvp.Key != "longsword").ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
        };
        var manager = new SaveManager(this.tempDirectory, this.content);
        var state = this.CreateState(withLongsword: true);
        Assert.True((await manager.SaveSlotAsync(state, Metadata("item-slot", "Campaign"))).Success);

        var loadMissing = await new SaveManager(this.tempDirectory, missingItems).LoadAsync("item-slot");
        Assert.False(loadMissing.Success);
        Assert.Equal(SaveErrorCode.MissingContent, loadMissing.Code);
        Assert.Contains("longsword", loadMissing.Error!, StringComparison.OrdinalIgnoreCase);

        var saveMissing = await new SaveManager(this.tempDirectory, missingItems).SaveSlotAsync(state, Metadata("item-slot-2", "Campaign"));
        Assert.False(saveMissing.Success);
        Assert.Equal(SaveErrorCode.MissingContent, saveMissing.Code);
    }

    [Fact]
    public async Task Journal_IsBoundedAndReadInOrder()
    {
        var manager = new SaveManager(this.tempDirectory, this.content, maxJournalEntries: 3);
        await manager.SaveSlotAsync(this.CreateState(), Metadata("journal-slot", "Campaign"));
        for (var i = 1; i <= 5; i++)
        {
            await manager.AppendJournalAsync("journal-slot", i * 10, "event", $"Entry {i}");
        }

        var journal = await manager.ReadJournalAsync("journal-slot");
        Assert.Equal(3, journal.Count);
        Assert.Equal(new[] { "Entry 3", "Entry 4", "Entry 5" }, journal.Select(e => e.Summary).ToArray());
        Assert.Equal(30, journal[0].ElapsedSeconds);
    }

    [Fact]
    public async Task DefaultSaveAsync_UsesGameIdSlotAndVersionTooNewIsRejected()
    {
        var manager = new SaveManager(this.tempDirectory, this.content);
        var state = this.CreateState(clockSeconds: 77);
        await manager.SaveAsync(state);
        var saveId = state.GameId.ToString("N");
        var loaded = await manager.LoadAsync(saveId);
        Assert.True(loaded.Success, loaded.Error);
        Assert.Equal(77, loaded.State!.Clock.ElapsedSeconds);

        var path = Path.Combine(this.tempDirectory, saveId + ".db");
        var futureEnvelope = MessagePackSerializer.Deserialize<SaveEnvelope>(SaveCodec.Serialize(state, schemaVersion: SaveCodec.CurrentSchemaVersion + 1));
        var futureBytes = MessagePackSerializer.Serialize(futureEnvelope);
        await using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE snapshots SET envelope = $bytes WHERE generation = (SELECT MAX(generation) FROM snapshots)";
            command.Parameters.AddWithValue("$bytes", futureBytes);
            await command.ExecuteNonQueryAsync();
        }

        var futureLoad = await manager.LoadAsync(saveId);
        Assert.False(futureLoad.Success);
        Assert.Equal(SaveErrorCode.VersionTooNew, futureLoad.Code);
    }
}
