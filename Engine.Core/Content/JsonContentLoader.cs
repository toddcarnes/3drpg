// <copyright file="JsonContentLoader.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

using System.Security.Cryptography;
using System.Text;
using Engine.Core.Abstractions;
using Engine.Core.Rules;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

/// <summary>
/// JSON content loader for development mode and tests.
/// </summary>
public sealed class JsonContentLoader : IContentLoader
{
    private readonly string contentRoot;
    private readonly JsonSerializerSettings settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonContentLoader"/> class.
    /// </summary>
    /// <param name="contentRoot">Path to the Content directory.</param>
    public JsonContentLoader(string contentRoot)
    {
        this.contentRoot = contentRoot ?? throw new ArgumentNullException(nameof(contentRoot));
        this.settings = CreateSettings();
    }

    /// <summary>Gets the configured content root directory.</summary>
    public string ContentRoot => this.contentRoot;

    /// <inheritdoc/>
    public event Action<GameContent>? ContentReloaded;

    /// <inheritdoc/>
    public Task<GameContent> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(this.LoadCore());
    }

    /// <inheritdoc/>
    public Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var content = this.LoadCore();
        this.ContentReloaded?.Invoke(content);
        return Task.CompletedTask;
    }

    internal static JsonSerializerSettings CreateSettings()
    {
        var settings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore,
        };
        settings.Converters.Add(new StringEnumConverter());
        settings.Converters.Add(new DiceExpressionConverter());
        settings.Converters.Add(new NullableDiceExpressionConverter());
        settings.Converters.Add(new DamageResistancesConverter());
        settings.Converters.Add(new DamageImmunitiesConverter());
        settings.Converters.Add(new ConditionImmunitiesConverter());
        return settings;
    }

    private static IReadOnlyDictionary<string, T> LoadType<T>(string contentRoot, string typeName, JsonSerializerSettings settings)
        where T : ContentDefinition
    {
        var directory = Path.Combine(contentRoot, typeName);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"Content directory not found: {directory}");
        }

        var result = new SortedDictionary<string, T>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(directory, "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            var json = File.ReadAllText(file);
            var definition = JsonConvert.DeserializeObject<T>(json, settings)
                ?? throw new InvalidDataException($"Could not deserialize content file: {file}");
            var id = string.IsNullOrWhiteSpace(definition.Id)
                ? Path.GetFileNameWithoutExtension(file)
                : definition.Id;
            result[id] = definition;
        }

        return result;
    }

    private static IReadOnlyDictionary<string, T> LoadOptionalType<T>(string contentRoot, string typeName, JsonSerializerSettings settings)
        where T : ContentDefinition
    {
        var directory = Path.Combine(contentRoot, typeName);
        if (!Directory.Exists(directory))
        {
            return new SortedDictionary<string, T>(StringComparer.Ordinal);
        }

        return LoadType<T>(contentRoot, typeName, settings);
    }

    private static string ComputeContentHash(string contentRoot, IEnumerable<string> folders)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in folders
            .Select(f => Path.Combine(contentRoot, f))
            .Where(Directory.Exists)
            .SelectMany(d => Directory.GetFiles(d, "*.json"))
            .OrderBy(f => f, StringComparer.Ordinal))
        {
            var relative = Path.GetRelativePath(contentRoot, file).Replace('\\', '/');
            hash.AppendData(Encoding.UTF8.GetBytes(relative));
            hash.AppendData(File.ReadAllBytes(file));
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private GameContent LoadCore()
    {
        if (!Directory.Exists(this.contentRoot))
        {
            throw new DirectoryNotFoundException($"Content root not found: {this.contentRoot}");
        }

        // Multi-pack Content root (loose Base/pack.json + Campaigns/watchtower-frontier, or compiled-only
        // Content/Compiled/*.3drpgpack archives): compose Base + the authored tutorial campaign so legacy callers
        // and tests loading "Content" transparently get the authored content stack.
        if (!Directory.Exists(Path.Combine(this.contentRoot, "Classes")))
        {
            var builtIns = ContentPackLoader.DiscoverBuiltInPacks(this.contentRoot);
            if (builtIns.Count == 0)
            {
                throw new InvalidDataException(
                    $"No content packs found under '{this.contentRoot}'. Expected loose packs at " +
                    $"'{Path.Combine(this.contentRoot, "Base", "pack.json")}' plus Campaigns/Mods, or compiled " +
                    $"'{ContentPackLoader.ArchiveExtension}' archives under '{Path.Combine(this.contentRoot, "Compiled")}'.");
            }

            var packs = builtIns
                .Where(pack => pack.Kind == PackKind.Base)
                .Take(1)
                .Concat(builtIns.Where(pack => string.Equals(pack.Id, CoreProtectedContent.TutorialCampaignId, StringComparison.OrdinalIgnoreCase) && pack.Kind == PackKind.Campaign))
                .ToList();
            if (packs.Count == 0)
            {
                throw new InvalidDataException(
                    $"No Base Rules pack found under '{this.contentRoot}'. Provide the loose Base pack or " +
                    $"'{Path.Combine(this.contentRoot, "Compiled", CoreProtectedContent.DefaultBasePackId + ContentPackLoader.ArchiveExtension)}'.");
            }

            var composed = ContentPackLoader.Compose(packs, validateDomainRules: false);
            if (!composed.Success || composed.Content is null)
            {
                var summary = string.Join("; ", composed.Errors.Select(e => e.Message));
                throw new InvalidDataException($"Failed to compose Content packs from '{this.contentRoot}': {summary}");
            }

            return composed.Content;
        }

        var folders = new[]
        {
            "Classes", "Species", "Spells", "Items", "Monsters", "Backgrounds", "Feats", "Skills", "Languages", "Conditions",
            "Scenes", "LightSources", "Traps", "EncounterTables", "Hazards",
            "WorldStates", "Dialogues", "Quests", "Localizations", "Factions", "Crimes", "Jurisdictions",
            "Merchants", "Services", "CraftingRecipes", "EconomyPolicies",
            "WorldgenThemes", "QuestTemplates", "LootTables", "NpcTemplates", "NameTables", "NameCultures",
            "FactionArchetypes", "JurisdictionArchetypes", "EconomyArchetypes",
            "MerchantArchetypes", "DialogueArchetypes",
        };
        var hash = ComputeContentHash(this.contentRoot, folders);
        return new GameContent
        {
            Classes = LoadType<ClassDefinition>(this.contentRoot, "Classes", this.settings),
            Species = LoadType<SpeciesDefinition>(this.contentRoot, "Species", this.settings),
            Spells = LoadType<SpellDefinition>(this.contentRoot, "Spells", this.settings),
            Items = LoadType<ItemDefinition>(this.contentRoot, "Items", this.settings),
            Monsters = LoadType<MonsterDefinition>(this.contentRoot, "Monsters", this.settings),
            Backgrounds = LoadType<BackgroundDefinition>(this.contentRoot, "Backgrounds", this.settings),
            Feats = LoadType<FeatDefinition>(this.contentRoot, "Feats", this.settings),
            Skills = LoadType<SkillDefinition>(this.contentRoot, "Skills", this.settings),
            Languages = LoadType<LanguageDefinition>(this.contentRoot, "Languages", this.settings),
            Conditions = LoadType<ConditionDefinition>(this.contentRoot, "Conditions", this.settings),
            Scenes = LoadType<SceneDefinition>(this.contentRoot, "Scenes", this.settings),
            LightSources = LoadType<LightSourceDefinition>(this.contentRoot, "LightSources", this.settings),
            Traps = LoadType<TrapDefinition>(this.contentRoot, "Traps", this.settings),
            EncounterTables = LoadType<EncounterTableDefinition>(this.contentRoot, "EncounterTables", this.settings),
            Hazards = LoadType<HazardDefinition>(this.contentRoot, "Hazards", this.settings),
            WorldStates = LoadOptionalType<WorldStateCatalogDefinition>(this.contentRoot, "WorldStates", this.settings),
            Dialogues = LoadOptionalType<DialogueDefinition>(this.contentRoot, "Dialogues", this.settings),
            Quests = LoadOptionalType<QuestDefinition>(this.contentRoot, "Quests", this.settings),
            Localizations = LoadOptionalType<LocalizationTableDefinition>(this.contentRoot, "Localizations", this.settings),
            Factions = LoadOptionalType<FactionDefinition>(this.contentRoot, "Factions", this.settings),
            Crimes = LoadOptionalType<CrimeDefinition>(this.contentRoot, "Crimes", this.settings),
            Jurisdictions = LoadOptionalType<JurisdictionDefinition>(this.contentRoot, "Jurisdictions", this.settings),
            Merchants = LoadOptionalType<MerchantDefinition>(this.contentRoot, "Merchants", this.settings),
            Services = LoadOptionalType<ServiceDefinition>(this.contentRoot, "Services", this.settings),
            CraftingRecipes = LoadOptionalType<CraftingRecipeDefinition>(this.contentRoot, "CraftingRecipes", this.settings),
            EconomyPolicies = LoadOptionalType<EconomyPolicyDefinition>(this.contentRoot, "EconomyPolicies", this.settings),
            WorldgenThemes = LoadOptionalType<WorldgenThemeDefinition>(this.contentRoot, "WorldgenThemes", this.settings),
            QuestTemplates = LoadOptionalType<QuestTemplateDefinition>(this.contentRoot, "QuestTemplates", this.settings),
            LootTables = LoadOptionalType<LootTableDefinition>(this.contentRoot, "LootTables", this.settings),
            NpcTemplates = LoadOptionalType<NpcTemplateDefinition>(this.contentRoot, "NpcTemplates", this.settings),
            NameTables = LoadOptionalType<NameTableDefinition>(this.contentRoot, "NameTables", this.settings),
            NameCultures = LoadOptionalType<NameCultureDefinition>(this.contentRoot, "NameCultures", this.settings),
            FactionArchetypes = LoadOptionalType<FactionArchetypeDefinition>(this.contentRoot, "FactionArchetypes", this.settings),
            JurisdictionArchetypes = LoadOptionalType<JurisdictionArchetypeDefinition>(this.contentRoot, "JurisdictionArchetypes", this.settings),
            EconomyArchetypes = LoadOptionalType<EconomyArchetypeDefinition>(this.contentRoot, "EconomyArchetypes", this.settings),
            MerchantArchetypes = LoadOptionalType<MerchantArchetypeDefinition>(this.contentRoot, "MerchantArchetypes", this.settings),
            DialogueArchetypes = LoadOptionalType<DialogueArchetypeDefinition>(this.contentRoot, "DialogueArchetypes", this.settings),
            Version = new ContentVersion(1, 0, 0, hash),
            LoadedAt = DateTime.UtcNow,
        };
    }

    private static DiceExpression ParseDiceOrConstant(string raw)
    {
        var normalized = raw.Trim().Replace('D', 'd');
        return normalized.Contains('d')
            ? DiceExpression.Parse(normalized)
            : new DiceExpression(0, 1, int.Parse(normalized, System.Globalization.CultureInfo.InvariantCulture));
    }

    private sealed class DiceExpressionConverter : JsonConverter<DiceExpression>
    {
        public override DiceExpression ReadJson(JsonReader reader, Type objectType, DiceExpression existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.String)
            {
                return ParseDiceOrConstant((string)reader.Value!);
            }

            throw new JsonSerializationException($"Expected dice notation string, got {reader.TokenType}.");
        }

        public override void WriteJson(JsonWriter writer, DiceExpression value, JsonSerializer serializer)
        {
            writer.WriteValue(value.ToString());
        }
    }

    private sealed class NullableDiceExpressionConverter : JsonConverter<DiceExpression?>
    {
        public override DiceExpression? ReadJson(JsonReader reader, Type objectType, DiceExpression? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
            {
                return null;
            }

            if (reader.TokenType == JsonToken.String)
            {
                return ParseDiceOrConstant((string)reader.Value!);
            }

            throw new JsonSerializationException($"Expected dice notation string, got {reader.TokenType}.");
        }

        public override void WriteJson(JsonWriter writer, DiceExpression? value, JsonSerializer serializer)
        {
            if (value is null)
            {
                writer.WriteNull();
                return;
            }

            writer.WriteValue(value.Value.ToString());
        }
    }

    private sealed class DamageResistancesConverter : JsonConverter<DamageResistances>
    {
        public override DamageResistances ReadJson(JsonReader reader, Type objectType, DamageResistances? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            var array = JArray.Load(reader);
            var types = array.Select(t => (DamageType)Enum.Parse(typeof(DamageType), t.Value<string>()!, true)).ToList();
            return new DamageResistances(types);
        }

        public override void WriteJson(JsonWriter writer, DamageResistances? value, JsonSerializer serializer)
        {
            if (value is null)
            {
                writer.WriteNull();
                return;
            }

            serializer.Serialize(writer, value.Types);
        }
    }

    private sealed class DamageImmunitiesConverter : JsonConverter<DamageImmunities>
    {
        public override DamageImmunities ReadJson(JsonReader reader, Type objectType, DamageImmunities? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            var array = JArray.Load(reader);
            var types = array.Select(t => (DamageType)Enum.Parse(typeof(DamageType), t.Value<string>()!, true)).ToList();
            return new DamageImmunities(types);
        }

        public override void WriteJson(JsonWriter writer, DamageImmunities? value, JsonSerializer serializer)
        {
            if (value is null)
            {
                writer.WriteNull();
                return;
            }

            serializer.Serialize(writer, value.Types);
        }
    }

    private sealed class ConditionImmunitiesConverter : JsonConverter<ConditionImmunities>
    {
        public override ConditionImmunities ReadJson(JsonReader reader, Type objectType, ConditionImmunities? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            var array = JArray.Load(reader);
            var types = new List<Condition>();
            foreach (var token in array)
            {
                var raw = token.Value<string>()!;
                if (string.Equals(raw, "Exhaustion", StringComparison.OrdinalIgnoreCase))
                {
                    types.Add(Condition.Exhaustion1);
                }
                else
                {
                    types.Add((Condition)Enum.Parse(typeof(Condition), raw, true));
                }
            }

            return new ConditionImmunities(types);
        }

        public override void WriteJson(JsonWriter writer, ConditionImmunities? value, JsonSerializer serializer)
        {
            if (value is null)
            {
                writer.WriteNull();
                return;
            }

            serializer.Serialize(writer, value.Types);
        }
    }
}
