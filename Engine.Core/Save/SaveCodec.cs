// <copyright file="SaveCodec.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Save;

using System.IO.Compression;
using System.Security.Cryptography;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using MessagePack;

/// <summary>Metadata stored alongside a save file/slot.</summary>
/// <param name="SaveId">Save slot/file identifier.</param>
/// <param name="DisplayName">Display name.</param>
/// <param name="CreatedAt">Creation UTC time.</param>
/// <param name="UpdatedAt">Last update UTC time.</param>
/// <param name="ElapsedSeconds">In-game elapsed clock seconds.</param>
/// <param name="GameId">Game id.</param>
/// <param name="SceneId">Optional current scene id.</param>
/// <param name="PartySummary">Party summary text.</param>
/// <param name="ContentFingerprint">Content fingerprint/pack metadata.</param>
/// <param name="SchemaVersion">Snapshot schema version.</param>
/// <param name="Corrupt">Whether file/slot was detected corrupt.</param>
/// <param name="Recovered">Whether load required backup recovery.</param>
/// <param name="NeedsMigration">Whether slot requires migration before load.</param>
/// <param name="CampaignId">Optional bound campaign pack id.</param>
/// <param name="CampaignVersion">Optional bound campaign SemVer.</param>
/// <param name="CampaignHash">Optional bound campaign content hash.</param>
/// <param name="ModPackIds">Optional ordered mod pack ids.</param>
/// <param name="WorldgenThemeId">Optional worldgen theme id.</param>
/// <param name="WorldSeed">Optional world seed.</param>
/// <param name="WorldgenPresetId">Optional worldgen preset id.</param>
/// <param name="HostPlayerId">Optional host player id.</param>
/// <param name="WorldName">Optional player-facing procedural world name.</param>
/// <param name="LastSaveWasAutosave">Whether the last write to the slot was an autosave.</param>
/// <param name="Tag">Optional player tag/label for the slot.</param>
/// <param name="MilestoneLeveling">Whether host-awarded milestone leveling was enabled for the saved session.</param>
/// <param name="LinkedVaultCharacterIds">Optional Character Vault ids linked by campaign characters in this save.</param>
public sealed record SaveMetadata(
    string SaveId,
    string DisplayName,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    long ElapsedSeconds,
    Guid GameId,
    string? SceneId,
    string PartySummary,
    string ContentFingerprint,
    int SchemaVersion,
    bool Corrupt = false,
    bool Recovered = false,
    bool NeedsMigration = false,
    string? CampaignId = null,
    string? CampaignVersion = null,
    string? CampaignHash = null,
    IReadOnlyList<string>? ModPackIds = null,
    string? WorldgenThemeId = null,
    ulong? WorldSeed = null,
    string? WorldgenPresetId = null,
    Guid? HostPlayerId = null,
    string? WorldName = null,
    bool LastSaveWasAutosave = false,
    string? Tag = null,
    bool MilestoneLeveling = false,
    IReadOnlyList<Guid>? LinkedVaultCharacterIds = null);

/// <summary>Upcaster migrating a snapshot DTO from an older schema version to a newer one.</summary>
public interface ISaveUpcaster
{
    /// <summary>Gets source schema version.</summary>
    int FromSchemaVersion { get; }

    /// <summary>Gets destination schema version.</summary>
    int ToSchemaVersion { get; }

    /// <summary>Upcasts a snapshot DTO.</summary>
    /// <param name="dto">Old DTO.</param>
    /// <returns>Upcasted DTO.</returns>
    GameStateDto Upcast(GameStateDto dto);
}

/// <summary>Upcaster migrating a standalone Vault character DTO from an older schema version to a newer one.</summary>
public interface ICharacterUpcaster
{
    /// <summary>Gets source schema version.</summary>
    int FromSchemaVersion { get; }

    /// <summary>Gets destination schema version.</summary>
    int ToSchemaVersion { get; }

    /// <summary>Upcasts a character DTO.</summary>
    /// <param name="dto">Old character DTO.</param>
    /// <returns>Upcasted character DTO.</returns>
    CharacterDto Upcast(CharacterDto dto);
}

/// <summary>Result of decoding a versioned Vault character envelope.</summary>
/// <param name="Character">Restored canonical character.</param>
/// <param name="Dto">Restored character DTO.</param>
/// <param name="Envelope">Envelope metadata.</param>
/// <param name="Warnings">Upgrade/diagnostic warnings.</param>
public sealed record CharacterDecodeResult(
    Character Character,
    CharacterDto Dto,
    SaveEnvelope Envelope,
    IReadOnlyList<string> Warnings);

/// <summary>Result of decoding a versioned save envelope.</summary>
/// <param name="State">Restored canonical game state.</param>
/// <param name="Dto">Restored snapshot DTO.</param>
/// <param name="Envelope">Envelope metadata.</param>
/// <param name="Warnings">Upgrade/diagnostic warnings.</param>
public sealed record SaveDecodeResult(
    GameState State,
    GameStateDto Dto,
    SaveEnvelope Envelope,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Pure versioned save snapshot codec: deterministic DTO mapping, checksum, optional GZip,
/// upcasters, and content-reference validation (ADR 0015).
/// </summary>
public static class SaveCodec
{
    /// <summary>Current envelope format version.</summary>
    public const int CurrentEnvelopeVersion = 1;

    /// <summary>Current snapshot schema version.</summary>
    public const int CurrentSchemaVersion = 11;

    /// <summary>Current standalone Character Vault schema version (independent of game-save schema).</summary>
    public const int CurrentCharacterSchemaVersion = 2;

    /// <summary>
    /// Converts canonical GameState into deterministic snapshot DTO.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <returns>Snapshot DTO.</returns>
    public static GameStateDto ToDto(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new GameStateDto
        {
            GameId = state.GameId,
            Party = new PartyDto
            {
                Active = state.Party.Active.Select(m => new PartyMemberDto { CharacterId = m.CharacterId, OwnerId = m.OwnerId }).ToList(),
                Roster = state.Party.Roster.Select(m => new PartyMemberDto { CharacterId = m.CharacterId, OwnerId = m.OwnerId }).ToList(),
            },
            Characters = state.Characters.Values.OrderBy(c => c.Id).Select(ToCharacterDto).ToList(),
            ClockSeconds = state.Clock.ElapsedSeconds,
            RngSeed = state.Rng.Seed,
            RngCounter = state.Rng.Counter,
            CurrentSceneId = state.CurrentSceneId,
            ActiveCombat = state.ActiveCombat is null ? null : ToCombatDto(state.ActiveCombat),
            WorldState = state.WorldState is null ? null : ToWorldDto(state.WorldState),
            TimestampTicks = state.Timestamp.Ticks,
            Exploration = state.Exploration is null ? null : ToExplorationDto(state.Exploration),
            ProceduralWorld = state.ProceduralWorld is null ? null : ToProceduralWorldDto(state.ProceduralWorld),
            WorldRuntime = state.WorldRuntime is null ? null : ToWorldRuntimeDto(state.WorldRuntime),
            GroundLoot = state.GroundLootItems.Select(ToGroundLootDto).ToList(),
            TrackedQuestId = state.TrackedQuestId,
        };
    }

    /// <summary>
    /// Restores canonical GameState from a snapshot DTO.
    /// </summary>
    /// <param name="dto">Snapshot DTO.</param>
    /// <returns>Restored game state.</returns>
    public static GameState FromDto(GameStateDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var active = dto.Party.Active.Select(m => new PartyMember(m.CharacterId, m.OwnerId)).ToArray();
        var roster = dto.Party.Roster.Select(m => new PartyMember(m.CharacterId, m.OwnerId)).ToArray();
        var characters = dto.Characters
            .Select(FromCharacterDto)
            .OrderBy(c => c.Id)
            .ToDictionary(c => c.Id);
        return new GameState(
            dto.GameId,
            new Party(active, roster),
            characters,
            new GameClock(dto.ClockSeconds),
            new RngState(dto.RngSeed, dto.RngCounter),
            dto.CurrentSceneId,
            dto.ActiveCombat is null ? null : FromCombatDto(dto.ActiveCombat),
            dto.WorldState is null ? null : FromWorldDto(dto.WorldState),
            new DateTime(dto.TimestampTicks, DateTimeKind.Utc),
            dto.Exploration is null ? null : FromExplorationDto(dto.Exploration),
            dto.ProceduralWorld is null ? null : FromProceduralWorldDto(dto.ProceduralWorld),
            dto.WorldRuntime is null ? null : FromWorldRuntimeDto(dto.WorldRuntime),
            (dto.GroundLoot ?? new List<GroundLootDto>()).Select(FromGroundLootDto).ToArray(),
            dto.TrackedQuestId);
    }

    /// <summary>
    /// Serializes a GameState snapshot into deterministic versioned envelope bytes.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="contentFingerprint">Content fingerprint/pack metadata.</param>
    /// <param name="compress">Whether to GZip compress the snapshot payload.</param>
    /// <param name="schemaVersion">Schema version to stamp.</param>
    /// <returns>Serialized envelope bytes.</returns>
    public static byte[] Serialize(
        GameState state,
        string contentFingerprint = "",
        bool compress = false,
        int schemaVersion = CurrentSchemaVersion)
    {
        var dto = ToDto(state);
        return SerializeDto(dto, contentFingerprint, compress, schemaVersion);
    }

    /// <summary>
    /// Serializes a snapshot DTO into envelope bytes.
    /// </summary>
    /// <param name="dto">Snapshot DTO.</param>
    /// <param name="contentFingerprint">Content fingerprint.</param>
    /// <param name="compress">Whether to compress payload.</param>
    /// <param name="schemaVersion">Schema version to stamp.</param>
    /// <returns>Serialized envelope bytes.</returns>
    public static byte[] SerializeDto(
        GameStateDto dto,
        string contentFingerprint = "",
        bool compress = false,
        int schemaVersion = CurrentSchemaVersion)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var payload = MessagePackSerializer.Serialize(dto);
        var checksum = ComputeChecksum(payload);
        var storedPayload = compress ? Compress(payload) : payload;
        var envelope = new SaveEnvelope
        {
            EnvelopeVersion = CurrentEnvelopeVersion,
            SchemaVersion = schemaVersion,
            ContentFingerprint = contentFingerprint ?? string.Empty,
            Checksum = checksum,
            Compressed = compress,
            Payload = storedPayload,
        };
        return MessagePackSerializer.Serialize(envelope);
    }

    /// <summary>
    /// Serializes a single character into deterministic versioned envelope bytes for the Character Vault.
    /// </summary>
    /// <param name="character">Character to serialize.</param>
    /// <param name="contentFingerprint">Content fingerprint metadata.</param>
    /// <param name="compress">Whether to compress the character payload.</param>
    /// <param name="schemaVersion">Schema version stamp.</param>
    /// <returns>Serialized character envelope bytes.</returns>
    public static byte[] SerializeCharacter(
        Character character,
        string contentFingerprint = "",
        bool compress = false,
        int schemaVersion = CurrentCharacterSchemaVersion)
    {
        ArgumentNullException.ThrowIfNull(character);
        var payload = MessagePackSerializer.Serialize(ToCharacterDto(character));
        var envelope = new SaveEnvelope
        {
            EnvelopeVersion = CurrentEnvelopeVersion,
            SchemaVersion = schemaVersion,
            ContentFingerprint = contentFingerprint ?? string.Empty,
            Checksum = ComputeChecksum(payload),
            Compressed = compress,
            Payload = compress ? Compress(payload) : payload,
        };
        return MessagePackSerializer.Serialize(envelope);
    }

    /// <summary>
    /// Deserializes and validates a single character envelope produced by <see cref="SerializeCharacter"/>,
    /// applying optional schema upcasters in order.
    /// </summary>
    /// <param name="bytes">Envelope bytes.</param>
    /// <param name="upcasters">Optional character schema upcasters.</param>
    /// <returns>Restored character.</returns>
    /// <exception cref="InvalidDataException">Thrown when envelope/version/checksum is invalid.</exception>
    public static Character DeserializeCharacter(byte[] bytes, IEnumerable<ICharacterUpcaster>? upcasters = null)
        => DecodeCharacter(bytes, upcasters).Character;

    /// <summary>
    /// Decodes and validates a single character envelope, applying schema upcasters in order and returning diagnostics.
    /// </summary>
    /// <param name="bytes">Envelope bytes.</param>
    /// <param name="upcasters">Optional character schema upcasters.</param>
    /// <returns>Decoded character result.</returns>
    /// <exception cref="InvalidDataException">Thrown when envelope/version/checksum is invalid.</exception>
    public static CharacterDecodeResult DecodeCharacter(byte[] bytes, IEnumerable<ICharacterUpcaster>? upcasters = null)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        SaveEnvelope envelope;
        try
        {
            envelope = MessagePackSerializer.Deserialize<SaveEnvelope>(bytes)
                ?? throw new InvalidDataException("Character save envelope was empty.");
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("Character save envelope could not be deserialized.", ex);
        }

        if (envelope.EnvelopeVersion != CurrentEnvelopeVersion)
        {
            throw new InvalidDataException(envelope.EnvelopeVersion > CurrentEnvelopeVersion
                ? $"Save envelope version {envelope.EnvelopeVersion} is newer than supported version {CurrentEnvelopeVersion}."
                : $"Save envelope version {envelope.EnvelopeVersion} is unsupported.");
        }

        if (envelope.SchemaVersion > CurrentCharacterSchemaVersion)
        {
            throw new InvalidDataException($"Character schema version {envelope.SchemaVersion} is newer than supported version {CurrentCharacterSchemaVersion}.");
        }

        var payload = envelope.Compressed ? Decompress(envelope.Payload) : envelope.Payload;
        if (!string.Equals(ComputeChecksum(payload), envelope.Checksum, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Character snapshot checksum mismatch.");
        }

        CharacterDto dto;
        try
        {
            dto = MessagePackSerializer.Deserialize<CharacterDto>(payload)
                ?? throw new InvalidDataException("Character payload was empty.");
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("Character payload could not be deserialized.", ex);
        }

        var warnings = new List<string>();
        var schemaVersion = envelope.SchemaVersion;
        var chain = (upcasters ?? Array.Empty<ICharacterUpcaster>()).OrderBy(u => u.FromSchemaVersion).ToList();
        while (schemaVersion < CurrentCharacterSchemaVersion)
        {
            var next = chain.FirstOrDefault(u => u.FromSchemaVersion == schemaVersion);
            if (next is null || next.ToSchemaVersion <= schemaVersion)
            {
                throw new InvalidDataException($"No character upcaster available from schema version {schemaVersion} to {CurrentCharacterSchemaVersion}.");
            }

            dto = next.Upcast(dto);
            warnings.Add($"Upcast character schema {schemaVersion} -> {next.ToSchemaVersion}.");
            schemaVersion = next.ToSchemaVersion;
        }

        return new CharacterDecodeResult(FromCharacterDto(dto), dto, envelope, warnings);
    }

    /// <summary>
    /// Deserializes and validates envelope bytes, applying upcasters in order.
    /// </summary>
    /// <param name="bytes">Envelope bytes.</param>
    /// <param name="upcasters">Optional schema upcasters.</param>
    /// <returns>Decode result.</returns>
    /// <exception cref="InvalidDataException">Thrown when envelope/version/checksum is invalid.</exception>
    public static SaveDecodeResult Decode(byte[] bytes, IEnumerable<ISaveUpcaster>? upcasters = null)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        SaveEnvelope envelope;
        try
        {
            envelope = MessagePackSerializer.Deserialize<SaveEnvelope>(bytes)
                ?? throw new InvalidDataException("Save envelope was empty.");
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("Save envelope could not be deserialized.", ex);
        }

        if (envelope.EnvelopeVersion != CurrentEnvelopeVersion)
        {
            throw new InvalidDataException(envelope.EnvelopeVersion > CurrentEnvelopeVersion
                ? $"Save envelope version {envelope.EnvelopeVersion} is newer than supported version {CurrentEnvelopeVersion}."
                : $"Save envelope version {envelope.EnvelopeVersion} is unsupported.");
        }

        if (envelope.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Save schema version {envelope.SchemaVersion} is newer than supported version {CurrentSchemaVersion}.");
        }

        var payload = envelope.Compressed ? Decompress(envelope.Payload) : envelope.Payload;
        var checksum = ComputeChecksum(payload);
        if (!string.Equals(checksum, envelope.Checksum, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Save snapshot checksum mismatch.");
        }

        GameStateDto dto;
        try
        {
            dto = MessagePackSerializer.Deserialize<GameStateDto>(payload)
                ?? throw new InvalidDataException("Save snapshot payload was empty.");
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("Save snapshot payload could not be deserialized.", ex);
        }

        var warnings = new List<string>();
        var schemaVersion = envelope.SchemaVersion;
        var chain = (upcasters ?? Array.Empty<ISaveUpcaster>()).OrderBy(u => u.FromSchemaVersion).ToList();
        while (schemaVersion < CurrentSchemaVersion)
        {
            var next = chain.FirstOrDefault(u => u.FromSchemaVersion == schemaVersion);
            if (next is null || next.ToSchemaVersion <= schemaVersion)
            {
                throw new InvalidDataException($"No save upcaster available from schema version {schemaVersion} to {CurrentSchemaVersion}.");
            }

            dto = next.Upcast(dto);
            warnings.Add($"Upcast save schema {schemaVersion} -> {next.ToSchemaVersion}.");
            schemaVersion = next.ToSchemaVersion;
        }

        var state = FromDto(dto);
        return new SaveDecodeResult(state, dto, envelope, warnings);
    }

    /// <summary>
    /// Validates that content ids referenced by a game state all exist in loaded content.
    /// </summary>
    /// <param name="state">Game state to validate.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Missing/incompatible reference errors; empty when valid.</returns>
    public static IReadOnlyList<string> ValidateContentReferences(GameState state, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        var errors = new List<string>();
        foreach (var character in state.Characters.Values)
        {
            if (!content.Classes.ContainsKey(character.ClassId))
            {
                errors.Add($"Character '{character.Id}' references missing class '{character.ClassId}'.");
            }

            if (!content.Species.ContainsKey(character.SpeciesId))
            {
                errors.Add($"Character '{character.Id}' references missing species '{character.SpeciesId}'.");
            }
            else if (!string.IsNullOrWhiteSpace(character.LineageId) &&
                     content.Species[character.SpeciesId].Lineages?.Any(l => string.Equals(l.Id, character.LineageId, StringComparison.OrdinalIgnoreCase)) != true)
            {
                errors.Add($"Character '{character.Id}' references missing lineage '{character.LineageId}'.");
            }

            if (!content.Backgrounds.ContainsKey(character.BackgroundId))
            {
                errors.Add($"Character '{character.Id}' references missing background '{character.BackgroundId}'.");
            }

            foreach (var featId in character.Progression.FeatIds)
            {
                if (!content.Feats.ContainsKey(featId))
                {
                    errors.Add($"Character '{character.Id}' references missing feat '{featId}'.");
                }
            }

            foreach (var entry in FlattenItems(character.Inventory.Items))
            {
                if (!content.Items.ContainsKey(entry.ItemId))
                {
                    errors.Add($"Character '{character.Id}' inventory references missing item '{entry.ItemId}'.");
                }
            }

            foreach (var spellId in character.Spellcasting.Cantrips
                         .Concat(character.Spellcasting.PreparedSpells)
                         .Concat(character.Spellcasting.Spellbook)
                         .Concat(character.Spellcasting.AlwaysPrepared)
                         .Concat(character.Spellcasting.Innate)
                         .Concat(character.Spellcasting.ActiveConcentrationSpellId is null ? Array.Empty<string>() : new[] { character.Spellcasting.ActiveConcentrationSpellId }))
            {
                if (!content.Spells.ContainsKey(spellId))
                {
                    errors.Add($"Character '{character.Id}' references missing spell '{spellId}'.");
                }
            }
        }

        if (state.ProceduralWorld is null && state.CurrentSceneId is not null && !content.Scenes.ContainsKey(state.CurrentSceneId))
        {
            errors.Add($"Current scene '{state.CurrentSceneId}' is missing from content.");
        }

        if (state.Exploration is not null)
        {
            if (state.ProceduralWorld is null && state.Exploration.SceneId is not null && !content.Scenes.ContainsKey(state.Exploration.SceneId))
            {
                errors.Add($"Exploration scene '{state.Exploration.SceneId}' is missing from content.");
            }

            foreach (var trapId in state.Exploration.Traps.Keys)
            {
                if (!content.Traps.ContainsKey(trapId))
                {
                    errors.Add($"Exploration references missing trap '{trapId}'.");
                }
            }

            foreach (var characterId in state.Exploration.SpellPreparationCharacters)
            {
                if (!state.Characters.ContainsKey(characterId))
                {
                    errors.Add($"Exploration spell-preparation window references missing character '{characterId}'.");
                }
            }
        }

        foreach (var loot in state.GroundLootItems)
        {
            if (loot.Item is not null && !content.Items.ContainsKey(loot.Item.ItemId))
            {
                errors.Add($"Ground loot '{loot.LootId}' references missing item '{loot.Item.ItemId}'.");
            }

            if (state.ProceduralWorld is null &&
                !string.IsNullOrWhiteSpace(loot.SceneId) &&
                !content.Scenes.ContainsKey(loot.SceneId))
            {
                errors.Add($"Ground loot '{loot.LootId}' references missing scene '{loot.SceneId}'.");
            }
        }

        if (state.ActiveCombat is not null)
        {
            foreach (var combatant in state.ActiveCombat.Combatants.Values.Where(c => !c.IsPlayerCharacter && c.MonsterId is not null))
            {
                if (!content.Monsters.ContainsKey(combatant.MonsterId!))
                {
                    errors.Add($"Combat references missing monster '{combatant.MonsterId}'.");
                }
            }
        }

        return errors;
    }

    private static CharacterDto ToCharacterDto(Character character) => new()
    {
        Id = character.Id,
        OwnerId = character.OwnerId,
        Name = character.Name,
        ClassId = character.ClassId,
        SpeciesId = character.SpeciesId,
        LineageId = character.LineageId,
        BackgroundId = character.BackgroundId,
        AbilityScores = ToAbilityDto(character.AbilityScores),
        CurrentHp = character.CurrentHp,
        MaxHp = character.MaxHp,
        TemporaryHp = character.TemporaryHp,
        Exhaustion = character.Exhaustion,
        Progression = ToProgressionDto(character.Progression),
        Inventory = ToInventoryDto(character.Inventory),
        Spellcasting = ToSpellcastingDto(character.Spellcasting),
        ActiveEffects = character.ActiveEffects.Select(ToActiveEffectDto).ToList(),
        ProficiencyGrants = character.ProficiencyGrants.Select(g => new ProficiencyGrantDto
        {
            Kind = (int)g.Kind,
            Id = g.Id,
            Source = g.Source,
            GrantsExpertise = g.GrantsExpertise,
        }).ToList(),
        VaultCharacterId = character.VaultCharacterId,
        VaultBaseVersion = character.VaultBaseVersion,
        Languages = character.Languages.ToList(),
        WeaponMasteries = character.WeaponMasteries.ToList(),
        Alignment = character.Alignment is { } alignment ? (int)alignment : null,
        CustomChoices = character.CustomChoices
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ToList(), StringComparer.Ordinal),
        IsDead = character.IsDead,
        OptionState = ToOptionStateDto(character.OptionState),
    };

    private static CharacterOptionStateDto ToOptionStateDto(CharacterOptionState state) => new()
    {
        PactWeaponItemId = state.PactWeaponItemId,
        PactWeaponDamageType = state.PactWeaponDamageType,
        FamiliarFormId = state.FamiliarFormId,
        GazeTargetId = state.GazeTargetId,
        ProtectorWardIds = state.ProtectorWardIds.ToList(),
        FamiliarResistanceDamageType = state.FamiliarResistanceDamageType,
        FamiliarResistanceRound = state.FamiliarResistanceRound,
    };

    private static CharacterOptionState FromOptionStateDto(CharacterOptionStateDto? dto) => dto is null
        ? new CharacterOptionState()
        : new CharacterOptionState
        {
            PactWeaponItemId = dto.PactWeaponItemId,
            PactWeaponDamageType = dto.PactWeaponDamageType,
            FamiliarFormId = dto.FamiliarFormId,
            GazeTargetId = dto.GazeTargetId,
            ProtectorWardIds = (dto.ProtectorWardIds ?? new List<Guid>()).ToArray(),
            FamiliarResistanceDamageType = dto.FamiliarResistanceDamageType,
            FamiliarResistanceRound = dto.FamiliarResistanceRound,
        };

    private static Character FromCharacterDto(CharacterDto dto)
    {
        var progression = new ProgressionInputs
        {
            ClassLevels = dto.Progression.ClassLevels.ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase),
            ExperiencePoints = dto.Progression.ExperiencePoints,
            SubclassByClass = dto.Progression.SubclassByClass.ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase),
            FeatIds = dto.Progression.FeatIds.ToArray(),
            HitPointGains = dto.Progression.HitPointGains.ToArray(),
            FeatureChoices = dto.Progression.FeatureChoices.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)e.Values.ToArray(), StringComparer.OrdinalIgnoreCase),
            ChoiceSubSelections = dto.Progression.ChoiceSubSelections.ToDictionary(e => e.Key, e => (IReadOnlyList<string>)e.Values.ToArray(), StringComparer.OrdinalIgnoreCase),
            AbilityScoreIncreases = dto.Progression.AbilityScoreIncreases.Select(i => new AbilityScoreIncrease((Ability)i.Ability, i.Amount, i.Source)).ToArray(),
            FeatureResourceUses = dto.Progression.FeatureResourceUses.ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase),
            HitDiceSpent = dto.Progression.HitDiceSpent.ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase),
        };
        var inventory = new InventoryState(
            dto.Inventory.Items.Select(FromItemDto).ToArray(),
            new Currency(dto.Inventory.Currency.Copper, dto.Inventory.Currency.Silver, dto.Inventory.Currency.Electrum, dto.Inventory.Currency.Gold, dto.Inventory.Currency.Platinum),
            dto.Inventory.Equipment.Select(e => new EquippedItem((EquipmentSlot)e.Slot, e.EntryId)).ToArray(),
            dto.Inventory.AttunedEntryIds.ToArray(),
            dto.Inventory.Settings is null ? null : new InventorySettings(dto.Inventory.Settings.WeightlessCoins, dto.Inventory.Settings.EncumbranceVariant, dto.Inventory.Settings.MaxAttunedItems, dto.Inventory.Settings.IgnoreItemSizeLimits));
        var spellcasting = new SpellcastingState(
            dto.Spellcasting.Cantrips.ToArray(),
            dto.Spellcasting.PreparedSpells.ToArray(),
            dto.Spellcasting.Spellbook.ToArray(),
            dto.Spellcasting.SlotsRemaining.ToDictionary(e => e.Key, e => e.Value),
            dto.Spellcasting.AlwaysPreparedSpells.ToArray(),
            dto.Spellcasting.KnownInvocations.ToArray(),
            dto.Spellcasting.InnateSpells.ToArray(),
            dto.Spellcasting.FreeCastUses.ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase),
            dto.Spellcasting.ActiveConcentrationSpellId,
            dto.Spellcasting.ActiveConcentrationDuration is null ? null : FromEffectDurationDto(dto.Spellcasting.ActiveConcentrationDuration),
            dto.Spellcasting.ActiveConcentrationAdvantage);
        return new Character
        {
            Id = dto.Id,
            OwnerId = dto.OwnerId,
            Name = dto.Name,
            ClassId = dto.ClassId,
            SpeciesId = dto.SpeciesId,
            LineageId = dto.LineageId,
            BackgroundId = dto.BackgroundId,
            AbilityScores = FromAbilityDto(dto.AbilityScores),
            CurrentHp = dto.CurrentHp,
            MaxHp = dto.MaxHp,
            TemporaryHp = dto.TemporaryHp,
            Exhaustion = dto.Exhaustion,
            Progression = progression,
            Inventory = inventory,
            Spellcasting = spellcasting,
            ActiveEffects = dto.ActiveEffects.Select(FromActiveEffectDto).ToArray(),
            ProficiencyGrants = dto.ProficiencyGrants.Select(g => new ProficiencyGrant((ProficiencyKind)g.Kind, g.Id, g.Source, g.GrantsExpertise)).ToArray(),
            VaultCharacterId = dto.VaultCharacterId,
            VaultBaseVersion = dto.VaultBaseVersion,
            Languages = (dto.Languages ?? new List<string>()).ToArray(),
            WeaponMasteries = (dto.WeaponMasteries ?? new List<string>()).ToArray(),
            Alignment = dto.Alignment is { } alignmentValue ? (CharacterAlignment)alignmentValue : null,
            CustomChoices = (dto.CustomChoices ?? new Dictionary<string, List<string>>())
                .ToDictionary(
                    kvp => kvp.Key,
                    kvp => (IReadOnlyList<string>)(kvp.Value ?? new List<string>()).ToArray(),
                    StringComparer.Ordinal),
            IsDead = dto.IsDead,
            OptionState = FromOptionStateDto(dto.OptionState),
        };
    }

    private static AbilityScoresDto ToAbilityDto(AbilityScores scores)
        => new() { Strength = scores.Strength, Dexterity = scores.Dexterity, Constitution = scores.Constitution, Intelligence = scores.Intelligence, Wisdom = scores.Wisdom, Charisma = scores.Charisma };

    private static AbilityScores FromAbilityDto(AbilityScoresDto dto)
        => new(dto.Strength, dto.Dexterity, dto.Constitution, dto.Intelligence, dto.Wisdom, dto.Charisma);

    private static ProgressionDto ToProgressionDto(ProgressionInputs progression) => new()
    {
        ClassLevels = progression.ClassLevels.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringIntDto { Key = e.Key, Value = e.Value }).ToList(),
        ExperiencePoints = progression.ExperiencePoints,
        SubclassByClass = progression.SubclassByClass.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringStringDto { Key = e.Key, Value = e.Value }).ToList(),
        FeatIds = progression.FeatIds.ToList(),
        HitPointGains = progression.HitPointGains.ToList(),
        FeatureChoices = progression.FeatureChoices.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringListDto { Key = e.Key, Values = e.Value.ToList() }).ToList(),
        ChoiceSubSelections = progression.ChoiceSubSelections.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringListDto { Key = e.Key, Values = e.Value.ToList() }).ToList(),
        AbilityScoreIncreases = progression.AbilityScoreIncreases.Select(i => new AbilityScoreIncreaseDto { Ability = (int)i.Ability, Amount = i.Amount, Source = i.Source }).ToList(),
        FeatureResourceUses = progression.FeatureResourceUses.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringIntDto { Key = e.Key, Value = e.Value }).ToList(),
        HitDiceSpent = progression.HitDiceSpent.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringIntDto { Key = e.Key, Value = e.Value }).ToList(),
    };

    private static InventoryDto ToInventoryDto(InventoryState inventory) => new()
    {
        Items = inventory.Items.Select(ToItemDto).ToList(),
        Currency = new CurrencyDto
        {
            Copper = inventory.Currency.Copper,
            Silver = inventory.Currency.Silver,
            Electrum = inventory.Currency.Electrum,
            Gold = inventory.Currency.Gold,
            Platinum = inventory.Currency.Platinum,
        },
        Equipment = inventory.Equipped.Select(e => new EquippedItemDto { Slot = (int)e.Slot, EntryId = e.EntryId }).ToList(),
        AttunedEntryIds = inventory.AttunedIds.ToList(),
        Settings = inventory.Settings is null ? null : new InventorySettingsDto
        {
            WeightlessCoins = inventory.Settings.WeightlessCoins,
            EncumbranceVariant = inventory.Settings.EncumbranceVariant,
            MaxAttunedItems = inventory.Settings.MaxAttunedItems,
            IgnoreItemSizeLimits = inventory.Settings.IgnoreItemSizeLimits,
        },
    };

    private static ItemEntryDto ToItemDto(ItemEntry entry) => new()
    {
        ItemId = entry.ItemId,
        Quantity = entry.Quantity,
        Charges = entry.Charges,
        InstanceId = entry.InstanceId,
        AttunementKey = entry.AttunementKey,
        Identified = entry.Identified,
        Contents = entry.Contents?.Select(ToItemDto).ToList(),
    };

    private static ItemEntry FromItemDto(ItemEntryDto dto)
        => new(dto.ItemId, dto.Quantity, dto.Charges, dto.InstanceId, dto.AttunementKey, dto.Identified, dto.Contents?.Select(FromItemDto).ToArray());

    private static SpellcastingDto ToSpellcastingDto(SpellcastingState state) => new()
    {
        Cantrips = state.Cantrips.ToList(),
        PreparedSpells = state.PreparedSpells.ToList(),
        Spellbook = state.Spellbook.ToList(),
        SlotsRemaining = state.SlotsRemaining.OrderBy(e => e.Key).Select(e => new IntIntDto { Key = e.Key, Value = e.Value }).ToList(),
        AlwaysPreparedSpells = state.AlwaysPrepared.ToList(),
        KnownInvocations = state.Invocations.ToList(),
        InnateSpells = state.Innate.ToList(),
        FreeCastUses = (state.FreeCastUses ?? new Dictionary<string, int>()).OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringIntDto { Key = e.Key, Value = e.Value }).ToList(),
        ActiveConcentrationSpellId = state.ActiveConcentrationSpellId,
        ActiveConcentrationDuration = state.ActiveConcentrationDuration is null ? null : ToEffectDurationDto(state.ActiveConcentrationDuration),
        ActiveConcentrationAdvantage = state.ActiveConcentrationAdvantage,
    };

    private static ActiveEffectDto ToActiveEffectDto(ActiveEffect effect) => new()
    {
        Id = effect.Id,
        SourceId = effect.SourceId,
        Duration = ToEffectDurationDto(effect.Duration),
        ConditionId = effect.ConditionId,
        Modifiers = effect.Modifiers.Select(m => new ModifierContributionDto { Source = m.Source, Bonus = m.Bonus, Advantage = (int)m.Advantage }).ToList(),
        Stacking = (int)effect.Stacking,
        RepeatSaveAbility = effect.RepeatSaveAbility is null ? null : (int)effect.RepeatSaveAbility.Value,
        RepeatSaveDC = effect.RepeatSaveDC,
    };

    private static ActiveEffect FromActiveEffectDto(ActiveEffectDto dto) => new()
    {
        Id = dto.Id,
        SourceId = dto.SourceId,
        Duration = FromEffectDurationDto(dto.Duration),
        ConditionId = dto.ConditionId,
        Modifiers = dto.Modifiers.Select(m => new ModifierContribution(m.Source, m.Bonus, (AdvantageState)m.Advantage)).ToArray(),
        Stacking = (EffectStacking)dto.Stacking,
        RepeatSaveAbility = dto.RepeatSaveAbility is null ? null : (Ability)dto.RepeatSaveAbility.Value,
        RepeatSaveDC = dto.RepeatSaveDC,
    };

    private static EffectDurationDto ToEffectDurationDto(EffectDuration duration)
        => new() { Type = (int)duration.Type, Value = duration.Value, Boundary = (int)duration.Boundary, RequiresConcentration = duration.RequiresConcentration };

    private static EffectDuration FromEffectDurationDto(EffectDurationDto dto)
        => new((Engine.Core.Domain.DurationType)dto.Type, dto.Value, (DurationBoundary)dto.Boundary, dto.RequiresConcentration);

    private static CombatDto ToCombatDto(CombatState combat) => new()
    {
        CombatId = combat.CombatId,
        Round = combat.Round,
        SceneId = combat.SceneId,
        InitiativeOrder = combat.InitiativeOrder.ToList(),
        CurrentTurnIndex = combat.CurrentTurnIndex,
        Phase = (int)combat.Phase,
        Combatants = combat.Combatants.Values.OrderBy(c => c.Id).Select(ToCombatantDto).ToList(),
        Allowances = combat.Allowances.OrderBy(e => e.Key).Select(e => new CombatantAllowanceDto
        {
            CombatantId = e.Key,
            Actions = e.Value.Actions,
            BonusActions = e.Value.BonusActions,
            Reactions = e.Value.Reactions,
            MovementFeet = e.Value.MovementFeet,
            FreeObjectInteraction = e.Value.FreeObjectInteraction,
        }).ToList(),
        PendingReactions = combat.PendingReactions.Select(ToPendingReactionDto).ToList(),
        HiddenCreatures = combat.HiddenStates.Values.OrderBy(h => h.CreatureId).Select(h => new HiddenCreatureDto
        {
            CreatureId = h.CreatureId,
            CheckTotal = h.CheckTotal,
        }).ToList(),
        SurprisedCombatantIds = combat.SurprisedCombatantIds.ToList(),
    };

    private static PendingReactionDto ToPendingReactionDto(PendingReaction frame) => new()
    {
        Id = frame.Id,
        Kind = (int)frame.Kind,
        Summary = frame.Summary,
        TriggerSubjectId = frame.TriggerSubjectId,
        ReactorId = frame.ReactorId,
        RemainingReactorIds = frame.RemainingReactorIds.ToList(),
        SuspendedStep = frame.SuspendedStep is null ? null : ToSuspendedStepDto(frame.SuspendedStep),
    };

    private static PendingReaction FromPendingReactionDto(PendingReactionDto dto) => new(
        dto.Id,
        (PendingReactionKind)dto.Kind,
        dto.Summary,
        dto.TriggerSubjectId,
        dto.ReactorId,
        dto.RemainingReactorIds ?? new List<Guid>(),
        dto.SuspendedStep is null ? null : FromSuspendedStepDto(dto.SuspendedStep));

    private static SuspendedCombatStepDto ToSuspendedStepDto(SuspendedCombatStep step) => new()
    {
        Kind = (int)step.Kind,
        ActorId = step.ActorId,
        Destination = step.Destination is null ? null : ToPositionDto(step.Destination.Value),
        Path = step.Path?.Select(ToPositionDto).ToList(),
        StepIndex = step.StepIndex,
        CostFeet = step.CostFeet,
        BudgetFeet = step.BudgetFeet,
        OaChecked = step.OaChecked,
    };

    private static SuspendedCombatStep FromSuspendedStepDto(SuspendedCombatStepDto dto) => new(
        (SuspendedStepKind)dto.Kind,
        dto.ActorId,
        dto.Destination is null ? null : FromPositionDto(dto.Destination),
        dto.Path?.Select(FromPositionDto).ToArray(),
        dto.StepIndex,
        dto.CostFeet,
        dto.BudgetFeet,
        dto.OaChecked);

    private static ReadiedActionDto ToReadiedActionDto(ReadiedAction readied) => new()
    {
        Trigger = new TriggerSpecDto
        {
            Kind = (int)readied.Trigger.Kind,
            Subject = (int)readied.Trigger.Subject,
            SubjectId = readied.Trigger.SubjectId,
            RangeFeet = readied.Trigger.RangeFeet,
            ConditionId = readied.Trigger.ConditionId,
            AttackOutcome = (int)readied.Trigger.AttackOutcome,
        },
        Payload = new ReadiedPayloadDto
        {
            Kind = (int)readied.Payload.Kind,
            TargetId = readied.Payload.TargetId,
            TargetIds = readied.Payload.TargetIds?.ToList(),
            Origin = readied.Payload.Origin is null ? null : ToPositionDto(readied.Payload.Origin.Value),
            Destination = readied.Payload.Destination is null ? null : ToPositionDto(readied.Payload.Destination.Value),
            SpellId = readied.Payload.SpellId,
            SpellSourceKind = readied.Payload.SpellSource is null ? null : (int)readied.Payload.SpellSource.Kind,
            SpellSourceSlotLevel = readied.Payload.SpellSource?.SlotLevel,
            SpellSourceId = readied.Payload.SpellSource?.SourceId,
            SkillId = readied.Payload.SkillId,
            ObjectId = readied.Payload.ObjectId,
        },
        EffectiveSlotLevel = readied.EffectiveSlotLevel,
    };

    private static ReadiedAction FromReadiedActionDto(ReadiedActionDto dto) => new(
        new TriggerSpec(
            (CombatTriggerKind)dto.Trigger.Kind,
            (CombatTriggerSubject)dto.Trigger.Subject,
            dto.Trigger.SubjectId,
            dto.Trigger.RangeFeet,
            dto.Trigger.ConditionId,
            (CombatAttackOutcome)dto.Trigger.AttackOutcome),
        new ReadiedPayload(
            (CombatActionKind)dto.Payload.Kind,
            dto.Payload.TargetId,
            dto.Payload.TargetIds,
            dto.Payload.Origin is null ? null : FromPositionDto(dto.Payload.Origin),
            dto.Payload.Destination is null ? null : FromPositionDto(dto.Payload.Destination),
            dto.Payload.SpellId,
            dto.Payload.SpellSourceKind is null
                ? null
                : new SpellCastSource(
                    (SpellCastSourceKind)dto.Payload.SpellSourceKind.Value,
                    dto.Payload.SpellSourceSlotLevel,
                    dto.Payload.SpellSourceId),
            dto.Payload.SkillId,
            dto.Payload.ObjectId),
        dto.EffectiveSlotLevel);

    private static CombatantDto ToCombatantDto(CombatantState combatant) => new()
    {
        Id = combatant.Id,
        Name = combatant.Name,
        Team = combatant.Team,
        IsPlayerCharacter = combatant.IsPlayerCharacter,
        MonsterId = combatant.MonsterId,
        Character = combatant.Character is null ? null : ToCharacterDto(combatant.Character),
        Hp = combatant.Hp,
        MaxHp = combatant.MaxHp,
        TempHp = combatant.TempHp,
        ArmorClass = combatant.ArmorClass,
        Initiative = combatant.Initiative,
        Speed = combatant.Speed,
        Size = (int)combatant.Size,
        AbilityScores = ToAbilityDto(combatant.AbilityScores),
        SavingThrowBonuses = combatant.SavingThrowBonuses.OrderBy(e => e.Key).Select(e => new AbilityIntDto { Ability = (int)e.Key, Value = e.Value }).ToList(),
        Resistances = combatant.Resistances.Select(r => (int)r).ToList(),
        Immunities = combatant.Immunities.Select(r => (int)r).ToList(),
        ConditionImmunities = combatant.ConditionImmunities.ToList(),
        ActiveEffects = combatant.ActiveEffects.Select(ToActiveEffectDto).ToList(),
        Exhaustion = combatant.Exhaustion,
        DeathSaveSuccesses = combatant.DeathSaveSuccesses,
        DeathSaveFailures = combatant.DeathSaveFailures,
        IsStable = combatant.IsStable,
        IsDead = combatant.IsDead,
        IsDodging = combatant.IsDodging,
        IsDisengaged = combatant.IsDisengaged,
        HasHelpAdvantage = combatant.HasHelpAdvantage,
        Position = ToPositionDto(combatant.Position),
        ReadiedAction = combatant.ReadiedAction is null ? null : ToReadiedActionDto(combatant.ReadiedAction),
        UsedTurnOptions = combatant.UsedTurnOptions.ToList(),
        ExtraAttacksRemaining = combatant.ExtraAttacksRemaining,
        AttackedThisTurn = combatant.AttackedThisTurn.ToList(),
        MultiattackDefenseSourceId = combatant.MultiattackDefenseSourceId,
    };

    private static CombatState FromCombatDto(CombatDto dto)
    {
        var combatants = dto.Combatants.Select(FromCombatantDto).ToDictionary(c => c.Id);
        var allowances = dto.Allowances.ToDictionary(
            e => e.CombatantId,
            e => new CombatantAllowances(e.Actions, e.BonusActions, e.Reactions, e.MovementFeet, e.FreeObjectInteraction));
        return new CombatState(dto.CombatId)
        {
            Round = dto.Round,
            SceneId = dto.SceneId,
            InitiativeOrder = dto.InitiativeOrder.ToArray(),
            CurrentTurnIndex = dto.CurrentTurnIndex,
            Phase = (CombatPhase)dto.Phase,
            Combatants = combatants,
            Allowances = allowances,
            PendingReactions = (dto.PendingReactions ?? new List<PendingReactionDto>()).Select(FromPendingReactionDto).ToArray(),
            HiddenCreatures = (dto.HiddenCreatures ?? new List<HiddenCreatureDto>()).ToDictionary(h => h.CreatureId, h => new HiddenCreatureState(h.CreatureId, h.CheckTotal)),
            SurprisedCombatantIds = (dto.SurprisedCombatantIds ?? new List<Guid>()).ToArray(),
        };
    }

    private static CombatantState FromCombatantDto(CombatantDto dto) => new()
    {
        Id = dto.Id,
        Name = dto.Name,
        Team = dto.Team,
        IsPlayerCharacter = dto.IsPlayerCharacter,
        MonsterId = dto.MonsterId,
        Character = dto.Character is null ? null : FromCharacterDto(dto.Character),
        Hp = dto.Hp,
        MaxHp = dto.MaxHp,
        TempHp = dto.TempHp,
        ArmorClass = dto.ArmorClass,
        Initiative = dto.Initiative,
        Speed = dto.Speed,
        Size = (Size)dto.Size,
        AbilityScores = FromAbilityDto(dto.AbilityScores),
        SavingThrowBonuses = dto.SavingThrowBonuses.ToDictionary(e => (Ability)e.Ability, e => e.Value),
        Resistances = dto.Resistances.Select(r => (DamageType)r).ToArray(),
        Immunities = dto.Immunities.Select(r => (DamageType)r).ToArray(),
        ConditionImmunities = dto.ConditionImmunities.ToArray(),
        ActiveEffects = dto.ActiveEffects.Select(FromActiveEffectDto).ToArray(),
        Exhaustion = dto.Exhaustion,
        DeathSaveSuccesses = dto.DeathSaveSuccesses,
        DeathSaveFailures = dto.DeathSaveFailures,
        IsStable = dto.IsStable,
        IsDead = dto.IsDead,
        IsDodging = dto.IsDodging,
        IsDisengaged = dto.IsDisengaged,
        HasHelpAdvantage = dto.HasHelpAdvantage,
        Position = FromPositionDto(dto.Position),
        ReadiedAction = dto.ReadiedAction is null ? null : FromReadiedActionDto(dto.ReadiedAction),
        UsedTurnOptions = (dto.UsedTurnOptions ?? new List<string>()).ToArray(),
        ExtraAttacksRemaining = dto.ExtraAttacksRemaining,
        AttackedThisTurn = (dto.AttackedThisTurn ?? new List<Guid>()).ToArray(),
        MultiattackDefenseSourceId = dto.MultiattackDefenseSourceId,
    };

    private static GridPositionDto ToPositionDto(GridPosition position)
        => new() { X = position.X, Y = position.Y, Elevation = position.Z };

    private static GridPosition FromPositionDto(GridPositionDto dto)
        => new(dto.X, dto.Y, dto.Elevation);

    private static ExplorationDto ToExplorationDto(ExplorationState state) => new()
    {
        SceneId = state.SceneId,
        Positions = state.Positions.OrderBy(e => e.Key).Select(e => new PositionDto { Id = e.Key, Position = ToPositionDto(e.Value) }).ToList(),
        Traps = state.Traps.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new TrapStateDto
        {
            TrapId = e.Value.TrapId,
            Detected = e.Value.Detected,
            Disarmed = e.Value.Disarmed,
            Triggered = e.Value.Triggered,
        }).ToList(),
        Doors = state.Doors.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new DoorStateDto
        {
            DoorId = e.Value.DoorId,
            Open = e.Value.Open,
            Discovered = e.Value.Discovered,
            Unlocked = e.Value.Unlocked,
        }).ToList(),
        LastEncounterCheckSeconds = state.LastEncounterCheckSeconds.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringLongDto { Key = e.Key, Value = e.Value }).ToList(),
        LastLongRestCompletedSeconds = state.LastLongRestCompletedSeconds,
        ActiveRest = state.ActiveRest is null ? null : new RestProgressDto
        {
            Kind = (int)state.ActiveRest.Kind,
            StartElapsedSeconds = state.ActiveRest.StartElapsedSeconds,
            Interruptions = state.ActiveRest.Interruptions,
            ShortRestBenefitsApplied = state.ActiveRest.ShortRestBenefitsApplied,
        },
        SpellPreparationCharacterIds = state.SpellPreparationCharacters.ToList(),
        HiddenCreatures = state.HiddenStates.Values.OrderBy(h => h.CreatureId).Select(h => new HiddenCreatureDto
        {
            CreatureId = h.CreatureId,
            CheckTotal = h.CheckTotal,
        }).ToList(),
    };

    private static GroundLootDto ToGroundLootDto(GroundLoot loot) => new()
    {
        LootId = loot.LootId,
        SceneId = loot.SceneId,
        Label = loot.Label,
        Item = loot.Item is null ? null : ToItemDto(loot.Item),
        CurrencyCopper = loot.CurrencyCopper,
        X = loot.X,
        Y = loot.Y,
        Z = loot.Z,
    };

    private static GroundLoot FromGroundLootDto(GroundLootDto dto)
        => new(dto.LootId, dto.SceneId, dto.Label, dto.Item is null ? null : FromItemDto(dto.Item), dto.CurrencyCopper, dto.X, dto.Y, dto.Z);

    private static ExplorationState FromExplorationDto(ExplorationDto dto) => new()
    {
        SceneId = dto.SceneId,
        Positions = dto.Positions.ToDictionary(e => e.Id, e => FromPositionDto(e.Position)),
        Traps = dto.Traps.ToDictionary(e => e.TrapId, e => new TrapRuntimeState(e.TrapId, e.Detected, e.Disarmed, e.Triggered), StringComparer.OrdinalIgnoreCase),
        Doors = dto.Doors.ToDictionary(e => e.DoorId, e => new DoorRuntimeState(e.DoorId, e.Open, e.Discovered, e.Unlocked), StringComparer.OrdinalIgnoreCase),
        LastEncounterCheckSeconds = dto.LastEncounterCheckSeconds.ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase),
        LastLongRestCompletedSeconds = dto.LastLongRestCompletedSeconds,
        ActiveRest = dto.ActiveRest is null ? null : new RestProgress((RestKind)dto.ActiveRest.Kind, dto.ActiveRest.StartElapsedSeconds, dto.ActiveRest.Interruptions, dto.ActiveRest.ShortRestBenefitsApplied),
        SpellPreparationCharacterIds = (dto.SpellPreparationCharacterIds ?? new List<Guid>()).ToArray(),
        HiddenCreatures = (dto.HiddenCreatures ?? new List<HiddenCreatureDto>()).ToDictionary(h => h.CreatureId, h => new HiddenCreatureState(h.CreatureId, h.CheckTotal)),
    };

    private static WorldStateDto ToWorldDto(WorldState state) => new()
    {
        Flags = state.Flags.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringBoolDto { Key = e.Key, Value = e.Value }).ToList(),
        Counters = state.Counters.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new StringIntDto { Key = e.Key, Value = e.Value }).ToList(),
    };

    private static WorldState FromWorldDto(WorldStateDto dto) => new()
    {
        Flags = dto.Flags.ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase),
        Counters = dto.Counters.ToDictionary(e => e.Key, e => e.Value, StringComparer.OrdinalIgnoreCase),
    };

    private static string ComputeChecksum(byte[] payload)
        => Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();

    private static byte[] Compress(byte[] payload)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            gzip.Write(payload, 0, payload.Length);
        }

        return output.ToArray();
    }

    private static byte[] Decompress(byte[] payload)
    {
        try
        {
            using var input = new MemoryStream(payload);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return output.ToArray();
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            throw new InvalidDataException("Save snapshot compressed payload could not be decompressed.", ex);
        }
    }

    private static ProceduralWorldStateDto ToProceduralWorldDto(ProceduralWorldState state) => new()
    {
        WorldSeed = state.WorldSeed,
        ThemeId = state.ThemeId,
        PresetId = state.PresetId,
        GeneratorVersion = state.GeneratorVersion,
        RealizedChunkIds = state.RealizedChunkIds.OrderBy(id => id, StringComparer.OrdinalIgnoreCase).ToList(),
        RealizedSites = state.RealizedSites.Values
            .OrderBy(s => s.SiteId, StringComparer.OrdinalIgnoreCase)
            .Select(s => new RealizedSiteDto
            {
                SiteId = s.SiteId,
                TemplateId = s.TemplateId,
                Discovered = s.Discovered,
                Mutated = s.Mutated,
                RealizedAtSeconds = s.RealizedAtSeconds,
                Visited = s.Visited,
                Cleared = s.Cleared,
            })
            .ToList(),
        GenerationOptions = new WorldGenerationOptionsDto
        {
            Size = (int)state.GenerationOptions.Size,
            WaterCoverage = state.GenerationOptions.WaterCoverage,
            TemperatureBias = state.GenerationOptions.TemperatureBias,
            MoistureBias = state.GenerationOptions.MoistureBias,
            Ruggedness = state.GenerationOptions.Ruggedness,
            RiverDensity = state.GenerationOptions.RiverDensity,
            SettlementDensity = state.GenerationOptions.SettlementDensity,
            SiteDensity = state.GenerationOptions.SiteDensity,
            RoadDensity = state.GenerationOptions.RoadDensity,
            MonsterAbundance = state.GenerationOptions.MonsterAbundance,
            WildlifeAbundance = state.GenerationOptions.WildlifeAbundance,
            HazardIntensity = state.GenerationOptions.HazardIntensity,
            MaxDangerTier = state.GenerationOptions.MaxDangerTier,
            MultiClimateWorld = state.GenerationOptions.MultiClimateWorld,
            FactionCount = state.GenerationOptions.FactionCount,
        },
        PartyOverlandPosition = state.PartyOverlandPosition is { } pos
            ? new OverlandCoordinateDto { X = pos.X, Y = pos.Y }
            : null,
        RevealedTiles = state.RevealedTiles
            .OrderBy(c => c.Y)
            .ThenBy(c => c.X)
            .Select(c => new OverlandCoordinateDto { X = c.X, Y = c.Y })
            .ToList(),
        VisitedTiles = state.VisitedTiles
            .OrderBy(c => c.Y)
            .ThenBy(c => c.X)
            .Select(c => new OverlandCoordinateDto { X = c.X, Y = c.Y })
            .ToList(),
        StartingSiteId = state.StartingSiteId,
    };

    private static ProceduralWorldState FromProceduralWorldDto(ProceduralWorldStateDto dto) => new(
        dto.WorldSeed,
        dto.ThemeId,
        dto.PresetId,
        string.IsNullOrWhiteSpace(dto.GeneratorVersion) ? "1.0.0" : dto.GeneratorVersion,
        dto.RealizedChunkIds.ToArray(),
        dto.RealizedSites.ToDictionary(
            s => s.SiteId,
            s => new RealizedSiteRecord(s.SiteId, s.TemplateId, s.Discovered, s.Mutated, s.RealizedAtSeconds, s.Visited, s.Cleared),
            StringComparer.OrdinalIgnoreCase),
        dto.GenerationOptions is null
            ? WorldGenerationOptions.Default
            : new WorldGenerationOptions(
                Size: (WorldSize)dto.GenerationOptions.Size,
                WaterCoverage: dto.GenerationOptions.WaterCoverage,
                TemperatureBias: dto.GenerationOptions.TemperatureBias,
                MoistureBias: dto.GenerationOptions.MoistureBias,
                Ruggedness: dto.GenerationOptions.Ruggedness,
                RiverDensity: dto.GenerationOptions.RiverDensity,
                SettlementDensity: dto.GenerationOptions.SettlementDensity,
                SiteDensity: dto.GenerationOptions.SiteDensity,
                RoadDensity: dto.GenerationOptions.RoadDensity,
                MonsterAbundance: dto.GenerationOptions.MonsterAbundance,
                WildlifeAbundance: dto.GenerationOptions.WildlifeAbundance,
                HazardIntensity: dto.GenerationOptions.HazardIntensity,
                MaxDangerTier: dto.GenerationOptions.MaxDangerTier,
                MultiClimateWorld: dto.GenerationOptions.MultiClimateWorld,
                FactionCount: dto.GenerationOptions.FactionCount).Normalize(),
        dto.PartyOverlandPosition is null
            ? null
            : new OverlandCoordinate(dto.PartyOverlandPosition.X, dto.PartyOverlandPosition.Y),
        (dto.RevealedTiles ?? new List<OverlandCoordinateDto>())
            .Select(c => new OverlandCoordinate(c.X, c.Y))
            .ToArray(),
        (dto.VisitedTiles ?? new List<OverlandCoordinateDto>())
            .Select(c => new OverlandCoordinate(c.X, c.Y))
            .ToArray(),
        string.IsNullOrWhiteSpace(dto.StartingSiteId) ? null : dto.StartingSiteId);

    private static WorldRuntimeDto ToWorldRuntimeDto(WorldRuntimeState state) => new()
    {
        Variables = state.Variables
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new StringStringDto { Key = kvp.Key, Value = kvp.Value })
            .ToList(),
        FactionReputations = state.FactionReputations
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new StringIntDto { Key = kvp.Key, Value = kvp.Value })
            .ToList(),
        NpcAttitudes = state.NpcAttitudes
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new StringIntDto { Key = kvp.Key, Value = (int)kvp.Value })
            .ToList(),
        RegionStates = state.RegionStates
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new StringStringDto { Key = kvp.Key, Value = kvp.Value })
            .ToList(),
        Discoveries = state.Discoveries.OrderBy(id => id, StringComparer.Ordinal).ToList(),
        Quests = state.Quests
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new QuestRuntimeSnapshotDto
            {
                QuestId = kvp.Value.QuestId,
                Status = kvp.Value.Status,
                StageId = kvp.Value.StageId,
                ObjectiveCounts = kvp.Value.ObjectiveCounts
                    .OrderBy(o => o.Key, StringComparer.Ordinal)
                    .Select(o => new StringIntDto { Key = o.Key, Value = o.Value })
                    .ToList(),
            })
            .ToList(),
        Merchants = state.Merchants
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new MerchantRuntimeSnapshotDto
            {
                MerchantId = kvp.Value.MerchantId,
                Copper = kvp.Value.Copper,
                Stock = kvp.Value.Stock
                    .OrderBy(s => s.Key, StringComparer.Ordinal)
                    .Select(s => new StringIntDto { Key = s.Key, Value = s.Value })
                    .ToList(),
                Buyback = kvp.Value.BuybackEntries
                    .Select(entry => new MerchantBuybackEntryDto
                    {
                        BuybackId = entry.BuybackId,
                        Entry = ToItemDto(entry.Entry),
                        UnitPriceCopper = entry.UnitPriceCopper,
                    })
                    .ToList(),
            })
            .ToList(),
        Jurisdictions = state.Jurisdictions
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new JurisdictionRuntimeSnapshotDto
            {
                JurisdictionId = kvp.Value.JurisdictionId,
                Heat = kvp.Value.Heat,
                BountyCopper = kvp.Value.BountyCopper,
            })
            .ToList(),
        ActiveDialogues = state.ActiveDialogues
            .OrderBy(d => d.PlayerId)
            .Select(d => new ActiveDialogueSnapshotDto { PlayerId = d.PlayerId, DialogueId = d.DialogueId, NodeId = d.NodeId })
            .ToList(),
        RadiantQuests = state.RadiantQuests
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => ToRadiantQuestDto(kvp.Value))
            .ToList(),
        PendingRadiantOffers = state.PendingRadiantOffers
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => ToRadiantQuestDto(kvp.Value))
            .ToList(),
        RadiantOfferSequences = state.RadiantOfferSequences
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new StringIntDto { Key = kvp.Key, Value = kvp.Value })
            .ToList(),
        UnlockedRadiantTemplates = state.UnlockedRadiantTemplates
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList(),
        RolledContainerLoot = state.RolledContainerLoot
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new RolledLootEntryDto { Key = kvp.Key, Loot = ToRolledLootDto(kvp.Value) })
            .ToList(),
        RolledSiteEncounters = state.RolledSiteEncounters
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new RolledEncounterEntryDto { Key = kvp.Key, Encounter = ToRolledEncounterDto(kvp.Value) })
            .ToList(),
        SceneMutations = state.SceneMutations
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => new SceneMutationStateDto
            {
                SceneId = kvp.Value.SceneId,
                Doors = kvp.Value.Doors.Values
                    .OrderBy(d => d.DoorId, StringComparer.Ordinal)
                    .Select(d => new DoorStateDto { DoorId = d.DoorId, Open = d.Open, Discovered = d.Discovered, Unlocked = d.Unlocked })
                    .ToList(),
                Traps = kvp.Value.Traps.Values
                    .OrderBy(t => t.TrapId, StringComparer.Ordinal)
                    .Select(t => new TrapStateDto { TrapId = t.TrapId, Detected = t.Detected, Disarmed = t.Disarmed, Triggered = t.Triggered })
                    .ToList(),
                ClearedMarkerIds = kvp.Value.ClearedMarkerIds.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            })
            .ToList(),
        PendingTravel = state.PendingTravel is null
            ? null
            : new PendingTravelDto
            {
                TargetSiteId = state.PendingTravel.TargetSiteId,
                TargetX = state.PendingTravel.TargetX,
                TargetY = state.PendingTravel.TargetY,
                Pace = (int)state.PendingTravel.Pace,
                EncounterSceneId = state.PendingTravel.EncounterSceneId,
                DestinationLabel = state.PendingTravel.DestinationLabel,
            },
        NameUniqueness = state.NameUniqueness is null
            ? new NameUniquenessDto()
            : new NameUniquenessDto
            {
                UsedNames = state.NameUniqueness.UsedNames
                    .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
                    .Select(kvp => new NameUniquenessScopeDto
                    {
                        Key = kvp.Key,
                        Names = kvp.Value.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList(),
                    })
                    .ToList(),
                Assignments = state.NameUniqueness.Assignments
                    .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
                    .Select(kvp => new StringStringDto { Key = kvp.Key, Value = kvp.Value })
                    .ToList(),
            },
    };

    private static WorldRuntimeState FromWorldRuntimeDto(WorldRuntimeDto dto) => new()
    {
        Variables = dto.Variables.ToDictionary(
            item => item.Key,
            item => item.Value,
            StringComparer.OrdinalIgnoreCase),
        FactionReputations = dto.FactionReputations.ToDictionary(
            item => item.Key,
            item => item.Value,
            StringComparer.OrdinalIgnoreCase),
        NpcAttitudes = dto.NpcAttitudes.ToDictionary(
            item => item.Key,
            item => (NpcAttitude)item.Value,
            StringComparer.OrdinalIgnoreCase),
        RegionStates = dto.RegionStates.ToDictionary(
            item => item.Key,
            item => item.Value,
            StringComparer.OrdinalIgnoreCase),
        Discoveries = (dto.Discoveries ?? new List<string>()).ToArray(),
        Quests = dto.Quests.ToDictionary(
            q => q.QuestId,
            q => new QuestRuntimeSnapshot(
                q.QuestId,
                q.Status,
                q.StageId,
                (q.ObjectiveCounts ?? new List<StringIntDto>()).ToDictionary(
                    item => item.Key,
                    item => item.Value,
                    StringComparer.OrdinalIgnoreCase)),
            StringComparer.OrdinalIgnoreCase),
        Merchants = dto.Merchants.ToDictionary(
            m => m.MerchantId,
            m => new MerchantRuntimeSnapshot(
                m.MerchantId,
                m.Copper,
                (m.Stock ?? new List<StringIntDto>()).ToDictionary(
                    item => item.Key,
                    item => item.Value,
                    StringComparer.OrdinalIgnoreCase),
                (m.Buyback ?? new List<MerchantBuybackEntryDto>())
                    .Select(entry => new MerchantBuybackRecord(
                        entry.BuybackId,
                        FromItemDto(entry.Entry),
                        entry.UnitPriceCopper))
                    .ToArray()),
            StringComparer.OrdinalIgnoreCase),
        Jurisdictions = dto.Jurisdictions.ToDictionary(
            j => j.JurisdictionId,
            j => new JurisdictionRuntimeSnapshot(j.JurisdictionId, j.Heat, j.BountyCopper),
            StringComparer.OrdinalIgnoreCase),
        ActiveDialogues = (dto.ActiveDialogues ?? new List<ActiveDialogueSnapshotDto>())
            .Select(d => new ActiveDialogueSnapshot(d.PlayerId, d.DialogueId, d.NodeId))
            .ToArray(),
        RadiantQuests = dto.RadiantQuests
            .Select(FromRadiantQuestDto)
            .ToDictionary(q => q.QuestId, StringComparer.OrdinalIgnoreCase),
        PendingRadiantOffers = dto.PendingRadiantOffers
            .Select(FromRadiantQuestDto)
            .ToDictionary(q => q.GiverNpcId, StringComparer.OrdinalIgnoreCase),
        RadiantOfferSequences = dto.RadiantOfferSequences.ToDictionary(
            item => item.Key,
            item => item.Value,
            StringComparer.OrdinalIgnoreCase),
        UnlockedRadiantTemplates = (dto.UnlockedRadiantTemplates ?? new List<string>()).ToArray(),
        RolledContainerLoot = (dto.RolledContainerLoot ?? new List<RolledLootEntryDto>())
            .ToDictionary(entry => entry.Key, entry => FromRolledLootDto(entry.Loot), StringComparer.OrdinalIgnoreCase),
        RolledSiteEncounters = (dto.RolledSiteEncounters ?? new List<RolledEncounterEntryDto>())
            .ToDictionary(entry => entry.Key, entry => FromRolledEncounterDto(entry.Encounter), StringComparer.OrdinalIgnoreCase),
        SceneMutations = (dto.SceneMutations ?? new List<SceneMutationStateDto>())
            .ToDictionary(
                entry => entry.SceneId,
                entry => new SceneMutationState(
                    entry.SceneId,
                    (entry.Doors ?? new List<DoorStateDto>()).ToDictionary(
                        d => d.DoorId,
                        d => new DoorRuntimeState(d.DoorId, d.Open, d.Discovered, d.Unlocked),
                        StringComparer.OrdinalIgnoreCase),
                    (entry.Traps ?? new List<TrapStateDto>()).ToDictionary(
                        t => t.TrapId,
                        t => new TrapRuntimeState(t.TrapId, t.Detected, t.Disarmed, t.Triggered),
                        StringComparer.OrdinalIgnoreCase),
                    entry.ClearedMarkerIds ?? new List<string>()),
                StringComparer.OrdinalIgnoreCase),
        PendingTravel = dto.PendingTravel is null
            ? null
            : new PendingTravelSnapshot(
                dto.PendingTravel.TargetSiteId,
                dto.PendingTravel.TargetX,
                dto.PendingTravel.TargetY,
                (TravelPace)dto.PendingTravel.Pace,
                dto.PendingTravel.EncounterSceneId,
                dto.PendingTravel.DestinationLabel),
        NameUniqueness = dto.NameUniqueness is null
            ? NameUniquenessSnapshot.Empty
            : new NameUniquenessSnapshot(
                (dto.NameUniqueness.UsedNames ?? new List<NameUniquenessScopeDto>()).ToDictionary(
                    entry => entry.Key,
                    entry => (IReadOnlyList<string>)(entry.Names ?? new List<string>()).ToArray(),
                    StringComparer.Ordinal),
                (dto.NameUniqueness.Assignments ?? new List<StringStringDto>()).ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value,
                    StringComparer.Ordinal)),
    };

    private static RadiantQuestInstanceDto ToRadiantQuestDto(RadiantQuestInstance quest) => new()
    {
        QuestId = quest.QuestId,
        TemplateId = quest.TemplateId,
        Title = quest.Title,
        Summary = quest.Summary,
        OfferText = quest.OfferText,
        CompletionText = quest.CompletionText,
        Category = (int)quest.Category,
        Status = (int)quest.Status,
        GiverNpcId = quest.GiverNpcId,
        GiverTemplateId = quest.GiverTemplateId,
        GiverSiteId = quest.GiverSiteId,
        GiverSceneId = quest.GiverSceneId,
        GiverFactionId = quest.GiverFactionId,
        GiverName = quest.GiverName,
        GiverSettlementName = quest.GiverSettlementName,
        Targets = quest.Targets.Select(ToBoundQuestTargetDto).ToList(),
        Objectives = quest.Objectives.Select(o => new RadiantQuestObjectiveStateDto
        {
            ObjectiveId = o.ObjectiveId,
            ObjectiveType = (int)o.ObjectiveType,
            TargetSlotId = o.TargetSlotId,
            Description = o.Description,
            RequiredCount = o.RequiredCount,
            CurrentCount = o.CurrentCount,
            Optional = o.Optional,
            CraftingRecipeId = o.CraftingRecipeId,
            DeliveryItemId = o.DeliveryItemId,
            DeliveryQuantity = o.DeliveryQuantity,
            DeliveryGrantOnAccept = o.DeliveryGrantOnAccept,
            DeliverySource = o.DeliverySource,
        }).ToList(),
        Rewards = ToRewardBundleDto(quest.Rewards),
        Repeatable = quest.Repeatable,
        CooldownHours = quest.CooldownHours,
        TimeLimitHours = quest.TimeLimitHours,
        ExpiryBehavior = (int)quest.ExpiryBehavior,
        OfferSequence = quest.OfferSequence,
        CreatedAtSeconds = quest.CreatedAtSeconds,
        StartedAtSeconds = quest.StartedAtSeconds,
        CompletedAtSeconds = quest.CompletedAtSeconds,
        ExpiresAtSeconds = quest.ExpiresAtSeconds,
        CooldownUntilSeconds = quest.CooldownUntilSeconds,
        Seed = quest.Seed,
        Level = quest.Level,
        DangerTier = quest.DangerTier,
    };

    private static RadiantQuestInstance FromRadiantQuestDto(RadiantQuestInstanceDto dto) => new(
        dto.QuestId,
        dto.TemplateId,
        dto.Title,
        dto.Summary,
        dto.OfferText,
        dto.CompletionText,
        (QuestTemplateCategory)dto.Category,
        (RadiantQuestStatus)dto.Status,
        dto.GiverNpcId,
        dto.GiverTemplateId,
        dto.GiverSiteId,
        dto.GiverSceneId,
        dto.GiverFactionId,
        dto.GiverName,
        dto.GiverSettlementName,
        (dto.Targets ?? new List<BoundQuestTargetDto>()).Select(FromBoundQuestTargetDto).ToArray(),
        (dto.Objectives ?? new List<RadiantQuestObjectiveStateDto>()).Select(o => new RadiantQuestObjectiveState(
            o.ObjectiveId,
            (QuestTemplateObjectiveType)o.ObjectiveType,
            o.TargetSlotId,
            o.Description,
            o.RequiredCount,
            o.CurrentCount,
            o.Optional,
            o.CraftingRecipeId,
            o.DeliveryItemId,
            o.DeliveryQuantity,
            o.DeliveryGrantOnAccept,
            o.DeliverySource)).ToArray(),
        FromRewardBundleDto(dto.Rewards ?? new RadiantQuestRewardBundleDto()),
        dto.Repeatable,
        dto.CooldownHours,
        dto.TimeLimitHours,
        (QuestExpiryBehavior)dto.ExpiryBehavior,
        dto.OfferSequence,
        dto.CreatedAtSeconds,
        dto.StartedAtSeconds,
        dto.CompletedAtSeconds,
        dto.ExpiresAtSeconds,
        dto.CooldownUntilSeconds,
        dto.Seed,
        dto.Level,
        dto.DangerTier);

    private static BoundQuestTargetDto ToBoundQuestTargetDto(BoundQuestTarget target) => new()
    {
        SlotId = target.SlotId,
        TargetKind = (int)target.TargetKind,
        Resolution = (int)target.Resolution,
        TargetId = target.TargetId,
        DisplayName = target.DisplayName,
        EntityIds = target.EntityIds.ToList(),
        SceneId = target.SceneId,
        RegionId = target.RegionId,
        FactionId = target.FactionId,
        NeedsGeneration = target.NeedsGeneration,
        RequestedSiteKind = target.RequestedSiteKind is null ? null : (int)target.RequestedSiteKind.Value,
        ThemeId = target.ThemeId,
        BiomeId = target.BiomeId,
        DangerTier = target.DangerTier,
        FallbackSceneId = target.FallbackSceneId,
    };

    private static BoundQuestTarget FromBoundQuestTargetDto(BoundQuestTargetDto dto) => new(
        dto.SlotId,
        (QuestTargetKind)dto.TargetKind,
        (RadiantTargetResolution)dto.Resolution,
        dto.TargetId,
        dto.DisplayName,
        dto.EntityIds ?? new List<string>(),
        dto.SceneId,
        dto.RegionId,
        dto.FactionId,
        dto.NeedsGeneration,
        dto.RequestedSiteKind is null ? null : (ProceduralSiteKind)dto.RequestedSiteKind.Value,
        dto.ThemeId,
        dto.BiomeId,
        dto.DangerTier,
        dto.FallbackSceneId);

    private static RadiantQuestRewardBundleDto ToRewardBundleDto(RadiantQuestRewardBundle bundle) => new()
    {
        Xp = bundle.Xp,
        CurrencyCp = bundle.CurrencyCp,
        Items = bundle.Items.Select(i => new RadiantItemGrantDto { ItemId = i.ItemId, Quantity = i.Quantity }).ToList(),
        Reputation = bundle.Reputation.Select(r => new RadiantFactionReputationGrantDto
        {
            FactionId = r.FactionId,
            SourceFactionId = r.SourceFactionId,
            Delta = r.Delta,
        }).ToList(),
        LootRolls = bundle.LootRolls.Select(ToRolledLootDto).ToList(),
        UnlockedTemplateIds = bundle.UnlockedTemplateIds.ToList(),
        FollowUpTemplateIds = bundle.FollowUpTemplateIds.ToList(),
        Effects = bundle.Effects.Select(ToEffectActionDto).ToList(),
    };

    private static RadiantQuestRewardBundle FromRewardBundleDto(RadiantQuestRewardBundleDto dto) => new(
        dto.Xp,
        dto.CurrencyCp,
        (dto.Items ?? new List<RadiantItemGrantDto>()).Select(i => new RadiantItemGrant(i.ItemId, i.Quantity)).ToArray(),
        (dto.Reputation ?? new List<RadiantFactionReputationGrantDto>())
            .Select(r => new RadiantFactionReputationGrant(r.FactionId, r.SourceFactionId, r.Delta))
            .ToArray(),
        (dto.LootRolls ?? new List<RolledLootDto>()).Select(FromRolledLootDto).ToArray(),
        dto.UnlockedTemplateIds ?? new List<string>(),
        dto.FollowUpTemplateIds ?? new List<string>(),
        (dto.Effects ?? new List<EffectActionDto>()).Select(FromEffectActionDto).ToArray());

    private static EffectActionDto ToEffectActionDto(EffectAction effect) => new()
    {
        Kind = (int)effect.Kind,
        Key = effect.Key,
        TargetId = effect.TargetId,
        SecondaryId = effect.SecondaryId,
        BoolValue = effect.BoolValue,
        IntValue = effect.IntValue,
        StringValue = effect.StringValue,
        Condition = effect.Condition is null ? null : ToConditionDto(effect.Condition),
        ThenEffects = effect.ThenEffects?.Select(ToEffectActionDto).ToList(),
        ElseEffects = effect.ElseEffects?.Select(ToEffectActionDto).ToList(),
    };

    private static EffectAction FromEffectActionDto(EffectActionDto dto) => new(
        (EffectKind)dto.Kind,
        dto.Key,
        dto.TargetId,
        dto.SecondaryId,
        dto.BoolValue,
        dto.IntValue,
        dto.StringValue,
        dto.Condition is null ? null : FromConditionDto(dto.Condition),
        dto.ThenEffects?.Select(FromEffectActionDto).ToList(),
        dto.ElseEffects?.Select(FromEffectActionDto).ToList());

    private static ConditionExpressionDto ToConditionDto(ConditionExpression condition) => new()
    {
        Kind = (int)condition.Kind,
        Children = condition.Children?.Select(ToConditionDto).ToList(),
        Child = condition.Child is null ? null : ToConditionDto(condition.Child),
        Key = condition.Key,
        TargetId = condition.TargetId,
        SecondaryId = condition.SecondaryId,
        Operator = condition.Operator,
        BoolValue = condition.BoolValue,
        IntValue = condition.IntValue,
        StringValue = condition.StringValue,
    };

    private static ConditionExpression FromConditionDto(ConditionExpressionDto dto) => new(
        (ConditionKind)dto.Kind,
        dto.Children?.Select(FromConditionDto).ToList(),
        dto.Child is null ? null : FromConditionDto(dto.Child),
        dto.Key,
        dto.TargetId,
        dto.SecondaryId,
        dto.Operator,
        dto.BoolValue,
        dto.IntValue,
        dto.StringValue);

    private static RolledLootDto ToRolledLootDto(RolledLoot loot) => new()
    {
        PrimaryTableId = loot.PrimaryTableId,
        Currency = loot.Currency.Select(c => new RolledLootCurrencyDto
        {
            Denomination = (int)c.Denomination,
            Amount = c.Amount,
            CopperValue = c.CopperValue,
            SourceTableId = c.SourceTableId,
        }).ToList(),
        Items = loot.Items.Select(i => new RolledLootItemDto
        {
            ItemId = i.ItemId,
            Name = i.Name,
            Quantity = i.Quantity,
            SourceTableId = i.SourceTableId,
            GeneratedName = i.GeneratedName,
        }).ToList(),
        Valuables = loot.Valuables.Select(v => new RolledLootValuableDto
        {
            ValuableId = v.ValuableId,
            Name = v.Name,
            Category = (int)v.Category,
            UnitValueGp = v.UnitValueGp,
            Quantity = v.Quantity,
            SourceTableId = v.SourceTableId,
            GeneratedName = v.GeneratedName,
        }).ToList(),
        SourceTableIds = loot.SourceTableIds.ToList(),
        Diagnostics = loot.Diagnostics.ToList(),
    };

    private static RolledLoot FromRolledLootDto(RolledLootDto dto) => new(
        dto.PrimaryTableId,
        (dto.Currency ?? new List<RolledLootCurrencyDto>()).Select(c => new RolledLootCurrency(
            (CoinDenomination)c.Denomination,
            c.Amount,
            c.CopperValue,
            c.SourceTableId)).ToArray(),
        (dto.Items ?? new List<RolledLootItemDto>()).Select(i => new RolledLootItem(
            i.ItemId,
            i.Name,
            i.Quantity,
            i.SourceTableId,
            i.GeneratedName)).ToArray(),
        (dto.Valuables ?? new List<RolledLootValuableDto>()).Select(v => new RolledLootValuable(
            v.ValuableId,
            v.Name,
            (LootValuableCategory)v.Category,
            v.UnitValueGp,
            v.Quantity,
            v.SourceTableId,
            v.GeneratedName)).ToArray(),
        dto.SourceTableIds ?? new List<string>(),
        dto.Diagnostics ?? new List<string>());

    private static RolledEncounterDto ToRolledEncounterDto(RolledEncounter encounter) => new()
    {
        TableId = encounter.TableId,
        PartyLevel = encounter.PartyLevel,
        PartySize = encounter.PartySize,
        DangerTier = encounter.DangerTier,
        Groups = encounter.Groups.Select(g => new RolledEncounterGroupDto
        {
            MonsterId = g.MonsterId,
            Name = g.Name,
            Count = g.Count,
            ChallengeRating = g.ChallengeRating,
            XpEach = g.XpEach,
            Weight = g.Weight,
        }).ToList(),
        TotalXp = encounter.TotalXp,
        BudgetXp = encounter.BudgetXp,
        DifficultyLabel = encounter.DifficultyLabel,
        UsedFallback = encounter.UsedFallback,
        Diagnostics = encounter.Diagnostics.ToList(),
    };

    private static RolledEncounter FromRolledEncounterDto(RolledEncounterDto dto) => new(
        dto.TableId,
        dto.PartyLevel,
        dto.PartySize,
        dto.DangerTier,
        (dto.Groups ?? new List<RolledEncounterGroupDto>()).Select(g => new RolledEncounterGroup(
            g.MonsterId,
            g.Name,
            g.Count,
            g.ChallengeRating,
            g.XpEach,
            g.Weight)).ToArray(),
        dto.TotalXp,
        dto.BudgetXp,
        dto.DifficultyLabel,
        dto.UsedFallback,
        dto.Diagnostics ?? new List<string>());

    private static IEnumerable<ItemEntry> FlattenItems(IEnumerable<ItemEntry> entries)
    {
        foreach (var entry in entries)
        {
            yield return entry;
            if (entry.Contents is not null)
            {
                foreach (var nested in FlattenItems(entry.Contents))
                {
                    yield return nested;
                }
            }
        }
    }
}
