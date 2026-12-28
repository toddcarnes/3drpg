// <copyright file="SaveManager.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using System.Globalization;
using System.Text.RegularExpressions;
using Engine.Core.Abstractions;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

/// <summary>
/// SQLite save manager implementing one WAL-mode file per campaign save, queryable metadata,
/// current+backup snapshot generations, checksum validation/recovery, bounded journal, and content validation.
/// </summary>
public sealed class SaveManager : ISaveManager
{
    private static readonly Regex SaveIdPattern = new("^[A-Za-z0-9._-]+$", RegexOptions.Compiled);
    private readonly string savesDirectory;
    private readonly GameContent? content;
    private readonly int backupRetention;
    private readonly int maxJournalEntries;
    private readonly IReadOnlyList<ISaveUpcaster> upcasters;
    private readonly bool compressSnapshots;
    private readonly Dictionary<string, SemaphoreSlim> fileLocks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="SaveManager"/> class.
    /// </summary>
    /// <param name="savesDirectory">Directory containing SQLite save files.</param>
    /// <param name="content">Optional loaded content for reference validation on save/load.</param>
    /// <param name="backupRetention">Number of previous generations retained in addition to current (default 9, keeping 10 recent checkpoints).</param>
    /// <param name="maxJournalEntries">Maximum journal rows retained per save.</param>
    /// <param name="upcasters">Optional snapshot upcasters for older schema versions.</param>
    /// <param name="compressSnapshots">Whether snapshot payloads are GZip compressed.</param>
    public SaveManager(
        string savesDirectory,
        GameContent? content = null,
        int backupRetention = 9,
        int maxJournalEntries = 1000,
        IEnumerable<ISaveUpcaster>? upcasters = null,
        bool compressSnapshots = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(savesDirectory);
        if (backupRetention < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(backupRetention));
        }

        if (maxJournalEntries < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxJournalEntries));
        }

        this.savesDirectory = savesDirectory;
        this.content = content;
        this.backupRetention = backupRetention;
        this.maxJournalEntries = maxJournalEntries;
        this.upcasters = upcasters?.ToArray() ?? Array.Empty<ISaveUpcaster>();
        this.compressSnapshots = compressSnapshots;
        Directory.CreateDirectory(savesDirectory);
    }

    /// <summary>Gets the saves directory.</summary>
    public string SavesDirectory => this.savesDirectory;

    /// <summary>Gets the backup retention count.</summary>
    public int BackupRetention => this.backupRetention;

    /// <inheritdoc/>
    public async Task SaveAsync(GameState state, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        var saveId = state.GameId.ToString("N");
        var existing = await this.TryReadMetaAsync(saveId, cancellationToken);
        var now = DateTime.UtcNow;
        var metadata = new SaveMetadata(
            saveId,
            existing?.DisplayName ?? $"Campaign {saveId[..8]}",
            existing?.CreatedAt ?? now,
            now,
            state.Clock.ElapsedSeconds,
            state.GameId,
            state.CurrentSceneId,
            BuildPartySummary(state),
            this.content?.Version.Hash ?? string.Empty,
            SaveCodec.CurrentSchemaVersion);
        var result = await this.SaveSlotAsync(state, metadata, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException(result.Error ?? "Save failed.");
        }
    }

    /// <inheritdoc/>
    public Task<SaveOperationResult> SaveSlotAsync(GameState state, SaveMetadata metadata, CancellationToken cancellationToken = default)
        => this.SaveSlotAsync(state, metadata, contentOverride: null, cancellationToken);

    /// <summary>Persists a save slot using an explicit per-session GameContent for reference validation.</summary>
    /// <param name="state">Game state.</param>
    /// <param name="metadata">Save slot metadata.</param>
    /// <param name="contentOverride">Optional per-session composed content (falls back to default content).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Save operation result.</returns>
    public async Task<SaveOperationResult> SaveSlotAsync(
        GameState state,
        SaveMetadata metadata,
        GameContent? contentOverride,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(metadata);
        if (!SaveIdPattern.IsMatch(metadata.SaveId))
        {
            return new SaveOperationResult(false, metadata, SaveErrorCode.Io, $"Invalid save id '{metadata.SaveId}'.");
        }

        var effectiveContent = contentOverride ?? this.content;
        if (effectiveContent is not null)
        {
            var errors = SaveCodec.ValidateContentReferences(state, effectiveContent);
            if (errors.Count > 0)
            {
                return new SaveOperationResult(false, metadata, SaveErrorCode.MissingContent, string.Join("; ", errors));
            }
        }

        byte[] envelope;
        try
        {
            envelope = SaveCodec.Serialize(state, metadata.ContentFingerprint, this.compressSnapshots);
        }
        catch (Exception ex)
        {
            return new SaveOperationResult(false, metadata, SaveErrorCode.Io, $"Serialization failed: {ex.Message}");
        }

        var gate = this.GetLock(metadata.SaveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var path = this.GetSavePath(metadata.SaveId);
            await using var connection = await OpenConnectionAsync(path, create: true, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            var existingCreatedAt = await ReadMetaValueAsync(connection, transaction, "created_at", cancellationToken);
            var createdAt = metadata.CreatedAt == default
                ? DateTime.UtcNow
                : metadata.CreatedAt;
            var updatedAt = metadata.UpdatedAt == default ? DateTime.UtcNow : metadata.UpdatedAt;
            await InsertSnapshotAsync(connection, transaction, envelope, updatedAt, metadata.LastSaveWasAutosave, cancellationToken);
            await PruneBackupsAsync(connection, transaction, cancellationToken);
            await SetMetaAsync(connection, transaction, "schema_version", SaveCodec.CurrentSchemaVersion.ToString(CultureInfo.InvariantCulture), cancellationToken);
            await SetMetaAsync(connection, transaction, "game_id", state.GameId.ToString(), cancellationToken);
            await SetMetaAsync(connection, transaction, "content_fingerprint", metadata.ContentFingerprint ?? string.Empty, cancellationToken);
            await SetMetaAsync(connection, transaction, "created_at", existingCreatedAt ?? createdAt.ToString("O", CultureInfo.InvariantCulture), cancellationToken);
            await SetMetaAsync(connection, transaction, "updated_at", updatedAt.ToString("O", CultureInfo.InvariantCulture), cancellationToken);
            await SetMetaAsync(connection, transaction, "display_name", metadata.DisplayName ?? metadata.SaveId, cancellationToken);
            await SetMetaAsync(connection, transaction, "last_save_was_autosave", metadata.LastSaveWasAutosave ? "true" : "false", cancellationToken);
            var existingTag = await ReadMetaValueAsync(connection, transaction, "tag", cancellationToken);
            var tagToWrite = metadata.Tag ?? existingTag;
            if (tagToWrite is not null)
            {
                await SetMetaAsync(connection, transaction, "tag", tagToWrite, cancellationToken);
            }

            await SetMetaAsync(connection, transaction, "scene_id", metadata.SceneId ?? string.Empty, cancellationToken);
            await SetMetaAsync(connection, transaction, "elapsed_seconds", state.Clock.ElapsedSeconds.ToString(CultureInfo.InvariantCulture), cancellationToken);
            await SetMetaAsync(connection, transaction, "party_summary", metadata.PartySummary ?? string.Empty, cancellationToken);
            if (!string.IsNullOrWhiteSpace(metadata.CampaignId))
            {
                await SetMetaAsync(connection, transaction, "campaign_id", metadata.CampaignId, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(metadata.CampaignVersion))
            {
                await SetMetaAsync(connection, transaction, "campaign_version", metadata.CampaignVersion, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(metadata.CampaignHash))
            {
                await SetMetaAsync(connection, transaction, "campaign_hash", metadata.CampaignHash, cancellationToken);
            }

            if (metadata.ModPackIds is not null)
            {
                await SetMetaAsync(connection, transaction, "mod_pack_ids_json", JsonConvert.SerializeObject(metadata.ModPackIds), cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(metadata.WorldgenThemeId))
            {
                await SetMetaAsync(connection, transaction, "worldgen_theme_id", metadata.WorldgenThemeId, cancellationToken);
            }

            if (metadata.WorldSeed.HasValue)
            {
                await SetMetaAsync(connection, transaction, "world_seed", metadata.WorldSeed.Value.ToString(CultureInfo.InvariantCulture), cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(metadata.WorldgenPresetId))
            {
                await SetMetaAsync(connection, transaction, "worldgen_preset_id", metadata.WorldgenPresetId, cancellationToken);
            }

            if (metadata.HostPlayerId.HasValue)
            {
                await SetMetaAsync(connection, transaction, "host_player_id", metadata.HostPlayerId.Value.ToString(), cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(metadata.WorldName))
            {
                await SetMetaAsync(connection, transaction, "world_name", metadata.WorldName, cancellationToken);
            }

            await SetMetaAsync(connection, transaction, "milestone_leveling", metadata.MilestoneLeveling ? "true" : "false", cancellationToken);
            var linkedVaultIds = CollectLinkedVaultCharacterIds(state);
            await SetMetaAsync(connection, transaction, "linked_vault_character_ids_json", JsonConvert.SerializeObject(linkedVaultIds), cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return new SaveOperationResult(true, metadata with { CreatedAt = createdAt, UpdatedAt = updatedAt, LinkedVaultCharacterIds = linkedVaultIds });
        }
        catch (Exception ex)
        {
            return new SaveOperationResult(false, metadata, SaveErrorCode.Io, ex.Message);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc/>
    public async Task<SaveLoadOutcome> LoadAsync(string saveId, CancellationToken cancellationToken = default)
    {
        return await this.LoadCoreAsync(saveId, preferBackup: false, contentOverride: null, cancellationToken);
    }

    /// <summary>Loads a save slot validating content references against a specific composed GameContent.</summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="contentOverride">Composed per-session GameContent.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Load outcome.</returns>
    public async Task<SaveLoadOutcome> LoadAsync(string saveId, GameContent? contentOverride, CancellationToken cancellationToken = default)
    {
        return await this.LoadCoreAsync(saveId, preferBackup: false, contentOverride, cancellationToken);
    }

    /// <summary>Creates an automatic timestamped backup copy of a save file before modifying its mod list.</summary>
    /// <param name="saveId">Source save slot id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Path to created backup file, or null if source save does not exist.</returns>
    public async Task<string?> CreateBackupCopyAsync(string saveId, CancellationToken cancellationToken = default)
    {
        if (!SaveIdPattern.IsMatch(saveId))
        {
            return null;
        }

        var gate = this.GetLock(saveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var sourcePath = this.GetSavePath(saveId);
            if (!File.Exists(sourcePath))
            {
                return null;
            }

            var backupsDir = Path.Combine(this.savesDirectory, "backups");
            Directory.CreateDirectory(backupsDir);
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var backupPath = Path.Combine(backupsDir, $"{saveId}.pre-mod-change-{stamp}.db");
            SqliteConnection.ClearAllPools();
            File.Copy(sourcePath, backupPath, overwrite: true);
            return backupPath;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Explicitly loads the previous generation backup snapshot for a save slot.
    /// </summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Load outcome.</returns>
    public async Task<SaveLoadOutcome> LoadBackupAsync(string saveId, CancellationToken cancellationToken = default)
    {
        return await this.LoadCoreAsync(saveId, preferBackup: true, contentOverride: null, cancellationToken);
    }

    /// <summary>
    /// Explicitly loads the previous generation backup snapshot for a save slot using explicit session content.
    /// </summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="contentOverride">Session composed content.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Load outcome.</returns>
    public async Task<SaveLoadOutcome> LoadBackupAsync(string saveId, GameContent contentOverride, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contentOverride);
        return await this.LoadCoreAsync(saveId, preferBackup: true, contentOverride, cancellationToken);
    }

    /// <summary>Loads a specific snapshot generation for a save slot (0 = newest, 1 = one checkpoint older, ...).</summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="generationIndex">Zero-based generation index ordered newest first.</param>
    /// <param name="contentOverride">Optional composed session content.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Load outcome.</returns>
    public async Task<SaveLoadOutcome> LoadGenerationAsync(
        string saveId,
        int generationIndex,
        GameContent? contentOverride = null,
        CancellationToken cancellationToken = default)
    {
        if (generationIndex < 0)
        {
            return new SaveLoadOutcome(false, Code: SaveErrorCode.NotFound, Error: "Generation index cannot be negative.");
        }

        return await this.LoadCoreAsync(saveId, preferBackup: false, contentOverride, cancellationToken, generationSkip: generationIndex);
    }

    /// <summary>Lists recoverable snapshot generations for a save slot, newest first.</summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Generation metadata ordered newest first.</returns>
    public async Task<IReadOnlyList<SaveGenerationMetadata>> ListGenerationsAsync(string saveId, CancellationToken cancellationToken = default)
    {
        var result = new List<SaveGenerationMetadata>();
        if (!SaveIdPattern.IsMatch(saveId))
        {
            return result;
        }

        var gate = this.GetLock(saveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var path = this.GetSavePath(saveId);
            if (!File.Exists(path))
            {
                return result;
            }

            await using var connection = await OpenConnectionAsync(path, create: false, cancellationToken);
            var rows = new List<(long Generation, DateTime CreatedAt, byte[] Envelope, bool IsAutosave)>();
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT generation, created_at, envelope, is_autosave FROM snapshots ORDER BY generation DESC";
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    rows.Add((reader.GetInt64(0), new DateTime(reader.GetInt64(1), DateTimeKind.Utc), (byte[])reader[2], reader.GetInt64(3) != 0));
                }
            }

            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                long elapsed = 0;
                string? sceneId = null;
                try
                {
                    var decoded = SaveCodec.Decode(row.Envelope, this.upcasters);
                    elapsed = decoded.State.Clock.ElapsedSeconds;
                    sceneId = decoded.State.CurrentSceneId;
                }
                catch (Exception)
                {
                }

                result.Add(new SaveGenerationMetadata(index, row.Generation, row.CreatedAt, elapsed, sceneId, row.IsAutosave));
            }
        }
        catch (Exception)
        {
        }
        finally
        {
            gate.Release();
        }

        return result;
    }

    /// <summary>Returns whether a save slot has a previous snapshot generation available for recovery.</summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when at least one older snapshot generation exists.</returns>
    public async Task<bool> HasPreviousGenerationAsync(string saveId, CancellationToken cancellationToken = default)
    {
        if (!SaveIdPattern.IsMatch(saveId))
        {
            return false;
        }

        var gate = this.GetLock(saveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var path = this.GetSavePath(saveId);
            if (!File.Exists(path))
            {
                return false;
            }

            await using var connection = await OpenConnectionAsync(path, create: false, cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM snapshots";
            var count = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken) ?? 0L, CultureInfo.InvariantCulture);
            return count > 1;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SaveMetadata>> ListSavesAsync(CancellationToken cancellationToken = default)
    {
        var saves = new List<SaveMetadata>();
        if (!Directory.Exists(this.savesDirectory))
        {
            return saves;
        }

        foreach (var file in Directory.GetFiles(this.savesDirectory, "*.db").OrderBy(f => f, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var saveId = Path.GetFileNameWithoutExtension(file);
            var metadata = await this.TryReadMetaAsync(saveId, cancellationToken);
            if (metadata is null)
            {
                var info = new FileInfo(file);
                saves.Add(new SaveMetadata(saveId, saveId, info.CreationTimeUtc, info.LastWriteTimeUtc, 0, Guid.Empty, null, string.Empty, string.Empty, 0, Corrupt: true));
                continue;
            }

            var corrupt = false;
            IReadOnlyList<Guid>? linkedVaultIds = metadata.LinkedVaultCharacterIds;
            try
            {
                await using var connection = await OpenConnectionAsync(file, create: false, cancellationToken);
                var latest = await ReadLatestEnvelopeAsync(connection, null, 0, cancellationToken);
                if (latest is null)
                {
                    corrupt = true;
                }
                else
                {
                    var decoded = SaveCodec.Decode(latest, this.upcasters);
                    linkedVaultIds ??= CollectLinkedVaultCharacterIds(decoded.State);
                }
            }
            catch (Exception)
            {
                corrupt = true;
            }

            saves.Add(metadata with
            {
                Corrupt = corrupt,
                NeedsMigration = metadata.SchemaVersion < SaveCodec.CurrentSchemaVersion,
                LinkedVaultCharacterIds = linkedVaultIds,
            });
        }

        return saves.OrderByDescending(m => m.UpdatedAt).ToArray();
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteSaveAsync(string saveId, CancellationToken cancellationToken = default)
    {
        if (!SaveIdPattern.IsMatch(saveId))
        {
            return false;
        }

        var gate = this.GetLock(saveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var path = this.GetSavePath(saveId);
            var removedBackups = DeleteBackupFiles(saveId);
            if (!File.Exists(path))
            {
                this.fileLocks.Remove(saveId);
                return removedBackups;
            }

            SqliteConnection.ClearAllPools();
            File.Delete(path);
            foreach (var suffix in new[] { "-wal", "-shm" })
            {
                var sidecar = path + suffix;
                if (File.Exists(sidecar))
                {
                    File.Delete(sidecar);
                }
            }

            this.fileLocks.Remove(saveId);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        finally
        {
            gate.Release();
        }
    }

    private bool DeleteBackupFiles(string saveId)
    {
        var backupsDir = Path.Combine(this.savesDirectory, "backups");
        if (!Directory.Exists(backupsDir))
        {
            return false;
        }

        var removed = false;
        var prefix = $"{saveId}.pre-mod-change-";
        foreach (var file in Directory.EnumerateFiles(backupsDir, $"{prefix}*", SearchOption.TopDirectoryOnly).ToArray())
        {
            var name = Path.GetFileName(file);
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                File.Delete(file);
                foreach (var suffix in new[] { "-wal", "-shm" })
                {
                    var sidecar = file + suffix;
                    if (File.Exists(sidecar))
                    {
                        File.Delete(sidecar);
                    }
                }

                removed = true;
            }
            catch (IOException)
            {
            }
        }

        return removed;
    }

    /// <summary>
    /// Renames a save slot's display name without changing its snapshot, tag, or updated timestamp.
    /// </summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="displayName">Validated display name.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when the slot was updated.</returns>
    public async Task<bool> RenameSaveAsync(string saveId, string displayName, CancellationToken cancellationToken = default)
    {
        if (!SaveIdPattern.IsMatch(saveId) || string.IsNullOrWhiteSpace(displayName))
        {
            return false;
        }

        var gate = this.GetLock(saveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var path = this.GetSavePath(saveId);
            if (!File.Exists(path))
            {
                return false;
            }

            await using var connection = await OpenConnectionAsync(path, create: false, cancellationToken);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            await SetMetaAsync(connection, transaction, "display_name", displayName, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Sets or clears a save slot's player tag without changing its snapshot or updated timestamp.
    /// </summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="tag">Normalized tag, or null/blank to clear.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when the slot was updated.</returns>
    public async Task<bool> SetSaveTagAsync(string saveId, string? tag, CancellationToken cancellationToken = default)
    {
        if (!SaveIdPattern.IsMatch(saveId))
        {
            return false;
        }

        var gate = this.GetLock(saveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var path = this.GetSavePath(saveId);
            if (!File.Exists(path))
            {
                return false;
            }

            await using var connection = await OpenConnectionAsync(path, create: false, cancellationToken);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            await SetMetaAsync(connection, transaction, "tag", tag ?? string.Empty, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Detaches a deleted Vault character link from a save slot's latest snapshot and metadata.
    /// </summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="vaultCharacterId">Vault character id to detach.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when the save was updated or did not reference the vault id.</returns>
    public async Task<bool> DetachVaultCharacterAsync(
        string saveId,
        Guid vaultCharacterId,
        CancellationToken cancellationToken = default)
    {
        if (!SaveIdPattern.IsMatch(saveId))
        {
            return false;
        }

        var gate = this.GetLock(saveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var path = this.GetSavePath(saveId);
            if (!File.Exists(path))
            {
                return false;
            }

            await using var connection = await OpenConnectionAsync(path, create: false, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var envelope = await ReadLatestEnvelopeAsync(connection, null, 0, cancellationToken);
            if (envelope is null)
            {
                return false;
            }

            SaveDecodeResult decoded;
            try
            {
                decoded = SaveCodec.Decode(envelope, this.upcasters);
            }
            catch (InvalidDataException)
            {
                return false;
            }

            var characters = new Dictionary<Guid, Character>(decoded.State.Characters);
            var changed = false;
            foreach (var kvp in characters.ToArray())
            {
                if (kvp.Value.VaultCharacterId == vaultCharacterId)
                {
                    characters[kvp.Key] = kvp.Value with { VaultCharacterId = null, VaultBaseVersion = null };
                    changed = true;
                }
            }

            if (!changed)
            {
                return true;
            }

            var updatedState = decoded.State with { Characters = characters };
            var updatedEnvelope = SaveCodec.Serialize(updatedState, decoded.Envelope.ContentFingerprint, this.compressSnapshots);
            var linkedVaultIds = CollectLinkedVaultCharacterIds(updatedState);
            var now = DateTime.UtcNow;
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            await InsertSnapshotAsync(connection, transaction, updatedEnvelope, now, isAutosave: false, cancellationToken);
            await SetMetaAsync(connection, transaction, "updated_at", now.ToString("O", CultureInfo.InvariantCulture), cancellationToken);
            await SetMetaAsync(connection, transaction, "linked_vault_character_ids_json", JsonConvert.SerializeObject(linkedVaultIds), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is SqliteException or IOException or InvalidOperationException)
        {
            return false;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Duplicates a save slot into a new slot file, copying the latest snapshot and metadata while
    /// marking the copy as manual and resetting its timestamps.
    /// </summary>
    /// <param name="sourceSaveId">Source save slot id.</param>
    /// <param name="targetSaveId">New target save slot id.</param>
    /// <param name="displayName">Display name for the copy.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Save result containing metadata for the copy.</returns>
    public async Task<SaveOperationResult> DuplicateSaveAsync(
        string sourceSaveId,
        string targetSaveId,
        string displayName,
        CancellationToken cancellationToken = default)
    {
        if (!SaveIdPattern.IsMatch(sourceSaveId) || !SaveIdPattern.IsMatch(targetSaveId))
        {
            return new SaveOperationResult(false, null, SaveErrorCode.Io, "Invalid save id.");
        }

        byte[]? envelope;
        Dictionary<string, string> sourceMeta;
        var sourceGate = this.GetLock(sourceSaveId);
        await sourceGate.WaitAsync(cancellationToken);
        try
        {
            var sourcePath = this.GetSavePath(sourceSaveId);
            if (!File.Exists(sourcePath))
            {
                return new SaveOperationResult(false, null, SaveErrorCode.NotFound, "Source save slot was not found.");
            }

            await using var sourceConnection = await OpenConnectionAsync(sourcePath, create: false, cancellationToken);
            envelope = await ReadLatestEnvelopeAsync(sourceConnection, null, 0, cancellationToken);
            sourceMeta = await ReadMetaDictionaryAsync(sourceConnection, cancellationToken);
            if (envelope is null || sourceMeta.Count == 0)
            {
                return new SaveOperationResult(false, null, SaveErrorCode.Corrupt, "Source save slot is corrupt and cannot be duplicated.");
            }
        }
        finally
        {
            sourceGate.Release();
        }

        var targetGate = this.GetLock(targetSaveId);
        await targetGate.WaitAsync(cancellationToken);
        try
        {
            var targetPath = this.GetSavePath(targetSaveId);
            if (File.Exists(targetPath))
            {
                return new SaveOperationResult(false, null, SaveErrorCode.Io, $"Save slot '{targetSaveId}' already exists.");
            }

            var now = DateTime.UtcNow;
            await using var targetConnection = await OpenConnectionAsync(targetPath, create: true, cancellationToken);
            await EnsureSchemaAsync(targetConnection, cancellationToken);
            await using var transaction = (SqliteTransaction)await targetConnection.BeginTransactionAsync(cancellationToken);
            await InsertSnapshotAsync(targetConnection, transaction, envelope, now, isAutosave: false, cancellationToken);
            foreach (var pair in sourceMeta)
            {
                var value = pair.Key switch
                {
                    "created_at" => now.ToString("O", CultureInfo.InvariantCulture),
                    "updated_at" => now.ToString("O", CultureInfo.InvariantCulture),
                    "display_name" => displayName,
                    "last_save_was_autosave" => "false",
                    _ => pair.Value,
                };
                await SetMetaAsync(targetConnection, transaction, pair.Key, value, cancellationToken);
            }

            await SetMetaAsync(targetConnection, transaction, "created_at", now.ToString("O", CultureInfo.InvariantCulture), cancellationToken);
            await SetMetaAsync(targetConnection, transaction, "updated_at", now.ToString("O", CultureInfo.InvariantCulture), cancellationToken);
            await SetMetaAsync(targetConnection, transaction, "display_name", displayName, cancellationToken);
            await SetMetaAsync(targetConnection, transaction, "last_save_was_autosave", "false", cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            return new SaveOperationResult(false, null, SaveErrorCode.Io, ex.Message);
        }
        finally
        {
            targetGate.Release();
        }

        var createdMeta = await this.TryReadMetaAsync(targetSaveId, cancellationToken);
        return createdMeta is null
            ? new SaveOperationResult(false, null, SaveErrorCode.Io, "Could not read duplicated save metadata.")
            : new SaveOperationResult(true, createdMeta);
    }

    /// <summary>
    /// Appends a bounded non-authoritative journal entry to a save slot.
    /// </summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="elapsedSeconds">Game clock elapsed seconds.</param>
    /// <param name="kind">Event kind.</param>
    /// <param name="summary">Summary text.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the write.</returns>
    public async Task AppendJournalAsync(
        string saveId,
        long elapsedSeconds,
        string kind,
        string summary,
        CancellationToken cancellationToken = default)
    {
        if (!SaveIdPattern.IsMatch(saveId))
        {
            throw new ArgumentException($"Invalid save id '{saveId}'.", nameof(saveId));
        }

        var gate = this.GetLock(saveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var path = this.GetSavePath(saveId);
            await using var connection = await OpenConnectionAsync(path, create: true, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            await using (var insert = connection.CreateCommand())
            {
                insert.Transaction = transaction;
                insert.CommandText = "INSERT INTO journal (elapsed_seconds, kind, summary, created_at) VALUES ($elapsed, $kind, $summary, $created)";
                insert.Parameters.AddWithValue("$elapsed", elapsedSeconds);
                insert.Parameters.AddWithValue("$kind", kind);
                insert.Parameters.AddWithValue("$summary", summary);
                insert.Parameters.AddWithValue("$created", DateTime.UtcNow.Ticks);
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            if (this.maxJournalEntries >= 0)
            {
                await using var trim = connection.CreateCommand();
                trim.Transaction = transaction;
                trim.CommandText = "DELETE FROM journal WHERE id NOT IN (SELECT id FROM journal ORDER BY id DESC LIMIT $max)";
                trim.Parameters.AddWithValue("$max", this.maxJournalEntries);
                await trim.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Reads journal entries in chronological order.
    /// </summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Journal entries.</returns>
    public async Task<IReadOnlyList<SaveJournalEntry>> ReadJournalAsync(string saveId, CancellationToken cancellationToken = default)
    {
        var path = this.GetSavePath(saveId);
        if (!File.Exists(path))
        {
            return Array.Empty<SaveJournalEntry>();
        }

        var entries = new List<SaveJournalEntry>();
        await using var connection = await OpenConnectionAsync(path, create: false, cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, elapsed_seconds, kind, summary, created_at FROM journal ORDER BY id";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            entries.Add(new SaveJournalEntry(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.GetString(2),
                reader.GetString(3),
                new DateTime(reader.GetInt64(4), DateTimeKind.Utc)));
        }

        return entries;
    }

    private async Task<SaveLoadOutcome> LoadCoreAsync(
        string saveId,
        bool preferBackup,
        GameContent? contentOverride,
        CancellationToken cancellationToken,
        int generationSkip = 0)
    {
        if (!SaveIdPattern.IsMatch(saveId))
        {
            return new SaveLoadOutcome(false, Code: SaveErrorCode.NotFound, Error: $"Invalid save id '{saveId}'.");
        }

        var path = this.GetSavePath(saveId);
        if (!File.Exists(path))
        {
            return new SaveLoadOutcome(false, Code: SaveErrorCode.NotFound, Error: $"Save slot '{saveId}' was not found.");
        }

        var gate = this.GetLock(saveId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var metadata = await this.TryReadMetaAsync(saveId, cancellationToken) ?? new SaveMetadata(saveId, saveId, DateTime.UtcNow, DateTime.UtcNow, 0, Guid.Empty, null, string.Empty, string.Empty, 0);
            await using var connection = await OpenConnectionAsync(path, create: false, cancellationToken);
            var generations = new List<(long Generation, byte[] Envelope)>();
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT generation, envelope FROM snapshots ORDER BY generation DESC";
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    generations.Add((reader.GetInt64(0), (byte[])reader[1]));
                }
            }

            if (generations.Count == 0)
            {
                return new SaveLoadOutcome(false, Metadata: metadata with { Corrupt = true }, Code: SaveErrorCode.Corrupt, Error: "Save contains no snapshot generations.");
            }

            var skipCount = generationSkip > 0 ? generationSkip : (preferBackup ? 1 : 0);
            var candidates = generations.Skip(skipCount).ToList();
            if (candidates.Count == 0)
            {
                return new SaveLoadOutcome(false, Metadata: metadata with { Corrupt = true }, Code: SaveErrorCode.Corrupt, Error: "No backup snapshot generation is available.");
            }

            var newestGeneration = generations[0].Generation;
            Exception? lastError = null;
            foreach (var candidate in candidates)
            {
                try
                {
                    var decoded = SaveCodec.Decode(candidate.Envelope, this.upcasters);
                    var effectiveContent = contentOverride ?? this.content;
                    if (effectiveContent is not null)
                    {
                        var errors = SaveCodec.ValidateContentReferences(decoded.State, effectiveContent);
                        if (errors.Count > 0)
                        {
                            return new SaveLoadOutcome(
                                false,
                                Metadata: metadata,
                                Code: SaveErrorCode.MissingContent,
                                Error: string.Join("; ", errors),
                                Warnings: decoded.Warnings);
                        }
                    }

                    var warnings = decoded.Warnings.ToList();
                    var recovered = candidate.Generation != newestGeneration || preferBackup || skipCount > 0;
                    if (recovered)
                    {
                        warnings.Add($"Recovered from backup checkpoint snapshot generation {candidate.Generation} (newest was generation {newestGeneration}).");
                    }

                    var restoredState = decoded.State;
                    var incompleteCharacterIds = new List<Guid>();
                    if (effectiveContent is not null && restoredState.Characters.Count > 0)
                    {
                        var updatedCharacters = new Dictionary<Guid, Character>(restoredState.Characters);
                        var anyCharacterUpdated = false;
                        foreach (var kvp in restoredState.Characters)
                        {
                            var audited = kvp.Value;
                            var audit = CharacterAuditRules.Audit(kvp.Value, effectiveContent);
                            if (audit.HasDeterministicRepairs)
                            {
                                audited = CharacterAuditRules.ApplyDeterministicRepairs(audited, effectiveContent);
                                anyCharacterUpdated = true;
                                warnings.Add($"Auto-repaired deterministic grants for '{kvp.Value.Name}'.");
                            }

                            var migrated = StartingKitRules.ExpandLegacyStartingKits(audited, effectiveContent, out var kitsExpanded);
                            if (kitsExpanded)
                            {
                                audited = migrated;
                                anyCharacterUpdated = true;
                                warnings.Add($"Expanded legacy starting kit items for '{kvp.Value.Name}'.");
                            }

                            if (anyCharacterUpdated)
                            {
                                updatedCharacters[kvp.Key] = audited;
                            }

                            if (audit.NeedsPlayerInput)
                            {
                                incompleteCharacterIds.Add(kvp.Key);
                                warnings.Add($"Character '{kvp.Value.Name}' needs repair ({audit.MissingChoices.Count} missing choice(s)).");
                            }
                        }

                        if (anyCharacterUpdated)
                        {
                            restoredState = restoredState with { Characters = updatedCharacters };
                        }
                    }

                    var loadedMetadata = metadata with
                    {
                        SchemaVersion = decoded.Envelope.SchemaVersion,
                        ContentFingerprint = decoded.Envelope.ContentFingerprint,
                        UpdatedAt = metadata.UpdatedAt,
                        Corrupt = false,
                        Recovered = recovered,
                        NeedsMigration = decoded.Envelope.SchemaVersion < SaveCodec.CurrentSchemaVersion || incompleteCharacterIds.Count > 0,
                    };
                    return new SaveLoadOutcome(
                        true,
                        restoredState,
                        loadedMetadata,
                        SaveErrorCode.None,
                        null,
                        recovered,
                        warnings,
                        incompleteCharacterIds);
                }
                catch (InvalidDataException ex)
                {
                    lastError = ex;
                }
            }

            var message = lastError?.Message ?? "Save snapshot is corrupt.";
            var code = message.Contains("newer than supported", StringComparison.OrdinalIgnoreCase)
                ? SaveErrorCode.VersionTooNew
                : SaveErrorCode.Corrupt;
            return new SaveLoadOutcome(false, Metadata: metadata with { Corrupt = true }, Code: code, Error: message);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<SaveMetadata?> TryReadMetaAsync(string saveId, CancellationToken cancellationToken)
    {
        var path = this.GetSavePath(saveId);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            await using var connection = await OpenConnectionAsync(path, create: false, cancellationToken);
            var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT key, value FROM meta";
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    meta[reader.GetString(0)] = reader.GetString(1);
                }
            }

            if (meta.Count == 0)
            {
                return null;
            }

            var createdAt = DateTime.TryParse(meta.GetValueOrDefault("created_at"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var created) ? created : DateTime.UtcNow;
            var updatedAt = DateTime.TryParse(meta.GetValueOrDefault("updated_at"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var updated) ? updated : createdAt;
            var gameId = Guid.TryParse(meta.GetValueOrDefault("game_id"), out var parsedGameId) ? parsedGameId : Guid.Empty;
            var elapsed = long.TryParse(meta.GetValueOrDefault("elapsed_seconds"), CultureInfo.InvariantCulture, out var parsedElapsed) ? parsedElapsed : 0;
            var schema = int.TryParse(meta.GetValueOrDefault("schema_version"), CultureInfo.InvariantCulture, out var parsedSchema) ? parsedSchema : 0;
            var scene = meta.GetValueOrDefault("scene_id");
            var campaignId = meta.GetValueOrDefault("campaign_id");
            var campaignVersion = meta.GetValueOrDefault("campaign_version");
            var campaignHash = meta.GetValueOrDefault("campaign_hash");
            IReadOnlyList<string>? modPackIds = null;
            if (meta.TryGetValue("mod_pack_ids_json", out var modsJson) && !string.IsNullOrWhiteSpace(modsJson))
            {
                try
                {
                    modPackIds = JsonConvert.DeserializeObject<string[]>(modsJson);
                }
                catch (JsonException)
                {
                    modPackIds = null;
                }
            }

            var worldgenThemeId = meta.GetValueOrDefault("worldgen_theme_id");
            ulong? worldSeed = ulong.TryParse(meta.GetValueOrDefault("world_seed"), CultureInfo.InvariantCulture, out var parsedSeed) ? parsedSeed : null;
            var worldgenPresetId = meta.GetValueOrDefault("worldgen_preset_id");
            var worldName = meta.GetValueOrDefault("world_name");
            var lastSaveWasAutosave = string.Equals(meta.GetValueOrDefault("last_save_was_autosave"), "true", StringComparison.OrdinalIgnoreCase);
            var tag = meta.GetValueOrDefault("tag");
            Guid? hostPlayerId = Guid.TryParse(meta.GetValueOrDefault("host_player_id"), out var parsedHost) ? parsedHost : null;
            IReadOnlyList<Guid>? linkedVaultIds = null;
            if (meta.TryGetValue("linked_vault_character_ids_json", out var linkedJson) && !string.IsNullOrWhiteSpace(linkedJson))
            {
                try
                {
                    var parsedIds = JsonConvert.DeserializeObject<string[]>(linkedJson) ?? Array.Empty<string>();
                    linkedVaultIds = parsedIds
                        .Select(value => Guid.TryParse(value, out var id) ? id : (Guid?)null)
                        .Where(id => id is not null)
                        .Select(id => id!.Value)
                        .Distinct()
                        .ToArray();
                }
                catch (JsonException)
                {
                    linkedVaultIds = null;
                }
            }

            return new SaveMetadata(
                saveId,
                meta.GetValueOrDefault("display_name") ?? saveId,
                createdAt,
                updatedAt,
                elapsed,
                gameId,
                string.IsNullOrWhiteSpace(scene) ? null : scene,
                meta.GetValueOrDefault("party_summary") ?? string.Empty,
                meta.GetValueOrDefault("content_fingerprint") ?? string.Empty,
                schema,
                CampaignId: string.IsNullOrWhiteSpace(campaignId) ? null : campaignId,
                CampaignVersion: string.IsNullOrWhiteSpace(campaignVersion) ? null : campaignVersion,
                CampaignHash: string.IsNullOrWhiteSpace(campaignHash) ? null : campaignHash,
                ModPackIds: modPackIds,
                WorldgenThemeId: string.IsNullOrWhiteSpace(worldgenThemeId) ? null : worldgenThemeId,
                WorldSeed: worldSeed,
                WorldgenPresetId: string.IsNullOrWhiteSpace(worldgenPresetId) ? null : worldgenPresetId,
                HostPlayerId: hostPlayerId,
                WorldName: string.IsNullOrWhiteSpace(worldName) ? null : worldName,
                LastSaveWasAutosave: lastSaveWasAutosave,
                Tag: string.IsNullOrWhiteSpace(tag) ? null : tag,
                MilestoneLeveling: string.Equals(meta.GetValueOrDefault("milestone_leveling"), "true", StringComparison.OrdinalIgnoreCase),
                LinkedVaultCharacterIds: linkedVaultIds);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static IReadOnlyList<Guid> CollectLinkedVaultCharacterIds(GameState state)
        => state.Characters.Values
            .Where(character => character.VaultCharacterId is not null)
            .Select(character => character.VaultCharacterId!.Value)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

    private SemaphoreSlim GetLock(string saveId)
    {
        lock (this.fileLocks)
        {
            if (!this.fileLocks.TryGetValue(saveId, out var gate))
            {
                gate = new SemaphoreSlim(1, 1);
                this.fileLocks[saveId] = gate;
            }

            return gate;
        }
    }

    private string GetSavePath(string saveId) => Path.Combine(this.savesDirectory, saveId + ".db");

    private static async Task<SqliteConnection> OpenConnectionAsync(string path, bool create, CancellationToken cancellationToken)
    {
        var mode = create ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite;
        var connection = new SqliteConnection($"Data Source={path};Mode={mode}");
        await connection.OpenAsync(cancellationToken);
        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000;";
            await pragma.ExecuteNonQueryAsync(cancellationToken);
        }

        return connection;
    }

    private static async Task EnsureSchemaAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS snapshots (generation INTEGER PRIMARY KEY AUTOINCREMENT, created_at INTEGER NOT NULL, envelope BLOB NOT NULL, is_autosave INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS journal (id INTEGER PRIMARY KEY AUTOINCREMENT, elapsed_seconds INTEGER NOT NULL, kind TEXT NOT NULL, summary TEXT NOT NULL, created_at INTEGER NOT NULL);";
        await command.ExecuteNonQueryAsync(cancellationToken);

        var hasAutosaveColumn = false;
        await using (var info = connection.CreateCommand())
        {
            info.CommandText = "PRAGMA table_info(snapshots)";
            await using var reader = await info.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (string.Equals(reader.GetString(1), "is_autosave", StringComparison.OrdinalIgnoreCase))
                {
                    hasAutosaveColumn = true;
                    break;
                }
            }
        }

        if (!hasAutosaveColumn)
        {
            await using var alter = connection.CreateCommand();
            alter.CommandText = "ALTER TABLE snapshots ADD COLUMN is_autosave INTEGER NOT NULL DEFAULT 0";
            await alter.ExecuteNonQueryAsync(cancellationToken);
            await using var migrate = connection.CreateCommand();
            migrate.CommandText = "UPDATE snapshots SET is_autosave = 1 WHERE EXISTS (SELECT 1 FROM meta WHERE key = 'last_save_was_autosave' AND value = 'true')";
            await migrate.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task InsertSnapshotAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        byte[] envelope,
        DateTime createdAt,
        bool isAutosave,
        CancellationToken cancellationToken)
    {
        await using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO snapshots (created_at, envelope, is_autosave) VALUES ($created, $envelope, $autosave)";
        insert.Parameters.AddWithValue("$created", createdAt.Ticks);
        insert.Parameters.AddWithValue("$envelope", envelope);
        insert.Parameters.AddWithValue("$autosave", isAutosave ? 1 : 0);
        await insert.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task PruneBackupsAsync(SqliteConnection connection, SqliteTransaction transaction, CancellationToken cancellationToken)
    {
        // Only prune older automatic snapshots; manual saves/checkpoints are never auto-deleted.
        await using var prune = connection.CreateCommand();
        prune.Transaction = transaction;
        prune.CommandText = @"
            DELETE FROM snapshots
            WHERE is_autosave = 1
              AND generation NOT IN (
                  SELECT generation FROM snapshots
                  WHERE is_autosave = 1
                  ORDER BY generation DESC
                  LIMIT $keep
              )";
        prune.Parameters.AddWithValue("$keep", this.backupRetention + 1);
        await prune.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<Dictionary<string, string>> ReadMetaDictionaryAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT key, value FROM meta";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            meta[reader.GetString(0)] = reader.GetString(1);
        }

        return meta;
    }

    private static async Task<string?> ReadMetaValueAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string key,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT value FROM meta WHERE key = $key";
        command.Parameters.AddWithValue("$key", key);
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    private static async Task SetMetaAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string key,
        string value,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO meta (key, value) VALUES ($key, $value) ON CONFLICT(key) DO UPDATE SET value = excluded.value";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<byte[]?> ReadLatestEnvelopeAsync(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        int skip,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT envelope FROM snapshots ORDER BY generation DESC LIMIT 1 OFFSET $skip";
        command.Parameters.AddWithValue("$skip", skip);
        return await command.ExecuteScalarAsync(cancellationToken) as byte[];
    }

    private static string BuildPartySummary(GameState state)
    {
        var names = state.Party.Active
            .Where(m => state.Characters.ContainsKey(m.CharacterId))
            .Select(m => $"{state.Characters[m.CharacterId].Name} (L{state.Characters[m.CharacterId].Level} {state.Characters[m.CharacterId].ClassId})");
        return string.Join(", ", names);
    }
}
