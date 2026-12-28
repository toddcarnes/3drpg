// <copyright file="CharacterVault.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

/// <summary>Vault operation error codes.</summary>
public enum VaultErrorCode
{
    /// <summary>No error.</summary>
    None,

    /// <summary>Vault character not found.</summary>
    NotFound,

    /// <summary>Character belongs to another player.</summary>
    Forbidden,

    /// <summary>Duplicate/conflict error.</summary>
    Conflict,

    /// <summary>Payload/version validation failed.</summary>
    Corrupt,

    /// <summary>I/O error.</summary>
    Io,
}

/// <summary>Optional provenance metadata describing where a vault character copy came from.</summary>
/// <param name="CampaignId">Campaign pack id associated with the copy.</param>
/// <param name="CampaignName">Human-readable campaign name associated with the copy.</param>
/// <param name="WorldName">Optional player-facing procedural world name.</param>
/// <param name="SourceSaveId">Most recent campaign save slot id that synced this copy.</param>
/// <param name="SourceSaveName">Most recent campaign save display name.</param>
/// <param name="OriginVaultCharacterId">Original vault character id when this row was created as a divergence branch or explicit copy.</param>
/// <param name="IsBranch">Whether this row was created as a divergence branch/copy.</param>
/// <param name="IsCopy">Whether this row was created as an explicit independent copy of another vault row.</param>
/// <param name="IsOriginal">Whether this row is positively recorded as an original/master vault character.</param>
public sealed record VaultCharacterProvenance(
    string? CampaignId = null,
    string? CampaignName = null,
    string? WorldName = null,
    string? SourceSaveId = null,
    string? SourceSaveName = null,
    Guid? OriginVaultCharacterId = null,
    bool IsBranch = false,
    bool IsCopy = false,
    bool IsOriginal = false);

/// <summary>Queryable vault character metadata.</summary>
/// <param name="VaultCharacterId">Vault character id.</param>
/// <param name="OwnerPlayerId">Owning player id.</param>
/// <param name="Name">Character name.</param>
/// <param name="ClassId">Class id.</param>
/// <param name="SpeciesId">Species id.</param>
/// <param name="Level">Character level.</param>
/// <param name="CurrentVersion">Current vault version.</param>
/// <param name="CreatedAtUtc">Creation UTC time.</param>
/// <param name="UpdatedAtUtc">Update UTC time.</param>
/// <param name="RequiredPackIds">Optional non-base Content Pack ids required by this character.</param>
/// <param name="Provenance">Optional campaign/branch provenance metadata.</param>
public sealed record VaultCharacterSummary(
    Guid VaultCharacterId,
    Guid OwnerPlayerId,
    string Name,
    string ClassId,
    string SpeciesId,
    int Level,
    int CurrentVersion,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<string>? RequiredPackIds = null,
    VaultCharacterProvenance? Provenance = null);

/// <summary>Result of a Character Vault operation.</summary>
/// <param name="Success">Whether the operation succeeded.</param>
/// <param name="Code">Error code.</param>
/// <param name="Error">Error message.</param>
/// <param name="Character">Character snapshot when applicable.</param>
/// <param name="Summary">Summary metadata when applicable.</param>
/// <param name="Version">Version number when applicable.</param>
/// <param name="BranchCreated">Whether diverged sync created a new vault branch copy.</param>
public sealed record VaultOperationResult(
    bool Success,
    VaultErrorCode Code = VaultErrorCode.None,
    string? Error = null,
    Character? Character = null,
    VaultCharacterSummary? Summary = null,
    int? Version = null,
    bool BranchCreated = false);

/// <summary>
/// Server-level SQLite Character Vault: per-player persistent versioned characters separate from campaign saves,
/// supporting copy-on-join import and versioned sync-back with branch creation on divergence.
/// </summary>
public sealed class CharacterVault
{
    private readonly string databasePath;
    private readonly string contentFingerprint;
    private readonly GameContent? content;
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <summary>
    /// Initializes a new instance of the <see cref="CharacterVault"/> class.
    /// </summary>
    /// <param name="databasePath">Path to the server profile/vault SQLite database.</param>
    /// <param name="content">Optional loaded content for fingerprint metadata and legacy kit migration.</param>
    public CharacterVault(string databasePath, GameContent? content = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        this.databasePath = databasePath;
        this.content = content;
        this.contentFingerprint = content?.Version.Hash ?? string.Empty;
        var directory = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    /// <summary>Gets the SQLite database path.</summary>
    public string DatabasePath => this.databasePath;

    /// <summary>
    /// Creates a new version-1 vault character for a player.
    /// </summary>
    /// <param name="ownerPlayerId">Owning player id.</param>
    /// <param name="character">Character to store.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="provenance">Optional provenance metadata for copies/recovered rows.</param>
    /// <returns>Vault operation result.</returns>
    public async Task<VaultOperationResult> CreateAsync(
        Guid ownerPlayerId,
        Character character,
        CancellationToken cancellationToken = default,
        VaultCharacterProvenance? provenance = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        provenance ??= new VaultCharacterProvenance(IsOriginal: true);
        var vaultId = character.Id == Guid.Empty ? Guid.NewGuid() : character.Id;
        var stored = character with
        {
            Id = vaultId,
            OwnerId = ownerPlayerId,
            VaultCharacterId = null,
            VaultBaseVersion = null,
        };
        byte[] payload;
        try
        {
            payload = SaveCodec.SerializeCharacter(stored, this.contentFingerprint);
        }
        catch (Exception ex)
        {
            return new VaultOperationResult(false, VaultErrorCode.Io, ex.Message);
        }

        await this.gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            await using (var exists = connection.CreateCommand())
            {
                exists.Transaction = transaction;
                exists.CommandText = "SELECT 1 FROM vault_characters WHERE character_id = $id";
                exists.Parameters.AddWithValue("$id", vaultId.ToString());
                if (await exists.ExecuteScalarAsync(cancellationToken) is not null)
                {
                    return new VaultOperationResult(false, VaultErrorCode.Conflict, $"Vault character '{vaultId}' already exists.");
                }
            }

            var now = DateTime.UtcNow;
            await using (var insert = connection.CreateCommand())
            {
                insert.Transaction = transaction;
                insert.CommandText = @"
                    INSERT INTO vault_characters (character_id, owner_player_id, name, class_id, species_id, level, current_version, created_at, updated_at, content_fingerprint, provenance_json)
                    VALUES ($id, $owner, $name, $class, $species, $level, 1, $created, $updated, $fp, $prov);
                    INSERT INTO vault_character_versions (character_id, version, payload, created_at, content_fingerprint)
                    VALUES ($id, 1, $payload, $created, $fp);";
                insert.Parameters.AddWithValue("$id", vaultId.ToString());
                insert.Parameters.AddWithValue("$owner", ownerPlayerId.ToString());
                insert.Parameters.AddWithValue("$name", stored.Name);
                insert.Parameters.AddWithValue("$class", stored.ClassId);
                insert.Parameters.AddWithValue("$species", stored.SpeciesId);
                insert.Parameters.AddWithValue("$level", stored.Level);
                insert.Parameters.AddWithValue("$created", now.Ticks);
                insert.Parameters.AddWithValue("$updated", now.Ticks);
                insert.Parameters.AddWithValue("$fp", this.contentFingerprint);
                insert.Parameters.AddWithValue("$payload", payload);
                insert.Parameters.AddWithValue("$prov", SerializeProvenance(provenance));
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            var summary = this.BuildSummary(stored, ownerPlayerId, 1, now, now, provenance);
            return new VaultOperationResult(true, Summary: summary, Character: stored, Version: 1);
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return new VaultOperationResult(false, VaultErrorCode.Io, ex.Message);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Gets a vault character snapshot (current or specific version) for its owner.
    /// </summary>
    /// <param name="ownerPlayerId">Owning player id.</param>
    /// <param name="vaultCharacterId">Vault character id.</param>
    /// <param name="version">Optional specific version; defaults to current.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Vault operation result.</returns>
    public async Task<VaultOperationResult> GetAsync(
        Guid ownerPlayerId,
        Guid vaultCharacterId,
        int? version = null,
        CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return new VaultOperationResult(false, VaultErrorCode.NotFound, $"Vault character '{vaultCharacterId}' was not found.");
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var summary = await ReadSummaryAsync(connection, vaultCharacterId, cancellationToken);
            if (summary is null)
            {
                return new VaultOperationResult(false, VaultErrorCode.NotFound, $"Vault character '{vaultCharacterId}' was not found.");
            }

            if (summary.OwnerPlayerId != ownerPlayerId)
            {
                return new VaultOperationResult(false, VaultErrorCode.Forbidden, "Vault character belongs to another player.");
            }

            var selectedVersion = version ?? summary.CurrentVersion;
            byte[]? payload;
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT payload FROM vault_character_versions WHERE character_id = $id AND version = $version";
                command.Parameters.AddWithValue("$id", vaultCharacterId.ToString());
                command.Parameters.AddWithValue("$version", selectedVersion);
                payload = await command.ExecuteScalarAsync(cancellationToken) as byte[];
            }

            if (payload is null)
            {
                return new VaultOperationResult(false, VaultErrorCode.NotFound, $"Vault character version {selectedVersion} was not found.");
            }

            try
            {
                var character = SaveCodec.DeserializeCharacter(payload);
                if (this.content is not null)
                {
                    character = StartingKitRules.ExpandLegacyStartingKits(character, this.content, out _);
                }

                return new VaultOperationResult(true, Character: character, Summary: summary, Version: selectedVersion);
            }
            catch (InvalidDataException ex)
            {
                return new VaultOperationResult(false, VaultErrorCode.Corrupt, ex.Message);
            }
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return new VaultOperationResult(false, VaultErrorCode.Io, ex.Message);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Lists vault character summaries for a player.
    /// </summary>
    /// <param name="ownerPlayerId">Owning player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Vault character summaries sorted by last update descending.</returns>
    public async Task<IReadOnlyList<VaultCharacterSummary>> ListAsync(Guid ownerPlayerId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return Array.Empty<VaultCharacterSummary>();
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var summaries = new List<VaultCharacterSummary>();
            await using var command = connection.CreateCommand();
            command.CommandText = @"
                SELECT character_id, owner_player_id, name, class_id, species_id, level, current_version, created_at, updated_at, provenance_json
                FROM vault_characters WHERE owner_player_id = $owner ORDER BY updated_at DESC";
            command.Parameters.AddWithValue("$owner", ownerPlayerId.ToString());
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                summaries.Add(new VaultCharacterSummary(
                    Guid.Parse(reader.GetString(0)),
                    Guid.Parse(reader.GetString(1)),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetInt32(5),
                    reader.GetInt32(6),
                    new DateTime(reader.GetInt64(7), DateTimeKind.Utc),
                    new DateTime(reader.GetInt64(8), DateTimeKind.Utc),
                    Provenance: ParseProvenance(reader.IsDBNull(9) ? null : reader.GetString(9))));
            }

            return await this.BackfillLegacyRolesAsync(connection, summaries, cancellationToken);
        }
        finally
        {
            this.gate.Release();
        }
    }

    private static bool HasExplicitRole(VaultCharacterProvenance? provenance)
        => provenance is not null && (provenance.IsOriginal || provenance.IsBranch || provenance.IsCopy);

    private async Task<IReadOnlyList<VaultCharacterSummary>> BackfillLegacyRolesAsync(
        SqliteConnection connection,
        List<VaultCharacterSummary> summaries,
        CancellationToken cancellationToken)
    {
        var groups = summaries
            .GroupBy(summary => (
                summary.OwnerPlayerId,
                Name: summary.Name.ToLowerInvariant(),
                ClassId: summary.ClassId.ToLowerInvariant(),
                SpeciesId: summary.SpeciesId.ToLowerInvariant()))
            .ToArray();
        var updatedById = new Dictionary<Guid, VaultCharacterSummary>();
        foreach (var group in groups)
        {
            var rows = group.ToArray();
            if (rows.Any(row => row.Provenance?.IsOriginal == true))
            {
                continue;
            }

            var candidate = rows
                .Where(row => !HasExplicitRole(row.Provenance))
                .OrderBy(row => row.CreatedAtUtc)
                .ThenBy(row => row.UpdatedAtUtc)
                .ThenBy(row => row.VaultCharacterId)
                .FirstOrDefault();
            if (candidate is null)
            {
                continue;
            }

            var promoted = MergeProvenance(candidate.Provenance, new VaultCharacterProvenance(IsOriginal: true));
            await using var update = connection.CreateCommand();
            update.CommandText = "UPDATE vault_characters SET provenance_json = $prov WHERE character_id = $id AND owner_player_id = $owner";
            update.Parameters.AddWithValue("$prov", SerializeProvenance(promoted));
            update.Parameters.AddWithValue("$id", candidate.VaultCharacterId.ToString());
            update.Parameters.AddWithValue("$owner", candidate.OwnerPlayerId.ToString());
            await update.ExecuteNonQueryAsync(cancellationToken);
            updatedById[candidate.VaultCharacterId] = candidate with { Provenance = promoted };
        }

        if (updatedById.Count == 0)
        {
            return summaries;
        }

        return summaries
            .Select(summary => updatedById.TryGetValue(summary.VaultCharacterId, out var updated) ? updated : summary)
            .ToArray();
    }

    /// <summary>
    /// Deletes a vault character and all of its versions for its owner.
    /// </summary>
    /// <param name="ownerPlayerId">Owning player id.</param>
    /// <param name="vaultCharacterId">Vault character id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when deleted.</returns>
    public async Task<bool> DeleteAsync(Guid ownerPlayerId, Guid vaultCharacterId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return false;
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            await using (var deleteVersions = connection.CreateCommand())
            {
                deleteVersions.Transaction = transaction;
                deleteVersions.CommandText = "DELETE FROM vault_character_versions WHERE character_id IN (SELECT character_id FROM vault_characters WHERE character_id = $id AND owner_player_id = $owner)";
                deleteVersions.Parameters.AddWithValue("$id", vaultCharacterId.ToString());
                deleteVersions.Parameters.AddWithValue("$owner", ownerPlayerId.ToString());
                await deleteVersions.ExecuteNonQueryAsync(cancellationToken);
            }

            int affected;
            await using (var delete = connection.CreateCommand())
            {
                delete.Transaction = transaction;
                delete.CommandText = "DELETE FROM vault_characters WHERE character_id = $id AND owner_player_id = $owner";
                delete.Parameters.AddWithValue("$id", vaultCharacterId.ToString());
                delete.Parameters.AddWithValue("$owner", ownerPlayerId.ToString());
                affected = await delete.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return affected > 0;
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Imports a vault character as a campaign-local copy linked to vault id and base version.
    /// </summary>
    /// <param name="ownerPlayerId">Owning player id.</param>
    /// <param name="vaultCharacterId">Vault character id.</param>
    /// <param name="campaignCharacterId">New campaign-local character id.</param>
    /// <param name="version">Optional specific source version; defaults to current.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Campaign-local character copy.</returns>
    public async Task<VaultOperationResult> ImportToCampaignAsync(
        Guid ownerPlayerId,
        Guid vaultCharacterId,
        Guid campaignCharacterId,
        int? version = null,
        CancellationToken cancellationToken = default)
    {
        if (campaignCharacterId == Guid.Empty)
        {
            return new VaultOperationResult(false, VaultErrorCode.Conflict, "Campaign character id is required.");
        }

        var source = await this.GetAsync(ownerPlayerId, vaultCharacterId, version, cancellationToken);
        if (!source.Success || source.Character is null)
        {
            return source;
        }

        var copied = source.Character with
        {
            Id = campaignCharacterId,
            OwnerId = ownerPlayerId,
            VaultCharacterId = vaultCharacterId,
            VaultBaseVersion = source.Version ?? source.Summary?.CurrentVersion ?? 1,
        };
        return new VaultOperationResult(true, Character: copied, Summary: source.Summary, Version: copied.VaultBaseVersion);
    }

    /// <summary>
    /// Creates an independent copy of a vault character's current version.
    /// </summary>
    /// <param name="ownerPlayerId">Owning player id.</param>
    /// <param name="sourceVaultCharacterId">Source vault character id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Copy operation result; summary/version refer to the new copy.</returns>
    public async Task<VaultOperationResult> CopyAsync(
        Guid ownerPlayerId,
        Guid sourceVaultCharacterId,
        CancellationToken cancellationToken = default)
    {
        var source = await this.GetAsync(ownerPlayerId, sourceVaultCharacterId, cancellationToken: cancellationToken);
        if (!source.Success || source.Character is null)
        {
            return source;
        }

        var copyId = Guid.NewGuid();
        var copied = source.Character with
        {
            Id = copyId,
            OwnerId = ownerPlayerId,
            VaultCharacterId = null,
            VaultBaseVersion = null,
        };
        var provenance = new VaultCharacterProvenance(
            OriginVaultCharacterId: sourceVaultCharacterId,
            IsCopy: true,
            IsOriginal: false);
        return await this.CreateAsync(ownerPlayerId, copied, cancellationToken, provenance);
    }

    /// <summary>
    /// Updates stored provenance metadata for a vault character without changing its version.
    /// </summary>
    /// <param name="ownerPlayerId">Owning player id.</param>
    /// <param name="vaultCharacterId">Vault character id.</param>
    /// <param name="provenance">Provenance to merge.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when the vault character was found/owned and updated.</returns>
    public async Task<bool> RecordProvenanceAsync(
        Guid ownerPlayerId,
        Guid vaultCharacterId,
        VaultCharacterProvenance provenance,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return false;
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var summary = await ReadSummaryAsync(connection, vaultCharacterId, cancellationToken);
            if (summary is null || summary.OwnerPlayerId != ownerPlayerId)
            {
                return false;
            }

            var merged = MergeProvenance(summary.Provenance, provenance);
            await using var update = connection.CreateCommand();
            update.CommandText = "UPDATE vault_characters SET provenance_json = $prov WHERE character_id = $id AND owner_player_id = $owner";
            update.Parameters.AddWithValue("$prov", SerializeProvenance(merged));
            update.Parameters.AddWithValue("$id", vaultCharacterId.ToString());
            update.Parameters.AddWithValue("$owner", ownerPlayerId.ToString());
            return await update.ExecuteNonQueryAsync(cancellationToken) > 0;
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return false;
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Syncs campaign-local changes back to the vault with version checks:
    /// fast-forwards when base version matches current, otherwise creates a new vault branch/copy.
    /// </summary>
    /// <param name="ownerPlayerId">Owning player id.</param>
    /// <param name="vaultCharacterId">Linked vault character id.</param>
    /// <param name="updatedCharacter">Updated campaign-local character.</param>
    /// <param name="baseVersion">Vault version the campaign copy was based on.</param>
    /// <param name="provenance">Optional campaign/save provenance to record on the vault copy.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Sync result; BranchCreated true when divergence created a new vault copy.</returns>
    public async Task<VaultOperationResult> SyncFromCampaignAsync(
        Guid ownerPlayerId,
        Guid vaultCharacterId,
        Character updatedCharacter,
        int baseVersion,
        VaultCharacterProvenance? provenance = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updatedCharacter);
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return new VaultOperationResult(false, VaultErrorCode.NotFound, "Vault character was not found.");
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var summary = await ReadSummaryAsync(connection, vaultCharacterId, cancellationToken);
            if (summary is null)
            {
                return new VaultOperationResult(false, VaultErrorCode.NotFound, $"Vault character '{vaultCharacterId}' was not found.");
            }

            if (summary.OwnerPlayerId != ownerPlayerId)
            {
                return new VaultOperationResult(false, VaultErrorCode.Forbidden, "Vault character belongs to another player.");
            }

            var now = DateTime.UtcNow;
            if (summary.CurrentVersion == baseVersion)
            {
                var nextVersion = summary.CurrentVersion + 1;
                var stored = updatedCharacter with { Id = vaultCharacterId, OwnerId = ownerPlayerId, VaultCharacterId = null, VaultBaseVersion = null };
                var payload = SaveCodec.SerializeCharacter(stored, this.contentFingerprint);
                var mergedProvenance = MergeProvenance(summary.Provenance, provenance);
                await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
                await using (var insert = connection.CreateCommand())
                {
                    insert.Transaction = transaction;
                    insert.CommandText = "INSERT INTO vault_character_versions (character_id, version, payload, created_at, content_fingerprint) VALUES ($id, $version, $payload, $created, $fp)";
                    insert.Parameters.AddWithValue("$id", vaultCharacterId.ToString());
                    insert.Parameters.AddWithValue("$version", nextVersion);
                    insert.Parameters.AddWithValue("$payload", payload);
                    insert.Parameters.AddWithValue("$created", now.Ticks);
                    insert.Parameters.AddWithValue("$fp", this.contentFingerprint);
                    await insert.ExecuteNonQueryAsync(cancellationToken);
                }

                await using (var update = connection.CreateCommand())
                {
                    update.Transaction = transaction;
                    update.CommandText = "UPDATE vault_characters SET current_version = $version, updated_at = $updated, name = $name, class_id = $class, species_id = $species, level = $level, provenance_json = $prov WHERE character_id = $id";
                    update.Parameters.AddWithValue("$version", nextVersion);
                    update.Parameters.AddWithValue("$updated", now.Ticks);
                    update.Parameters.AddWithValue("$name", stored.Name);
                    update.Parameters.AddWithValue("$class", stored.ClassId);
                    update.Parameters.AddWithValue("$species", stored.SpeciesId);
                    update.Parameters.AddWithValue("$level", stored.Level);
                    update.Parameters.AddWithValue("$prov", SerializeProvenance(mergedProvenance));
                    update.Parameters.AddWithValue("$id", vaultCharacterId.ToString());
                    await update.ExecuteNonQueryAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
                var newSummary = this.BuildSummary(stored, ownerPlayerId, nextVersion, summary.CreatedAtUtc, now, mergedProvenance);
                return new VaultOperationResult(true, Summary: newSummary, Character: stored, Version: nextVersion);
            }

            // Diverged: never silently overwrite; create a new vault branch/copy.
            var branchId = Guid.NewGuid();
            var branchCharacter = updatedCharacter with
            {
                Id = branchId,
                OwnerId = ownerPlayerId,
                VaultCharacterId = null,
                VaultBaseVersion = null,
            };
            var branchProvenance = (provenance ?? new VaultCharacterProvenance()) with
            {
                IsBranch = true,
                IsCopy = false,
                IsOriginal = false,
                OriginVaultCharacterId = vaultCharacterId,
            };
            var branchPayload = SaveCodec.SerializeCharacter(branchCharacter, this.contentFingerprint);
            await using (var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken))
            {
                await using (var insert = connection.CreateCommand())
                {
                    insert.Transaction = transaction;
                    insert.CommandText = @"
                        INSERT INTO vault_characters (character_id, owner_player_id, name, class_id, species_id, level, current_version, created_at, updated_at, content_fingerprint, provenance_json)
                        VALUES ($id, $owner, $name, $class, $species, $level, 1, $created, $updated, $fp, $prov);
                        INSERT INTO vault_character_versions (character_id, version, payload, created_at, content_fingerprint)
                        VALUES ($id, 1, $payload, $created, $fp);";
                    insert.Parameters.AddWithValue("$id", branchId.ToString());
                    insert.Parameters.AddWithValue("$owner", ownerPlayerId.ToString());
                    insert.Parameters.AddWithValue("$name", branchCharacter.Name);
                    insert.Parameters.AddWithValue("$class", branchCharacter.ClassId);
                    insert.Parameters.AddWithValue("$species", branchCharacter.SpeciesId);
                    insert.Parameters.AddWithValue("$level", branchCharacter.Level);
                    insert.Parameters.AddWithValue("$created", now.Ticks);
                    insert.Parameters.AddWithValue("$updated", now.Ticks);
                    insert.Parameters.AddWithValue("$fp", this.contentFingerprint);
                    insert.Parameters.AddWithValue("$payload", branchPayload);
                    insert.Parameters.AddWithValue("$prov", SerializeProvenance(branchProvenance));
                    await insert.ExecuteNonQueryAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            }

            var branchSummary = this.BuildSummary(branchCharacter, ownerPlayerId, 1, now, now, branchProvenance);
            return new VaultOperationResult(true, Summary: branchSummary, Character: branchCharacter, Version: 1, BranchCreated: true);
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return new VaultOperationResult(false, VaultErrorCode.Io, ex.Message);
        }
        finally
        {
            this.gate.Release();
        }
    }

    private VaultCharacterSummary BuildSummary(
        Character character,
        Guid ownerPlayerId,
        int version,
        DateTime createdAt,
        DateTime updatedAt,
        VaultCharacterProvenance? provenance = null)
        => new(character.Id, ownerPlayerId, character.Name, character.ClassId, character.SpeciesId, character.Level, version, createdAt, updatedAt, Provenance: provenance);

    private static async Task<VaultCharacterSummary?> ReadSummaryAsync(SqliteConnection connection, Guid vaultCharacterId, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT character_id, owner_player_id, name, class_id, species_id, level, current_version, created_at, updated_at, provenance_json
            FROM vault_characters WHERE character_id = $id";
        command.Parameters.AddWithValue("$id", vaultCharacterId.ToString());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new VaultCharacterSummary(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetString(4),
            reader.GetInt32(5),
            reader.GetInt32(6),
            new DateTime(reader.GetInt64(7), DateTimeKind.Utc),
            new DateTime(reader.GetInt64(8), DateTimeKind.Utc),
            Provenance: ParseProvenance(reader.IsDBNull(9) ? null : reader.GetString(9)));
    }

    private static VaultCharacterProvenance? ParseProvenance(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || string.Equals(json.Trim(), "{}", StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            return JsonConvert.DeserializeObject<VaultCharacterProvenance>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string SerializeProvenance(VaultCharacterProvenance? provenance)
        => provenance is null ? "{}" : JsonConvert.SerializeObject(provenance);

    private static VaultCharacterProvenance? MergeProvenance(
        VaultCharacterProvenance? existing,
        VaultCharacterProvenance? incoming)
    {
        if (incoming is null)
        {
            return existing;
        }

        var baseline = existing ?? new VaultCharacterProvenance();
        return baseline with
        {
            CampaignId = incoming.CampaignId ?? baseline.CampaignId,
            CampaignName = incoming.CampaignName ?? baseline.CampaignName,
            WorldName = incoming.WorldName ?? baseline.WorldName,
            SourceSaveId = incoming.SourceSaveId ?? baseline.SourceSaveId,
            SourceSaveName = incoming.SourceSaveName ?? baseline.SourceSaveName,
            OriginVaultCharacterId = baseline.OriginVaultCharacterId ?? incoming.OriginVaultCharacterId,
            IsBranch = baseline.IsBranch || incoming.IsBranch,
            IsCopy = baseline.IsCopy || incoming.IsCopy,
            IsOriginal = baseline.IsOriginal || (incoming.IsOriginal && !baseline.IsBranch && !baseline.IsCopy),
        };
    }

    /// <summary>
    /// Deletes divergence-branch vault rows whose source save no longer exists and that are not linked by any existing save.
    /// Original/standalone vault characters and rows with unknown provenance are never deleted.
    /// </summary>
    /// <param name="existingSaveIds">All remaining campaign save slot ids.</param>
    /// <param name="linkedVaultCharacterIds">Vault character ids still referenced by remaining saves.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Number of orphaned branch rows deleted.</returns>
    public async Task<int> DeleteOrphanedBranchesAsync(
        IReadOnlyCollection<string> existingSaveIds,
        IReadOnlyCollection<Guid> linkedVaultCharacterIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(existingSaveIds);
        ArgumentNullException.ThrowIfNull(linkedVaultCharacterIds);
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(this.databasePath))
            {
                return 0;
            }

            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            var existingSaves = new HashSet<string>(existingSaveIds, StringComparer.OrdinalIgnoreCase);
            var linkedVaultIds = new HashSet<Guid>(linkedVaultCharacterIds);
            var orphanIds = new List<Guid>();
            await using (var select = connection.CreateCommand())
            {
                select.CommandText = "SELECT character_id, provenance_json FROM vault_characters";
                await using var reader = await select.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var provenance = ParseProvenance(reader.IsDBNull(1) ? null : reader.GetString(1));
                    if ((provenance?.IsBranch != true && provenance?.IsCopy != true) ||
                        string.IsNullOrWhiteSpace(provenance.SourceSaveId))
                    {
                        continue;
                    }

                    if (!Guid.TryParse(reader.GetString(0), out var characterId))
                    {
                        continue;
                    }

                    if (!existingSaves.Contains(provenance.SourceSaveId) && !linkedVaultIds.Contains(characterId))
                    {
                        orphanIds.Add(characterId);
                    }
                }
            }

            if (orphanIds.Count == 0)
            {
                return 0;
            }

            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            foreach (var orphanId in orphanIds)
            {
                await using (var deleteVersions = connection.CreateCommand())
                {
                    deleteVersions.Transaction = transaction;
                    deleteVersions.CommandText = "DELETE FROM vault_character_versions WHERE character_id = $id";
                    deleteVersions.Parameters.AddWithValue("$id", orphanId.ToString());
                    await deleteVersions.ExecuteNonQueryAsync(cancellationToken);
                }

                await using (var delete = connection.CreateCommand())
                {
                    delete.Transaction = transaction;
                    delete.CommandText = "DELETE FROM vault_characters WHERE character_id = $id";
                    delete.Parameters.AddWithValue("$id", orphanId.ToString());
                    await delete.ExecuteNonQueryAsync(cancellationToken);
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return orphanIds.Count;
        }
        catch (Exception ex) when (ex is SqliteException or IOException)
        {
            return 0;
        }
        finally
        {
            this.gate.Release();
        }
    }

    private static async Task<SqliteConnection> OpenAsync(string path, CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection($"Data Source={path};Mode=ReadWriteCreate");
        await connection.OpenAsync(cancellationToken);
        await using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000;";
        await pragma.ExecuteNonQueryAsync(cancellationToken);
        return connection;
    }

    /// <summary>
    /// Validates whether a Vault character can be staged into a Lobby with the given composed content, active packs, and campaign rules.
    /// </summary>
    /// <param name="ownerPlayerId">Owning player id.</param>
    /// <param name="vaultCharacterId">Vault character id.</param>
    /// <param name="effectiveContent">Composed effective GameContent for the lobby.</param>
    /// <param name="activePackIds">Pack ids active in the lobby load order.</param>
    /// <param name="campaign">Optional campaign metadata (for AllowVaultImport / AllowedImportLevelRange).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of diagnostic errors (empty when compatible).</returns>
    public async Task<IReadOnlyList<string>> ValidateForLobbyAsync(
        Guid ownerPlayerId,
        Guid vaultCharacterId,
        GameContent effectiveContent,
        IReadOnlySet<string> activePackIds,
        CampaignMetadata? campaign = null,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();
        var loaded = await this.GetAsync(ownerPlayerId, vaultCharacterId, cancellationToken: cancellationToken);
        if (!loaded.Success || loaded.Character is null)
        {
            errors.Add(loaded.Error ?? "Vault character could not be loaded.");
            return errors;
        }

        if (campaign is not null)
        {
            if (!campaign.AllowVaultImport)
            {
                errors.Add("This campaign does not allow importing characters from the Character Vault.");
            }

            if (campaign.AllowedImportLevelRange is { } range &&
                (loaded.Character.Level < range.Min || loaded.Character.Level > range.Max))
            {
                errors.Add($"Character level {loaded.Character.Level} is outside this campaign's allowed import level range ({range.Min}-{range.Max}).");
            }
        }

        var requiredPacks = await this.GetRequiredPackIdsAsync(vaultCharacterId, cancellationToken);
        foreach (var req in requiredPacks)
        {
            if (!activePackIds.Contains(req))
            {
                errors.Add($"Character requires Content Pack '{req}', which is not active in this lobby.");
            }
        }

        var dummyState = new GameState(
            Guid.NewGuid(),
            new Party(new[] { new PartyMember(loaded.Character.Id, ownerPlayerId) }, new[] { new PartyMember(loaded.Character.Id, ownerPlayerId) }),
            new Dictionary<Guid, Character> { [loaded.Character.Id] = loaded.Character },
            Engine.Core.Rules.GameClock.Zero,
            new Engine.Core.Rules.RngState(1, 0),
            null,
            WorldState: new WorldState(),
            Timestamp: DateTime.UtcNow);
        errors.AddRange(SaveCodec.ValidateContentReferences(dummyState, effectiveContent));
        return errors;
    }

    /// <summary>Records non-base pack ids required by a Vault character.</summary>
    /// <param name="vaultCharacterId">Vault character id.</param>
    /// <param name="requiredPackIds">Pack ids.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the update.</returns>
    public async Task SetRequiredPackIdsAsync(Guid vaultCharacterId, IReadOnlyList<string> requiredPackIds, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE vault_characters SET required_pack_ids_json = $packs WHERE character_id = $id";
            cmd.Parameters.AddWithValue("$packs", JsonConvert.SerializeObject(requiredPackIds ?? Array.Empty<string>()));
            cmd.Parameters.AddWithValue("$id", vaultCharacterId.ToString());
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>Gets non-base pack ids required by a Vault character.</summary>
    /// <param name="vaultCharacterId">Vault character id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Required pack ids.</returns>
    public async Task<IReadOnlyList<string>> GetRequiredPackIdsAsync(Guid vaultCharacterId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await OpenAsync(this.databasePath, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT required_pack_ids_json FROM vault_characters WHERE character_id = $id";
            cmd.Parameters.AddWithValue("$id", vaultCharacterId.ToString());
            var raw = await cmd.ExecuteScalarAsync(cancellationToken) as string;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return Array.Empty<string>();
            }

            return JsonConvert.DeserializeObject<string[]>(raw) ?? Array.Empty<string>();
        }
        finally
        {
            this.gate.Release();
        }
    }

    private static async Task EnsureSchemaAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS vault_characters (
                character_id TEXT PRIMARY KEY,
                owner_player_id TEXT NOT NULL,
                name TEXT NOT NULL,
                class_id TEXT NOT NULL,
                species_id TEXT NOT NULL,
                level INTEGER NOT NULL,
                current_version INTEGER NOT NULL,
                created_at INTEGER NOT NULL,
                updated_at INTEGER NOT NULL,
                content_fingerprint TEXT NOT NULL,
                required_pack_ids_json TEXT NOT NULL DEFAULT '[]',
                provenance_json TEXT NOT NULL DEFAULT '{}'
            );
            CREATE TABLE IF NOT EXISTS vault_character_versions (
                character_id TEXT NOT NULL,
                version INTEGER NOT NULL,
                payload BLOB NOT NULL,
                created_at INTEGER NOT NULL,
                content_fingerprint TEXT NOT NULL,
                PRIMARY KEY (character_id, version)
            );";
        await command.ExecuteNonQueryAsync(cancellationToken);

        // Migrate older profiles.db files missing required_pack_ids_json
        try
        {
            await using var alter = connection.CreateCommand();
            alter.CommandText = "ALTER TABLE vault_characters ADD COLUMN required_pack_ids_json TEXT NOT NULL DEFAULT '[]'";
            await alter.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqliteException)
        {
            // Column already exists.
        }

        try
        {
            await using var alterProvenance = connection.CreateCommand();
            alterProvenance.CommandText = "ALTER TABLE vault_characters ADD COLUMN provenance_json TEXT NOT NULL DEFAULT '{}'";
            await alterProvenance.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqliteException)
        {
            // Column already exists.
        }
    }
}
