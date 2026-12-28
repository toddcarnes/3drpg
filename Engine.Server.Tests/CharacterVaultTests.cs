namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class CharacterVaultTests : IDisposable
{
    private static readonly Lazy<GameContent> LazyContent = new(() =>
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        return new JsonContentLoader(Path.Combine(directory!.FullName, "Content")).LoadAsync().GetAwaiter().GetResult();
    });

    private readonly string tempDirectory;
    private readonly CharacterVault vault;

    public CharacterVaultTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-vault-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
        this.vault = new CharacterVault(Path.Combine(this.tempDirectory, "profiles.db"), LazyContent.Value);
    }

    public void Dispose()
    {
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

    private static Character CreateCharacter(Guid ownerId, string name = "Aria", int hp = 11)
        => new()
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Name = name,
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = AbilityScores.StandardArray,
            Progression = ProgressionInputs.LevelOne("fighter") with { HitPointGains = new[] { 10 } },
            CurrentHp = hp,
            MaxHp = 11,
        };

    [Fact]
    public async Task CreateGetListDelete_StoreVersionedVaultCharactersPerPlayer()
    {
        var owner = Guid.NewGuid();
        var character = CreateCharacter(owner);
        var created = await this.vault.CreateAsync(owner, character);
        Assert.True(created.Success, created.Error);
        Assert.Equal(1, created.Version);
        Assert.Equal(character.Id, created.Summary!.VaultCharacterId);
        Assert.Equal(1, created.Summary.CurrentVersion);

        var fetched = await this.vault.GetAsync(owner, character.Id);
        Assert.True(fetched.Success, fetched.Error);
        Assert.Equal("Aria", fetched.Character!.Name);
        Assert.Equal(character.Id, fetched.Character.Id);

        var otherOwner = Guid.NewGuid();
        Assert.Equal(VaultErrorCode.Forbidden, (await this.vault.GetAsync(otherOwner, character.Id)).Code);
        Assert.Empty(await this.vault.ListAsync(otherOwner));
        var listed = Assert.Single(await this.vault.ListAsync(owner));
        Assert.Equal("fighter", listed.ClassId);
        Assert.Equal(1, listed.Level);

        var duplicate = await this.vault.CreateAsync(owner, character);
        Assert.False(duplicate.Success);
        Assert.Equal(VaultErrorCode.Conflict, duplicate.Code);

        Assert.False(await this.vault.DeleteAsync(otherOwner, character.Id));
        Assert.True(await this.vault.DeleteAsync(owner, character.Id));
        Assert.Equal(VaultErrorCode.NotFound, (await this.vault.GetAsync(owner, character.Id)).Code);
        Assert.Empty(await this.vault.ListAsync(owner));
    }

    [Fact]
    public async Task Get_LegacyVaultCharacterWithStartingKit_ExpandsKitIntoItems()
    {
        var owner = Guid.NewGuid();
        var content = LazyContent.Value;
        var character = CreateCharacter(owner) with
        {
            Inventory = InventoryRules.AddItem(InventoryState.Empty, content.Items, "burglars-pack").Inventory,
        };
        var created = await this.vault.CreateAsync(owner, character);
        Assert.True(created.Success, created.Error);

        var fetched = await this.vault.GetAsync(owner, character.Id);
        Assert.True(fetched.Success, fetched.Error);
        var items = fetched.Character!.Inventory.Items;
        Assert.DoesNotContain(items, item => item.ItemId == "burglars-pack");
        Assert.Contains(items, item => item.ItemId == "backpack");
        Assert.Contains(items, item => item.ItemId == "candle" && item.Quantity == 10);
    }

    [Fact]
    public async Task SyncBack_FastForwardsWhenBaseMatchesAndCreatesBranchOnDivergence()
    {
        var owner = Guid.NewGuid();
        var original = CreateCharacter(owner);
        await this.vault.CreateAsync(owner, original);

        var campaignCopy = (await this.vault.ImportToCampaignAsync(owner, original.Id, Guid.NewGuid())).Character!;
        Assert.Equal(original.Id, campaignCopy.VaultCharacterId);
        Assert.Equal(1, campaignCopy.VaultBaseVersion);
        Assert.NotEqual(original.Id, campaignCopy.Id);

        var fastForward = await this.vault.SyncFromCampaignAsync(owner, original.Id, campaignCopy with { Name = "Aria Updated", CurrentHp = 7 }, 1);
        Assert.True(fastForward.Success, fastForward.Error);
        Assert.False(fastForward.BranchCreated);
        Assert.Equal(2, fastForward.Version);
        Assert.Equal(2, fastForward.Summary!.CurrentVersion);

        var current = await this.vault.GetAsync(owner, original.Id);
        Assert.Equal("Aria Updated", current.Character!.Name);
        Assert.Equal(7, current.Character.CurrentHp);
        var version1 = await this.vault.GetAsync(owner, original.Id, version: 1);
        Assert.Equal("Aria", version1.Character!.Name);
        Assert.Equal(11, version1.Character.CurrentHp);

        var divergedCharacter = fastForward.Character! with { Name = "Aria Branch", CurrentHp = 3 };
        var branch = await this.vault.SyncFromCampaignAsync(owner, original.Id, divergedCharacter, baseVersion: 1);
        Assert.True(branch.Success, branch.Error);
        Assert.True(branch.BranchCreated);
        Assert.Equal(1, branch.Version);
        Assert.NotEqual(original.Id, branch.Summary!.VaultCharacterId);
        Assert.Equal(VaultErrorCode.None, branch.Code);

        var currentAfterBranch = await this.vault.GetAsync(owner, original.Id);
        Assert.Equal("Aria Updated", currentAfterBranch.Character!.Name);
        var branchFetched = await this.vault.GetAsync(owner, branch.Summary.VaultCharacterId);
        Assert.Equal("Aria Branch", branchFetched.Character!.Name);
        var all = await this.vault.ListAsync(owner);
        Assert.Equal(2, all.Count);
        Assert.Contains(all, s => s.VaultCharacterId == original.Id && s.CurrentVersion == 2);
        Assert.Contains(all, s => s.VaultCharacterId == branch.Summary.VaultCharacterId && s.CurrentVersion == 1);

        Assert.Equal(VaultErrorCode.Forbidden, (await this.vault.ImportToCampaignAsync(Guid.NewGuid(), original.Id, Guid.NewGuid())).Code);
    }

    [Fact]
    public async Task CopyAsync_CreatesIndependentCopyWithProvenance()
    {
        var owner = Guid.NewGuid();
        var original = CreateCharacter(owner);
        var created = await this.vault.CreateAsync(owner, original);
        Assert.True(created.Success, created.Error);

        var copied = await this.vault.CopyAsync(owner, original.Id);
        Assert.True(copied.Success, copied.Error);
        var copyId = copied.Summary!.VaultCharacterId;
        Assert.NotEqual(original.Id, copyId);
        Assert.True(copied.Summary.Provenance!.IsCopy);
        Assert.False(copied.Summary.Provenance.IsBranch);
        Assert.Equal(original.Id, copied.Summary.Provenance.OriginVaultCharacterId);
        Assert.Equal(1, copied.Version);

        var updatedCopy = copied.Character! with { CurrentHp = 4 };
        var synced = await this.vault.SyncFromCampaignAsync(owner, copyId, updatedCopy, 1);
        Assert.True(synced.Success, synced.Error);
        Assert.Equal(2, synced.Summary!.CurrentVersion);
        Assert.True(synced.Summary.Provenance!.IsCopy);
        Assert.Equal(original.Id, synced.Summary.Provenance.OriginVaultCharacterId);
        Assert.Equal(11, (await this.vault.GetAsync(owner, original.Id)).Character!.CurrentHp);
        Assert.Equal(4, (await this.vault.GetAsync(owner, copyId)).Character!.CurrentHp);
    }

    [Fact]
    public async Task LegacyRowsWithoutProvenance_BackfillEarliestOriginalAndLeaveOthersLegacy()
    {
        var owner = Guid.NewGuid();
        var first = CreateCharacter(owner);
        var second = CreateCharacter(owner);
        var third = CreateCharacter(owner);
        Assert.True((await this.vault.CreateAsync(owner, first)).Success);
        Assert.True((await this.vault.CreateAsync(owner, second)).Success);
        Assert.True((await this.vault.CreateAsync(owner, third)).Success);

        // Simulate pre-provenance rows: all provenance_json = '{}' with distinct creation times.
        await using (var connection = new SqliteConnection($"Data Source={this.vault.DatabasePath};Mode=ReadWrite"))
        {
            await connection.OpenAsync();
            await using var update = connection.CreateCommand();
            update.CommandText = @"
                UPDATE vault_characters SET provenance_json = '{}';
                UPDATE vault_characters SET created_at = $first WHERE character_id = $firstId;
                UPDATE vault_characters SET created_at = $second WHERE character_id = $secondId;
                UPDATE vault_characters SET created_at = $third WHERE character_id = $thirdId;";
            var now = DateTime.UtcNow.Ticks;
            update.Parameters.AddWithValue("$first", now - 3000);
            update.Parameters.AddWithValue("$second", now - 2000);
            update.Parameters.AddWithValue("$third", now - 1000);
            update.Parameters.AddWithValue("$firstId", first.Id.ToString());
            update.Parameters.AddWithValue("$secondId", second.Id.ToString());
            update.Parameters.AddWithValue("$thirdId", third.Id.ToString());
            await update.ExecuteNonQueryAsync();
        }

        var listed = await this.vault.ListAsync(owner);
        Assert.Equal(3, listed.Count);
        Assert.True(Assert.Single(listed, row => row.VaultCharacterId == first.Id).Provenance?.IsOriginal == true);
        Assert.Null(Assert.Single(listed, row => row.VaultCharacterId == second.Id).Provenance);
        Assert.Null(Assert.Single(listed, row => row.VaultCharacterId == third.Id).Provenance);

        // Repeated listing is idempotent and does not promote extra rows.
        var listedAgain = await this.vault.ListAsync(owner);
        Assert.Single(listedAgain, row => row.Provenance?.IsOriginal == true);
        Assert.Equal(2, listedAgain.Count(row => row.Provenance?.IsOriginal != true));
    }

    [Fact]
    public async Task ProvenanceAndOrphanCleanup_DeleteOnlyUnreferencedBranches()
    {
        var owner = Guid.NewGuid();
        var original = CreateCharacter(owner);
        await this.vault.CreateAsync(owner, original);
        var campaignCopy = (await this.vault.ImportToCampaignAsync(owner, original.Id, Guid.NewGuid())).Character!;
        var provenance = new VaultCharacterProvenance(
            CampaignId: "watchtower-frontier",
            CampaignName: "Watchtower Frontier Tutorial",
            WorldName: "Test World",
            SourceSaveId: "save-a",
            SourceSaveName: "Save A");

        var fastForward = await this.vault.SyncFromCampaignAsync(owner, original.Id, campaignCopy with { CurrentHp = 8 }, 1, provenance);
        Assert.True(fastForward.Success, fastForward.Error);
        Assert.False(fastForward.BranchCreated);
        Assert.False(fastForward.Summary!.Provenance?.IsBranch ?? false);
        Assert.Equal("save-a", fastForward.Summary.Provenance?.SourceSaveId);

        var branch = await this.vault.SyncFromCampaignAsync(owner, original.Id, campaignCopy with { CurrentHp = 3 }, baseVersion: 1, provenance: provenance);
        Assert.True(branch.Success, branch.Error);
        Assert.True(branch.BranchCreated);
        var branchId = branch.Summary!.VaultCharacterId;
        Assert.True(branch.Summary.Provenance!.IsBranch);
        Assert.Equal(original.Id, branch.Summary.Provenance.OriginVaultCharacterId);
        Assert.Equal("watchtower-frontier", branch.Summary.Provenance.CampaignId);
        Assert.Equal("save-a", branch.Summary.Provenance.SourceSaveId);

        // Branch is still linked by its source save (save-a exists), so cleanup must keep it.
        var kept = await this.vault.DeleteOrphanedBranchesAsync(new[] { "save-a", "save-b" }, new[] { branchId });
        Assert.Equal(0, kept);
        Assert.Equal(2, (await this.vault.ListAsync(owner)).Count);

        // Unreferenced branch whose source save is gone is deleted; original/standalone rows remain.
        var deleted = await this.vault.DeleteOrphanedBranchesAsync(new[] { "other-save" }, new[] { original.Id });
        Assert.Equal(1, deleted);
        var remaining = await this.vault.ListAsync(owner);
        var onlyOriginal = Assert.Single(remaining);
        Assert.Equal(original.Id, onlyOriginal.VaultCharacterId);
        Assert.False(onlyOriginal.Provenance?.IsBranch ?? false);
    }
}
