# Engine.Core.Content API

[Back to Engine API Reference](README.md)

Generated from XML documentation in `Engine.Core.xml`. Do not edit by hand.

## Types

- [`ActionDefinition`](#actiondefinition) - public sealed record
- [`ActionType`](#actiontype) - enum
- [`Alignment`](#alignment) - enum
- [`ArchetypeAffinity`](#archetypeaffinity) - public sealed record
- [`ArchetypeTargetKind`](#archetypetargetkind) - enum
- [`ArmorType`](#armortype) - enum
- [`AttackInfo`](#attackinfo) - public sealed record
- [`AttitudePriceModifierDefinition`](#attitudepricemodifierdefinition) - public sealed record
- [`AttunementRequirement`](#attunementrequirement) - public sealed record
- [`AuthorityGuardTemplateDefinition`](#authorityguardtemplatedefinition) - public sealed record
- [`AuthorityRole`](#authorityrole) - enum
- [`BackgroundDefinition`](#backgrounddefinition) - public sealed record
- [`BiomeDefinition`](#biomedefinition) - public sealed record
- [`CampaignMetadata`](#campaignmetadata) - public sealed record
- [`CastingTime`](#castingtime) - public sealed record
- [`CellHeightOffset`](#cellheightoffset) - public sealed record
- [`ChoiceOptionDefinition`](#choiceoptiondefinition) - public sealed record
- [`ChoiceOptionMechanicsDefinition`](#choiceoptionmechanicsdefinition) - public sealed record
- [`ChoiceOptionPrerequisites`](#choiceoptionprerequisites) - public sealed record
- [`ChoiceSpec`](#choicespec) - public sealed record
- [`ChoiceSpecKinds`](#choicespeckinds) - public static class
- [`ChoiceUnavailableVisibility`](#choiceunavailablevisibility) - enum
- [`ClassDefinition`](#classdefinition) - public sealed record
- [`ClassFeatureMechanics`](#classfeaturemechanics) - public sealed record
- [`ClassLevelFeatures`](#classlevelfeatures) - public sealed record
- [`ClassResourceDefinition`](#classresourcedefinition) - public sealed record
- [`CoinDenomination`](#coindenomination) - enum
- [`Components`](#components) - public sealed record
- [`Condition`](#condition) - enum
- [`ConditionDefinition`](#conditiondefinition) - public sealed record
- [`ConditionExpression`](#conditionexpression) - public sealed record
- [`ConditionImmunities`](#conditionimmunities) - public sealed record
- [`ConditionKind`](#conditionkind) - enum
- [`ConditionMechanics`](#conditionmechanics) - public sealed record
- [`ContentDefinition`](#contentdefinition) - public abstract record
- [`ContentLoadOrder`](#contentloadorder) - public sealed record
- [`ContentPackLoader`](#contentpackloader) - public static class
- [`ContentPackManifest`](#contentpackmanifest) - public sealed record
- [`ContrabandLegality`](#contrabandlegality) - enum
- [`ContrabandRuleDefinition`](#contrabandruledefinition) - public sealed record
- [`CoreProtectedContent`](#coreprotectedcontent) - public static class
- [`CraftingFailurePolicy`](#craftingfailurepolicy) - enum
- [`CraftingRecipeDefinition`](#craftingrecipedefinition) - public sealed record
- [`CraftingRecipeKind`](#craftingrecipekind) - enum
- [`CreatureType`](#creaturetype) - enum
- [`CrimeAggravatorDefinition`](#crimeaggravatordefinition) - public sealed record
- [`CrimeCategory`](#crimecategory) - enum
- [`CrimeDecayPolicyDefinition`](#crimedecaypolicydefinition) - public sealed record
- [`CrimeDefinition`](#crimedefinition) - public sealed record
- [`CrimeJustificationDefinition`](#crimejustificationdefinition) - public sealed record
- [`CrimeJustificationKind`](#crimejustificationkind) - enum
- [`CrimeMigrationDefinition`](#crimemigrationdefinition) - public sealed record
- [`CrimePenaltyDefinition`](#crimepenaltydefinition) - public sealed record
- [`CrimePolicyRule`](#crimepolicyrule) - public sealed record
- [`CrimeRepeatPolicyDefinition`](#crimerepeatpolicydefinition) - public sealed record
- [`CrimeReportingPriority`](#crimereportingpriority) - enum
- [`CrimeSeverity`](#crimeseverity) - enum
- [`CrimeStoryHooksDefinition`](#crimestoryhooksdefinition) - public sealed record
- [`CrimeVictimScope`](#crimevictimscope) - enum
- [`DamageEffect`](#damageeffect) - public sealed record
- [`DamageImmunities`](#damageimmunities) - public sealed record
- [`DamageResistances`](#damageresistances) - public sealed record
- [`DamageType`](#damagetype) - enum
- [`DialogueArchetypeDefinition`](#dialoguearchetypedefinition) - public sealed record
- [`DialogueChoiceDefinition`](#dialoguechoicedefinition) - public sealed record
- [`DialogueDefinition`](#dialoguedefinition) - public sealed record
- [`DialogueNodeDefinition`](#dialoguenodedefinition) - public sealed record
- [`DialogueSkillCheckDefinition`](#dialogueskillcheckdefinition) - public sealed record
- [`Duration`](#duration) - public sealed record
- [`DurationType`](#durationtype) - enum
- [`EconomyArchetypeDefinition`](#economyarchetypedefinition) - public sealed record
- [`EconomyPolicyDefinition`](#economypolicydefinition) - public sealed record
- [`EconomyPolicyMigrationDefinition`](#economypolicymigrationdefinition) - public sealed record
- [`EconomyRoundingMode`](#economyroundingmode) - enum
- [`EconomySettingsDefinition`](#economysettingsdefinition) - public sealed record
- [`EconomySettingsDelta`](#economysettingsdelta) - public sealed record
- [`EffectAction`](#effectaction) - public sealed record
- [`EffectKind`](#effectkind) - enum
- [`EffectType`](#effecttype) - enum
- [`EncounterTableDefinition`](#encountertabledefinition) - public sealed record
- [`EncounterTableEntry`](#encountertableentry) - public sealed record
- [`EquipmentItem`](#equipmentitem) - public sealed record
- [`EquipmentOption`](#equipmentoption) - public sealed record
- [`FactionArchetypeDefinition`](#factionarchetypedefinition) - public sealed record
- [`FactionCategory`](#factioncategory) - enum
- [`FactionDeedAttributionMode`](#factiondeedattributionmode) - enum
- [`FactionDeedDefinition`](#factiondeeddefinition) - public sealed record
- [`FactionDeedScope`](#factiondeedscope) - enum
- [`FactionDeedVisibilityMode`](#factiondeedvisibilitymode) - enum
- [`FactionDefinition`](#factiondefinition) - public sealed record
- [`FactionDuesDefinition`](#factionduesdefinition) - public sealed record
- [`FactionGuardResponse`](#factionguardresponse) - enum
- [`FactionHallDefinition`](#factionhalldefinition) - public sealed record
- [`FactionMembershipDefinition`](#factionmembershipdefinition) - public sealed record
- [`FactionMembershipEligibilityDefinition`](#factionmembershipeligibilitydefinition) - public sealed record
- [`FactionMigrationDefinition`](#factionmigrationdefinition) - public sealed record
- [`FactionNpcRoleDefinition`](#factionnpcroledefinition) - public sealed record
- [`FactionNpcRoleKind`](#factionnpcrolekind) - enum
- [`FactionObligationDefinition`](#factionobligationdefinition) - public sealed record
- [`FactionPropagationFilter`](#factionpropagationfilter) - enum
- [`FactionQuestHookDefinition`](#factionquesthookdefinition) - public sealed record
- [`FactionQuestHookType`](#factionquesthooktype) - enum
- [`FactionRankDefinition`](#factionrankdefinition) - public sealed record
- [`FactionRankPrivilegesDefinition`](#factionrankprivilegesdefinition) - public sealed record
- [`FactionRelationDefinition`](#factionrelationdefinition) - public sealed record
- [`FactionRelationPreference`](#factionrelationpreference) - public sealed record
- [`FactionRelationType`](#factionrelationtype) - enum
- [`FactionReputationScaleDefinition`](#factionreputationscaledefinition) - public sealed record
- [`FactionReputationTierDefinition`](#factionreputationtierdefinition) - public sealed record
- [`FactionServiceDefinition`](#factionservicedefinition) - public sealed record
- [`FactionServiceKind`](#factionservicekind) - enum
- [`FeatCategory`](#featcategory) - enum
- [`FeatDefinition`](#featdefinition) - public sealed record
- [`FeatPrerequisites`](#featprerequisites) - public sealed record
- [`FeatureDefinition`](#featuredefinition) - public sealed record
- [`FeatureType`](#featuretype) - enum
- [`FencePolicyDefinition`](#fencepolicydefinition) - public sealed record
- [`FixedAbilityBlock`](#fixedabilityblock) - public sealed record
- [`GeneratedWorldOriginDefinition`](#generatedworldorigindefinition) - public sealed record
- [`GenerationBudget`](#generationbudget) - public sealed record
- [`GenerationTriggerKind`](#generationtriggerkind) - enum
- [`GenerationTriggerRule`](#generationtriggerrule) - public sealed record
- [`HazardDefinition`](#hazarddefinition) - public sealed record
- [`ItemArmorMechanics`](#itemarmormechanics) - public sealed record
- [`ItemContainerMechanics`](#itemcontainermechanics) - public sealed record
- [`ItemDefinition`](#itemdefinition) - public sealed record
- [`ItemMagicMechanics`](#itemmagicmechanics) - public sealed record
- [`ItemMechanics`](#itemmechanics) - public sealed record
- [`ItemProperties`](#itemproperties) - public sealed record
- [`ItemSize`](#itemsize) - enum
- [`ItemType`](#itemtype) - enum
- [`ItemWeaponMechanics`](#itemweaponmechanics) - public sealed record
- [`JsonContentLoader`](#jsoncontentloader) - public sealed class
- [`JurisdictionAgreementDefinition`](#jurisdictionagreementdefinition) - public sealed record
- [`JurisdictionArchetypeDefinition`](#jurisdictionarchetypedefinition) - public sealed record
- [`JurisdictionAuthorityTemplate`](#jurisdictionauthoritytemplate) - public sealed record
- [`JurisdictionDefinition`](#jurisdictiondefinition) - public sealed record
- [`JurisdictionLawEntryDefinition`](#jurisdictionlawentrydefinition) - public sealed record
- [`JurisdictionMigrationDefinition`](#jurisdictionmigrationdefinition) - public sealed record
- [`JurisdictionQuestHookDefinition`](#jurisdictionquesthookdefinition) - public sealed record
- [`JurisdictionQuestHookKind`](#jurisdictionquesthookkind) - enum
- [`JurisdictionScope`](#jurisdictionscope) - enum
- [`LanguageCategory`](#languagecategory) - enum
- [`LanguageDefinition`](#languagedefinition) - public sealed record
- [`LawEnforcementStatus`](#lawenforcementstatus) - enum
- [`LevelRange`](#levelrange) - public sealed record
- [`LightSourceDefinition`](#lightsourcedefinition) - public sealed record
- [`LineageDefinition`](#lineagedefinition) - public sealed record
- [`LocalizationTableDefinition`](#localizationtabledefinition) - public sealed record
- [`LootCurrencyRoll`](#lootcurrencyroll) - public sealed record
- [`LootEntryKind`](#lootentrykind) - enum
- [`LootTableDefinition`](#loottabledefinition) - public sealed record
- [`LootTableEntry`](#loottableentry) - public sealed record
- [`LootTableMigration`](#loottablemigration) - public sealed record
- [`LootTableScope`](#loottablescope) - enum
- [`LootValuableCategory`](#lootvaluablecategory) - enum
- [`LootValuableEntry`](#lootvaluableentry) - public sealed record
- [`MerchantArchetypeDefinition`](#merchantarchetypedefinition) - public sealed record
- [`MerchantAttitudeTier`](#merchantattitudetier) - enum
- [`MerchantDefinition`](#merchantdefinition) - public sealed record
- [`MerchantHagglePolicyDefinition`](#merchanthagglepolicydefinition) - public sealed record
- [`MerchantMigrationDefinition`](#merchantmigrationdefinition) - public sealed record
- [`MerchantStockEntryDefinition`](#merchantstockentrydefinition) - public sealed record
- [`MerchantStockPoolEntryDefinition`](#merchantstockpoolentrydefinition) - public sealed record
- [`MerchantTradePolicyDefinition`](#merchanttradepolicydefinition) - public sealed record
- [`MerchantType`](#merchanttype) - enum
- [`MerchantWealthDefinition`](#merchantwealthdefinition) - public sealed record
- [`ModCompatibilityResult`](#modcompatibilityresult) - public sealed record
- [`ModMetadata`](#modmetadata) - public sealed record
- [`MonsterActionMechanics`](#monsteractionmechanics) - public sealed record
- [`MonsterDamagePart`](#monsterdamagepart) - public sealed record
- [`MonsterDefinition`](#monsterdefinition) - public sealed record
- [`MonsterTraitMechanics`](#monstertraitmechanics) - public sealed record
- [`NameCultureDefinition`](#nameculturedefinition) - public sealed record
- [`NamePattern`](#namepattern) - public sealed record
- [`NamePool`](#namepool) - public sealed record
- [`NameTableCategory`](#nametablecategory) - enum
- [`NameTableDefinition`](#nametabledefinition) - public sealed record
- [`NameTableMigration`](#nametablemigration) - public sealed record
- [`NameUniquenessPolicy`](#nameuniquenesspolicy) - public sealed record
- [`NameUniquenessScope`](#nameuniquenessscope) - enum
- [`NpcAbilityGenerationMethod`](#npcabilitygenerationmethod) - enum
- [`NpcAttitude`](#npcattitude) - enum
- [`NpcScheduleSlot`](#npcscheduleslot) - public sealed record
- [`NpcTemplateDefinition`](#npctemplatedefinition) - public sealed record
- [`NpcTemplateMigration`](#npctemplatemigration) - public sealed record
- [`NpcTemplateRole`](#npctemplaterole) - enum
- [`PackCompositionResult`](#packcompositionresult) - public sealed record
- [`PackConflictWarning`](#packconflictwarning) - public sealed record
- [`PackDependency`](#packdependency) - public sealed record
- [`PackDescriptor`](#packdescriptor) - public sealed record
- [`PackKind`](#packkind) - enum
- [`PackSourceKind`](#packsourcekind) - enum
- [`PackValidationError`](#packvalidationerror) - public sealed record
- [`PriceModifierRuleDefinition`](#pricemodifierruledefinition) - public sealed record
- [`PriceModifierScope`](#pricemodifierscope) - enum
- [`PrisonFacilityDefinition`](#prisonfacilitydefinition) - public sealed record
- [`ProceduralSiteKind`](#proceduralsitekind) - enum
- [`ProceduralWorldExportRequest`](#proceduralworldexportrequest) - public sealed record
- [`ProceduralWorldExportResult`](#proceduralworldexportresult) - public sealed record
- [`ProceduralWorldExporter`](#proceduralworldexporter) - public static class
- [`PropertyAccessMode`](#propertyaccessmode) - enum
- [`PropertyZoneDefinition`](#propertyzonedefinition) - public sealed record
- [`QuestDefinition`](#questdefinition) - public sealed record
- [`QuestExpiryBehavior`](#questexpirybehavior) - enum
- [`QuestObjectiveDefinition`](#questobjectivedefinition) - public sealed record
- [`QuestObjectiveKind`](#questobjectivekind) - enum
- [`QuestOutcome`](#questoutcome) - enum
- [`QuestRewardDefinition`](#questrewarddefinition) - public sealed record
- [`QuestStageDefinition`](#queststagedefinition) - public sealed record
- [`QuestTargetKind`](#questtargetkind) - enum
- [`QuestTargetSelector`](#questtargetselector) - public sealed record
- [`QuestTemplateCategory`](#questtemplatecategory) - enum
- [`QuestTemplateDefinition`](#questtemplatedefinition) - public sealed record
- [`QuestTemplateFactionReputationDelta`](#questtemplatefactionreputationdelta) - public sealed record
- [`QuestTemplateMigration`](#questtemplatemigration) - public sealed record
- [`QuestTemplateObjective`](#questtemplateobjective) - public sealed record
- [`QuestTemplateObjectiveType`](#questtemplateobjectivetype) - enum
- [`QuestTemplateReward`](#questtemplatereward) - public sealed record
- [`QuestTransitionDefinition`](#questtransitiondefinition) - public sealed record
- [`Range`](#range) - public sealed record
- [`RangeType`](#rangetype) - enum
- [`Rarity`](#rarity) - enum
- [`RecipeIngredientDefinition`](#recipeingredientdefinition) - public sealed record
- [`RecipeMigrationDefinition`](#recipemigrationdefinition) - public sealed record
- [`RegionGenerationRules`](#regiongenerationrules) - public sealed record
- [`ReputationPriceModifierDefinition`](#reputationpricemodifierdefinition) - public sealed record
- [`RestockScheduleDefinition`](#restockscheduledefinition) - public sealed record
- [`RestockScheduleMode`](#restockschedulemode) - enum
- [`RuleVariantDefaults`](#rulevariantdefaults) - public sealed record
- [`SaveEffect`](#saveeffect) - enum
- [`SavingThrowInfo`](#savingthrowinfo) - public sealed record
- [`SceneDefinition`](#scenedefinition) - public sealed record
- [`SceneDoor`](#scenedoor) - public sealed record
- [`SceneElevationLayer`](#sceneelevationlayer) - public sealed record
- [`SceneLight`](#scenelight) - public sealed record
- [`SceneTrapPlacement`](#scenetrapplacement) - public sealed record
- [`SceneTrigger`](#scenetrigger) - public sealed record
- [`School`](#school) - enum
- [`SemVer`](#semver) - public struct
- [`Senses`](#senses) - public sealed record
- [`ServiceCategory`](#servicecategory) - enum
- [`ServiceCostUnit`](#servicecostunit) - enum
- [`ServiceDefinition`](#servicedefinition) - public sealed record
- [`ServiceMigrationDefinition`](#servicemigrationdefinition) - public sealed record
- [`SettlementSize`](#settlementsize) - enum
- [`ShopScheduleDefinition`](#shopscheduledefinition) - public sealed record
- [`SiteTemplate`](#sitetemplate) - public sealed record
- [`Size`](#size) - enum
- [`SpeciesDefinition`](#speciesdefinition) - public sealed record
- [`SpellDefinition`](#spelldefinition) - public sealed record
- [`SpellEffect`](#spelleffect) - public sealed record
- [`SpellMechanics`](#spellmechanics) - public sealed record
- [`SpellResolution`](#spellresolution) - public sealed record
- [`SpellResolutionKind`](#spellresolutionkind) - enum
- [`SpellTargetKind`](#spelltargetkind) - enum
- [`SpellTargeting`](#spelltargeting) - public sealed record
- [`SpellcastingInfo`](#spellcastinginfo) - public sealed record
- [`SpellcastingServiceDefinition`](#spellcastingservicedefinition) - public sealed record
- [`SpellcastingServiceTierDefinition`](#spellcastingservicetierdefinition) - public sealed record
- [`StockRestockBehavior`](#stockrestockbehavior) - enum
- [`StockTableProfileDefinition`](#stocktableprofiledefinition) - public sealed record
- [`StructuredSpellEffect`](#structuredspelleffect) - public sealed record
- [`SubclassDefinition`](#subclassdefinition) - public sealed record
- [`TerrainPaletteEntry`](#terrainpaletteentry) - public sealed record
- [`TerrainRuleDefinition`](#terrainruledefinition) - public sealed record
- [`ToolProficiencyReference`](#toolproficiencyreference) - public sealed record
- [`TrainingServiceDefinition`](#trainingservicedefinition) - public sealed record
- [`TrainingType`](#trainingtype) - enum
- [`TraitDefinition`](#traitdefinition) - public sealed record
- [`TraitType`](#traittype) - enum
- [`TrapDefinition`](#trapdefinition) - public sealed record
- [`TrialMode`](#trialmode) - enum
- [`TrialProcedureDefinition`](#trialproceduredefinition) - public sealed record
- [`VerticalConnector`](#verticalconnector) - public sealed record
- [`VerticalConnectorKind`](#verticalconnectorkind) - enum
- [`WantedGuardResponse`](#wantedguardresponse) - enum
- [`WantedScaleDefinition`](#wantedscaledefinition) - public sealed record
- [`WantedTierDefinition`](#wantedtierdefinition) - public sealed record
- [`WeaponMasteryProperty`](#weaponmasteryproperty) - enum
- [`WeaponProperty`](#weaponproperty) - enum
- [`WeightedNameEntry`](#weightednameentry) - public sealed record
- [`WeightedTerrainSymbol`](#weightedterrainsymbol) - public sealed record
- [`WitnessReportingPolicyDefinition`](#witnessreportingpolicydefinition) - public sealed record
- [`WorldCounterDefinition`](#worldcounterdefinition) - public sealed record
- [`WorldDiscoveryDefinition`](#worlddiscoverydefinition) - public sealed record
- [`WorldFactionDefinition`](#worldfactiondefinition) - public sealed record
- [`WorldFlagDefinition`](#worldflagdefinition) - public sealed record
- [`WorldMode`](#worldmode) - enum
- [`WorldNpcDefinition`](#worldnpcdefinition) - public sealed record
- [`WorldRegionDefinition`](#worldregiondefinition) - public sealed record
- [`WorldStateCatalogDefinition`](#worldstatecatalogdefinition) - public sealed record
- [`WorldStateMigrationDefinition`](#worldstatemigrationdefinition) - public sealed record
- [`WorldStateVisibility`](#worldstatevisibility) - enum
- [`WorldVariableDefinition`](#worldvariabledefinition) - public sealed record
- [`WorldgenPresetDefinition`](#worldgenpresetdefinition) - public sealed record
- [`WorldgenThemeDefinition`](#worldgenthemedefinition) - public sealed record
- [`WorldgenThemeMigration`](#worldgenthememigration) - public sealed record

## `ActionDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ActionDefinition>`

Monster, NPC, or feature action definition.

### Constructors

#### `public ActionDefinition(string Id, string Name, string Description, ActionType Type, int? Recharge, AttackInfo? Attack, SpellEffect? Effect, MonsterActionMechanics? Mechanics)`

Monster, NPC, or feature action definition.

**Parameters:**

- `Id` (`string`): Stable action id.
- `Name` (`string`): Display name.
- `Description` (`string`): Rules text.
- `Type` (`ActionType`): Action cost category.
- `Recharge` (`int?`): Optional recharge threshold (5-6 for recharge 5-6).
- `Attack` (`AttackInfo?`): Optional legacy attack payload.
- `Effect` (`SpellEffect?`): Optional legacy spell effect payload.
- `Mechanics` (`MonsterActionMechanics?`): Optional structured monster action mechanics.

### Properties

#### `public AttackInfo? Attack { get; init; }`

Optional legacy attack payload.

#### `public string Description { get; init; }`

Rules text.

#### `public SpellEffect? Effect { get; init; }`

Optional legacy spell effect payload.

#### `public string Id { get; init; }`

Stable action id.

#### `public MonsterActionMechanics? Mechanics { get; init; }`

Optional structured monster action mechanics.

#### `public string Name { get; init; }`

Display name.

#### `public int? Recharge { get; init; }`

Optional recharge threshold (5-6 for recharge 5-6).

#### `public ActionType Type { get; init; }`

Action cost category.

## `ActionType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Action or time-cost category.

### Values

#### `Action = 0`

Standard action.

#### `BonusAction = 1`

Bonus action.

#### `Reaction = 2`

Reaction triggered by a condition.

#### `Minute = 3`

One or more minutes.

#### `Hour = 4`

One or more hours.

#### `Special = 5`

Special or narrative timing.

## `Alignment`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Moral and ethical alignment.

### Values

#### `LawfulGood = 0`

Lawful good.

#### `NeutralGood = 1`

Neutral good.

#### `ChaoticGood = 2`

Chaotic good.

#### `LawfulNeutral = 3`

Lawful neutral.

#### `Neutral = 4`

Neutral.

#### `TrueNeutral = 5`

True neutral.

#### `ChaoticNeutral = 6`

Chaotic neutral.

#### `LawfulEvil = 7`

Lawful evil.

#### `NeutralEvil = 8`

Neutral evil.

#### `ChaoticEvil = 9`

Chaotic evil.

#### `Unaligned = 10`

Unaligned.

## `ArchetypeAffinity`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ArchetypeAffinity>`

Soft weight multiplier applied when another selected archetype matches a target.

### Constructors

#### `public ArchetypeAffinity(ArchetypeTargetKind TargetKind, string TargetValue, double WeightMultiplier)`

Soft weight multiplier applied when another selected archetype matches a target.

**Parameters:**

- `TargetKind` (`ArchetypeTargetKind`): Context facet being matched.
- `TargetValue` (`string`): Target id, category name, or tag (case-insensitive).
- `WeightMultiplier` (`double`): Multiplier applied to the candidate archetype weight.

### Properties

#### `public ArchetypeTargetKind TargetKind { get; init; }`

Context facet being matched.

#### `public string TargetValue { get; init; }`

Target id, category name, or tag (case-insensitive).

#### `public double WeightMultiplier { get; init; }`

Multiplier applied to the candidate archetype weight.

## `ArchetypeTargetKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Target kind matched by a soft archetype affinity weight multiplier.

### Values

#### `FactionArchetype = 0`

Match a faction archetype id.

#### `FactionCategory = 1`

Match a faction category name.

#### `FactionTag = 2`

Match a faction tag.

#### `JurisdictionArchetype = 3`

Match a jurisdiction archetype id.

#### `JurisdictionTag = 4`

Match a jurisdiction tag.

#### `EconomyArchetype = 5`

Match an economy archetype id.

## `ArmorType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Armor category.

### Values

#### `Light = 0`

Light armor.

#### `Medium = 1`

Medium armor.

#### `Heavy = 2`

Heavy armor.

#### `Shield = 3`

Shield.

## `AttackInfo`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<AttackInfo>`

Legacy monster attack descriptor.

### Constructors

#### `public AttackInfo(int Bonus, Range Range, DiceExpression DamageDice, DamageType DamageType, bool IsSpellAttack)`

Legacy monster attack descriptor.

**Parameters:**

- `Bonus` (`int`): Attack roll bonus.
- `Range` (`Range`): Attack range descriptor.
- `DamageDice` (`DiceExpression`): Damage dice expression.
- `DamageType` (`DamageType`): Damage type dealt.
- `IsSpellAttack` (`bool`): Whether the attack is a spell attack.

### Properties

#### `public int Bonus { get; init; }`

Attack roll bonus.

#### `public DiceExpression DamageDice { get; init; }`

Damage dice expression.

#### `public DamageType DamageType { get; init; }`

Damage type dealt.

#### `public bool IsSpellAttack { get; init; }`

Whether the attack is a spell attack.

#### `public Range Range { get; init; }`

Attack range descriptor.

## `AttitudePriceModifierDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<AttitudePriceModifierDefinition>`

Pricing and haggling adjustment tied to an NPC attitude tier.

### Constructors

#### `public AttitudePriceModifierDefinition(MerchantAttitudeTier Attitude, double BuyMultiplierDelta, double SellMultiplierDelta, double ServiceMultiplierDelta, int HaggleDcDelta)`

Pricing and haggling adjustment tied to an NPC attitude tier.

### Properties

#### `public MerchantAttitudeTier Attitude { get; init; }`

#### `public double BuyMultiplierDelta { get; init; }`

#### `public int HaggleDcDelta { get; init; }`

#### `public double SellMultiplierDelta { get; init; }`

#### `public double ServiceMultiplierDelta { get; init; }`

## `AttunementRequirement`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<AttunementRequirement>`

One alternative prerequisite for attuning to an item.

### Constructors

#### `public AttunementRequirement(bool RequiresSpellcasting, IReadOnlyList<string>? ClassIds, IReadOnlyList<string>? SpeciesIds, IReadOnlyList<string>? AttunedItemIds)`

One alternative prerequisite for attuning to an item.

**Parameters:**

- `RequiresSpellcasting` (`bool`): Whether the creature must have a spellcasting class.
- `ClassIds` (`IReadOnlyList<string>?`): Class ids, at least one of which the creature must have.
- `SpeciesIds` (`IReadOnlyList<string>?`): Species ids, at least one of which the creature must have.
- `AttunedItemIds` (`IReadOnlyList<string>?`): Item ids, at least one of which the creature must be attuned to.

### Properties

#### `public IReadOnlyList<string>? AttunedItemIds { get; init; }`

Item ids, at least one of which the creature must be attuned to.

#### `public IReadOnlyList<string>? ClassIds { get; init; }`

Class ids, at least one of which the creature must have.

#### `public bool RequiresSpellcasting { get; init; }`

Whether the creature must have a spellcasting class.

#### `public IReadOnlyList<string>? SpeciesIds { get; init; }`

Species ids, at least one of which the creature must have.

## `AuthorityGuardTemplateDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<AuthorityGuardTemplateDefinition>`

Guard, patrol, investigator, or magistrate authority template.

### Constructors

#### `public AuthorityGuardTemplateDefinition(string Id, string Name, AuthorityRole Role, IReadOnlyList<string>? NpcIds, string? MonsterTemplateId, IReadOnlyList<string>? ScheduleTags, IReadOnlyList<string>? PatrolSceneIds, bool PreferNonlethalCapture, bool Corruptible, string? BribeSkillId, int BribeDc, int AlertEscalationMinutes, int BackupCount, string? ConfrontationDialogueId)`

Guard, patrol, investigator, or magistrate authority template.

### Properties

#### `public int AlertEscalationMinutes { get; init; }`

#### `public int BackupCount { get; init; }`

#### `public int BribeDc { get; init; }`

#### `public string? BribeSkillId { get; init; }`

#### `public string? ConfrontationDialogueId { get; init; }`

#### `public bool Corruptible { get; init; }`

#### `public string Id { get; init; }`

#### `public string? MonsterTemplateId { get; init; }`

#### `public string Name { get; init; }`

#### `public IReadOnlyList<string>? NpcIds { get; init; }`

#### `public IReadOnlyList<string>? PatrolSceneIds { get; init; }`

#### `public bool PreferNonlethalCapture { get; init; }`

#### `public AuthorityRole Role { get; init; }`

#### `public IReadOnlyList<string>? ScheduleTags { get; init; }`

## `AuthorityRole`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Functional role of an authority or guard template.

### Values

#### `PatrolGuard = 0`

Roving street or road patrol guard.

#### `CheckpointSentry = 1`

Gate or checkpoint inspector.

#### `Investigator = 2`

Crime-scene and evidence investigator.

#### `Warden = 3`

Jail or prison warden.

#### `Captain = 4`

Commanding watch captain.

#### `Magistrate = 5`

Presiding judge or magistrate.

#### `BountyHunter = 6`

Licensed bounty hunter pursuing wanted fugitives.

## `BackgroundDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<BackgroundDefinition>`, `IEquatable<ContentDefinition>`

Background definition

### Constructors

#### `public BackgroundDefinition(string Id, string Name, string Description, IReadOnlyList<Ability> AbilityScores, string Feat, IReadOnlyList<string> SkillProficiencies, IReadOnlyList<ToolProficiencyReference> ToolProficiencies, IReadOnlyList<string> Languages, FeatureDefinition Feature, IReadOnlyList<EquipmentOption> StartingEquipment)`

Background definition

**Parameters:**

- `Id` (`string`): Stable background id.
- `Name` (`string`): Display name.
- `Description` (`string`): Background description.
- `AbilityScores` (`IReadOnlyList<Ability>`): Ability scores allowed for the background's score increases.
- `Feat` (`string`): Origin feat id granted by the background.
- `SkillProficiencies` (`IReadOnlyList<string>`): Granted skill proficiencies.
- `ToolProficiencies` (`IReadOnlyList<ToolProficiencyReference>`): Granted tool proficiencies or choices.
- `Languages` (`IReadOnlyList<string>`): Granted language ids or language choice references.
- `Feature` (`FeatureDefinition`): Background feature definition.
- `StartingEquipment` (`IReadOnlyList<EquipmentOption>`): Selectable starting equipment options.

### Properties

#### `public IReadOnlyList<Ability> AbilityScores { get; init; }`

Ability scores allowed for the background's score increases.

#### `public string Feat { get; init; }`

Origin feat id granted by the background.

#### `public FeatureDefinition Feature { get; init; }`

Background feature definition.

#### `public IReadOnlyList<string> Languages { get; init; }`

Granted language ids or language choice references.

#### `public IReadOnlyList<string> SkillProficiencies { get; init; }`

Granted skill proficiencies.

#### `public IReadOnlyList<EquipmentOption> StartingEquipment { get; init; }`

Selectable starting equipment options.

#### `public IReadOnlyList<ToolProficiencyReference> ToolProficiencies { get; init; }`

Granted tool proficiencies or choices.

## `BiomeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<BiomeDefinition>`

Biome configuration inside a worldgen theme.

### Constructors

#### `public BiomeDefinition(string Id, string Name, double TravelSpeedModifier, IReadOnlyList<WeightedTerrainSymbol> TerrainWeights, IReadOnlyList<string>? HazardIds, IReadOnlyList<string>? EncounterTableIds, IReadOnlyList<string>? WeatherTags)`

Biome configuration inside a worldgen theme.

### Properties

#### `public IReadOnlyList<string>? EncounterTableIds { get; init; }`

#### `public IReadOnlyList<string>? HazardIds { get; init; }`

#### `public string Id { get; init; }`

#### `public string Name { get; init; }`

#### `public IReadOnlyList<WeightedTerrainSymbol> TerrainWeights { get; init; }`

#### `public double TravelSpeedModifier { get; init; }`

#### `public IReadOnlyList<string>? WeatherTags { get; init; }`

## `CampaignMetadata`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CampaignMetadata>`

Campaign-specific metadata inside pack.json (required when Kind == Campaign).

### Constructors

#### `public CampaignMetadata(WorldMode WorldMode, string? StartingSceneId, string? InitialWorldStateId, IReadOnlyList<string>? WorldgenThemeIds, IReadOnlyList<WorldgenPresetDefinition>? WorldgenPresets, LevelRange? RecommendedLevelRange, RuleVariantDefaults? DefaultRuleVariants, bool AllowVaultImport, LevelRange? AllowedImportLevelRange, IReadOnlyList<string>? Tags, GeneratedWorldOriginDefinition? GeneratedWorldOrigin, IReadOnlyList<string>? StartingQuestIds)`

Campaign-specific metadata inside pack.json (required when Kind == Campaign).

### Properties

#### `public bool AllowVaultImport { get; init; }`

#### `public LevelRange? AllowedImportLevelRange { get; init; }`

#### `public RuleVariantDefaults? DefaultRuleVariants { get; init; }`

#### `public GeneratedWorldOriginDefinition? GeneratedWorldOrigin { get; init; }`

#### `public string? InitialWorldStateId { get; init; }`

#### `public LevelRange? RecommendedLevelRange { get; init; }`

#### `public IReadOnlyList<string>? StartingQuestIds { get; init; }`

#### `public string? StartingSceneId { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public WorldMode WorldMode { get; init; }`

#### `public IReadOnlyList<WorldgenPresetDefinition>? WorldgenPresets { get; init; }`

#### `public IReadOnlyList<string>? WorldgenThemeIds { get; init; }`

## `CastingTime`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CastingTime>`

Time required to cast a spell or use an action.

### Constructors

#### `public CastingTime(ActionType Type, int Value)`

Time required to cast a spell or use an action.

**Parameters:**

- `Type` (`ActionType`): Unit of time.
- `Value` (`int`): Number of units.

### Properties

#### `public ActionType Type { get; init; }`

Unit of time.

#### `public int Value { get; init; }`

Number of units.

## `CellHeightOffset`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CellHeightOffset>`

Optional per-cell vertical height offset in feet within an elevation layer (for slopes/ledges).

### Constructors

#### `public CellHeightOffset(int X, int Y, int OffsetFeet)`

Optional per-cell vertical height offset in feet within an elevation layer (for slopes/ledges).

**Parameters:**

- `X` (`int`): Grid X coordinate.
- `Y` (`int`): Grid Y coordinate.
- `OffsetFeet` (`int`): Height offset in feet relative to the layer's `ElevationFeet`.

### Properties

#### `public int OffsetFeet { get; init; }`

Height offset in feet relative to the layer's `ElevationFeet`.

#### `public int X { get; init; }`

Grid X coordinate.

#### `public int Y { get; init; }`

Grid Y coordinate.

## `ChoiceOptionDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ChoiceOptionDefinition>`

One selectable option within a structured feature choice or option set.

### Constructors

#### `public ChoiceOptionDefinition(string Id, string Name, string Description, bool Repeatable, ChoiceOptionPrerequisites? Prerequisites, IReadOnlyList<string>? Effects, IReadOnlyList<ChoiceSpec>? SubChoices, string? DeferredMechanics, ChoiceOptionMechanicsDefinition? Mechanics)`

One selectable option within a structured feature choice or option set.

**Parameters:**

- `Id` (`string`): Stable option id.
- `Name` (`string`): Display name.
- `Description` (`string`): Player-facing description.
- `Repeatable` (`bool`): Whether the option may be selected more than once.
- `Prerequisites` (`ChoiceOptionPrerequisites?`): Optional prerequisites for selecting the option.
- `Effects` (`IReadOnlyList<string>?`): Optional legacy effect tokens.
- `SubChoices` (`IReadOnlyList<ChoiceSpec>?`): Optional nested choice specifications.
- `DeferredMechanics` (`string?`): Optional note describing mechanics not yet modeled.
- `Mechanics` (`ChoiceOptionMechanicsDefinition?`): Optional structured option mechanics.

### Properties

#### `public string? DeferredMechanics { get; init; }`

Optional note describing mechanics not yet modeled.

#### `public string Description { get; init; }`

Player-facing description.

#### `public IReadOnlyList<string>? Effects { get; init; }`

Optional legacy effect tokens.

#### `public string Id { get; init; }`

Stable option id.

#### `public ChoiceOptionMechanicsDefinition? Mechanics { get; init; }`

Optional structured option mechanics.

#### `public string Name { get; init; }`

Display name.

#### `public ChoiceOptionPrerequisites? Prerequisites { get; init; }`

Optional prerequisites for selecting the option.

#### `public bool Repeatable { get; init; }`

Whether the option may be selected more than once.

#### `public IReadOnlyList<ChoiceSpec>? SubChoices { get; init; }`

Optional nested choice specifications.

## `ChoiceOptionMechanicsDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ChoiceOptionMechanicsDefinition>`

Structured activation, trigger, usage, and effect metadata for a selectable option.

### Constructors

#### `public ChoiceOptionMechanicsDefinition(string Kind, string? Activation, string? Trigger, string? Resource, int? Cost, int? Uses, int? PerTurn, string? Recharge, string? Targeting, string? SaveAbility, string? DamageDice, string? DamageType, string? ConditionId, int? DurationRounds, bool RestSwappable, IReadOnlyList<string>? Effects)`

Structured activation, trigger, usage, and effect metadata for a selectable option.

**Parameters:**

- `Kind` (`string`): Mechanic kind (passive, active, triggered, modifier, rest-swap).
- `Activation` (`string?`): Action cost token (action, bonus-action, reaction, free, rest).
- `Trigger` (`string?`): Trigger token (for example hit-with-pact-weapon, on-cast, rest).
- `Resource` (`string?`): Optional resource id (sorcery-points, pact-slot, hit-die, option resource).
- `Cost` (`int?`): Optional resource cost.
- `Uses` (`int?`): Optional per-rest uses when the option owns a resource.
- `PerTurn` (`int?`): Optional per-turn use limit.
- `Recharge` (`string?`): Optional recharge timing token (short-rest, long-rest, short-or-long-rest, per-turn).
- `Targeting` (`string?`): Optional targeting token (self, creature, weapon, spell, ...).
- `SaveAbility` (`string?`): Optional saving throw ability for option effects.
- `DamageDice` (`string?`): Optional damage dice for option effects.
- `DamageType` (`string?`): Optional damage type for option effects.
- `ConditionId` (`string?`): Optional condition id applied by the option.
- `DurationRounds` (`int?`): Optional condition duration in rounds.
- `RestSwappable` (`bool`): Whether this option/sub-choice can be replaced during a matching rest.
- `Effects` (`IReadOnlyList<string>?`): Structured effect tokens resolved by runtime rules.

### Properties

#### `public string? Activation { get; init; }`

Action cost token (action, bonus-action, reaction, free, rest).

#### `public string? ConditionId { get; init; }`

Optional condition id applied by the option.

#### `public int? Cost { get; init; }`

Optional resource cost.

#### `public string? DamageDice { get; init; }`

Optional damage dice for option effects.

#### `public string? DamageType { get; init; }`

Optional damage type for option effects.

#### `public int? DurationRounds { get; init; }`

Optional condition duration in rounds.

#### `public IReadOnlyList<string>? Effects { get; init; }`

Structured effect tokens resolved by runtime rules.

#### `public string Kind { get; init; }`

Mechanic kind (passive, active, triggered, modifier, rest-swap).

#### `public int? PerTurn { get; init; }`

Optional per-turn use limit.

#### `public string? Recharge { get; init; }`

Optional recharge timing token (short-rest, long-rest, short-or-long-rest, per-turn).

#### `public string? Resource { get; init; }`

Optional resource id (sorcery-points, pact-slot, hit-die, option resource).

#### `public bool RestSwappable { get; init; }`

Whether this option/sub-choice can be replaced during a matching rest.

#### `public string? SaveAbility { get; init; }`

Optional saving throw ability for option effects.

#### `public string? Targeting { get; init; }`

Optional targeting token (self, creature, weapon, spell, ...).

#### `public string? Trigger { get; init; }`

Trigger token (for example hit-with-pact-weapon, on-cast, rest).

#### `public int? Uses { get; init; }`

Optional per-rest uses when the option owns a resource.

## `ChoiceOptionPrerequisites`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ChoiceOptionPrerequisites>`

Structured prerequisites for a selectable class option.

### Constructors

#### `public ChoiceOptionPrerequisites(int? ClassLevel, int? CharacterLevel, IReadOnlyList<string>? RequiredOptionIds, IReadOnlyList<string>? RequiredFeatureIds, IReadOnlyDictionary<Ability, int>? Abilities, IReadOnlyList<Ability>? AbilityChoices, int? AbilityChoiceMinimum, bool RequiresSpellcasting, string? PrerequisiteText)`

Structured prerequisites for a selectable class option.

**Parameters:**

- `ClassLevel` (`int?`): Minimum class level required.
- `CharacterLevel` (`int?`): Minimum total character level required.
- `RequiredOptionIds` (`IReadOnlyList<string>?`): Option ids that must already be selected.
- `RequiredFeatureIds` (`IReadOnlyList<string>?`): Feature ids that must be present.
- `Abilities` (`IReadOnlyDictionary<Ability, int>?`): Minimum ability scores required.
- `AbilityChoices` (`IReadOnlyList<Ability>?`): Abilities that may satisfy the ability prerequisite.
- `AbilityChoiceMinimum` (`int?`): Minimum combined score for the chosen abilities.
- `RequiresSpellcasting` (`bool`): Whether the character must have the Spellcasting feature.
- `PrerequisiteText` (`string?`): Optional display text for complex prerequisites.

### Properties

#### `public IReadOnlyDictionary<Ability, int>? Abilities { get; init; }`

Minimum ability scores required.

#### `public int? AbilityChoiceMinimum { get; init; }`

Minimum combined score for the chosen abilities.

#### `public IReadOnlyList<Ability>? AbilityChoices { get; init; }`

Abilities that may satisfy the ability prerequisite.

#### `public int? CharacterLevel { get; init; }`

Minimum total character level required.

#### `public int? ClassLevel { get; init; }`

Minimum class level required.

#### `public string? PrerequisiteText { get; init; }`

Optional display text for complex prerequisites.

#### `public IReadOnlyList<string>? RequiredFeatureIds { get; init; }`

Feature ids that must be present.

#### `public IReadOnlyList<string>? RequiredOptionIds { get; init; }`

Option ids that must already be selected.

#### `public bool RequiresSpellcasting { get; init; }`

Whether the character must have the Spellcasting feature.

## `ChoiceSpec`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ChoiceSpec>`

Unified structured choice specification (feature-level or option-scoped).

### Constructors

#### `public ChoiceSpec(string Kind, int Count, string? Key, string? Prompt, bool DistinctAcrossInstances, string? OptionSetId, IReadOnlyList<ChoiceOptionDefinition>? Options, IReadOnlyList<string>? SkillReferences, bool SkillReferencesRestricted, string? Grant, string? FeatCategory, string? WeaponMasteryFilter, IReadOnlyList<string>? SpellLists, string? SpellSource, int? SpellLevel, int? MinSpellLevel, int? MaxSpellLevel, bool AllowCantrips, bool RitualOnly, bool ActionCastOnly, bool CastableOnly, string? School, IReadOnlyList<string>? DamageTypes, IReadOnlyList<string>? Abilities, IReadOnlyList<string>? ToolCategories, string? LanguageCategory, IReadOnlyList<string>? Languages, bool AllowOwned, bool DamageDealingOnly, bool AttackRollOnly, int? MinRangeFeet)`

Unified structured choice specification (feature-level or option-scoped).

**Parameters:**

- `Kind` (`string`): Choice kind token from `ChoiceSpecKinds`.
- `Count` (`int`): Number of picks granted by this choice.
- `Key` (`string?`): Optional stable choice key used to track selections.
- `Prompt` (`string?`): Optional display prompt.
- `DistinctAcrossInstances` (`bool`): Whether picks must be distinct across repeated instances.
- `OptionSetId` (`string?`): Option set id for option-set choices.
- `Options` (`IReadOnlyList<ChoiceOptionDefinition>?`): Inline options for fixed-option choices.
- `SkillReferences` (`IReadOnlyList<string>?`): Allowed skill ids for skill choices.
- `SkillReferencesRestricted` (`bool`): Whether skill references restrict the allowed choices.
- `Grant` (`string?`): Optional grant token describing what the choice awards.
- `FeatCategory` (`string?`): Feat category filter.
- `WeaponMasteryFilter` (`string?`): Weapon mastery filter token.
- `SpellLists` (`IReadOnlyList<string>?`): Spell list ids that may be chosen from.
- `SpellSource` (`string?`): Spell source filter token.
- `SpellLevel` (`int?`): Exact spell level filter.
- `MinSpellLevel` (`int?`): Minimum spell level filter.
- `MaxSpellLevel` (`int?`): Maximum spell level filter.
- `AllowCantrips` (`bool`): Whether cantrips may be chosen.
- `RitualOnly` (`bool`): Whether only ritual spells may be chosen.
- `ActionCastOnly` (`bool`): Whether only action-cast spells may be chosen.
- `CastableOnly` (`bool`): Whether only currently castable spells may be chosen.
- `School` (`string?`): Spell school filter token.
- `DamageTypes` (`IReadOnlyList<string>?`): Allowed damage type tokens.
- `Abilities` (`IReadOnlyList<string>?`): Allowed ability tokens.
- `ToolCategories` (`IReadOnlyList<string>?`): Allowed tool category tokens.
- `LanguageCategory` (`string?`): Language category filter.
- `Languages` (`IReadOnlyList<string>?`): Allowed language ids.
- `AllowOwned` (`bool`): Whether already-owned options may be chosen.
- `DamageDealingOnly` (`bool`): Whether choices must deal damage.
- `AttackRollOnly` (`bool`): Whether choices must use an attack roll.
- `MinRangeFeet` (`int?`): Minimum spell range in feet.

### Properties

#### `public IReadOnlyList<string>? Abilities { get; init; }`

Allowed ability tokens.

#### `public bool ActionCastOnly { get; init; }`

Whether only action-cast spells may be chosen.

#### `public bool AllowCantrips { get; init; }`

Whether cantrips may be chosen.

#### `public bool AllowOwned { get; init; }`

Whether already-owned options may be chosen.

#### `public bool AttackRollOnly { get; init; }`

Whether choices must use an attack roll.

#### `public bool CastableOnly { get; init; }`

Whether only currently castable spells may be chosen.

#### `public int Count { get; init; }`

Number of picks granted by this choice.

#### `public bool DamageDealingOnly { get; init; }`

Whether choices must deal damage.

#### `public IReadOnlyList<string>? DamageTypes { get; init; }`

Allowed damage type tokens.

#### `public bool DistinctAcrossInstances { get; init; }`

Whether picks must be distinct across repeated instances.

#### `public string? FeatCategory { get; init; }`

Feat category filter.

#### `public string? Grant { get; init; }`

Optional grant token describing what the choice awards.

#### `public string? Key { get; init; }`

Optional stable choice key used to track selections.

#### `public string Kind { get; init; }`

Choice kind token from `ChoiceSpecKinds`.

#### `public string? LanguageCategory { get; init; }`

Language category filter.

#### `public IReadOnlyList<string>? Languages { get; init; }`

Allowed language ids.

#### `public int? MaxSpellLevel { get; init; }`

Maximum spell level filter.

#### `public int? MinRangeFeet { get; init; }`

Minimum spell range in feet.

#### `public int? MinSpellLevel { get; init; }`

Minimum spell level filter.

#### `public string? OptionSetId { get; init; }`

Option set id for option-set choices.

#### `public IReadOnlyList<ChoiceOptionDefinition>? Options { get; init; }`

Inline options for fixed-option choices.

#### `public string? Prompt { get; init; }`

Optional display prompt.

#### `public bool RitualOnly { get; init; }`

Whether only ritual spells may be chosen.

#### `public string? School { get; init; }`

Spell school filter token.

#### `public IReadOnlyList<string>? SkillReferences { get; init; }`

Allowed skill ids for skill choices.

#### `public bool SkillReferencesRestricted { get; init; }`

Whether skill references restrict the allowed choices.

#### `public int? SpellLevel { get; init; }`

Exact spell level filter.

#### `public IReadOnlyList<string>? SpellLists { get; init; }`

Spell list ids that may be chosen from.

#### `public string? SpellSource { get; init; }`

Spell source filter token.

#### `public IReadOnlyList<string>? ToolCategories { get; init; }`

Allowed tool category tokens.

#### `public string? WeaponMasteryFilter { get; init; }`

Weapon mastery filter token.

## `ChoiceSpecKinds`

- **Assembly:** `Engine.Core`
- **Kind:** `public static class`

Known choice spec kinds.

### Fields

#### `public const string Ability = "ability"`

Ability score choice.

#### `public const string Cantrip = "cantrip"`

Cantrip choice.

#### `public const string DamageType = "damageType"`

Damage type choice.

#### `public const string Feat = "feat"`

Feat choice filtered by category.

#### `public const string FixedOptions = "fixedOptions"`

Inline fixed options.

#### `public const string Invocations = "invocations"`

Warlock invocation option set governed by the class table quota.

#### `public const string Language = "language"`

Language choice.

#### `public const string OptionSet = "optionSet"`

Fixed option list from an embedded option set.

#### `public const string OriginFeat = "originFeat"`

Origin feat choice.

#### `public const string Skill = "skill"`

Skill proficiency/expertise choice.

#### `public const string Spell = "spell"`

Spell choice.

#### `public const string Tool = "tool"`

Tool proficiency choice.

#### `public const string WeaponMastery = "weaponMastery"`

Weapon mastery choice.

## `ChoiceUnavailableVisibility`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

How an unavailable dialogue choice is presented to the active speaker.

### Values

#### `Hide = 0`

Omit the choice from the speaker's options.

#### `ShowDisabled = 1`

Show the choice grayed out with its disabled reason.

## `ClassDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ClassDefinition>`, `IEquatable<ContentDefinition>`

Class definition (Fighter, Wizard, etc.)

### Constructors

#### `public ClassDefinition(string Id, string Name, string Description, int HitDie, Ability PrimaryAbility, IReadOnlyList<Ability> SavingThrowProficiencies, IReadOnlyList<string> SkillOptions, int SkillChoices, IReadOnlyList<string> WeaponProficiencies, IReadOnlyList<ToolProficiencyReference> ToolProficiencies, IReadOnlyList<string> ArmorTraining, IReadOnlyList<EquipmentOption> StartingEquipment, IReadOnlyDictionary<int, ClassLevelFeatures> LevelFeatures, SpellcastingInfo? Spellcasting, IReadOnlyList<SubclassDefinition>? Subclasses, IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>? ChoiceOptionSets, IReadOnlyList<ClassResourceDefinition>? Resources)`

Class definition (Fighter, Wizard, etc.)

**Parameters:**

- `Id` (`string`): Stable class id.
- `Name` (`string`): Display name.
- `Description` (`string`): Class description.
- `HitDie` (`int`): Hit die size (for example 10 for d10).
- `PrimaryAbility` (`Ability`): Primary ability for the class.
- `SavingThrowProficiencies` (`IReadOnlyList<Ability>`): Saving throw proficiencies.
- `SkillOptions` (`IReadOnlyList<string>`): Skill ids available for class skill choices.
- `SkillChoices` (`int`): Number of class skill choices.
- `WeaponProficiencies` (`IReadOnlyList<string>`): Weapon proficiency ids or groupings.
- `ToolProficiencies` (`IReadOnlyList<ToolProficiencyReference>`): Tool proficiencies or choices.
- `ArmorTraining` (`IReadOnlyList<string>`): Armor training categories.
- `StartingEquipment` (`IReadOnlyList<EquipmentOption>`): Selectable starting equipment options.
- `LevelFeatures` (`IReadOnlyDictionary<int, ClassLevelFeatures>`): Class features keyed by class level.
- `Spellcasting` (`SpellcastingInfo?`): Optional spellcasting rules for the class.
- `Subclasses` (`IReadOnlyList<SubclassDefinition>?`): Optional subclasses available to the class.
- `ChoiceOptionSets` (`IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>?`): Optional named option sets used by class features.
- `Resources` (`IReadOnlyList<ClassResourceDefinition>?`): Optional class resource pools.

### Properties

#### `public IReadOnlyList<string> ArmorTraining { get; init; }`

Armor training categories.

#### `public IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>? ChoiceOptionSets { get; init; }`

Optional named option sets used by class features.

#### `public int HitDie { get; init; }`

Hit die size (for example 10 for d10).

#### `public IReadOnlyDictionary<int, ClassLevelFeatures> LevelFeatures { get; init; }`

Class features keyed by class level.

#### `public Ability PrimaryAbility { get; init; }`

Primary ability for the class.

#### `public IReadOnlyList<ClassResourceDefinition>? Resources { get; init; }`

Optional class resource pools.

#### `public IReadOnlyList<Ability> SavingThrowProficiencies { get; init; }`

Saving throw proficiencies.

#### `public int SkillChoices { get; init; }`

Number of class skill choices.

#### `public IReadOnlyList<string> SkillOptions { get; init; }`

Skill ids available for class skill choices.

#### `public SpellcastingInfo? Spellcasting { get; init; }`

Optional spellcasting rules for the class.

#### `public IReadOnlyList<EquipmentOption> StartingEquipment { get; init; }`

Selectable starting equipment options.

#### `public IReadOnlyList<SubclassDefinition>? Subclasses { get; init; }`

Optional subclasses available to the class.

#### `public IReadOnlyList<ToolProficiencyReference> ToolProficiencies { get; init; }`

Tool proficiencies or choices.

#### `public IReadOnlyList<string> WeaponProficiencies { get; init; }`

Weapon proficiency ids or groupings.

## `ClassFeatureMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ClassFeatureMechanics>`

Structured runtime and choice mechanics for a class feature.

### Constructors

#### `public ClassFeatureMechanics(string Kind, string? Activation, string? Trigger, string? Resource, int? Uses, string? Recharge, IReadOnlyList<string>? Effects, bool RequiresChoice, string? ChoiceKind, int? ChoiceCount, IReadOnlyList<string>? ChoiceOptions, string? ChoiceFilter, IReadOnlyList<string>? GrantedLanguages, IReadOnlyList<string>? SkillReferences, IReadOnlyList<string>? ToolReferences, bool Unsupported, string? UnsupportedReason, string? Notes, string? ChoiceGrant, bool SkillReferencesRestricted, ChoiceSpec? ChoiceSpec, IReadOnlyList<ChoiceSpec>? ChoiceSpecs, bool RestSwappable)`

Structured runtime and choice mechanics for a class feature.

**Parameters:**

- `Kind` (`string`): Mechanic kind token (passive, active, triggered, choice, ...).
- `Activation` (`string?`): Optional action cost token.
- `Trigger` (`string?`): Optional trigger token.
- `Resource` (`string?`): Optional resource id consumed by the feature.
- `Uses` (`int?`): Optional number of uses per rest.
- `Recharge` (`string?`): Optional recharge timing token.
- `Effects` (`IReadOnlyList<string>?`): Optional structured effect tokens.
- `RequiresChoice` (`bool`): Whether using the feature grants a choice.
- `ChoiceKind` (`string?`): Optional legacy choice kind token.
- `ChoiceCount` (`int?`): Optional legacy number of choices.
- `ChoiceOptions` (`IReadOnlyList<string>?`): Optional legacy inline option ids.
- `ChoiceFilter` (`string?`): Optional legacy choice filter token.
- `GrantedLanguages` (`IReadOnlyList<string>?`): Optional language ids granted by the feature.
- `SkillReferences` (`IReadOnlyList<string>?`): Optional allowed skill ids.
- `ToolReferences` (`IReadOnlyList<string>?`): Optional allowed tool ids or categories.
- `Unsupported` (`bool`): Whether this feature contains mechanics the runtime does not model.
- `UnsupportedReason` (`string?`): Reason the feature is marked unsupported.
- `Notes` (`string?`): Optional implementation notes.
- `ChoiceGrant` (`string?`): Optional grant token awarded by the feature's choice.
- `SkillReferencesRestricted` (`bool`): Whether skill references restrict choices.
- `ChoiceSpec` (`ChoiceSpec?`): Optional primary structured choice specification.
- `ChoiceSpecs` (`IReadOnlyList<ChoiceSpec>?`): Optional additional structured choice specifications.
- `RestSwappable` (`bool`): Whether the feature's selection can be swapped on a rest.

### Properties

#### `public string? Activation { get; init; }`

Optional action cost token.

#### `public int? ChoiceCount { get; init; }`

Optional legacy number of choices.

#### `public string? ChoiceFilter { get; init; }`

Optional legacy choice filter token.

#### `public string? ChoiceGrant { get; init; }`

Optional grant token awarded by the feature's choice.

#### `public string? ChoiceKind { get; init; }`

Optional legacy choice kind token.

#### `public IReadOnlyList<string>? ChoiceOptions { get; init; }`

Optional legacy inline option ids.

#### `public ChoiceSpec? ChoiceSpec { get; init; }`

Optional primary structured choice specification.

#### `public IReadOnlyList<ChoiceSpec>? ChoiceSpecs { get; init; }`

Optional additional structured choice specifications.

#### `public IReadOnlyList<string>? Effects { get; init; }`

Optional structured effect tokens.

#### `public IReadOnlyList<string>? GrantedLanguages { get; init; }`

Optional language ids granted by the feature.

#### `public string Kind { get; init; }`

Mechanic kind token (passive, active, triggered, choice, ...).

#### `public string? Notes { get; init; }`

Optional implementation notes.

#### `public string? Recharge { get; init; }`

Optional recharge timing token.

#### `public bool RequiresChoice { get; init; }`

Whether using the feature grants a choice.

#### `public string? Resource { get; init; }`

Optional resource id consumed by the feature.

#### `public bool RestSwappable { get; init; }`

Whether the feature's selection can be swapped on a rest.

#### `public IReadOnlyList<string>? SkillReferences { get; init; }`

Optional allowed skill ids.

#### `public bool SkillReferencesRestricted { get; init; }`

Whether skill references restrict choices.

#### `public IReadOnlyList<string>? ToolReferences { get; init; }`

Optional allowed tool ids or categories.

#### `public string? Trigger { get; init; }`

Optional trigger token.

#### `public bool Unsupported { get; init; }`

Whether this feature contains mechanics the runtime does not model.

#### `public string? UnsupportedReason { get; init; }`

Reason the feature is marked unsupported.

#### `public int? Uses { get; init; }`

Optional number of uses per rest.

## `ClassLevelFeatures`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ClassLevelFeatures>`

Features, proficiency bonus, and optional spell slots gained at a specific class level.

### Constructors

#### `public ClassLevelFeatures(int Level, int ProficiencyBonus, IReadOnlyList<FeatureDefinition> Features, IReadOnlyDictionary<int, int>? SpellSlots)`

Features, proficiency bonus, and optional spell slots gained at a specific class level.

**Parameters:**

- `Level` (`int`): Class level.
- `ProficiencyBonus` (`int`): Proficiency bonus at this class level.
- `Features` (`IReadOnlyList<FeatureDefinition>`): Features gained at this class level.
- `SpellSlots` (`IReadOnlyDictionary<int, int>?`): Optional spell slots by spell level for this class level.

### Properties

#### `public IReadOnlyList<FeatureDefinition> Features { get; init; }`

Features gained at this class level.

#### `public int Level { get; init; }`

Class level.

#### `public int ProficiencyBonus { get; init; }`

Proficiency bonus at this class level.

#### `public IReadOnlyDictionary<int, int>? SpellSlots { get; init; }`

Optional spell slots by spell level for this class level.

## `ClassResourceDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ClassResourceDefinition>`

Content-defined class resource pool scaled by class level (for example Sorcery Points).

### Constructors

#### `public ClassResourceDefinition(string Id, string Name, string? FeatureId, string? Recharge, IReadOnlyDictionary<int, int>? MaxByLevel)`

Content-defined class resource pool scaled by class level (for example Sorcery Points).

**Parameters:**

- `Id` (`string`): Canonical resource id used by option mechanics and runtime feature resources.
- `Name` (`string`): Display name.
- `FeatureId` (`string?`): Optional owning feature id for sheet display.
- `Recharge` (`string?`): Recharge timing token (short-rest, long-rest, short-or-long-rest).
- `MaxByLevel` (`IReadOnlyDictionary<int, int>?`): Maximum resource points keyed by class level.

### Properties

#### `public string? FeatureId { get; init; }`

Optional owning feature id for sheet display.

#### `public string Id { get; init; }`

Canonical resource id used by option mechanics and runtime feature resources.

#### `public IReadOnlyDictionary<int, int>? MaxByLevel { get; init; }`

Maximum resource points keyed by class level.

#### `public string Name { get; init; }`

Display name.

#### `public string? Recharge { get; init; }`

Recharge timing token (short-rest, long-rest, short-or-long-rest).

## `CoinDenomination`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Standard SRD coin denomination.

### Values

#### `Cp = 0`

Copper pieces.

#### `Sp = 1`

Silver pieces.

#### `Ep = 2`

Electrum pieces.

#### `Gp = 3`

Gold pieces.

#### `Pp = 4`

Platinum pieces.

## `Components`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<Components>`

Spell components required to cast a spell.

### Constructors

#### `public Components(bool Verbal, bool Somatic, bool Material, string? MaterialDescription)`

Spell components required to cast a spell.

**Parameters:**

- `Verbal` (`bool`): Whether a verbal component is required.
- `Somatic` (`bool`): Whether a somatic component is required.
- `Material` (`bool`): Whether a material component is required.
- `MaterialDescription` (`string?`): Description of the material component, when applicable.

### Properties

#### `public bool Material { get; init; }`

Whether a material component is required.

#### `public string? MaterialDescription { get; init; }`

Description of the material component, when applicable.

#### `public bool Somatic { get; init; }`

Whether a somatic component is required.

#### `public bool Verbal { get; init; }`

Whether a verbal component is required.

## `Condition`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Standard SRD condition ids.

### Values

#### `Blinded = 0`

Blinded.

#### `Charmed = 1`

Charmed.

#### `Deafened = 2`

Deafened.

#### `Frightened = 3`

Frightened.

#### `Grappled = 4`

Grappled.

#### `Incapacitated = 5`

Incapacitated.

#### `Invisible = 6`

Invisible.

#### `Paralyzed = 7`

Paralyzed.

#### `Petrified = 8`

Petrified.

#### `Poisoned = 9`

Poisoned.

#### `Prone = 10`

Prone.

#### `Restrained = 11`

Restrained.

#### `Stunned = 12`

Stunned.

#### `Unconscious = 13`

Unconscious.

#### `Exhaustion1 = 14`

Exhaustion level 1.

#### `Exhaustion2 = 15`

Exhaustion level 2.

#### `Exhaustion3 = 16`

Exhaustion level 3.

#### `Exhaustion4 = 17`

Exhaustion level 4.

#### `Exhaustion5 = 18`

Exhaustion level 5.

#### `Exhaustion6 = 19`

Exhaustion level 6.

## `ConditionDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ConditionDefinition>`, `IEquatable<ContentDefinition>`

Structured condition definition content.

### Constructors

#### `public ConditionDefinition(string Id, string Name, string Description, ConditionMechanics Mechanics)`

Structured condition definition content.

**Parameters:**

- `Id` (`string`): Stable condition id.
- `Name` (`string`): Display name.
- `Description` (`string`): Rules text.
- `Mechanics` (`ConditionMechanics`): Structured condition mechanics.

### Properties

#### `public ConditionMechanics Mechanics { get; init; }`

Structured condition mechanics.

## `ConditionExpression`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ConditionExpression>`

Typed condition AST node evaluated deterministically against world/game/character state.

### Constructors

#### `public ConditionExpression(ConditionKind Kind, IReadOnlyList<ConditionExpression>? Children, ConditionExpression? Child, string? Key, string? TargetId, string? SecondaryId, string? Operator, bool? BoolValue, int? IntValue, string? StringValue)`

Typed condition AST node evaluated deterministically against world/game/character state.

### Properties

#### `public bool? BoolValue { get; init; }`

#### `public ConditionExpression? Child { get; init; }`

#### `public IReadOnlyList<ConditionExpression>? Children { get; init; }`

#### `public int? IntValue { get; init; }`

#### `public string? Key { get; init; }`

#### `public ConditionKind Kind { get; init; }`

#### `public string? Operator { get; init; }`

#### `public string? SecondaryId { get; init; }`

#### `public string? StringValue { get; init; }`

#### `public string? TargetId { get; init; }`

## `ConditionImmunities`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ConditionImmunities>`

Condition immunities for a monster.

### Constructors

#### `public ConditionImmunities(IReadOnlyList<Condition> Types)`

Condition immunities for a monster.

**Parameters:**

- `Types` (`IReadOnlyList<Condition>`): Immune conditions.

### Properties

#### `public IReadOnlyList<Condition> Types { get; init; }`

Immune conditions.

## `ConditionKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of node in a typed Condition AST.

### Values

#### `And = 0`

Logical conjunction of all child conditions.

#### `Or = 1`

Logical disjunction of child conditions.

#### `Not = 2`

Logical negation of a single child condition.

#### `Flag = 3`

Checks a declared boolean world-state flag.

#### `Counter = 4`

Compares a declared integer world-state counter.

#### `Variable = 5`

Compares a declared string/enum world-state variable.

#### `QuestStatus = 6`

Checks a quest's status (Available, Active, Completed, Failed, Expired).

#### `QuestStage = 7`

Checks whether a quest is currently on a specific stage.

#### `ObjectiveComplete = 8`

Checks whether a specific quest objective is complete.

#### `FactionReputation = 9`

Compares a faction's reputation score.

#### `NpcAttitude = 10`

Checks an NPC's attitude.

#### `ActorLevel = 11`

Compares the acting character's level.

#### `ActorClass = 12`

Checks the acting character's class id.

#### `ActorSpecies = 13`

Checks the acting character's species id.

#### `ActorSkillProficiency = 14`

Checks whether the acting character is proficient in a skill id.

#### `HasItem = 15`

Checks whether the acting character has an item id (optionally with count).

#### `KnowsSpell = 16`

Checks whether the acting character knows or has prepared a spell id.

#### `Discovery = 17`

Checks whether a discovery id has been marked.

#### `RegionState = 18`

Checks a region's current state.

#### `ClockElapsed = 19`

Compares elapsed game clock seconds.

## `ConditionMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ConditionMechanics>`

Structured mechanical effects of an SRD condition.

### Constructors

#### `public ConditionMechanics(bool Incapacitated, bool BreaksConcentration, bool SpeedZero, bool CannotSpeak, bool CannotSee, bool CannotHear, bool DisadvantageOnInitiative, AdvantageState AttacksFrom, AdvantageState AttacksAgainst, IReadOnlyList<Ability>? AutoFailSaves, IReadOnlyList<Ability>? SaveDisadvantage, IReadOnlyList<Ability>? CheckDisadvantage, IReadOnlyList<Ability>? CheckAdvantage, bool AutoCritWithin5Feet, bool ResistanceToAllDamage, bool PoisonImmunity, bool CannotAttackCharmer, bool CannotMoveCloserToSource, bool ConsideredHeavilyObscuredForHiding, bool CrawlOnly, bool DropsHeldItems, bool Prone, int SpeedPenaltyFeet, int D20TestPenaltyPerLevel, int SpeedPenaltyFeetPerLevel, bool CumulativeLevels, bool DiesAtMaxLevel)`

Structured mechanical effects of an SRD condition.

**Parameters:**

- `Incapacitated` (`bool`): Whether the creature cannot take actions or reactions.
- `BreaksConcentration` (`bool`): Whether the condition ends concentration.
- `SpeedZero` (`bool`): Whether the creature's speed becomes 0.
- `CannotSpeak` (`bool`): Whether the creature cannot speak.
- `CannotSee` (`bool`): Whether the creature cannot see.
- `CannotHear` (`bool`): Whether the creature cannot hear.
- `DisadvantageOnInitiative` (`bool`): Whether initiative rolls have disadvantage.
- `AttacksFrom` (`AdvantageState`): Advantage state for attacks made by the creature.
- `AttacksAgainst` (`AdvantageState`): Advantage state for attacks made against the creature.
- `AutoFailSaves` (`IReadOnlyList<Ability>?`): Abilities whose saving throws automatically fail.
- `SaveDisadvantage` (`IReadOnlyList<Ability>?`): Abilities whose saving throws have disadvantage.
- `CheckDisadvantage` (`IReadOnlyList<Ability>?`): Abilities whose ability checks have disadvantage.
- `CheckAdvantage` (`IReadOnlyList<Ability>?`): Abilities whose ability checks have advantage.
- `AutoCritWithin5Feet` (`bool`): Whether hits within 5 feet are automatic critical hits.
- `ResistanceToAllDamage` (`bool`): Whether the creature has resistance to all damage.
- `PoisonImmunity` (`bool`): Whether the creature is immune to poison.
- `CannotAttackCharmer` (`bool`): Whether the creature cannot attack the source that charmed it.
- `CannotMoveCloserToSource` (`bool`): Whether the creature cannot willingly move closer to the source.
- `ConsideredHeavilyObscuredForHiding` (`bool`): Whether the creature is heavily obscured for hiding.
- `CrawlOnly` (`bool`): Whether the creature can only crawl.
- `DropsHeldItems` (`bool`): Whether the condition causes held items to drop.
- `Prone` (`bool`): Whether the creature is prone.
- `SpeedPenaltyFeet` (`int`): Flat speed penalty in feet.
- `D20TestPenaltyPerLevel` (`int`): D20 Test penalty per exhaustion level.
- `SpeedPenaltyFeetPerLevel` (`int`): Speed penalty in feet per exhaustion level.
- `CumulativeLevels` (`bool`): Whether exhaustion levels accumulate.
- `DiesAtMaxLevel` (`bool`): Whether reaching maximum exhaustion kills the creature.

### Properties

#### `public AdvantageState AttacksAgainst { get; init; }`

Advantage state for attacks made against the creature.

#### `public AdvantageState AttacksFrom { get; init; }`

Advantage state for attacks made by the creature.

#### `public bool AutoCritWithin5Feet { get; init; }`

Whether hits within 5 feet are automatic critical hits.

#### `public IReadOnlyList<Ability>? AutoFailSaves { get; init; }`

Abilities whose saving throws automatically fail.

#### `public bool BreaksConcentration { get; init; }`

Whether the condition ends concentration.

#### `public bool CannotAttackCharmer { get; init; }`

Whether the creature cannot attack the source that charmed it.

#### `public bool CannotHear { get; init; }`

Whether the creature cannot hear.

#### `public bool CannotMoveCloserToSource { get; init; }`

Whether the creature cannot willingly move closer to the source.

#### `public bool CannotSee { get; init; }`

Whether the creature cannot see.

#### `public bool CannotSpeak { get; init; }`

Whether the creature cannot speak.

#### `public IReadOnlyList<Ability>? CheckAdvantage { get; init; }`

Abilities whose ability checks have advantage.

#### `public IReadOnlyList<Ability>? CheckDisadvantage { get; init; }`

Abilities whose ability checks have disadvantage.

#### `public bool ConsideredHeavilyObscuredForHiding { get; init; }`

Whether the creature is heavily obscured for hiding.

#### `public bool CrawlOnly { get; init; }`

Whether the creature can only crawl.

#### `public bool CumulativeLevels { get; init; }`

Whether exhaustion levels accumulate.

#### `public int D20TestPenaltyPerLevel { get; init; }`

D20 Test penalty per exhaustion level.

#### `public bool DiesAtMaxLevel { get; init; }`

Whether reaching maximum exhaustion kills the creature.

#### `public bool DisadvantageOnInitiative { get; init; }`

Whether initiative rolls have disadvantage.

#### `public bool DropsHeldItems { get; init; }`

Whether the condition causes held items to drop.

#### `public bool Incapacitated { get; init; }`

Whether the creature cannot take actions or reactions.

#### `public bool PoisonImmunity { get; init; }`

Whether the creature is immune to poison.

#### `public bool Prone { get; init; }`

Whether the creature is prone.

#### `public bool ResistanceToAllDamage { get; init; }`

Whether the creature has resistance to all damage.

#### `public IReadOnlyList<Ability>? SaveDisadvantage { get; init; }`

Abilities whose saving throws have disadvantage.

#### `public int SpeedPenaltyFeet { get; init; }`

Flat speed penalty in feet.

#### `public int SpeedPenaltyFeetPerLevel { get; init; }`

Speed penalty in feet per exhaustion level.

#### `public bool SpeedZero { get; init; }`

Whether the creature's speed becomes 0.

## `ContentDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public abstract record`
- **Implements:** `IEquatable<ContentDefinition>`

Base class for all content definitions

### Properties

#### `public string Description { get; init; }`

#### `public string Id { get; init; }`

#### `public string Name { get; init; }`

## `ContentLoadOrder`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ContentLoadOrder>`

Ordered 3-tier load order: Base Rules -> Selected Campaign -> ordered Mods.

### Constructors

#### `public ContentLoadOrder(string BasePackId, string? CampaignPackId, IReadOnlyList<string> ModPackIds)`

Ordered 3-tier load order: Base Rules -> Selected Campaign -> ordered Mods.

### Properties

#### `public string BasePackId { get; init; }`

#### `public string? CampaignPackId { get; init; }`

#### `public IReadOnlyList<string> ModPackIds { get; init; }`

## `ContentPackLoader`

- **Assembly:** `Engine.Core`
- **Kind:** `public static class`

Discovers, validates, and composes unified Content Packs (Base Rules -> Campaign -> ordered Mods) from loose JSON directories and .3drpgpack ZIP archives (raw JSON or compiled MessagePack).

### Methods

#### `public static ModCompatibilityResult CheckModCompatibility(PackDescriptor mod, PackDescriptor? campaign, IReadOnlyDictionary<string, PackDescriptor>? knownPacks)`

Checks whether a Mod pack is compatible with a given Campaign or Generator Pack, evaluating explicit `compatibleWorldModes`, `targetCampaignIds`, and direct/transitive campaign dependencies.

**Parameters:**

- `mod` (`PackDescriptor`): Mod pack descriptor to evaluate.
- `campaign` (`PackDescriptor?`): Optional target campaign or generator pack descriptor.
- `knownPacks` (`IReadOnlyDictionary<string, PackDescriptor>?`): Optional lookup of known packs used to inspect transitive dependencies.

**Returns:** Compatibility result indicating whether the mod can load with the campaign.

#### `public static PackCompositionResult Compose(IReadOnlyList<PackDescriptor> orderedPacks, bool validateDomainRules, string engineVersion)`

Composes an ordered list of Content Packs (Base -> optional Campaign -> ordered Mods) into an immutable GameContent. Last-loaded pack wins on ID collisions (emitting a non-blocking PackConflictWarning).

**Parameters:**

- `orderedPacks` (`IReadOnlyList<PackDescriptor>`): Ordered pack descriptors (Base first, optional Campaign second, then Mods).
- `validateDomainRules` (`bool`): Whether to run domain cross-reference validators on the composed content.
- `engineVersion` (`string`): Engine SemVer string used for minEngineVersion checks.

**Returns:** Composition result containing effective GameContent, warnings, and errors.

#### `public static string ComputeLoadOrderFingerprint(IReadOnlyList<PackDescriptor> orderedPacks)`

Computes a deterministic SHA-256 fingerprint for an ordered list of packs.

**Parameters:**

- `orderedPacks` (`IReadOnlyList<PackDescriptor>`): Ordered pack descriptors.

**Returns:** Lowercase hex SHA-256 fingerprint.

#### `public static byte[] CreateArchiveBytes(IReadOnlyDictionary<string, byte[]> entries)`

Creates a deterministic .3drpgpack ZIP archive in memory from explicit entry name/content pairs. Entries are written in ordinal filename order with fixed ZIP timestamps so identical inputs yield identical bytes.

**Parameters:**

- `entries` (`IReadOnlyDictionary<string, byte[]>`): Pack archive entries keyed by archive-relative path (pack.json at root).

**Returns:** Deterministic ZIP archive bytes.

#### `public static void CreateArchiveFromDirectory(string packDirectory, string outputArchivePath, string? compiledDirectory)`

Creates a .3drpgpack ZIP archive from a loose pack directory, optionally including compiled MessagePack outputs.

**Parameters:**

- `packDirectory` (`string`): Source loose pack directory containing pack.json.
- `outputArchivePath` (`string`): Destination .3drpgpack file path.
- `compiledDirectory` (`string?`): Optional directory containing compiled .msgpack outputs.

#### `public static IReadOnlyList<PackDescriptor> DiscoverBuiltInPacks(string contentRoot, bool preferCompiledArchives)`

Discovers built-in packs under a standard Content root (Base/, Campaigns/, Mods/) or a compiled-only deployment (`Content/Compiled/*.3drpgpack`, or a directory containing only `*.3drpgpack` archives).

**Parameters:**

- `contentRoot` (`string`): Path to Content root (or a compiled-only Content/Compiled directory).
- `preferCompiledArchives` (`bool`): When true, a fresh compiled archive under `Compiled/<packId>.3drpgpack` is preferred over its loose source directory, and compiled-only archives are discovered when loose source packs are absent. ContentPipeline passes false so it always validates and compiles the loose source packs.

**Returns:** List of built-in pack descriptors.

#### `public static IReadOnlyList<PackDescriptor> DiscoverPacksInDirectory(string directory, bool isBuiltIn)`

Discovers all loose directories (containing pack.json) and .3drpgpack archives directly inside a folder.

**Parameters:**

- `directory` (`string`): Directory to scan.
- `isBuiltIn` (`bool`): Whether discovered packs are built-in.

**Returns:** List of discovered pack descriptors.

#### `public static PackDescriptor ReadDescriptor(string sourcePath, bool isBuiltIn)`

Reads a lightweight PackDescriptor from either a directory or a .3drpgpack archive.

**Parameters:**

- `sourcePath` (`string`): Path to pack directory or .3drpgpack archive.
- `isBuiltIn` (`bool`): Whether this pack ships with the engine.

**Returns:** Pack descriptor.

#### `public static IReadOnlyList<PackValidationError> ValidateArchiveSafety(string archivePath, long maxBytes)`

Validates that a .3drpgpack archive is within size limits, has no path-traversal entries, and contains a valid pack.json.

**Parameters:**

- `archivePath` (`string`): Path to the .3drpgpack archive.
- `maxBytes` (`long`): Maximum allowed compressed archive size in bytes.

**Returns:** List of validation errors (empty when safe).

#### `public static void WriteArchive(string outputArchivePath, IReadOnlyDictionary<string, byte[]> entries)`

Writes a deterministic .3drpgpack ZIP archive to disk from explicit entry name/content pairs.

**Parameters:**

- `outputArchivePath` (`string`): Destination .3drpgpack file path.
- `entries` (`IReadOnlyDictionary<string, byte[]>`): Pack archive entries keyed by archive-relative path (pack.json at root).

### Fields

#### `public static readonly string[] AllContentTypes`

Canonical list of all 37 content-type directories supported in a Content Pack.

#### `public const string ArchiveExtension = ".3drpgpack"`

Standard file extension for packaged Content Packs.

#### `public const long DefaultMaxArchiveBytes = 67108864`

Default maximum allowed .3drpgpack archive size for import (64 MiB).

## `ContentPackManifest`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ContentPackManifest>`

Manifest (pack.json) describing a Base Rules, Campaign, or Mod Content Pack.

### Constructors

#### `public ContentPackManifest(string Id, string Name, string Description, PackKind Kind, string Version, string? MinEngineVersion, IReadOnlyList<PackDependency>? Dependencies, string? ContentHash, string? Author, string? Homepage, string? UpdateUrl, string? Changelog, IReadOnlyDictionary<string, IReadOnlyList<string>>? Removals, CampaignMetadata? Campaign, ModMetadata? Mod)`

Manifest (pack.json) describing a Base Rules, Campaign, or Mod Content Pack.

### Properties

#### `public string? Author { get; init; }`

#### `public CampaignMetadata? Campaign { get; init; }`

#### `public string? Changelog { get; init; }`

#### `public string? ContentHash { get; init; }`

#### `public IReadOnlyList<PackDependency>? Dependencies { get; init; }`

#### `public string Description { get; init; }`

#### `public string? Homepage { get; init; }`

#### `public string Id { get; init; }`

#### `public PackKind Kind { get; init; }`

#### `public string? MinEngineVersion { get; init; }`

#### `public ModMetadata? Mod { get; init; }`

#### `public string Name { get; init; }`

#### `public IReadOnlyDictionary<string, IReadOnlyList<string>>? Removals { get; init; }`

#### `public string? UpdateUrl { get; init; }`

#### `public string Version { get; init; }`

## `ContrabandLegality`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Contraband legality classification for items or tags.

### Values

#### `Banned = 0`

Possession is unconditionally banned.

#### `PermitRequired = 1`

Possession requires satisfying the permit condition.

#### `Taxed = 2`

Possession is legal when taxed/declared, illegal if smuggled.

#### `StolenOnly = 3`

Flagged only when bearing a stolen ownership marker.

## `ContrabandRuleDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ContrabandRuleDefinition>`

Contraband and stolen-item inspection rule within a jurisdiction.

### Constructors

#### `public ContrabandRuleDefinition(string Id, string Name, ContrabandLegality Legality, string CrimeId, IReadOnlyList<string>? ItemIds, IReadOnlyList<string>? ItemTags, ConditionExpression? PermitCondition, int FenceMarkupPercent, bool ConfiscateOnInspection)`

Contraband and stolen-item inspection rule within a jurisdiction.

### Properties

#### `public bool ConfiscateOnInspection { get; init; }`

#### `public string CrimeId { get; init; }`

#### `public int FenceMarkupPercent { get; init; }`

#### `public string Id { get; init; }`

#### `public IReadOnlyList<string>? ItemIds { get; init; }`

#### `public IReadOnlyList<string>? ItemTags { get; init; }`

#### `public ContrabandLegality Legality { get; init; }`

#### `public string Name { get; init; }`

#### `public ConditionExpression? PermitCondition { get; init; }`

## `CoreProtectedContent`

- **Assembly:** `Engine.Core`
- **Kind:** `public static class`

Core SRD primitive IDs that engine rules reference directly and packs cannot remove/tombstone.

### Methods

#### `public static bool IsRemovalProtected(string contentType, string recordId)`

Checks whether removing the given record ID in the given content type is prohibited.

**Parameters:**

- `contentType` (`string`): Content type directory name (e.g., Skills, Conditions).
- `recordId` (`string`): Record identifier.

**Returns:** True when the record is protected from removal.

### Fields

#### `public const string CurrentEngineVersion = "1.0.0"`

Current engine SemVer string used for minEngineVersion checks.

#### `public const string DefaultBasePackId = "base-srd"`

Default built-in Base Rules pack id.

#### `public const string DefaultCampaignId = "endless-frontier"`

Default main-game campaign id (procedural Endless Frontier).

#### `public const string DefaultProceduralCampaignId = "endless-frontier"`

Default built-in procedural roguelike campaign id.

#### `public static readonly IReadOnlySet<string> ProtectedConditionIds`

The 15 built-in SRD condition IDs protected from removal.

#### `public static readonly IReadOnlySet<string> ProtectedSkillIds`

The 18 built-in SRD skill IDs protected from removal.

#### `public const string TutorialCampaignId = "watchtower-frontier"`

Default built-in authored tutorial campaign id.

## `CraftingFailurePolicy`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Policy applied when a crafting check or commission fails.

### Values

#### `LoseMaterials = 0`

Raw materials are consumed on failure.

#### `RetryAllowed = 1`

Player may retry without losing materials.

#### `PartialRefund = 2`

Partial refund of fee/materials.

#### `DelayOnly = 3`

Crafting takes additional time but succeeds.

## `CraftingRecipeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<CraftingRecipeDefinition>`

Structured definition for downtime crafting, repairs, and merchant special orders/commissions.

### Constructors

#### `public CraftingRecipeDefinition(string Id, string Name, string Description, CraftingRecipeKind RecipeKind, string OutputItemId, int OutputQuantity, int RawMaterialCostCopper, string? NameKey, string? DescriptionKey, int SchemaVersion, string? OutputSpellId, int? OutputCharges, IReadOnlyList<RecipeIngredientDefinition>? Ingredients, IReadOnlyList<string>? RequiredToolItemIds, string? RequiredSkillId, int? CheckDc, int? MinCasterLevel, string? RequiredSpellId, int CommissionFeeCopper, double DepositFraction, double CancellationRefundFraction, double CraftingDays, double CraftingHours, bool AllowPlayerCrafting, bool AllowMerchantCommission, SettlementSize? MinSettlementSize, CraftingFailurePolicy FailurePolicy, ConditionExpression? AvailabilityCondition, IReadOnlyList<EffectAction>? OnCompleteEffects, IReadOnlyList<string>? Tags, IReadOnlyList<RecipeMigrationDefinition>? Migrations)`

Structured definition for downtime crafting, repairs, and merchant special orders/commissions.

### Properties

#### `public bool AllowMerchantCommission { get; init; }`

#### `public bool AllowPlayerCrafting { get; init; }`

#### `public ConditionExpression? AvailabilityCondition { get; init; }`

#### `public double CancellationRefundFraction { get; init; }`

#### `public int? CheckDc { get; init; }`

#### `public int CommissionFeeCopper { get; init; }`

#### `public double CraftingDays { get; init; }`

#### `public double CraftingHours { get; init; }`

#### `public double DepositFraction { get; init; }`

#### `public string? DescriptionKey { get; init; }`

#### `public CraftingFailurePolicy FailurePolicy { get; init; }`

#### `public IReadOnlyList<RecipeIngredientDefinition>? Ingredients { get; init; }`

#### `public IReadOnlyList<RecipeMigrationDefinition>? Migrations { get; init; }`

#### `public int? MinCasterLevel { get; init; }`

#### `public SettlementSize? MinSettlementSize { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public IReadOnlyList<EffectAction>? OnCompleteEffects { get; init; }`

#### `public int? OutputCharges { get; init; }`

#### `public string OutputItemId { get; init; }`

#### `public int OutputQuantity { get; init; }`

#### `public string? OutputSpellId { get; init; }`

#### `public int RawMaterialCostCopper { get; init; }`

#### `public CraftingRecipeKind RecipeKind { get; init; }`

#### `public string? RequiredSkillId { get; init; }`

#### `public string? RequiredSpellId { get; init; }`

#### `public IReadOnlyList<string>? RequiredToolItemIds { get; init; }`

#### `public int SchemaVersion { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

## `CraftingRecipeKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of crafting recipe or special order.

### Values

#### `NonmagicalCrafting = 0`

SRD nonmagical equipment crafting.

#### `PotionBrewing = 1`

Potion brewing (e.g., Herbalism Kit).

#### `ScrollScribing = 2`

Spell scroll scribing.

#### `MagicItemCrafting = 3`

Magic item crafting.

#### `SpecialOrder = 4`

Merchant special order.

#### `Commission = 5`

Artisan commission.

#### `Repair = 6`

Item repair recipe.

#### `Custom = 7`

Custom mod recipe.

## `CreatureType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Creature type for monsters and species.

### Values

#### `Aberration = 0`

Aberration.

#### `Beast = 1`

Beast.

#### `Celestial = 2`

Celestial.

#### `Construct = 3`

Construct.

#### `Dragon = 4`

Dragon.

#### `Elemental = 5`

Elemental.

#### `Fey = 6`

Fey.

#### `Fiend = 7`

Fiend.

#### `Giant = 8`

Giant.

#### `Humanoid = 9`

Humanoid.

#### `Monstrosity = 10`

Monstrosity.

#### `Ooze = 11`

Ooze.

#### `Plant = 12`

Plant.

#### `Undead = 13`

Undead.

## `CrimeAggravatorDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CrimeAggravatorDefinition>`

Aggravating factor that escalates a crime's bounty, heat, or severity.

### Constructors

#### `public CrimeAggravatorDefinition(string Id, string Name, string Description, ConditionExpression? Condition, double BountyMultiplier, int HeatBonus, int SeveritySteps)`

Aggravating factor that escalates a crime's bounty, heat, or severity.

### Properties

#### `public double BountyMultiplier { get; init; }`

#### `public ConditionExpression? Condition { get; init; }`

#### `public string Description { get; init; }`

#### `public int HeatBonus { get; init; }`

#### `public string Id { get; init; }`

#### `public string Name { get; init; }`

#### `public int SeveritySteps { get; init; }`

## `CrimeCategory`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Category of a data-driven crime definition.

### Values

#### `Theft = 0`

Unauthorized taking of owned property.

#### `Pickpocket = 1`

Stealing from a creature's person.

#### `Burglary = 2`

Breaking and entering a secured structure or container.

#### `Trespass = 3`

Unauthorized presence in a restricted or private zone.

#### `Assault = 4`

Unlawful nonlethal or harmful physical attack.

#### `AttemptedMurder = 5`

Lethal-intent attack that fails to kill the victim.

#### `Murder = 6`

Unlawful killing of a protected creature.

#### `Vandalism = 7`

Intentional destruction or defacement of property.

#### `Smuggling = 8`

Clandestine transport or trade of banned or untaxed goods.

#### `Contraband = 9`

Possession of illegal or restricted items.

#### `Fraud = 10`

Deceptive financial or contractual misconduct.

#### `Impersonation = 11`

Posing as an authority figure or another identity.

#### `Poaching = 12`

Unlawful hunting or harvesting in protected lands.

#### `DisturbingPeace = 13`

Public disorder, brawling, or alarm-raising misconduct.

#### `Bribery = 14`

Offering illicit payment to subvert an official.

#### `Jailbreak = 15`

Escaping lawful detention or prison.

#### `AidingEscape = 16`

Assisting a prisoner in escaping lawful custody.

#### `ResistingArrest = 17`

Fleeing or fighting lawful detention.

#### `FalseAccusation = 18`

Planting evidence or fabricating a criminal charge.

#### `Custom = 19`

Custom mod-defined crime category.

## `CrimeDecayPolicyDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CrimeDecayPolicyDefinition>`

Heat, bounty, witness memory, and cold-case decay/forgiveness policy.

### Constructors

#### `public CrimeDecayPolicyDefinition(int HeatDecayPerDay, double OutOfRegionDecayMultiplier, int BountyDecayPerDayCopper, int WitnessMemoryFadeDays, int ColdCaseDays, int MinDaysBeforeDecay, bool ClearOnSentenceServed, bool ClearOnFinePaid, bool AllowBribeClearance, double BribeMultiplier)`

Heat, bounty, witness memory, and cold-case decay/forgiveness policy.

### Properties

#### `public bool AllowBribeClearance { get; init; }`

#### `public int BountyDecayPerDayCopper { get; init; }`

#### `public double BribeMultiplier { get; init; }`

#### `public bool ClearOnFinePaid { get; init; }`

#### `public bool ClearOnSentenceServed { get; init; }`

#### `public int ColdCaseDays { get; init; }`

#### `public int HeatDecayPerDay { get; init; }`

#### `public int MinDaysBeforeDecay { get; init; }`

#### `public double OutOfRegionDecayMultiplier { get; init; }`

#### `public int WitnessMemoryFadeDays { get; init; }`

## `CrimeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<CrimeDefinition>`

Complete structured definition of a crime.

### Constructors

#### `public CrimeDefinition(string Id, string Name, string Description, CrimeCategory Category, CrimeSeverity Severity, int BaseBountyCopper, int BaseHeat, CrimeReportingPriority ReportingPriority, CrimeVictimScope VictimScope, CrimePenaltyDefinition DefaultPenalties, string? NameKey, string? DescriptionKey, int BaseReputationPenalty, int BaseJailHours, bool RequiresWitness, int MinWitnessCount, int MinEvidenceWeight, bool CanBeDiscoveredLater, string? NonlethalAlternativeCrimeId, IReadOnlyList<CrimeAggravatorDefinition>? Aggravators, IReadOnlyList<CrimeJustificationDefinition>? Justifications, CrimeRepeatPolicyDefinition? RepeatOffense, CrimeStoryHooksDefinition? Hooks, IReadOnlyList<string>? Tags, int Version, IReadOnlyList<CrimeMigrationDefinition>? Migrations)`

Complete structured definition of a crime.

### Properties

#### `public IReadOnlyList<CrimeAggravatorDefinition>? Aggravators { get; init; }`

#### `public int BaseBountyCopper { get; init; }`

#### `public int BaseHeat { get; init; }`

#### `public int BaseJailHours { get; init; }`

#### `public int BaseReputationPenalty { get; init; }`

#### `public bool CanBeDiscoveredLater { get; init; }`

#### `public CrimeCategory Category { get; init; }`

#### `public CrimePenaltyDefinition DefaultPenalties { get; init; }`

#### `public string? DescriptionKey { get; init; }`

#### `public CrimeStoryHooksDefinition? Hooks { get; init; }`

#### `public IReadOnlyList<CrimeJustificationDefinition>? Justifications { get; init; }`

#### `public IReadOnlyList<CrimeMigrationDefinition>? Migrations { get; init; }`

#### `public int MinEvidenceWeight { get; init; }`

#### `public int MinWitnessCount { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public string? NonlethalAlternativeCrimeId { get; init; }`

#### `public CrimeRepeatPolicyDefinition? RepeatOffense { get; init; }`

#### `public CrimeReportingPriority ReportingPriority { get; init; }`

#### `public bool RequiresWitness { get; init; }`

#### `public CrimeSeverity Severity { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public int Version { get; init; }`

#### `public CrimeVictimScope VictimScope { get; init; }`

## `CrimeJustificationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CrimeJustificationDefinition>`

Justification or mitigating factor for an apparent crime.

### Constructors

#### `public CrimeJustificationDefinition(string Id, string Name, string Description, CrimeJustificationKind Kind, ConditionExpression? Condition, bool NegatesCrime, int SeverityReductionSteps, double BountyMultiplier)`

Justification or mitigating factor for an apparent crime.

### Properties

#### `public double BountyMultiplier { get; init; }`

#### `public ConditionExpression? Condition { get; init; }`

#### `public string Description { get; init; }`

#### `public string Id { get; init; }`

#### `public CrimeJustificationKind Kind { get; init; }`

#### `public string Name { get; init; }`

#### `public bool NegatesCrime { get; init; }`

#### `public int SeverityReductionSteps { get; init; }`

## `CrimeJustificationKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Legal or mitigating justification kind for an apparent offense.

### Values

#### `SelfDefense = 0`

Acted in defense against an unlawful attack.

#### `DefenseOfOthers = 1`

Acted to protect another threatened creature.

#### `LawfulAuthority = 2`

Acted under lawful warrant, rank, or deputized authority.

#### `OwnerConsent = 3`

Acted with the property owner's explicit consent.

#### `Accidental = 4`

Unintended or accidental harm without criminal intent.

#### `MindControl = 5`

Compelled by charm, domination, or magical coercion.

#### `Custom = 6`

Custom mod-defined justification.

## `CrimeMigrationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CrimeMigrationDefinition>`

Save migration record for renamed crime identifiers.

### Constructors

#### `public CrimeMigrationDefinition(int FromVersion, int ToVersion, IReadOnlyDictionary<string, string>? CrimeIdRemaps)`

Save migration record for renamed crime identifiers.

### Properties

#### `public IReadOnlyDictionary<string, string>? CrimeIdRemaps { get; init; }`

#### `public int FromVersion { get; init; }`

#### `public int ToVersion { get; init; }`

## `CrimePenaltyDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CrimePenaltyDefinition>`

Default sentencing and penalty parameters for a crime.

### Constructors

#### `public CrimePenaltyDefinition(int FineCopper, int JailHours, double RestitutionMultiplier, int CommunityServiceHours, bool ConfiscateStolenItems, bool ConfiscateContraband, int ExileDays, int ReputationPenalty, IReadOnlyList<EffectAction>? OnConvictionEffects)`

Default sentencing and penalty parameters for a crime.

### Properties

#### `public int CommunityServiceHours { get; init; }`

#### `public bool ConfiscateContraband { get; init; }`

#### `public bool ConfiscateStolenItems { get; init; }`

#### `public int ExileDays { get; init; }`

#### `public int FineCopper { get; init; }`

#### `public int JailHours { get; init; }`

#### `public IReadOnlyList<EffectAction>? OnConvictionEffects { get; init; }`

#### `public int ReputationPenalty { get; init; }`

#### `public double RestitutionMultiplier { get; init; }`

## `CrimePolicyRule`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CrimePolicyRule>`

Per-category/severity legal policy override applied when synthesizing a jurisdiction's legal code.

### Constructors

#### `public CrimePolicyRule(CrimeCategory? Category, CrimeSeverity? Severity, LawEnforcementStatus LegalStatus, double? BountyMultiplier, double? HeatMultiplier, double? JailHoursMultiplier, bool? AllowBail, double? BailMultiplier, bool? RequiresTrial)`

Per-category/severity legal policy override applied when synthesizing a jurisdiction's legal code.

**Parameters:**

- `Category` (`CrimeCategory?`): Optional crime category filter.
- `Severity` (`CrimeSeverity?`): Optional crime severity filter.
- `LegalStatus` (`LawEnforcementStatus`): Enforcement status assigned to matching crimes.
- `BountyMultiplier` (`double?`): Optional multiplier applied to the crime's base bounty.
- `HeatMultiplier` (`double?`): Optional multiplier applied to the crime's base heat.
- `JailHoursMultiplier` (`double?`): Optional multiplier applied to the crime's base jail hours.
- `AllowBail` (`bool?`): Optional bail availability override.
- `BailMultiplier` (`double?`): Optional bail multiplier override.
- `RequiresTrial` (`bool?`): Optional trial requirement override.

### Properties

#### `public bool? AllowBail { get; init; }`

Optional bail availability override.

#### `public double? BailMultiplier { get; init; }`

Optional bail multiplier override.

#### `public double? BountyMultiplier { get; init; }`

Optional multiplier applied to the crime's base bounty.

#### `public CrimeCategory? Category { get; init; }`

Optional crime category filter.

#### `public double? HeatMultiplier { get; init; }`

Optional multiplier applied to the crime's base heat.

#### `public double? JailHoursMultiplier { get; init; }`

Optional multiplier applied to the crime's base jail hours.

#### `public LawEnforcementStatus LegalStatus { get; init; }`

Enforcement status assigned to matching crimes.

#### `public bool? RequiresTrial { get; init; }`

Optional trial requirement override.

#### `public CrimeSeverity? Severity { get; init; }`

Optional crime severity filter.

## `CrimeRepeatPolicyDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CrimeRepeatPolicyDefinition>`

Repeat-offender escalation rules for a crime.

### Constructors

#### `public CrimeRepeatPolicyDefinition(int LookbackDays, int MaxStacks, int BountyEscalationPercentPerStack, int HeatBonusPerStack, int? SeverityEscalationAfterStacks)`

Repeat-offender escalation rules for a crime.

### Properties

#### `public int BountyEscalationPercentPerStack { get; init; }`

#### `public int HeatBonusPerStack { get; init; }`

#### `public int LookbackDays { get; init; }`

#### `public int MaxStacks { get; init; }`

#### `public int? SeverityEscalationAfterStacks { get; init; }`

## `CrimeReportingPriority`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Priority with which witnesses and guards report a crime.

### Values

#### `Low = 0`

Reported casually or only when convenient.

#### `Normal = 1`

Reported to the nearest authority within normal delay.

#### `High = 2`

Actively reported with urgency and shout alarms.

#### `Emergency = 3`

Immediate alarm and emergency backup escalation.

## `CrimeSeverity`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Severity tier of a crime.

### Values

#### `Infraction = 0`

Minor violation typically resolved by warning or small fine.

#### `Misdemeanor = 1`

Moderate offense carrying fines, restitution, or short detention.

#### `Felony = 2`

Serious offense carrying high bounty, jail time, or formal trial.

#### `Capital = 3`

Gravest offense carrying extreme bounty, exile, or capital sentencing.

## `CrimeStoryHooksDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CrimeStoryHooksDefinition>`

Dialogue, quest, and localization notice hooks for a crime.

### Constructors

#### `public CrimeStoryHooksDefinition(string? DialogueId, string? QuestId, string? NoticeKey)`

Dialogue, quest, and localization notice hooks for a crime.

### Properties

#### `public string? DialogueId { get; init; }`

#### `public string? NoticeKey { get; init; }`

#### `public string? QuestId { get; init; }`

## `CrimeVictimScope`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Victim or ownership scope to which a crime applies.

### Values

#### `Any = 0`

Applies regardless of victim classification.

#### `Citizen = 1`

Applies to citizens and residents.

#### `Authority = 2`

Applies specifically to guards, magistrates, or officials.

#### `FactionMember = 3`

Applies to members of the controlling faction.

#### `PropertyOwner = 4`

Applies to the legal owner of an item or container.

#### `PublicProperty = 5`

Applies to civic or public property.

#### `RestrictedZone = 6`

Applies inside a designated restricted zone.

## `DamageEffect`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<DamageEffect>`

Structured damage effect payload used by legacy spell effects.

### Constructors

#### `public DamageEffect(DiceExpression DamageDice, DamageType DamageType, SavingThrowInfo? Save)`

Structured damage effect payload used by legacy spell effects.

**Parameters:**

- `DamageDice` (`DiceExpression`): Damage dice expression.
- `DamageType` (`DamageType`): Damage type dealt.
- `Save` (`SavingThrowInfo?`): Optional saving throw configuration.

### Properties

#### `public DiceExpression DamageDice { get; init; }`

Damage dice expression.

#### `public DamageType DamageType { get; init; }`

Damage type dealt.

#### `public SavingThrowInfo? Save { get; init; }`

Optional saving throw configuration.

## `DamageImmunities`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<DamageImmunities>`

Damage immunities for a monster.

### Constructors

#### `public DamageImmunities(IReadOnlyList<DamageType> Types)`

Damage immunities for a monster.

**Parameters:**

- `Types` (`IReadOnlyList<DamageType>`): Immune damage types.

### Properties

#### `public IReadOnlyList<DamageType> Types { get; init; }`

Immune damage types.

## `DamageResistances`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<DamageResistances>`

Damage resistances for a monster.

### Constructors

#### `public DamageResistances(IReadOnlyList<DamageType> Types)`

Damage resistances for a monster.

**Parameters:**

- `Types` (`IReadOnlyList<DamageType>`): Resisted damage types.

### Properties

#### `public IReadOnlyList<DamageType> Types { get; init; }`

Resisted damage types.

## `DamageType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Damage type dealt or resisted.

### Values

#### `Acid = 0`

Corrosive acid damage.

#### `Bludgeoning = 1`

Blunt force damage.

#### `Cold = 2`

Freezing cold damage.

#### `Fire = 3`

Burning fire damage.

#### `Force = 4`

Pure magical force damage.

#### `Lightning = 5`

Electrical lightning damage.

#### `Necrotic = 6`

Life-draining necrotic damage.

#### `Piercing = 7`

Puncturing piercing damage.

#### `Poison = 8`

Toxic poison damage.

#### `Psychic = 9`

Psychic mental damage.

#### `Radiant = 10`

Divine radiant damage.

#### `Slashing = 11`

Cutting slashing damage.

#### `Thunder = 12`

Thunderous sonic damage.

## `DialogueArchetypeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<DialogueArchetypeDefinition>`

Reusable procedural dialogue archetype selected for a generated NPC and instantiated into a standard `DialogueDefinition` with tokens resolved by `PopulaceGenerator`.

### Constructors

#### `public DialogueArchetypeDefinition(string Id, string Name, string Description, string EntryNodeId, IReadOnlyList<DialogueNodeDefinition> Nodes, int Weight, IReadOnlyList<string>? Tags, IReadOnlyList<string>? ThemeTags, IReadOnlyList<string>? AnyBiomeIds, IReadOnlyList<int>? EligibleSettlementTiers, IReadOnlyList<NpcTemplateRole>? EligibleNpcRoles, IReadOnlyList<FactionCategory>? EligibleFactionCategories, IReadOnlyList<FactionCategory>? ExcludedFactionCategories, IReadOnlyList<string>? EligibleFactionTags, bool RequiresQuestTemplate, IReadOnlyList<QuestTemplateCategory>? EligibleQuestTemplateCategories, IReadOnlyList<string>? EligibleQuestTemplateIds, int SchemaVersion, IReadOnlyList<EffectAction>? OnEnterEffects, IReadOnlyList<EffectAction>? OnExitEffects, ConditionExpression? EntryConditions, bool IsFallback, int Version)`

Reusable procedural dialogue archetype selected for a generated NPC and instantiated into a standard `DialogueDefinition` with tokens resolved by `PopulaceGenerator`.

**Parameters:**

- `Id` (`string`): Archetype id.
- `Name` (`string`): Archetype display name.
- `Description` (`string`): Archetype description.
- `EntryNodeId` (`string`): Entry node id.
- `Nodes` (`IReadOnlyList<DialogueNodeDefinition>`): Dialogue node templates (text and structured fields may contain generation tokens).
- `Weight` (`int`): Relative selection weight.
- `Tags` (`IReadOnlyList<string>?`): Archetype tags.
- `ThemeTags` (`IReadOnlyList<string>?`): Compatible worldgen theme tags.
- `AnyBiomeIds` (`IReadOnlyList<string>?`): Compatible biome ids.
- `EligibleSettlementTiers` (`IReadOnlyList<int>?`): Compatible settlement tiers (1..3).
- `EligibleNpcRoles` (`IReadOnlyList<NpcTemplateRole>?`): Compatible NPC template roles.
- `EligibleFactionCategories` (`IReadOnlyList<FactionCategory>?`): Compatible NPC faction categories.
- `ExcludedFactionCategories` (`IReadOnlyList<FactionCategory>?`): Excluded NPC faction categories.
- `EligibleFactionTags` (`IReadOnlyList<string>?`): Compatible NPC faction tags.
- `RequiresQuestTemplate` (`bool`): Whether this archetype requires a bound quest template.
- `EligibleQuestTemplateCategories` (`IReadOnlyList<QuestTemplateCategory>?`): Compatible quest template categories.
- `EligibleQuestTemplateIds` (`IReadOnlyList<string>?`): Compatible quest template ids.
- `SchemaVersion` (`int`): Schema version.
- `OnEnterEffects` (`IReadOnlyList<EffectAction>?`): Dialogue on-enter effect templates.
- `OnExitEffects` (`IReadOnlyList<EffectAction>?`): Dialogue on-exit effect templates.
- `EntryConditions` (`ConditionExpression?`): Optional entry conditions.
- `IsFallback` (`bool`): Whether this archetype is only used when no normal archetype matches.
- `Version` (`int`): Content version.

### Properties

#### `public IReadOnlyList<string>? AnyBiomeIds { get; init; }`

Compatible biome ids.

#### `public IReadOnlyList<FactionCategory>? EligibleFactionCategories { get; init; }`

Compatible NPC faction categories.

#### `public IReadOnlyList<string>? EligibleFactionTags { get; init; }`

Compatible NPC faction tags.

#### `public IReadOnlyList<NpcTemplateRole>? EligibleNpcRoles { get; init; }`

Compatible NPC template roles.

#### `public IReadOnlyList<QuestTemplateCategory>? EligibleQuestTemplateCategories { get; init; }`

Compatible quest template categories.

#### `public IReadOnlyList<string>? EligibleQuestTemplateIds { get; init; }`

Compatible quest template ids.

#### `public IReadOnlyList<int>? EligibleSettlementTiers { get; init; }`

Compatible settlement tiers (1..3).

#### `public ConditionExpression? EntryConditions { get; init; }`

Optional entry conditions.

#### `public string EntryNodeId { get; init; }`

Entry node id.

#### `public IReadOnlyList<FactionCategory>? ExcludedFactionCategories { get; init; }`

Excluded NPC faction categories.

#### `public bool IsFallback { get; init; }`

Whether this archetype is only used when no normal archetype matches.

#### `public IReadOnlyList<DialogueNodeDefinition> Nodes { get; init; }`

Dialogue node templates (text and structured fields may contain generation tokens).

#### `public IReadOnlyList<EffectAction>? OnEnterEffects { get; init; }`

Dialogue on-enter effect templates.

#### `public IReadOnlyList<EffectAction>? OnExitEffects { get; init; }`

Dialogue on-exit effect templates.

#### `public bool RequiresQuestTemplate { get; init; }`

Whether this archetype requires a bound quest template.

#### `public int SchemaVersion { get; init; }`

Schema version.

#### `public IReadOnlyList<string>? Tags { get; init; }`

Archetype tags.

#### `public IReadOnlyList<string>? ThemeTags { get; init; }`

Compatible worldgen theme tags.

#### `public int Version { get; init; }`

Content version.

#### `public int Weight { get; init; }`

Relative selection weight.

## `DialogueChoiceDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<DialogueChoiceDefinition>`

Single player-selectable choice inside a dialogue node.

### Constructors

#### `public DialogueChoiceDefinition(string Id, string Text, string? LocalizationKey, ConditionExpression? Condition, ChoiceUnavailableVisibility VisibilityWhenUnavailable, string? DisabledReason, string? NextNodeId, bool EndsDialogue, DialogueSkillCheckDefinition? SkillCheck, IReadOnlyList<EffectAction>? Effects)`

Single player-selectable choice inside a dialogue node.

### Properties

#### `public ConditionExpression? Condition { get; init; }`

#### `public string? DisabledReason { get; init; }`

#### `public IReadOnlyList<EffectAction>? Effects { get; init; }`

#### `public bool EndsDialogue { get; init; }`

#### `public string Id { get; init; }`

#### `public string? LocalizationKey { get; init; }`

#### `public string? NextNodeId { get; init; }`

#### `public DialogueSkillCheckDefinition? SkillCheck { get; init; }`

#### `public string Text { get; init; }`

#### `public ChoiceUnavailableVisibility VisibilityWhenUnavailable { get; init; }`

## `DialogueDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<DialogueDefinition>`

Branching dialogue graph definition for an NPC or topic.

### Constructors

#### `public DialogueDefinition(string Id, string Name, string Description, string NpcId, string EntryNodeId, IReadOnlyList<DialogueNodeDefinition> Nodes, ConditionExpression? EntryConditions, IReadOnlyList<EffectAction>? OnEnterEffects, IReadOnlyList<EffectAction>? OnExitEffects)`

Branching dialogue graph definition for an NPC or topic.

### Properties

#### `public ConditionExpression? EntryConditions { get; init; }`

#### `public string EntryNodeId { get; init; }`

#### `public IReadOnlyList<DialogueNodeDefinition> Nodes { get; init; }`

#### `public string NpcId { get; init; }`

#### `public IReadOnlyList<EffectAction>? OnEnterEffects { get; init; }`

#### `public IReadOnlyList<EffectAction>? OnExitEffects { get; init; }`

## `DialogueNodeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<DialogueNodeDefinition>`

Single node in a branching dialogue graph.

### Constructors

#### `public DialogueNodeDefinition(string Id, string Speaker, string Text, string? LocalizationKey, string? AutoNextNodeId, bool EndsDialogue, IReadOnlyList<EffectAction>? OnEnterEffects, IReadOnlyList<DialogueChoiceDefinition>? Choices)`

Single node in a branching dialogue graph.

### Properties

#### `public string? AutoNextNodeId { get; init; }`

#### `public IReadOnlyList<DialogueChoiceDefinition>? Choices { get; init; }`

#### `public bool EndsDialogue { get; init; }`

#### `public string Id { get; init; }`

#### `public string? LocalizationKey { get; init; }`

#### `public IReadOnlyList<EffectAction>? OnEnterEffects { get; init; }`

#### `public string Speaker { get; init; }`

#### `public string Text { get; init; }`

## `DialogueSkillCheckDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<DialogueSkillCheckDefinition>`

Skill/ability/tool check attached to a dialogue choice.

### Constructors

#### `public DialogueSkillCheckDefinition(Ability Ability, int Dc, string SuccessNodeId, string FailureNodeId, string? SkillId, string? ToolId, bool Advantage, bool Disadvantage, int? InfluenceRetryHours, IReadOnlyList<EffectAction>? SuccessEffects, IReadOnlyList<EffectAction>? FailureEffects)`

Skill/ability/tool check attached to a dialogue choice.

### Properties

#### `public Ability Ability { get; init; }`

#### `public bool Advantage { get; init; }`

#### `public int Dc { get; init; }`

#### `public bool Disadvantage { get; init; }`

#### `public IReadOnlyList<EffectAction>? FailureEffects { get; init; }`

#### `public string FailureNodeId { get; init; }`

#### `public int? InfluenceRetryHours { get; init; }`

#### `public string? SkillId { get; init; }`

#### `public IReadOnlyList<EffectAction>? SuccessEffects { get; init; }`

#### `public string SuccessNodeId { get; init; }`

#### `public string? ToolId { get; init; }`

## `Duration`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<Duration>`

Spell or effect duration descriptor.

### Constructors

#### `public Duration(DurationType Type, int Value, bool Concentration)`

Spell or effect duration descriptor.

**Parameters:**

- `Type` (`DurationType`): Duration unit or special semantics.
- `Value` (`int`): Duration amount for round/minute/hour/day durations.
- `Concentration` (`bool`): Whether maintaining the effect requires concentration.

### Properties

#### `public bool Concentration { get; init; }`

Whether maintaining the effect requires concentration.

#### `public DurationType Type { get; init; }`

Duration unit or special semantics.

#### `public int Value { get; init; }`

Duration amount for round/minute/hour/day durations.

## `DurationType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Duration category for spells and effects.

### Values

#### `Instantaneous = 0`

Ends immediately after resolution.

#### `Round = 1`

Lasts a number of rounds.

#### `Minute = 2`

Lasts a number of minutes.

#### `Hour = 3`

Lasts a number of hours.

#### `Day = 4`

Lasts a number of days.

#### `UntilDispelled = 5`

Persists until dispelled.

#### `UntilTriggered = 6`

Persists until a trigger occurs.

#### `Special = 7`

Special or narrative duration.

## `EconomyArchetypeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<EconomyArchetypeDefinition>`

Reusable procedural economy archetype selected per settlement and synthesized into an `EconomyPolicyDefinition`.

### Constructors

#### `public EconomyArchetypeDefinition(string Id, string Name, string Description, string? BasePolicyId, EconomySettingsDelta? Settings, int Weight, IReadOnlyList<string>? Tags, IReadOnlyList<string>? ThemeTags, IReadOnlyList<string>? AnyBiomeIds, IReadOnlyList<int>? EligibleSettlementTiers, IReadOnlyList<FactionCategory>? EligibleFactionCategories, IReadOnlyList<FactionCategory>? ExcludedFactionCategories, IReadOnlyList<string>? EligibleFactionTags, IReadOnlyList<string>? EligibleJurisdictionArchetypeIds, IReadOnlyList<string>? ExcludedJurisdictionArchetypeIds, IReadOnlyList<string>? EligibleJurisdictionTags, IReadOnlyList<ReputationPriceModifierDefinition>? ReputationPriceModifiers, IReadOnlyList<AttitudePriceModifierDefinition>? AttitudePriceModifiers, IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers, IReadOnlyList<ArchetypeAffinity>? Affinities, bool IsFallback, int Version)`

Reusable procedural economy archetype selected per settlement and synthesized into an `EconomyPolicyDefinition`.

### Properties

#### `public IReadOnlyList<ArchetypeAffinity>? Affinities { get; init; }`

#### `public IReadOnlyList<string>? AnyBiomeIds { get; init; }`

#### `public IReadOnlyList<AttitudePriceModifierDefinition>? AttitudePriceModifiers { get; init; }`

#### `public string? BasePolicyId { get; init; }`

#### `public IReadOnlyList<FactionCategory>? EligibleFactionCategories { get; init; }`

#### `public IReadOnlyList<string>? EligibleFactionTags { get; init; }`

#### `public IReadOnlyList<string>? EligibleJurisdictionArchetypeIds { get; init; }`

#### `public IReadOnlyList<string>? EligibleJurisdictionTags { get; init; }`

#### `public IReadOnlyList<int>? EligibleSettlementTiers { get; init; }`

#### `public IReadOnlyList<FactionCategory>? ExcludedFactionCategories { get; init; }`

#### `public IReadOnlyList<string>? ExcludedJurisdictionArchetypeIds { get; init; }`

#### `public bool IsFallback { get; init; }`

#### `public IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers { get; init; }`

#### `public IReadOnlyList<ReputationPriceModifierDefinition>? ReputationPriceModifiers { get; init; }`

#### `public EconomySettingsDelta? Settings { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public IReadOnlyList<string>? ThemeTags { get; init; }`

#### `public int Version { get; init; }`

#### `public int Weight { get; init; }`

## `EconomyPolicyDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<EconomyPolicyDefinition>`

Structured economy policy containing baseline settings, SRD spellcasting service tables, and pricing modifiers.

### Constructors

#### `public EconomyPolicyDefinition(string Id, string Name, string Description, EconomySettingsDefinition Settings, string? NameKey, string? DescriptionKey, int SchemaVersion, bool IsDefault, IReadOnlyList<SpellcastingServiceTierDefinition>? SpellcastingServiceTable, IReadOnlyList<ReputationPriceModifierDefinition>? ReputationPriceModifiers, IReadOnlyList<AttitudePriceModifierDefinition>? AttitudePriceModifiers, IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers, IReadOnlyList<EconomyPolicyMigrationDefinition>? Migrations, double RestockIntervalHoursMultiplier, int ServiceTierShift)`

Structured economy policy containing baseline settings, SRD spellcasting service tables, and pricing modifiers.

### Properties

#### `public IReadOnlyList<AttitudePriceModifierDefinition>? AttitudePriceModifiers { get; init; }`

#### `public string? DescriptionKey { get; init; }`

#### `public bool IsDefault { get; init; }`

#### `public IReadOnlyList<EconomyPolicyMigrationDefinition>? Migrations { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers { get; init; }`

#### `public IReadOnlyList<ReputationPriceModifierDefinition>? ReputationPriceModifiers { get; init; }`

#### `public double RestockIntervalHoursMultiplier { get; init; }`

#### `public int SchemaVersion { get; init; }`

#### `public int ServiceTierShift { get; init; }`

#### `public EconomySettingsDefinition Settings { get; init; }`

#### `public IReadOnlyList<SpellcastingServiceTierDefinition>? SpellcastingServiceTable { get; init; }`

## `EconomyPolicyMigrationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<EconomyPolicyMigrationDefinition>`

Versioned migration record for an economy policy definition.

### Constructors

#### `public EconomyPolicyMigrationDefinition(int FromVersion, int ToVersion, IReadOnlyDictionary<string, string>? PolicyIdRemaps)`

Versioned migration record for an economy policy definition.

### Properties

#### `public int FromVersion { get; init; }`

#### `public IReadOnlyDictionary<string, string>? PolicyIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `EconomyRoundingMode`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Rounding mode for deterministic price calculation.

### Values

#### `NearestCopper = 0`

Round to nearest copper piece.

#### `RoundUpCopper = 1`

Always round up to next copper piece.

#### `RoundDownCopper = 2`

Always round down to copper piece.

## `EconomySettingsDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<EconomySettingsDefinition>`

Campaign/mod economy settings record.

### Constructors

#### `public EconomySettingsDefinition(bool HagglingEnabled, bool FiniteMerchantWealth, double DefaultBuyPriceMultiplier, double DefaultEquipmentSellFraction, double DefaultValuablesSellFraction, double DefaultMagicItemSellFraction, double MinPriceMultiplier, double MaxPriceMultiplier, bool EnforceContrabandConfiscation, bool AllowFenceLaundering, EconomyRoundingMode RoundingMode)`

Campaign/mod economy settings record.

### Properties

#### `public bool AllowFenceLaundering { get; init; }`

#### `public double DefaultBuyPriceMultiplier { get; init; }`

#### `public double DefaultEquipmentSellFraction { get; init; }`

#### `public double DefaultMagicItemSellFraction { get; init; }`

#### `public double DefaultValuablesSellFraction { get; init; }`

#### `public bool EnforceContrabandConfiscation { get; init; }`

#### `public bool FiniteMerchantWealth { get; init; }`

#### `public bool HagglingEnabled { get; init; }`

#### `public double MaxPriceMultiplier { get; init; }`

#### `public double MinPriceMultiplier { get; init; }`

#### `public EconomyRoundingMode RoundingMode { get; init; }`

## `EconomySettingsDelta`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<EconomySettingsDelta>`

Typed deltas applied over a base `EconomyPolicyDefinition` when synthesizing a settlement economy.

### Constructors

#### `public EconomySettingsDelta(bool? HagglingEnabled, bool? FiniteMerchantWealth, double? BuyPriceMultiplier, double? EquipmentSellFraction, double? ValuablesSellFraction, double? MagicItemSellFraction, double? MinPriceMultiplier, double? MaxPriceMultiplier, bool? EnforceContrabandConfiscation, bool? AllowFenceLaundering, EconomyRoundingMode? RoundingMode, double? SpellcastingCostMultiplier, int? MaxSpellLevel, double? RestockIntervalHoursMultiplier, int? ServiceTierShift)`

Typed deltas applied over a base `EconomyPolicyDefinition` when synthesizing a settlement economy.

### Properties

#### `public bool? AllowFenceLaundering { get; init; }`

#### `public double? BuyPriceMultiplier { get; init; }`

#### `public bool? EnforceContrabandConfiscation { get; init; }`

#### `public double? EquipmentSellFraction { get; init; }`

#### `public bool? FiniteMerchantWealth { get; init; }`

#### `public bool? HagglingEnabled { get; init; }`

#### `public double? MagicItemSellFraction { get; init; }`

#### `public double? MaxPriceMultiplier { get; init; }`

#### `public int? MaxSpellLevel { get; init; }`

#### `public double? MinPriceMultiplier { get; init; }`

#### `public double? RestockIntervalHoursMultiplier { get; init; }`

#### `public EconomyRoundingMode? RoundingMode { get; init; }`

#### `public int? ServiceTierShift { get; init; }`

#### `public double? SpellcastingCostMultiplier { get; init; }`

#### `public double? ValuablesSellFraction { get; init; }`

## `EffectAction`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<EffectAction>`

Typed effect primitive applied atomically in deterministic order.

### Constructors

#### `public EffectAction(EffectKind Kind, string? Key, string? TargetId, string? SecondaryId, bool? BoolValue, int? IntValue, string? StringValue, ConditionExpression? Condition, IReadOnlyList<EffectAction>? ThenEffects, IReadOnlyList<EffectAction>? ElseEffects)`

Typed effect primitive applied atomically in deterministic order.

### Properties

#### `public bool? BoolValue { get; init; }`

#### `public ConditionExpression? Condition { get; init; }`

#### `public IReadOnlyList<EffectAction>? ElseEffects { get; init; }`

#### `public int? IntValue { get; init; }`

#### `public string? Key { get; init; }`

#### `public EffectKind Kind { get; init; }`

#### `public string? SecondaryId { get; init; }`

#### `public string? StringValue { get; init; }`

#### `public string? TargetId { get; init; }`

#### `public IReadOnlyList<EffectAction>? ThenEffects { get; init; }`

## `EffectKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of typed effect primitive.

### Values

#### `SetFlag = 0`

Sets a declared boolean world-state flag to `BoolValue`.

#### `ToggleFlag = 1`

Toggles a declared boolean world-state flag.

#### `SetCounter = 2`

Sets a declared integer world-state counter to `IntValue`.

#### `AddCounter = 3`

Adds `IntValue` to a declared integer world-state counter.

#### `SetVariable = 4`

Sets a declared string/enum world-state variable to `StringValue`.

#### `ModifyFactionReputation = 5`

Modifies a faction's reputation by `IntValue`.

#### `SetNpcAttitude = 6`

Sets an NPC's attitude to `StringValue`.

#### `StartQuest = 7`

Starts a quest by `TargetId`.

#### `AdvanceQuest = 8`

Advances a quest (`TargetId`) to stage (`SecondaryId`).

#### `CompleteQuest = 9`

Completes a quest by `TargetId`.

#### `FailQuest = 10`

Fails a quest by `TargetId`.

#### `ProgressObjective = 11`

Progresses an objective (`SecondaryId`) on quest (`TargetId`) by `IntValue`.

#### `GrantXp = 12`

Grants experience points (`IntValue`).

#### `GrantCurrency = 13`

Grants currency in copper pieces (`IntValue`).

#### `AddItem = 14`

Adds an item (`TargetId`, quantity `IntValue`).

#### `RemoveItem = 15`

Removes an item (`TargetId`, quantity `IntValue`).

#### `UnlockDoor = 16`

Unlocks a door (`TargetId`).

#### `LockDoor = 17`

Locks a door (`TargetId`).

#### `SetRegionState = 18`

Sets a region (`TargetId`) state to `StringValue`.

#### `MarkDiscovery = 19`

Marks a discovery (`TargetId`).

#### `EmitEvent = 20`

Emits a named world event (`Key`).

#### `EmitMessage = 21`

Emits a narrative message (`StringValue`).

#### `StartCombat = 22`

Starts combat with an encounter table or monster (`TargetId`).

#### `OpenDialogueNode = 23`

Opens a dialogue node (`TargetId`).

#### `Conditional = 24`

Conditionally executes `ThenEffects` or `ElseEffects`.

#### `StartRadiantQuest = 25`

Starts/accepts the pending procedural radiant quest offer for a giver (`TargetId` = giver NPC id or template id).

#### `TurnInRadiantQuest = 26`

Turns in a ready procedural radiant quest (`TargetId` = quest id or giver NPC id).

## `EffectType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Legacy coarse category of a spell effect payload.

### Values

#### `Damage = 0`

Deals damage.

#### `Healing = 1`

Restores hit points.

#### `Condition = 2`

Applies a condition.

#### `Buff = 3`

Applies a beneficial modifier.

#### `Debuff = 4`

Applies a harmful modifier.

#### `Summon = 5`

Summons creatures or objects.

#### `Teleport = 6`

Moves or teleports targets.

#### `Utility = 7`

Non-numeric utility effect.

#### `Area = 8`

Area effect marker.

## `EncounterTableDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<EncounterTableDefinition>`

Weighted encounter table definition.

### Constructors

#### `public EncounterTableDefinition(string Id, string Name, string Description, IReadOnlyList<EncounterTableEntry> Entries, string CheckFrequency, IReadOnlyList<string>? TerrainTags)`

Weighted encounter table definition.

**Parameters:**

- `Id` (`string`): Stable encounter table id.
- `Name` (`string`): Display name.
- `Description` (`string`): Table description.
- `Entries` (`IReadOnlyList<EncounterTableEntry>`): Weighted monster entries.
- `CheckFrequency` (`string`): Encounter check frequency token (hour, travel, scene, ...).
- `TerrainTags` (`IReadOnlyList<string>?`): Optional terrain tags where this table applies.

### Properties

#### `public string CheckFrequency { get; init; }`

Encounter check frequency token (hour, travel, scene, ...).

#### `public IReadOnlyList<EncounterTableEntry> Entries { get; init; }`

Weighted monster entries.

#### `public IReadOnlyList<string>? TerrainTags { get; init; }`

Optional terrain tags where this table applies.

## `EncounterTableEntry`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<EncounterTableEntry>`

One weighted monster entry in an encounter table.

### Constructors

#### `public EncounterTableEntry(string MonsterId, int Weight, int MinCount, int MaxCount, int? MinLevel, int? MaxLevel)`

One weighted monster entry in an encounter table.

**Parameters:**

- `MonsterId` (`string`): Monster content id.
- `Weight` (`int`): Relative selection weight.
- `MinCount` (`int`): Minimum group size.
- `MaxCount` (`int`): Maximum group size.
- `MinLevel` (`int?`): Optional minimum party level.
- `MaxLevel` (`int?`): Optional maximum party level.

### Properties

#### `public int MaxCount { get; init; }`

Maximum group size.

#### `public int? MaxLevel { get; init; }`

Optional maximum party level.

#### `public int MinCount { get; init; }`

Minimum group size.

#### `public int? MinLevel { get; init; }`

Optional minimum party level.

#### `public string MonsterId { get; init; }`

Monster content id.

#### `public int Weight { get; init; }`

Relative selection weight.

## `EquipmentItem`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<EquipmentItem>`

An item granted by an equipment option. Quantity is the number of copies; Note preserves source parentheticals such as "prayers" or "same as above".

### Constructors

#### `public EquipmentItem(string ItemId, int Quantity, string? Note)`

An item granted by an equipment option. Quantity is the number of copies; Note preserves source parentheticals such as "prayers" or "same as above".

**Parameters:**

- `ItemId` (`string`): Referenced item id.
- `Quantity` (`int`): Number of copies granted.
- `Note` (`string?`): Optional source parenthetical note.

### Properties

#### `public string ItemId { get; init; }`

Referenced item id.

#### `public string? Note { get; init; }`

Optional source parenthetical note.

#### `public int Quantity { get; init; }`

Number of copies granted.

## `EquipmentOption`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<EquipmentOption>`

One selectable starting-equipment option (for example "A" or "B") from a class or background. Items reference `ItemDefinition` by id; currency is tracked in copper pieces.

### Constructors

#### `public EquipmentOption(string Id, string Label, IReadOnlyList<EquipmentItem> Items, int CurrencyCp)`

One selectable starting-equipment option (for example "A" or "B") from a class or background. Items reference `ItemDefinition` by id; currency is tracked in copper pieces.

**Parameters:**

- `Id` (`string`): Option id (for example A or B).
- `Label` (`string`): Display label for the option.
- `Items` (`IReadOnlyList<EquipmentItem>`): Items granted by the option.
- `CurrencyCp` (`int`): Currency granted by the option in copper pieces.

### Properties

#### `public int CurrencyCp { get; init; }`

Currency granted by the option in copper pieces.

#### `public string Id { get; init; }`

Option id (for example A or B).

#### `public IReadOnlyList<EquipmentItem> Items { get; init; }`

Items granted by the option.

#### `public string Label { get; init; }`

Display label for the option.

## `FactionArchetypeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<FactionArchetypeDefinition>`

Reusable procedural faction archetype; selected as a subset per world and instantiated into a `FactionDefinition`.

### Constructors

#### `public FactionArchetypeDefinition(string Id, string Name, string Description, FactionCategory Category, string Alignment, FactionReputationScaleDefinition ReputationScale, int Weight, IReadOnlyList<string>? Tags, IReadOnlyList<string>? ThemeTags, IReadOnlyList<string>? AnyBiomeIds, IReadOnlyList<int>? EligibleSettlementTiers, IReadOnlyList<string>? RequiredArchetypeIds, IReadOnlyList<string>? ExcludedArchetypeIds, string? NameTableId, IReadOnlyList<FactionRelationPreference>? RelationPreferences, IReadOnlyList<ArchetypeAffinity>? Affinities, bool IsFallback, int Version)`

Reusable procedural faction archetype; selected as a subset per world and instantiated into a `FactionDefinition`.

### Properties

#### `public IReadOnlyList<ArchetypeAffinity>? Affinities { get; init; }`

#### `public string Alignment { get; init; }`

#### `public IReadOnlyList<string>? AnyBiomeIds { get; init; }`

#### `public FactionCategory Category { get; init; }`

#### `public IReadOnlyList<int>? EligibleSettlementTiers { get; init; }`

#### `public IReadOnlyList<string>? ExcludedArchetypeIds { get; init; }`

#### `public bool IsFallback { get; init; }`

#### `public string? NameTableId { get; init; }`

#### `public IReadOnlyList<FactionRelationPreference>? RelationPreferences { get; init; }`

#### `public FactionReputationScaleDefinition ReputationScale { get; init; }`

#### `public IReadOnlyList<string>? RequiredArchetypeIds { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public IReadOnlyList<string>? ThemeTags { get; init; }`

#### `public int Version { get; init; }`

#### `public int Weight { get; init; }`

## `FactionCategory`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Category of a faction, guild, settlement, or organization.

### Values

#### `Guild = 0`

Professional or adventuring guild.

#### `Order = 1`

Knightly, religious, or arcane order.

#### `Town = 2`

Town authority and citizenry.

#### `City = 3`

City authority and citizenry.

#### `Region = 4`

Regional authority or frontier territory.

#### `Militia = 5`

Local watch or militia force.

#### `MerchantLeague = 6`

Trade consortium or merchant league.

#### `Cult = 7`

Secretive or fanatical cult.

#### `CriminalOrganization = 8`

Thieves' guild, syndicate, or criminal organization.

#### `Tribe = 9`

Tribe, clan, or raiding band.

#### `Custom = 10`

Custom mod-defined organization category.

## `FactionDeedAttributionMode`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Attribution mode describing how the actor's identity is known for a deed.

### Values

#### `Known = 0`

Actor identity is known.

#### `Disguised = 1`

Actor is disguised and not directly attributed.

#### `Unattributed = 2`

Deed is unattributed.

## `FactionDeedDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionDeedDefinition>`

Structured deed or reputation-change template and trigger.

### Constructors

#### `public FactionDeedDefinition(string Id, string Name, int ReputationDelta, FactionDeedScope Scope, FactionDeedVisibilityMode VisibilityMode, FactionDeedAttributionMode AttributionMode, string? NameKey, string? Description, string? DescriptionKey, int RumorDelayMinutes, string? TriggerEventKey, ConditionExpression? Condition, IReadOnlyList<EffectAction>? OnAppliedEffects)`

Structured deed or reputation-change template and trigger.

### Properties

#### `public FactionDeedAttributionMode AttributionMode { get; init; }`

#### `public ConditionExpression? Condition { get; init; }`

#### `public string? Description { get; init; }`

#### `public string? DescriptionKey { get; init; }`

#### `public string Id { get; init; }`

#### `public string Name { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public IReadOnlyList<EffectAction>? OnAppliedEffects { get; init; }`

#### `public int ReputationDelta { get; init; }`

#### `public int RumorDelayMinutes { get; init; }`

#### `public FactionDeedScope Scope { get; init; }`

#### `public string? TriggerEventKey { get; init; }`

#### `public FactionDeedVisibilityMode VisibilityMode { get; init; }`

## `FactionDeedScope`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Scope of characters affected by a reputation deed.

### Values

#### `Actor = 0`

Only the acting character.

#### `Party = 1`

Active party members.

#### `Witnesses = 2`

Nearby witnesses or observers.

#### `RegionResidents = 3`

Residents of the settlement or region.

## `FactionDeedVisibilityMode`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Visibility and knowledge-propagation mode for a deed.

### Values

#### `Public = 0`

Immediately public knowledge.

#### `Witnessed = 1`

Only affects factions when witnessed.

#### `Secret = 2`

Hidden unless uncovered via evidence.

#### `FactionReported = 3`

Reported back through faction channels.

#### `Rumor = 4`

Spreads via rumor after a configured delay.

## `FactionDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<FactionDefinition>`

Complete structured definition of a faction, guild, town, or organization.

### Constructors

#### `public FactionDefinition(string Id, string Name, string Description, FactionCategory Category, FactionReputationScaleDefinition ReputationScale, string? NameKey, string? DescriptionKey, IReadOnlyList<string>? Tags, int Version, FactionMembershipDefinition? Membership, IReadOnlyList<FactionHallDefinition>? Halls, IReadOnlyList<FactionNpcRoleDefinition>? NpcRoles, IReadOnlyList<FactionServiceDefinition>? Services, IReadOnlyList<FactionQuestHookDefinition>? QuestHooks, IReadOnlyList<FactionRelationDefinition>? Relations, IReadOnlyList<string>? ControlledRegionIds, IReadOnlyList<string>? OwnershipTags, IReadOnlyList<FactionDeedDefinition>? Deeds, IReadOnlyList<FactionMigrationDefinition>? Migrations)`

Complete structured definition of a faction, guild, town, or organization.

### Properties

#### `public FactionCategory Category { get; init; }`

#### `public IReadOnlyList<string>? ControlledRegionIds { get; init; }`

#### `public IReadOnlyList<FactionDeedDefinition>? Deeds { get; init; }`

#### `public string? DescriptionKey { get; init; }`

#### `public IReadOnlyList<FactionHallDefinition>? Halls { get; init; }`

#### `public FactionMembershipDefinition? Membership { get; init; }`

#### `public IReadOnlyList<FactionMigrationDefinition>? Migrations { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public IReadOnlyList<FactionNpcRoleDefinition>? NpcRoles { get; init; }`

#### `public IReadOnlyList<string>? OwnershipTags { get; init; }`

#### `public IReadOnlyList<FactionQuestHookDefinition>? QuestHooks { get; init; }`

#### `public IReadOnlyList<FactionRelationDefinition>? Relations { get; init; }`

#### `public FactionReputationScaleDefinition ReputationScale { get; init; }`

#### `public IReadOnlyList<FactionServiceDefinition>? Services { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public int Version { get; init; }`

## `FactionDuesDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionDuesDefinition>`

Recurring dues policy for faction membership.

### Constructors

#### `public FactionDuesDefinition(int AmountCopper, int IntervalDays, int GracePeriodDays, int MissedDuesPenaltyReputation, int? ExpelAfterMissedIntervals)`

Recurring dues policy for faction membership.

### Properties

#### `public int AmountCopper { get; init; }`

#### `public int? ExpelAfterMissedIntervals { get; init; }`

#### `public int GracePeriodDays { get; init; }`

#### `public int IntervalDays { get; init; }`

#### `public int MissedDuesPenaltyReputation { get; init; }`

## `FactionGuardResponse`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Guard or authority response at a given reputation tier.

### Values

#### `Assist = 0`

Guards actively aid the character.

#### `Normal = 1`

Standard law-enforcement behavior.

#### `Suspicious = 2`

Guards watch closely and challenge the character.

#### `Detain = 3`

Guards attempt to detain or arrest the character.

#### `AttackOnSight = 4`

Guards attack the character on sight.

## `FactionHallDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionHallDefinition>`

Physical hall, chapterhouse, or headquarters belonging to a faction.

### Constructors

#### `public FactionHallDefinition(string Id, string Name, string? NameKey, string? SceneId, string? RegionId, string? MinRankId, string? MinReputationTierId, ConditionExpression? AccessCondition, IReadOnlyList<string>? Tags)`

Physical hall, chapterhouse, or headquarters belonging to a faction.

### Properties

#### `public ConditionExpression? AccessCondition { get; init; }`

#### `public string Id { get; init; }`

#### `public string? MinRankId { get; init; }`

#### `public string? MinReputationTierId { get; init; }`

#### `public string Name { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public string? RegionId { get; init; }`

#### `public string? SceneId { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

## `FactionMembershipDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionMembershipDefinition>`

Membership, rank ladder, dues, obligations, and leave/expulsion model.

### Constructors

#### `public FactionMembershipDefinition(bool Joinable, IReadOnlyList<FactionRankDefinition> Ranks, bool RequiresInvitation, int InitiationFeeCopper, FactionMembershipEligibilityDefinition? Eligibility, IReadOnlyList<string>? ExclusiveWithFactionIds, FactionDuesDefinition? Dues, IReadOnlyList<FactionObligationDefinition>? Obligations, IReadOnlyList<EffectAction>? LeaveEffects, IReadOnlyList<EffectAction>? ExpulsionEffects)`

Membership, rank ladder, dues, obligations, and leave/expulsion model.

### Properties

#### `public FactionDuesDefinition? Dues { get; init; }`

#### `public FactionMembershipEligibilityDefinition? Eligibility { get; init; }`

#### `public IReadOnlyList<string>? ExclusiveWithFactionIds { get; init; }`

#### `public IReadOnlyList<EffectAction>? ExpulsionEffects { get; init; }`

#### `public int InitiationFeeCopper { get; init; }`

#### `public bool Joinable { get; init; }`

#### `public IReadOnlyList<EffectAction>? LeaveEffects { get; init; }`

#### `public IReadOnlyList<FactionObligationDefinition>? Obligations { get; init; }`

#### `public IReadOnlyList<FactionRankDefinition> Ranks { get; init; }`

#### `public bool RequiresInvitation { get; init; }`

## `FactionMembershipEligibilityDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionMembershipEligibilityDefinition>`

Eligibility prerequisites required to join a faction or guild.

### Constructors

#### `public FactionMembershipEligibilityDefinition(int? MinLevel, IReadOnlyList<string>? AllowedClassIds, IReadOnlyList<string>? AllowedSpeciesIds, IReadOnlyList<string>? RequiredSkillIds, IReadOnlyList<string>? RequiredToolIds, IReadOnlyList<string>? RequiredFeatIds, string? MinReputationTierId, IReadOnlyList<string>? RequiredQuestIds, ConditionExpression? Condition)`

Eligibility prerequisites required to join a faction or guild.

### Properties

#### `public IReadOnlyList<string>? AllowedClassIds { get; init; }`

#### `public IReadOnlyList<string>? AllowedSpeciesIds { get; init; }`

#### `public ConditionExpression? Condition { get; init; }`

#### `public int? MinLevel { get; init; }`

#### `public string? MinReputationTierId { get; init; }`

#### `public IReadOnlyList<string>? RequiredFeatIds { get; init; }`

#### `public IReadOnlyList<string>? RequiredQuestIds { get; init; }`

#### `public IReadOnlyList<string>? RequiredSkillIds { get; init; }`

#### `public IReadOnlyList<string>? RequiredToolIds { get; init; }`

## `FactionMigrationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionMigrationDefinition>`

Save migration record for renamed faction, rank, or tier identifiers.

### Constructors

#### `public FactionMigrationDefinition(int FromVersion, int ToVersion, IReadOnlyDictionary<string, string>? FactionIdRemaps, IReadOnlyDictionary<string, string>? RankIdRemaps, IReadOnlyDictionary<string, string>? TierIdRemaps)`

Save migration record for renamed faction, rank, or tier identifiers.

### Properties

#### `public IReadOnlyDictionary<string, string>? FactionIdRemaps { get; init; }`

#### `public int FromVersion { get; init; }`

#### `public IReadOnlyDictionary<string, string>? RankIdRemaps { get; init; }`

#### `public IReadOnlyDictionary<string, string>? TierIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `FactionNpcRoleDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionNpcRoleDefinition>`

NPC role assignment within a faction.

### Constructors

#### `public FactionNpcRoleDefinition(string NpcId, FactionNpcRoleKind Role, string? NpcTemplateId, string? HallId, string? DialogueId, IReadOnlyList<string>? AvailabilityTags)`

NPC role assignment within a faction.

### Properties

#### `public IReadOnlyList<string>? AvailabilityTags { get; init; }`

#### `public string? DialogueId { get; init; }`

#### `public string? HallId { get; init; }`

#### `public string NpcId { get; init; }`

#### `public string? NpcTemplateId { get; init; }`

#### `public FactionNpcRoleKind Role { get; init; }`

## `FactionNpcRoleKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Role an NPC holds within a faction or guild.

### Values

#### `Guildmaster = 0`

Leader of the guild or chapter.

#### `Officer = 1`

Senior officer or lieutenant.

#### `Trainer = 2`

Skill, proficiency, or class trainer.

#### `Quartermaster = 3`

Equipment and supply quartermaster.

#### `Vendor = 4`

Faction-affiliated merchant or vendor.

#### `QuestGiver = 5`

Primary contract or quest giver.

#### `Guard = 6`

Guard, watchman, or enforcer.

#### `Recruiter = 7`

Membership recruiter or sponsor.

#### `Informant = 8`

Intelligence or rumor contact.

#### `Envoy = 9`

Diplomatic envoy or liaison.

## `FactionObligationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionObligationDefinition>`

Membership obligation or code of conduct rule.

### Constructors

#### `public FactionObligationDefinition(string Id, string Name, string Description, string? DescriptionKey, int ViolationPenaltyReputation, bool CausesExpulsion)`

Membership obligation or code of conduct rule.

### Properties

#### `public bool CausesExpulsion { get; init; }`

#### `public string Description { get; init; }`

#### `public string? DescriptionKey { get; init; }`

#### `public string Id { get; init; }`

#### `public string Name { get; init; }`

#### `public int ViolationPenaltyReputation { get; init; }`

## `FactionPropagationFilter`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Filter controlling which reputation deltas propagate along a relation edge.

### Values

#### `All = 0`

Propagate both positive and negative deltas.

#### `PositiveOnly = 1`

Propagate only positive deltas.

#### `NegativeOnly = 2`

Propagate only negative deltas.

#### `None = 3`

Do not propagate reputation deltas.

## `FactionQuestHookDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionQuestHookDefinition>`

Quest hook associating a quest with a faction's standing or rank ladder.

### Constructors

#### `public FactionQuestHookDefinition(string QuestId, FactionQuestHookType HookType, bool RequiresMembership, string? MinRankId, string? MinReputationTierId)`

Quest hook associating a quest with a faction's standing or rank ladder.

### Properties

#### `public FactionQuestHookType HookType { get; init; }`

#### `public string? MinRankId { get; init; }`

#### `public string? MinReputationTierId { get; init; }`

#### `public string QuestId { get; init; }`

#### `public bool RequiresMembership { get; init; }`

## `FactionQuestHookType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

How a quest hooks into a faction's progression or standing.

### Values

#### `Initiation = 0`

Trial or initiation quest to join the faction.

#### `Promotion = 1`

Promotion quest to advance to a higher rank.

#### `Contract = 2`

Repeatable or one-off faction contract.

#### `Standing = 3`

Quest gated by faction reputation standing.

#### `Crisis = 4`

Major political or regional crisis quest.

## `FactionRankDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionRankDefinition>`

Single rung in a faction's rank ladder.

### Constructors

#### `public FactionRankDefinition(string Id, string Name, int Order, int MinReputation, string? NameKey, string? Title, string? TitleKey, string? MinReputationTierId, int PromotionFeeCopper, IReadOnlyList<string>? RequiredQuestIds, ConditionExpression? PromotionCondition, int? DemotionReputationThreshold, FactionRankPrivilegesDefinition? Privileges)`

Single rung in a faction's rank ladder.

### Properties

#### `public int? DemotionReputationThreshold { get; init; }`

#### `public string Id { get; init; }`

#### `public int MinReputation { get; init; }`

#### `public string? MinReputationTierId { get; init; }`

#### `public string Name { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public int Order { get; init; }`

#### `public FactionRankPrivilegesDefinition? Privileges { get; init; }`

#### `public ConditionExpression? PromotionCondition { get; init; }`

#### `public int PromotionFeeCopper { get; init; }`

#### `public IReadOnlyList<string>? RequiredQuestIds { get; init; }`

#### `public string? Title { get; init; }`

#### `public string? TitleKey { get; init; }`

## `FactionRankPrivilegesDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionRankPrivilegesDefinition>`

Privileges unlocked by reaching a faction rank.

### Constructors

#### `public FactionRankPrivilegesDefinition(int DiscountPercent, int TrainingDiscountPercent, int StipendCopperPerInterval, IReadOnlyList<string>? UnlockedServiceIds, IReadOnlyList<string>? UnlockedHallIds, IReadOnlyList<string>? GrantedItemIds, IReadOnlyList<string>? GrantedSpellIds, IReadOnlyList<string>? GrantedTags)`

Privileges unlocked by reaching a faction rank.

### Properties

#### `public int DiscountPercent { get; init; }`

#### `public IReadOnlyList<string>? GrantedItemIds { get; init; }`

#### `public IReadOnlyList<string>? GrantedSpellIds { get; init; }`

#### `public IReadOnlyList<string>? GrantedTags { get; init; }`

#### `public int StipendCopperPerInterval { get; init; }`

#### `public int TrainingDiscountPercent { get; init; }`

#### `public IReadOnlyList<string>? UnlockedHallIds { get; init; }`

#### `public IReadOnlyList<string>? UnlockedServiceIds { get; init; }`

## `FactionRelationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionRelationDefinition>`

Directed political relation and reputation propagation edge to another faction.

### Constructors

#### `public FactionRelationDefinition(string TargetFactionId, FactionRelationType RelationType, double PropagationCoefficient, bool Symmetric, int MaxPropagationDepth, FactionPropagationFilter PropagationFilter, bool MutuallyExclusiveMembership, ConditionExpression? RelationChangeCondition)`

Directed political relation and reputation propagation edge to another faction.

### Properties

#### `public int MaxPropagationDepth { get; init; }`

#### `public bool MutuallyExclusiveMembership { get; init; }`

#### `public double PropagationCoefficient { get; init; }`

#### `public FactionPropagationFilter PropagationFilter { get; init; }`

#### `public ConditionExpression? RelationChangeCondition { get; init; }`

#### `public FactionRelationType RelationType { get; init; }`

#### `public bool Symmetric { get; init; }`

#### `public string TargetFactionId { get; init; }`

## `FactionRelationPreference`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionRelationPreference>`

Weighted preference for a relation stance against another faction category or archetype.

### Constructors

#### `public FactionRelationPreference(FactionRelationType RelationType, int Weight, FactionCategory? TargetCategory, string? TargetArchetypeId)`

Weighted preference for a relation stance against another faction category or archetype.

**Parameters:**

- `RelationType` (`FactionRelationType`): Preferred relation type.
- `Weight` (`int`): Relative weight among matching preferences.
- `TargetCategory` (`FactionCategory?`): Optional target faction category filter.
- `TargetArchetypeId` (`string?`): Optional target faction archetype id filter.

### Properties

#### `public FactionRelationType RelationType { get; init; }`

Preferred relation type.

#### `public string? TargetArchetypeId { get; init; }`

Optional target faction archetype id filter.

#### `public FactionCategory? TargetCategory { get; init; }`

Optional target faction category filter.

#### `public int Weight { get; init; }`

Relative weight among matching preferences.

## `FactionRelationType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Political relationship between two factions.

### Values

#### `Ally = 0`

Formal alliance.

#### `Friendly = 1`

Cordial and cooperative.

#### `Neutral = 2`

Neither friendly nor hostile.

#### `Unfriendly = 3`

Strained or distrustful.

#### `Hostile = 4`

Openly antagonistic.

#### `Rival = 5`

Direct institutional rivalry.

#### `Vassal = 6`

Subordinate vassal to an overlord faction.

#### `Overlord = 7`

Sovereign overlord of a vassal faction.

#### `AtWar = 8`

Active state of war.

## `FactionReputationScaleDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionReputationScaleDefinition>`

Numeric reputation scale and ordered tiers for a faction.

### Constructors

#### `public FactionReputationScaleDefinition(int MinValue, int MaxValue, int DefaultValue, IReadOnlyList<FactionReputationTierDefinition> Tiers, int? StartingValue)`

Numeric reputation scale and ordered tiers for a faction.

### Properties

#### `public int DefaultValue { get; init; }`

#### `public int MaxValue { get; init; }`

#### `public int MinValue { get; init; }`

#### `public int? StartingValue { get; init; }`

#### `public IReadOnlyList<FactionReputationTierDefinition> Tiers { get; init; }`

## `FactionReputationTierDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionReputationTierDefinition>`

Named reputation tier within a faction's numeric reputation scale.

### Constructors

#### `public FactionReputationTierDefinition(string Id, string Name, int MinValue, int MaxValue, NpcAttitude AttitudeMapping, string? NameKey, string? Title, string? TitleKey, int PriceModifierPercent, FactionGuardResponse GuardResponse, bool VendorAccess, bool TrainingAccess, bool QuestAccess, IReadOnlyList<string>? Benefits, IReadOnlyList<string>? Consequences)`

Named reputation tier within a faction's numeric reputation scale.

### Properties

#### `public NpcAttitude AttitudeMapping { get; init; }`

#### `public IReadOnlyList<string>? Benefits { get; init; }`

#### `public IReadOnlyList<string>? Consequences { get; init; }`

#### `public FactionGuardResponse GuardResponse { get; init; }`

#### `public string Id { get; init; }`

#### `public int MaxValue { get; init; }`

#### `public int MinValue { get; init; }`

#### `public string Name { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public int PriceModifierPercent { get; init; }`

#### `public bool QuestAccess { get; init; }`

#### `public string? Title { get; init; }`

#### `public string? TitleKey { get; init; }`

#### `public bool TrainingAccess { get; init; }`

#### `public bool VendorAccess { get; init; }`

## `FactionServiceDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FactionServiceDefinition>`

Service offered by a faction or guild (training, vendor, rest, contracts, etc.).

### Constructors

#### `public FactionServiceDefinition(string Id, string Name, FactionServiceKind Kind, int BaseCostCopper, string? NameKey, string? Description, string? DescriptionKey, bool RequiresMembership, string? MinRankId, string? MinReputationTierId, string? HallId, string? ProviderNpcId, ConditionExpression? Condition, IReadOnlyList<string>? OfferedItemIds, IReadOnlyList<string>? OfferedSpellIds, IReadOnlyList<string>? TrainableSkillIds)`

Service offered by a faction or guild (training, vendor, rest, contracts, etc.).

### Properties

#### `public int BaseCostCopper { get; init; }`

#### `public ConditionExpression? Condition { get; init; }`

#### `public string? Description { get; init; }`

#### `public string? DescriptionKey { get; init; }`

#### `public string? HallId { get; init; }`

#### `public string Id { get; init; }`

#### `public FactionServiceKind Kind { get; init; }`

#### `public string? MinRankId { get; init; }`

#### `public string? MinReputationTierId { get; init; }`

#### `public string Name { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public IReadOnlyList<string>? OfferedItemIds { get; init; }`

#### `public IReadOnlyList<string>? OfferedSpellIds { get; init; }`

#### `public string? ProviderNpcId { get; init; }`

#### `public bool RequiresMembership { get; init; }`

#### `public IReadOnlyList<string>? TrainableSkillIds { get; init; }`

## `FactionServiceKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of service offered by a faction or guild.

### Values

#### `Training = 0`

Skill, tool, or combat training.

#### `Vendor = 1`

Specialized vendor stock or requisitions.

#### `Crafting = 2`

Item crafting or repair.

#### `SafeRest = 3`

Safe lodging and rest.

#### `ContractBoard = 4`

Guild contracts and job postings.

#### `Healing = 5`

Medical or clerical healing.

#### `Identify = 6`

Arcane identification of magic items.

#### `BountyBoard = 7`

Bounty postings and turn-ins.

#### `Custom = 8`

Custom mod-defined service.

## `FeatCategory`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Feat category used for prerequisite filtering and feat selection.

### Values

#### `Origin = 0`

Origin feat.

#### `General = 1`

General feat.

#### `FightingStyle = 2`

Fighting style feat.

#### `EpicBoon = 3`

Epic boon feat.

## `FeatDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<FeatDefinition>`

Feat definition with category, prerequisites, and granted benefits.

### Constructors

#### `public FeatDefinition(string Id, string Name, string Description, FeatCategory Category, FeatPrerequisites Prerequisites, bool Repeatable, IReadOnlyList<FeatureDefinition> Benefits)`

Feat definition with category, prerequisites, and granted benefits.

**Parameters:**

- `Id` (`string`): Stable feat id.
- `Name` (`string`): Display name.
- `Description` (`string`): Rules text.
- `Category` (`FeatCategory`): Feat category.
- `Prerequisites` (`FeatPrerequisites`): Selection prerequisites.
- `Repeatable` (`bool`): Whether the feat may be taken more than once.
- `Benefits` (`IReadOnlyList<FeatureDefinition>`): Features granted by the feat.

### Properties

#### `public IReadOnlyList<FeatureDefinition> Benefits { get; init; }`

Features granted by the feat.

#### `public FeatCategory Category { get; init; }`

Feat category.

#### `public FeatPrerequisites Prerequisites { get; init; }`

Selection prerequisites.

#### `public bool Repeatable { get; init; }`

Whether the feat may be taken more than once.

## `FeatPrerequisites`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FeatPrerequisites>`

Prerequisites for selecting a feat.

### Constructors

#### `public FeatPrerequisites(int? Level, IReadOnlyDictionary<Ability, int>? Abilities, IReadOnlyList<Ability>? AbilityChoices, int? AbilityChoiceMinimum, IReadOnlyList<string>? Features, bool RequiresSpellcasting)`

Prerequisites for selecting a feat.

**Parameters:**

- `Level` (`int?`): Minimum character level.
- `Abilities` (`IReadOnlyDictionary<Ability, int>?`): Minimum ability scores required.
- `AbilityChoices` (`IReadOnlyList<Ability>?`): Abilities that may satisfy the ability prerequisite.
- `AbilityChoiceMinimum` (`int?`): Minimum combined score for the chosen abilities.
- `Features` (`IReadOnlyList<string>?`): Required feature ids or feature names.
- `RequiresSpellcasting` (`bool`): Whether the character must have the Spellcasting feature.

### Properties

#### `public IReadOnlyDictionary<Ability, int>? Abilities { get; init; }`

Minimum ability scores required.

#### `public int? AbilityChoiceMinimum { get; init; }`

Minimum combined score for the chosen abilities.

#### `public IReadOnlyList<Ability>? AbilityChoices { get; init; }`

Abilities that may satisfy the ability prerequisite.

#### `public IReadOnlyList<string>? Features { get; init; }`

Required feature ids or feature names.

#### `public int? Level { get; init; }`

Minimum character level.

#### `public bool RequiresSpellcasting { get; init; }`

Whether the character must have the Spellcasting feature.

## `FeatureDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FeatureDefinition>`

A class feature (Action Surge, Spellcasting, etc.)

### Constructors

#### `public FeatureDefinition(string Id, string Name, string Description, FeatureType Type, object? Data, ClassFeatureMechanics? Mechanics)`

A class feature (Action Surge, Spellcasting, etc.)

**Parameters:**

- `Id` (`string`): Stable feature id.
- `Name` (`string`): Display name.
- `Description` (`string`): Player-facing description.
- `Type` (`FeatureType`): Feature activation category.
- `Data` (`object?`): Optional legacy type-specific payload.
- `Mechanics` (`ClassFeatureMechanics?`): Optional structured feature mechanics.

### Properties

#### `public object? Data { get; init; }`

Optional legacy type-specific payload.

#### `public string Description { get; init; }`

Player-facing description.

#### `public string Id { get; init; }`

Stable feature id.

#### `public ClassFeatureMechanics? Mechanics { get; init; }`

Optional structured feature mechanics.

#### `public string Name { get; init; }`

Display name.

#### `public FeatureType Type { get; init; }`

Feature activation category.

## `FeatureType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Activation category of a class feature.

### Values

#### `Passive = 0`

Always-active passive feature.

#### `Active = 1`

Feature activated as an action or other active cost.

#### `Reaction = 2`

Feature used as a reaction to a trigger.

#### `Spellcasting = 3`

Feature that grants or supports spellcasting.

#### `Resource = 4`

Feature backed by a limited resource pool such as Channel Divinity.

## `FencePolicyDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FencePolicyDefinition>`

Fence and black-market trading/laundering configuration.

### Constructors

#### `public FencePolicyDefinition(double StolenSellFraction, double ContrabandSellFraction, bool IsBlackMarket, IReadOnlyList<string>? AcceptedStolenCategories, IReadOnlyList<string>? AcceptedContrabandCategories, bool LaunderingEnabled, double LaunderingFeeFraction, int LaunderingMinFeeCopper, int LaunderingDurationHours, double HeatRiskPerTransaction, double StingRiskChance, string? ExposureCrimeId, IReadOnlyList<EffectAction>? ExposureEffects, ConditionExpression? DiscoveryCondition, string? ContactNpcId)`

Fence and black-market trading/laundering configuration.

### Properties

#### `public IReadOnlyList<string>? AcceptedContrabandCategories { get; init; }`

#### `public IReadOnlyList<string>? AcceptedStolenCategories { get; init; }`

#### `public string? ContactNpcId { get; init; }`

#### `public double ContrabandSellFraction { get; init; }`

#### `public ConditionExpression? DiscoveryCondition { get; init; }`

#### `public string? ExposureCrimeId { get; init; }`

#### `public IReadOnlyList<EffectAction>? ExposureEffects { get; init; }`

#### `public double HeatRiskPerTransaction { get; init; }`

#### `public bool IsBlackMarket { get; init; }`

#### `public int LaunderingDurationHours { get; init; }`

#### `public bool LaunderingEnabled { get; init; }`

#### `public double LaunderingFeeFraction { get; init; }`

#### `public int LaunderingMinFeeCopper { get; init; }`

#### `public double StingRiskChance { get; init; }`

#### `public double StolenSellFraction { get; init; }`

## `FixedAbilityBlock`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FixedAbilityBlock>`

Fixed ability score block for NPC templates using Fixed generation.

### Constructors

#### `public FixedAbilityBlock(int Strength, int Dexterity, int Constitution, int Intelligence, int Wisdom, int Charisma)`

Fixed ability score block for NPC templates using Fixed generation.

### Properties

#### `public int Charisma { get; init; }`

#### `public int Constitution { get; init; }`

#### `public int Dexterity { get; init; }`

#### `public int Intelligence { get; init; }`

#### `public int Strength { get; init; }`

#### `public int Wisdom { get; init; }`

## `GeneratedWorldOriginDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GeneratedWorldOriginDefinition>`

Informational provenance metadata recorded on authored exports of generated worlds.

### Constructors

#### `public GeneratedWorldOriginDefinition(string WorldName, ulong WorldSeed, string ThemeId, string? PresetId, string? GeneratorVersion, string? SourceGeneratorPackId)`

Informational provenance metadata recorded on authored exports of generated worlds.

**Parameters:**

- `WorldName` (`string`): Player-facing exported world name.
- `WorldSeed` (`ulong`): Master procedural world seed that generated the world.
- `ThemeId` (`string`): Source worldgen theme id.
- `PresetId` (`string?`): Optional source worldgen preset id.
- `GeneratorVersion` (`string?`): Semantic version of the procedural generator that produced the world.
- `SourceGeneratorPackId` (`string?`): Optional source Generator Pack id.

### Properties

#### `public string? GeneratorVersion { get; init; }`

Semantic version of the procedural generator that produced the world.

#### `public string? PresetId { get; init; }`

Optional source worldgen preset id.

#### `public string? SourceGeneratorPackId { get; init; }`

Optional source Generator Pack id.

#### `public string ThemeId { get; init; }`

Source worldgen theme id.

#### `public string WorldName { get; init; }`

Player-facing exported world name.

#### `public ulong WorldSeed { get; init; }`

Master procedural world seed that generated the world.

## `GenerationBudget`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GenerationBudget>`

Density, difficulty, and retry budget for procedural worldgen.

### Constructors

#### `public GenerationBudget(int MinLevel, int MaxLevel, int MaxChunkCount, int MaxSitesPerRegion, int MaxEncountersPerSite, int MaxTrapsPerSite, int MaxRetries, bool RequireConnectivity, bool RequireSolvability, bool RequireSpawnSafety)`

Density, difficulty, and retry budget for procedural worldgen.

### Properties

#### `public int MaxChunkCount { get; init; }`

#### `public int MaxEncountersPerSite { get; init; }`

#### `public int MaxLevel { get; init; }`

#### `public int MaxRetries { get; init; }`

#### `public int MaxSitesPerRegion { get; init; }`

#### `public int MaxTrapsPerSite { get; init; }`

#### `public int MinLevel { get; init; }`

#### `public bool RequireConnectivity { get; init; }`

#### `public bool RequireSolvability { get; init; }`

#### `public bool RequireSpawnSafety { get; init; }`

## `GenerationTriggerKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Trigger condition that initiates deterministic procedural generation.

### Values

#### `CampaignInit = 0`

Initial world-base generation at campaign creation.

#### `RegionEnter = 1`

Lazy generation when entering an unrealized region.

#### `SiteEnter = 2`

Lazy generation when entering an unrealized local site.

#### `QuestDemand = 3`

On-demand generation when a radiant quest needs a target or location.

#### `HostCommand = 4`

Explicit host or developer console trigger.

#### `TimeThreshold = 5`

Triggered after an in-game elapsed time threshold.

#### `DistanceThreshold = 6`

Triggered after an overland distance threshold.

## `GenerationTriggerRule`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GenerationTriggerRule>`

Rule controlling when procedural generation triggers.

### Constructors

#### `public GenerationTriggerRule(string Id, GenerationTriggerKind TriggerKind, string ScopeKeyPrefix, int CooldownHours, int MaxGeneratedPerTrigger, string? TargetSiteTemplateId)`

Rule controlling when procedural generation triggers.

### Properties

#### `public int CooldownHours { get; init; }`

#### `public string Id { get; init; }`

#### `public int MaxGeneratedPerTrigger { get; init; }`

#### `public string ScopeKeyPrefix { get; init; }`

#### `public string? TargetSiteTemplateId { get; init; }`

#### `public GenerationTriggerKind TriggerKind { get; init; }`

## `HazardDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<HazardDefinition>`

Environmental hazard definition with optional saving throw, damage, and effects.

### Constructors

#### `public HazardDefinition(string Id, string Name, string Description, string Kind, Ability? SaveAbility, int? SaveDC, string? DamageDice, DamageType? DamageType, int? ExhaustionLevels, IReadOnlyList<string>? Effects)`

Environmental hazard definition with optional saving throw, damage, and effects.

**Parameters:**

- `Id` (`string`): Stable hazard id.
- `Name` (`string`): Display name.
- `Description` (`string`): Rules text.
- `Kind` (`string`): Hazard kind token.
- `SaveAbility` (`Ability?`): Ability used for the hazard save.
- `SaveDC` (`int?`): Saving throw DC.
- `DamageDice` (`string?`): Damage dice expression.
- `DamageType` (`DamageType?`): Damage type dealt.
- `ExhaustionLevels` (`int?`): Exhaustion levels applied.
- `Effects` (`IReadOnlyList<string>?`): Optional structured effect tokens.

### Properties

#### `public string? DamageDice { get; init; }`

Damage dice expression.

#### `public DamageType? DamageType { get; init; }`

Damage type dealt.

#### `public IReadOnlyList<string>? Effects { get; init; }`

Optional structured effect tokens.

#### `public int? ExhaustionLevels { get; init; }`

Exhaustion levels applied.

#### `public string Kind { get; init; }`

Hazard kind token.

#### `public Ability? SaveAbility { get; init; }`

Ability used for the hazard save.

#### `public int? SaveDC { get; init; }`

Saving throw DC.

## `ItemArmorMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ItemArmorMechanics>`

Structured armor or shield statistics for an item.

### Constructors

#### `public ItemArmorMechanics(string ArmorType, int? BaseArmorClass, int? ArmorClassBonus, int? StrengthRequirement, bool StealthDisadvantage)`

Structured armor or shield statistics for an item.

**Parameters:**

- `ArmorType` (`string`): Armor category token.
- `BaseArmorClass` (`int?`): Base armor class calculation value.
- `ArmorClassBonus` (`int?`): Flat armor class bonus added by the item.
- `StrengthRequirement` (`int?`): Minimum Strength score required to wear.
- `StealthDisadvantage` (`bool`): Whether wearing the armor imposes Stealth disadvantage.

### Properties

#### `public int? ArmorClassBonus { get; init; }`

Flat armor class bonus added by the item.

#### `public string ArmorType { get; init; }`

Armor category token.

#### `public int? BaseArmorClass { get; init; }`

Base armor class calculation value.

#### `public bool StealthDisadvantage { get; init; }`

Whether wearing the armor imposes Stealth disadvantage.

#### `public int? StrengthRequirement { get; init; }`

Minimum Strength score required to wear.

## `ItemContainerMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ItemContainerMechanics>`

Capacity and dimensional rules for a container item.

### Constructors

#### `public ItemContainerMechanics(double? CapacityWeightLb, double? CapacityVolumeCuFt, bool Extradimensional, bool WeightlessContents, string? AllowedItemType, int? CapacityCount, ItemSize? MaxItemSize)`

Capacity and dimensional rules for a container item.

**Parameters:**

- `CapacityWeightLb` (`double?`): Optional maximum total weight in pounds.
- `CapacityVolumeCuFt` (`double?`): Optional maximum volume in cubic feet.
- `Extradimensional` (`bool`): Whether the container has extradimensional storage.
- `WeightlessContents` (`bool`): Whether stored items contribute no carried weight.
- `AllowedItemType` (`string?`): Optional item type restriction.
- `CapacityCount` (`int?`): Optional maximum item count.
- `MaxItemSize` (`ItemSize?`): Optional maximum item size that fits inside.

### Properties

#### `public string? AllowedItemType { get; init; }`

Optional item type restriction.

#### `public int? CapacityCount { get; init; }`

Optional maximum item count.

#### `public double? CapacityVolumeCuFt { get; init; }`

Optional maximum volume in cubic feet.

#### `public double? CapacityWeightLb { get; init; }`

Optional maximum total weight in pounds.

#### `public bool Extradimensional { get; init; }`

Whether the container has extradimensional storage.

#### `public ItemSize? MaxItemSize { get; init; }`

Optional maximum item size that fits inside.

#### `public bool WeightlessContents { get; init; }`

Whether stored items contribute no carried weight.

## `ItemDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<ItemDefinition>`

Item definition

### Constructors

#### `public ItemDefinition(string Id, string Name, string Description, ItemType Type, int Weight, int Value, Rarity Rarity, bool RequiresAttunement, ItemProperties? Properties, ItemMechanics? Mechanics, ItemSize? Size)`

Item definition

**Parameters:**

- `Id` (`string`): Stable item id.
- `Name` (`string`): Display name.
- `Description` (`string`): Rules and flavor text.
- `Type` (`ItemType`): Item category.
- `Weight` (`int`): Weight in pounds.
- `Value` (`int`): Value in copper pieces.
- `Rarity` (`Rarity`): Item rarity.
- `RequiresAttunement` (`bool`): Whether the item requires attunement.
- `Properties` (`ItemProperties?`): Optional legacy item property sheet.
- `Mechanics` (`ItemMechanics?`): Optional structured item mechanics.
- `Size` (`ItemSize?`): Optional physical size class used for container checks.

### Properties

#### `public ItemMechanics? Mechanics { get; init; }`

Optional structured item mechanics.

#### `public ItemProperties? Properties { get; init; }`

Optional legacy item property sheet.

#### `public Rarity Rarity { get; init; }`

Item rarity.

#### `public bool RequiresAttunement { get; init; }`

Whether the item requires attunement.

#### `public ItemSize? Size { get; init; }`

Optional physical size class used for container checks.

#### `public ItemType Type { get; init; }`

Item category.

#### `public int Value { get; init; }`

Value in copper pieces.

#### `public int Weight { get; init; }`

Weight in pounds.

## `ItemMagicMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ItemMagicMechanics>`

Magic item parameters including attunement, charges, and spell casting.

### Constructors

#### `public ItemMagicMechanics(bool RequiresAttunement, IReadOnlyList<AttunementRequirement>? AttunementPrerequisites, int? MaxCharges, string? Recharge, string? SpellId, int? SpellCastLevel, int? ChargesPerCast)`

Magic item parameters including attunement, charges, and spell casting.

**Parameters:**

- `RequiresAttunement` (`bool`): Whether the item requires attunement.
- `AttunementPrerequisites` (`IReadOnlyList<AttunementRequirement>?`): Alternative prerequisite groups for attunement.
- `MaxCharges` (`int?`): Maximum charges held by the item.
- `Recharge` (`string?`): Recharge timing token.
- `SpellId` (`string?`): Spell id cast by the item.
- `SpellCastLevel` (`int?`): Spell level used when cast from the item.
- `ChargesPerCast` (`int?`): Charges consumed per cast.

### Properties

#### `public IReadOnlyList<AttunementRequirement>? AttunementPrerequisites { get; init; }`

Alternative prerequisite groups for attunement.

#### `public int? ChargesPerCast { get; init; }`

Charges consumed per cast.

#### `public int? MaxCharges { get; init; }`

Maximum charges held by the item.

#### `public string? Recharge { get; init; }`

Recharge timing token.

#### `public bool RequiresAttunement { get; init; }`

Whether the item requires attunement.

#### `public int? SpellCastLevel { get; init; }`

Spell level used when cast from the item.

#### `public string? SpellId { get; init; }`

Spell id cast by the item.

## `ItemMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ItemMechanics>`

Structured item mechanics combining slot, container, weapon, armor, magic, and tool behavior.

### Constructors

#### `public ItemMechanics(string? Slot, ItemContainerMechanics? Container, ItemWeaponMechanics? Weapon, ItemArmorMechanics? Armor, ItemMagicMechanics? Magic, IReadOnlyList<string>? Effects, string? ToolAbility, string? ToolUse, string? ToolCategory, string? ToolProficiencyId, bool IsKit, IReadOnlyList<EquipmentItem>? KitContents, bool Unsupported, string? UnsupportedReason, string? Notes)`

Structured item mechanics combining slot, container, weapon, armor, magic, and tool behavior.

**Parameters:**

- `Slot` (`string?`): Equipment slot token when the item can be equipped.
- `Container` (`ItemContainerMechanics?`): Container rules when the item stores other items.
- `Weapon` (`ItemWeaponMechanics?`): Weapon statistics when the item is a weapon.
- `Armor` (`ItemArmorMechanics?`): Armor statistics when the item is armor or a shield.
- `Magic` (`ItemMagicMechanics?`): Magic item parameters when the item is magical.
- `Effects` (`IReadOnlyList<string>?`): Optional structured effect tokens.
- `ToolAbility` (`string?`): Ability id used with tool checks.
- `ToolUse` (`string?`): Tool use description or category token.
- `ToolCategory` (`string?`): Tool category id.
- `ToolProficiencyId` (`string?`): Tool proficiency id granted or required.
- `IsKit` (`bool`): Whether the item represents a bundled kit.
- `KitContents` (`IReadOnlyList<EquipmentItem>?`): Items expanded when this kit is granted as starting equipment.
- `Unsupported` (`bool`): Whether the item uses mechanics the runtime does not model.
- `UnsupportedReason` (`string?`): Reason the item is marked unsupported.
- `Notes` (`string?`): Optional implementation notes.

### Properties

#### `public ItemArmorMechanics? Armor { get; init; }`

Armor statistics when the item is armor or a shield.

#### `public ItemContainerMechanics? Container { get; init; }`

Container rules when the item stores other items.

#### `public IReadOnlyList<string>? Effects { get; init; }`

Optional structured effect tokens.

#### `public bool IsKit { get; init; }`

Whether the item represents a bundled kit.

#### `public IReadOnlyList<EquipmentItem>? KitContents { get; init; }`

Items expanded when this kit is granted as starting equipment.

#### `public ItemMagicMechanics? Magic { get; init; }`

Magic item parameters when the item is magical.

#### `public string? Notes { get; init; }`

Optional implementation notes.

#### `public string? Slot { get; init; }`

Equipment slot token when the item can be equipped.

#### `public string? ToolAbility { get; init; }`

Ability id used with tool checks.

#### `public string? ToolCategory { get; init; }`

Tool category id.

#### `public string? ToolProficiencyId { get; init; }`

Tool proficiency id granted or required.

#### `public string? ToolUse { get; init; }`

Tool use description or category token.

#### `public bool Unsupported { get; init; }`

Whether the item uses mechanics the runtime does not model.

#### `public string? UnsupportedReason { get; init; }`

Reason the item is marked unsupported.

#### `public ItemWeaponMechanics? Weapon { get; init; }`

Weapon statistics when the item is a weapon.

## `ItemProperties`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ItemProperties>`

Legacy flat item property sheet used alongside `ItemMechanics`.

### Constructors

#### `public ItemProperties(DiceExpression? Damage, DamageType? DamageType, WeaponProperty[]? WeaponProperties, Range? Range, int? ArmorClass, ArmorType? ArmorType, int? StrengthRequirement, bool? StealthDisadvantage, SpellDefinition? Spell, int? Charges, bool? ConsumedOnUse)`

Legacy flat item property sheet used alongside `ItemMechanics`.

**Parameters:**

- `Damage` (`DiceExpression?`): Weapon damage dice expression.
- `DamageType` (`DamageType?`): Weapon damage type.
- `WeaponProperties` (`WeaponProperty[]?`): Weapon property list.
- `Range` (`Range?`): Weapon range descriptor.
- `ArmorClass` (`int?`): Armor class value.
- `ArmorType` (`ArmorType?`): Armor category.
- `StrengthRequirement` (`int?`): Minimum Strength score required.
- `StealthDisadvantage` (`bool?`): Whether the item imposes Stealth disadvantage.
- `Spell` (`SpellDefinition?`): Embedded spell definition for spell scrolls or similar items.
- `Charges` (`int?`): Number of charges.
- `ConsumedOnUse` (`bool?`): Whether the item is consumed on use.

### Properties

#### `public int? ArmorClass { get; init; }`

Armor class value.

#### `public ArmorType? ArmorType { get; init; }`

Armor category.

#### `public int? Charges { get; init; }`

Number of charges.

#### `public bool? ConsumedOnUse { get; init; }`

Whether the item is consumed on use.

#### `public DiceExpression? Damage { get; init; }`

Weapon damage dice expression.

#### `public DamageType? DamageType { get; init; }`

Weapon damage type.

#### `public Range? Range { get; init; }`

Weapon range descriptor.

#### `public SpellDefinition? Spell { get; init; }`

Embedded spell definition for spell scrolls or similar items.

#### `public bool? StealthDisadvantage { get; init; }`

Whether the item imposes Stealth disadvantage.

#### `public int? StrengthRequirement { get; init; }`

Minimum Strength score required.

#### `public WeaponProperty[]? WeaponProperties { get; init; }`

Weapon property list.

## `ItemSize`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Coarse physical size class for container fit checks (engine convention, not SRD data).

### Values

#### `Tiny = 0`

Coins, gems, rings, potions, scrolls, ammunition.

#### `Small = 1`

Daggers, small tools, pouches.

#### `Medium = 2`

Most weapons, armor, shields, and gear.

#### `Large = 3`

Heavy weapons, large packs, bulky gear.

#### `Huge = 4`

Mounts, vehicles, very large objects.

## `ItemType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Broad item category used by inventory and equipment rules.

### Values

#### `Weapon = 0`

Melee or ranged weapon.

#### `Armor = 1`

Body armor.

#### `Shield = 2`

Shield.

#### `Potion = 3`

Drinkable potion.

#### `Scroll = 4`

Magic scroll.

#### `Wand = 5`

Wand.

#### `Staff = 6`

Staff.

#### `Ring = 7`

Ring.

#### `Rod = 8`

Rod.

#### `WondrousItem = 9`

Wondrous item.

#### `Ammunition = 10`

Ammunition for ranged weapons.

#### `AdventuringGear = 11`

General adventuring gear.

#### `Tool = 12`

Artisan, gaming, musical, or other tool.

#### `Gem = 13`

Gem or gemstone.

#### `ArtObject = 14`

Art object or treasure.

#### `Currency = 15`

Currency item.

#### `Container = 16`

Bag, chest, or other container.

#### `Mount = 17`

Mount.

#### `Vehicle = 18`

Vehicle.

#### `Saddle = 19`

Saddle or riding tack.

#### `Service = 20`

Paid service.

#### `Lifestyle = 21`

Lifestyle expense.

#### `Food = 22`

Food or drink.

#### `Lodging = 23`

Lodging expense.

#### `Trinket = 24`

Trinket.

#### `Focus = 25`

Spellcasting focus.

## `ItemWeaponMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ItemWeaponMechanics>`

Structured weapon statistics for an item.

### Constructors

#### `public ItemWeaponMechanics(string Category, DiceExpression? Damage, DamageType? DamageType, IReadOnlyList<WeaponProperty>? Properties, int? RangeNormalFeet, int? RangeLongFeet, string? VersatileDamage, string? AmmunitionType, WeaponMasteryProperty? MasteryProperty)`

Structured weapon statistics for an item.

**Parameters:**

- `Category` (`string`): Weapon category token (simple or martial, melee or ranged).
- `Damage` (`DiceExpression?`): Damage dice expression.
- `DamageType` (`DamageType?`): Damage type dealt.
- `Properties` (`IReadOnlyList<WeaponProperty>?`): Weapon property list.
- `RangeNormalFeet` (`int?`): Normal range in feet for ranged weapons.
- `RangeLongFeet` (`int?`): Long range in feet for ranged weapons.
- `VersatileDamage` (`string?`): Versatile damage dice expression.
- `AmmunitionType` (`string?`): Required ammunition type.
- `MasteryProperty` (`WeaponMasteryProperty?`): Weapon mastery property.

### Properties

#### `public string? AmmunitionType { get; init; }`

Required ammunition type.

#### `public string Category { get; init; }`

Weapon category token (simple or martial, melee or ranged).

#### `public DiceExpression? Damage { get; init; }`

Damage dice expression.

#### `public DamageType? DamageType { get; init; }`

Damage type dealt.

#### `public WeaponMasteryProperty? MasteryProperty { get; init; }`

Weapon mastery property.

#### `public IReadOnlyList<WeaponProperty>? Properties { get; init; }`

Weapon property list.

#### `public int? RangeLongFeet { get; init; }`

Long range in feet for ranged weapons.

#### `public int? RangeNormalFeet { get; init; }`

Normal range in feet for ranged weapons.

#### `public string? VersatileDamage { get; init; }`

Versatile damage dice expression.

## `JsonContentLoader`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed class`
- **Implements:** `IContentLoader`

JSON content loader for development mode and tests.

### Constructors

#### `public JsonContentLoader(string contentRoot)`

Initializes a new instance of the `JsonContentLoader` class.

**Parameters:**

- `contentRoot` (`string`): Path to the Content directory.

### Properties

#### `public string ContentRoot { get; }`

Gets the configured content root directory.

### Methods

#### `public Task<GameContent> LoadAsync(CancellationToken cancellationToken)`

_Documentation inherited from a base type or interface._

#### `public Task ReloadAsync(CancellationToken cancellationToken)`

_Documentation inherited from a base type or interface._

### Events

#### `public event Action<GameContent> ContentReloaded`

_Documentation inherited from a base type or interface._

## `JurisdictionAgreementDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<JurisdictionAgreementDefinition>`

Inter-jurisdiction record-sharing and extradition agreement.

### Constructors

#### `public JurisdictionAgreementDefinition(string TargetJurisdictionId, bool SharesWantedRecords, bool ExtraditionEnabled, CrimeSeverity MinSeverityForExtradition, int SyncDelayHours, ConditionExpression? Condition)`

Inter-jurisdiction record-sharing and extradition agreement.

### Properties

#### `public ConditionExpression? Condition { get; init; }`

#### `public bool ExtraditionEnabled { get; init; }`

#### `public CrimeSeverity MinSeverityForExtradition { get; init; }`

#### `public bool SharesWantedRecords { get; init; }`

#### `public int SyncDelayHours { get; init; }`

#### `public string TargetJurisdictionId { get; init; }`

## `JurisdictionArchetypeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<JurisdictionArchetypeDefinition>`

Reusable procedural jurisdiction archetype selected per settlement and synthesized into a `JurisdictionDefinition`.

### Constructors

#### `public JurisdictionArchetypeDefinition(string Id, string Name, string Description, WantedScaleDefinition WantedScale, CrimeDecayPolicyDefinition DecayPolicy, WitnessReportingPolicyDefinition WitnessRules, TrialProcedureDefinition TrialProcedure, IReadOnlyList<CrimePolicyRule>? LawPolicy, int Weight, IReadOnlyList<string>? Tags, IReadOnlyList<string>? ThemeTags, IReadOnlyList<string>? AnyBiomeIds, IReadOnlyList<int>? EligibleSettlementTiers, IReadOnlyList<FactionCategory>? EligibleFactionCategories, IReadOnlyList<FactionCategory>? ExcludedFactionCategories, IReadOnlyList<string>? EligibleFactionTags, IReadOnlyList<string>? EligibleFactionArchetypeIds, IReadOnlyList<string>? ExcludedFactionArchetypeIds, string? NamePattern, LawEnforcementStatus DefaultLegalStatus, double BountyMultiplier, double HeatMultiplier, double JailHoursMultiplier, bool DefaultAllowBail, double DefaultBailMultiplier, bool DefaultRequiresTrial, IReadOnlyList<JurisdictionAuthorityTemplate>? Authorities, IReadOnlyList<ContrabandRuleDefinition>? ContrabandRules, IReadOnlyList<ArchetypeAffinity>? Affinities, bool IsFallback, int Version)`

Reusable procedural jurisdiction archetype selected per settlement and synthesized into a `JurisdictionDefinition`.

### Properties

#### `public IReadOnlyList<ArchetypeAffinity>? Affinities { get; init; }`

#### `public IReadOnlyList<string>? AnyBiomeIds { get; init; }`

#### `public IReadOnlyList<JurisdictionAuthorityTemplate>? Authorities { get; init; }`

#### `public double BountyMultiplier { get; init; }`

#### `public IReadOnlyList<ContrabandRuleDefinition>? ContrabandRules { get; init; }`

#### `public CrimeDecayPolicyDefinition DecayPolicy { get; init; }`

#### `public bool DefaultAllowBail { get; init; }`

#### `public double DefaultBailMultiplier { get; init; }`

#### `public LawEnforcementStatus DefaultLegalStatus { get; init; }`

#### `public bool DefaultRequiresTrial { get; init; }`

#### `public IReadOnlyList<string>? EligibleFactionArchetypeIds { get; init; }`

#### `public IReadOnlyList<FactionCategory>? EligibleFactionCategories { get; init; }`

#### `public IReadOnlyList<string>? EligibleFactionTags { get; init; }`

#### `public IReadOnlyList<int>? EligibleSettlementTiers { get; init; }`

#### `public IReadOnlyList<string>? ExcludedFactionArchetypeIds { get; init; }`

#### `public IReadOnlyList<FactionCategory>? ExcludedFactionCategories { get; init; }`

#### `public double HeatMultiplier { get; init; }`

#### `public bool IsFallback { get; init; }`

#### `public double JailHoursMultiplier { get; init; }`

#### `public IReadOnlyList<CrimePolicyRule>? LawPolicy { get; init; }`

#### `public string? NamePattern { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public IReadOnlyList<string>? ThemeTags { get; init; }`

#### `public TrialProcedureDefinition TrialProcedure { get; init; }`

#### `public int Version { get; init; }`

#### `public WantedScaleDefinition WantedScale { get; init; }`

#### `public int Weight { get; init; }`

#### `public WitnessReportingPolicyDefinition WitnessRules { get; init; }`

## `JurisdictionAuthorityTemplate`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<JurisdictionAuthorityTemplate>`

Authority/guard template instantiated into a generated settlement jurisdiction.

### Constructors

#### `public JurisdictionAuthorityTemplate(string Id, string Name, AuthorityRole Role, string? MonsterTemplateId, IReadOnlyList<string>? FallbackMonsterTemplateIds, bool PreferNonlethalCapture, bool Corruptible, int BribeDc, int AlertEscalationMinutes, int BackupCount)`

Authority/guard template instantiated into a generated settlement jurisdiction.

**Parameters:**

- `Id` (`string`): Template id suffix.
- `Name` (`string`): Authority display name.
- `Role` (`AuthorityRole`): Authority behavioral role.
- `MonsterTemplateId` (`string?`): Preferred base monster template id.
- `FallbackMonsterTemplateIds` (`IReadOnlyList<string>?`): Fallback monster template ids if preferred is absent.
- `PreferNonlethalCapture` (`bool`): Whether authorities prefer nonlethal capture.
- `Corruptible` (`bool`): Whether authorities accept bribes.
- `BribeDc` (`int`): Bribe difficulty class.
- `AlertEscalationMinutes` (`int`): Minutes until alert escalation.
- `BackupCount` (`int`): Backup responder count.

### Properties

#### `public int AlertEscalationMinutes { get; init; }`

Minutes until alert escalation.

#### `public int BackupCount { get; init; }`

Backup responder count.

#### `public int BribeDc { get; init; }`

Bribe difficulty class.

#### `public bool Corruptible { get; init; }`

Whether authorities accept bribes.

#### `public IReadOnlyList<string>? FallbackMonsterTemplateIds { get; init; }`

Fallback monster template ids if preferred is absent.

#### `public string Id { get; init; }`

Template id suffix.

#### `public string? MonsterTemplateId { get; init; }`

Preferred base monster template id.

#### `public string Name { get; init; }`

Authority display name.

#### `public bool PreferNonlethalCapture { get; init; }`

Whether authorities prefer nonlethal capture.

#### `public AuthorityRole Role { get; init; }`

Authority behavioral role.

## `JurisdictionDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<JurisdictionDefinition>`

Complete structured definition of a legal jurisdiction, authority network, and legal code.

### Constructors

#### `public JurisdictionDefinition(string Id, string Name, string Description, JurisdictionScope Scope, string ControllingFactionId, WantedScaleDefinition WantedScale, CrimeDecayPolicyDefinition DecayPolicy, IReadOnlyList<JurisdictionLawEntryDefinition> LegalCode, WitnessReportingPolicyDefinition WitnessRules, TrialProcedureDefinition TrialProcedure, string? NameKey, string? DescriptionKey, IReadOnlyList<string>? RegionIds, IReadOnlyList<string>? SceneIds, IReadOnlyList<ContrabandRuleDefinition>? ContrabandRules, IReadOnlyList<PropertyZoneDefinition>? PropertyZones, IReadOnlyList<AuthorityGuardTemplateDefinition>? Authorities, IReadOnlyList<PrisonFacilityDefinition>? Prisons, IReadOnlyList<JurisdictionAgreementDefinition>? InterJurisdictionAgreements, IReadOnlyList<JurisdictionQuestHookDefinition>? QuestHooks, IReadOnlyList<string>? Tags, int Version, IReadOnlyList<JurisdictionMigrationDefinition>? Migrations)`

Complete structured definition of a legal jurisdiction, authority network, and legal code.

### Properties

#### `public IReadOnlyList<AuthorityGuardTemplateDefinition>? Authorities { get; init; }`

#### `public IReadOnlyList<ContrabandRuleDefinition>? ContrabandRules { get; init; }`

#### `public string ControllingFactionId { get; init; }`

#### `public CrimeDecayPolicyDefinition DecayPolicy { get; init; }`

#### `public string? DescriptionKey { get; init; }`

#### `public IReadOnlyList<JurisdictionAgreementDefinition>? InterJurisdictionAgreements { get; init; }`

#### `public IReadOnlyList<JurisdictionLawEntryDefinition> LegalCode { get; init; }`

#### `public IReadOnlyList<JurisdictionMigrationDefinition>? Migrations { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public IReadOnlyList<PrisonFacilityDefinition>? Prisons { get; init; }`

#### `public IReadOnlyList<PropertyZoneDefinition>? PropertyZones { get; init; }`

#### `public IReadOnlyList<JurisdictionQuestHookDefinition>? QuestHooks { get; init; }`

#### `public IReadOnlyList<string>? RegionIds { get; init; }`

#### `public IReadOnlyList<string>? SceneIds { get; init; }`

#### `public JurisdictionScope Scope { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public TrialProcedureDefinition TrialProcedure { get; init; }`

#### `public int Version { get; init; }`

#### `public WantedScaleDefinition WantedScale { get; init; }`

#### `public WitnessReportingPolicyDefinition WitnessRules { get; init; }`

## `JurisdictionLawEntryDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<JurisdictionLawEntryDefinition>`

Per-jurisdiction legal code entry binding a crime definition to local rules.

### Constructors

#### `public JurisdictionLawEntryDefinition(string CrimeId, LawEnforcementStatus LegalStatus, int? BountyOverrideCopper, int? HeatOverride, int? JailHoursOverride, bool AllowBail, double BailMultiplier, bool RequiresTrial, ConditionExpression? Condition)`

Per-jurisdiction legal code entry binding a crime definition to local rules.

### Properties

#### `public bool AllowBail { get; init; }`

#### `public double BailMultiplier { get; init; }`

#### `public int? BountyOverrideCopper { get; init; }`

#### `public ConditionExpression? Condition { get; init; }`

#### `public string CrimeId { get; init; }`

#### `public int? HeatOverride { get; init; }`

#### `public int? JailHoursOverride { get; init; }`

#### `public LawEnforcementStatus LegalStatus { get; init; }`

#### `public bool RequiresTrial { get; init; }`

## `JurisdictionMigrationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<JurisdictionMigrationDefinition>`

Save migration record for renamed jurisdiction, wanted tier, or crime identifiers.

### Constructors

#### `public JurisdictionMigrationDefinition(int FromVersion, int ToVersion, IReadOnlyDictionary<string, string>? JurisdictionIdRemaps, IReadOnlyDictionary<string, string>? WantedTierIdRemaps, IReadOnlyDictionary<string, string>? CrimeIdRemaps)`

Save migration record for renamed jurisdiction, wanted tier, or crime identifiers.

### Properties

#### `public IReadOnlyDictionary<string, string>? CrimeIdRemaps { get; init; }`

#### `public int FromVersion { get; init; }`

#### `public IReadOnlyDictionary<string, string>? JurisdictionIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

#### `public IReadOnlyDictionary<string, string>? WantedTierIdRemaps { get; init; }`

## `JurisdictionQuestHookDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<JurisdictionQuestHookDefinition>`

Quest hook tied to a jurisdiction's justice system.

### Constructors

#### `public JurisdictionQuestHookDefinition(string QuestId, JurisdictionQuestHookKind HookKind, string? MinWantedTierId)`

Quest hook tied to a jurisdiction's justice system.

### Properties

#### `public JurisdictionQuestHookKind HookKind { get; init; }`

#### `public string? MinWantedTierId { get; init; }`

#### `public string QuestId { get; init; }`

## `JurisdictionQuestHookKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

How a quest hooks into a jurisdiction's justice system.

### Values

#### `BountyContract = 0`

Bounty contract issued by the jurisdiction.

#### `Amnesty = 1`

Amnesty task to clear active heat or wanted status.

#### `Pardon = 2`

Formal pardon quest.

#### `Jailbreak = 3`

Jailbreak or prisoner rescue quest.

#### `Investigation = 4`

Investigation or false-accusation clearing quest.

## `JurisdictionScope`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Geographic or political scope of a legal jurisdiction.

### Values

#### `Settlement = 0`

Small village or hamlet.

#### `Town = 1`

Chartered town.

#### `City = 2`

Major walled city or metropolis.

#### `Region = 3`

Broader frontier or provincial region.

#### `FactionTerritory = 4`

Territory governed directly by a faction or guild.

#### `Outpost = 5`

Military garrison, fort, or watchtower outpost.

#### `Custom = 6`

Custom mod-defined jurisdiction scope.

## `LanguageCategory`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

SRD 5.2.1 language availability category.

### Values

#### `Standard = 0`

Standard languages widely spoken across the Material Plane.

#### `Rare = 1`

Rare, planar, or secret languages granted by specific features.

## `LanguageDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<LanguageDefinition>`

Structured language definition from the SRD Standard or Rare tables (or mod content).

### Constructors

#### `public LanguageDefinition(string Id, string Name, string Description, LanguageCategory Category, string? Origin, IReadOnlyList<string>? Dialects, bool BuiltIn)`

Structured language definition from the SRD Standard or Rare tables (or mod content).

**Parameters:**

- `Id` (`string`): Stable language id.
- `Name` (`string`): Display name.
- `Description` (`string`): Description of the language.
- `Category` (`LanguageCategory`): Standard or rare language category.
- `Origin` (`string?`): Optional origin or script description.
- `Dialects` (`IReadOnlyList<string>?`): Optional dialect names.
- `BuiltIn` (`bool`): Whether the language is part of the built-in SRD base content.

### Properties

#### `public bool BuiltIn { get; init; }`

Whether the language is part of the built-in SRD base content.

#### `public LanguageCategory Category { get; init; }`

Standard or rare language category.

#### `public IReadOnlyList<string>? Dialects { get; init; }`

Optional dialect names.

#### `public string? Origin { get; init; }`

Optional origin or script description.

## `LawEnforcementStatus`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Enforcement status of a crime within a jurisdiction's legal code.

### Values

#### `Illegal = 0`

Act is illegal and prosecuted under normal penalties.

#### `Restricted = 1`

Act is illegal unless a permit or exception condition is met.

#### `Permitted = 2`

Act is permitted and not prosecuted in this jurisdiction.

#### `CapitalOffense = 3`

Act is treated as a capital offense in this jurisdiction.

## `LevelRange`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LevelRange>`

Inclusive character level range.

### Constructors

#### `public LevelRange(int Min, int Max)`

Inclusive character level range.

**Parameters:**

- `Min` (`int`): Minimum level (1-20).
- `Max` (`int`): Maximum level (1-20).

### Properties

#### `public int Max { get; init; }`

Maximum level (1-20).

#### `public int Min { get; init; }`

Minimum level (1-20).

## `LightSourceDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<LightSourceDefinition>`

Light source definition with bright and dim radii.

### Constructors

#### `public LightSourceDefinition(string Id, string Name, string Description, int BrightRadiusFeet, int DimRadiusFeet, int? DurationMinutes, bool Consumable, string? ItemId)`

Light source definition with bright and dim radii.

**Parameters:**

- `Id` (`string`): Stable light source id.
- `Name` (`string`): Display name.
- `Description` (`string`): Description of the light source.
- `BrightRadiusFeet` (`int`): Bright light radius in feet.
- `DimRadiusFeet` (`int`): Dim light radius in feet.
- `DurationMinutes` (`int?`): Optional burn duration in minutes.
- `Consumable` (`bool`): Whether the light source is consumed when used.
- `ItemId` (`string?`): Optional item id that provides the light source.

### Properties

#### `public int BrightRadiusFeet { get; init; }`

Bright light radius in feet.

#### `public bool Consumable { get; init; }`

Whether the light source is consumed when used.

#### `public int DimRadiusFeet { get; init; }`

Dim light radius in feet.

#### `public int? DurationMinutes { get; init; }`

Optional burn duration in minutes.

#### `public string? ItemId { get; init; }`

Optional item id that provides the light source.

## `LineageDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<LineageDefinition>`

A lineage within a species (for example Drow or Wood Elf).

### Constructors

#### `public LineageDefinition(string Id, string Name, string Description, IReadOnlyDictionary<Ability, int> AbilityScoreIncreases, IReadOnlyList<TraitDefinition> Traits)`

A lineage within a species (for example Drow or Wood Elf).

**Parameters:**

- `Id` (`string`): Stable lineage id.
- `Name` (`string`): Display name.
- `Description` (`string`): Player-facing description.
- `AbilityScoreIncreases` (`IReadOnlyDictionary<Ability, int>`): Ability score increases granted by the lineage.
- `Traits` (`IReadOnlyList<TraitDefinition>`): Lineage traits.

### Properties

#### `public IReadOnlyDictionary<Ability, int> AbilityScoreIncreases { get; init; }`

Ability score increases granted by the lineage.

#### `public IReadOnlyList<TraitDefinition> Traits { get; init; }`

Lineage traits.

## `LocalizationTableDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<LocalizationTableDefinition>`

Localization table mapping localization keys to text templates with dynamic tokens.

### Constructors

#### `public LocalizationTableDefinition(string Id, string Name, string Description, string Locale, IReadOnlyDictionary<string, string> Entries)`

Localization table mapping localization keys to text templates with dynamic tokens.

### Properties

#### `public IReadOnlyDictionary<string, string> Entries { get; init; }`

#### `public string Locale { get; init; }`

## `LootCurrencyRoll`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LootCurrencyRoll>`

Currency roll specification inside a loot table.

### Constructors

#### `public LootCurrencyRoll(CoinDenomination Denomination, string DiceNotation, double Chance)`

Currency roll specification inside a loot table.

### Properties

#### `public double Chance { get; init; }`

#### `public CoinDenomination Denomination { get; init; }`

#### `public string DiceNotation { get; init; }`

## `LootEntryKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of entry in a loot table.

### Values

#### `Item = 0`

Drops a concrete item definition.

#### `NestedTable = 1`

Rolls on a nested loot table.

#### `Valuable = 2`

Drops a gem, art object, or trade good from this table's valuables list.

#### `Nothing = 3`

Empty roll (no drop).

## `LootTableDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<LootTableDefinition>`

Top-level loot/treasure table definition.

### Constructors

#### `public LootTableDefinition(string Id, string Name, string Description, int SchemaVersion, LootTableScope Scope, int RollsMin, int RollsMax, IReadOnlyList<LootTableEntry> Entries, double? MinCr, double? MaxCr, int? MinLevel, int? MaxLevel, Rarity? RarityTier, IReadOnlyList<string>? ThemeTags, bool UniqueDrops, IReadOnlyList<LootCurrencyRoll>? CurrencyRolls, IReadOnlyList<LootValuableEntry>? Valuables, IReadOnlyList<LootTableMigration>? Migrations)`

Top-level loot/treasure table definition.

### Properties

#### `public IReadOnlyList<LootCurrencyRoll>? CurrencyRolls { get; init; }`

#### `public IReadOnlyList<LootTableEntry> Entries { get; init; }`

#### `public double? MaxCr { get; init; }`

#### `public int? MaxLevel { get; init; }`

#### `public IReadOnlyList<LootTableMigration>? Migrations { get; init; }`

#### `public double? MinCr { get; init; }`

#### `public int? MinLevel { get; init; }`

#### `public Rarity? RarityTier { get; init; }`

#### `public int RollsMax { get; init; }`

#### `public int RollsMin { get; init; }`

#### `public int SchemaVersion { get; init; }`

#### `public LootTableScope Scope { get; init; }`

#### `public IReadOnlyList<string>? ThemeTags { get; init; }`

#### `public bool UniqueDrops { get; init; }`

#### `public IReadOnlyList<LootValuableEntry>? Valuables { get; init; }`

## `LootTableEntry`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LootTableEntry>`

Single weighted drop entry inside a loot table.

### Constructors

#### `public LootTableEntry(LootEntryKind EntryKind, int Weight, int MinQuantity, int MaxQuantity, string? ItemId, string? NestedLootTableId, string? ValuableId, int? MinLevel, int? MaxLevel, Rarity? Rarity, string? NameTableId, ConditionExpression? Condition, bool GenerateName)`

Single weighted drop entry inside a loot table.

### Properties

#### `public ConditionExpression? Condition { get; init; }`

#### `public LootEntryKind EntryKind { get; init; }`

#### `public bool GenerateName { get; init; }`

#### `public string? ItemId { get; init; }`

#### `public int? MaxLevel { get; init; }`

#### `public int MaxQuantity { get; init; }`

#### `public int? MinLevel { get; init; }`

#### `public int MinQuantity { get; init; }`

#### `public string? NameTableId { get; init; }`

#### `public string? NestedLootTableId { get; init; }`

#### `public Rarity? Rarity { get; init; }`

#### `public string? ValuableId { get; init; }`

#### `public int Weight { get; init; }`

## `LootTableMigration`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LootTableMigration>`

Versioned migration record for loot tables.

### Constructors

#### `public LootTableMigration(int FromVersion, int ToVersion, string? Notes, IReadOnlyDictionary<string, string>? TableIdRemaps)`

Versioned migration record for loot tables.

### Properties

#### `public int FromVersion { get; init; }`

#### `public string? Notes { get; init; }`

#### `public IReadOnlyDictionary<string, string>? TableIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `LootTableScope`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Intended usage scope of a loot/treasure table.

### Values

#### `Individual = 0`

Individual creature pocket loot.

#### `Hoard = 1`

Multi-creature or dungeon treasure hoard.

#### `Container = 2`

Chest, crate, or container contents.

#### `QuestReward = 3`

Quest completion bonus reward.

#### `MerchantStock = 4`

Merchant rotating stock supplement.

#### `Boss = 5`

Boss encounter reward table.

#### `Custom = 6`

Custom mod-defined loot scope.

## `LootValuableCategory`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Category of non-item valuable treasure.

### Values

#### `Gem = 0`

Precious or semi-precious gemstone.

#### `ArtObject = 1`

Decorative or historical art object.

#### `TradeGood = 2`

Bulk trade good.

## `LootValuableEntry`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LootValuableEntry>`

Gem, art object, or trade good entry inside a loot table.

### Constructors

#### `public LootValuableEntry(string Id, string Name, LootValuableCategory Category, int ValueGp, int Weight, int MinQuantity, int MaxQuantity)`

Gem, art object, or trade good entry inside a loot table.

### Properties

#### `public LootValuableCategory Category { get; init; }`

#### `public string Id { get; init; }`

#### `public int MaxQuantity { get; init; }`

#### `public int MinQuantity { get; init; }`

#### `public string Name { get; init; }`

#### `public int ValueGp { get; init; }`

#### `public int Weight { get; init; }`

## `MerchantArchetypeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<MerchantArchetypeDefinition>`

Reusable procedural merchant archetype selected per settlement and instantiated into a `MerchantDefinition` by `PopulaceGenerator`.

### Constructors

#### `public MerchantArchetypeDefinition(string Id, string Name, string Description, MerchantType MerchantType, MerchantWealthDefinition Wealth, MerchantTradePolicyDefinition TradePolicy, int Weight, IReadOnlyList<string>? Tags, IReadOnlyList<string>? ThemeTags, IReadOnlyList<string>? AnyBiomeIds, IReadOnlyList<int>? EligibleSettlementTiers, int MinDangerTier, int MaxDangerTier, IReadOnlyList<FactionCategory>? EligibleFactionCategories, IReadOnlyList<FactionCategory>? ExcludedFactionCategories, IReadOnlyList<string>? EligibleFactionTags, IReadOnlyList<string>? EligibleEconomyTags, IReadOnlyList<string>? EligibleEconomyArchetypeIds, IReadOnlyList<string>? NpcTemplateIds, IReadOnlyList<string>? Specializations, int SchemaVersion, RestockScheduleDefinition? RestockSchedule, ShopScheduleDefinition? OperatingHours, MerchantHagglePolicyDefinition? Haggling, FencePolicyDefinition? Fence, IReadOnlyList<MerchantStockPoolEntryDefinition>? StockEntries, IReadOnlyList<StockTableProfileDefinition>? StockProfiles, IReadOnlyList<string>? ServiceIds, IReadOnlyList<string>? RecipeIds, IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers, bool IsFallback, int Version)`

Reusable procedural merchant archetype selected per settlement and instantiated into a `MerchantDefinition` by `PopulaceGenerator`.

**Parameters:**

- `Id` (`string`): Archetype id.
- `Name` (`string`): Archetype display name.
- `Description` (`string`): Archetype description.
- `MerchantType` (`MerchantType`): Merchant type for the generated merchant.
- `Wealth` (`MerchantWealthDefinition`): Base merchant wealth before tier/danger/economy scaling.
- `TradePolicy` (`MerchantTradePolicyDefinition`): Base buy/sell trade policy before economy overrides.
- `Weight` (`int`): Relative selection weight.
- `Tags` (`IReadOnlyList<string>?`): Archetype tags.
- `ThemeTags` (`IReadOnlyList<string>?`): Compatible worldgen theme tags.
- `AnyBiomeIds` (`IReadOnlyList<string>?`): Compatible biome ids.
- `EligibleSettlementTiers` (`IReadOnlyList<int>?`): Compatible settlement tiers (1..3).
- `MinDangerTier` (`int`): Minimum overland danger tier (1..4).
- `MaxDangerTier` (`int`): Maximum overland danger tier (1..4).
- `EligibleFactionCategories` (`IReadOnlyList<FactionCategory>?`): Compatible controlling faction categories.
- `ExcludedFactionCategories` (`IReadOnlyList<FactionCategory>?`): Excluded controlling faction categories.
- `EligibleFactionTags` (`IReadOnlyList<string>?`): Compatible controlling faction tags.
- `EligibleEconomyTags` (`IReadOnlyList<string>?`): Compatible economy archetype tags.
- `EligibleEconomyArchetypeIds` (`IReadOnlyList<string>?`): Compatible economy archetype ids.
- `NpcTemplateIds` (`IReadOnlyList<string>?`): Compatible keeper NPC template ids.
- `Specializations` (`IReadOnlyList<string>?`): Merchant specialization labels.
- `SchemaVersion` (`int`): Schema version.
- `RestockSchedule` (`RestockScheduleDefinition?`): Base restock schedule before economy interval multiplier.
- `OperatingHours` (`ShopScheduleDefinition?`): Operating hours policy.
- `Haggling` (`MerchantHagglePolicyDefinition?`): Base haggling policy.
- `Fence` (`FencePolicyDefinition?`): Fence/black-market policy.
- `StockEntries` (`IReadOnlyList<MerchantStockPoolEntryDefinition>?`): Declarative stock pool entries.
- `StockProfiles` (`IReadOnlyList<StockTableProfileDefinition>?`): Declarative category/rarity stock profiles.
- `ServiceIds` (`IReadOnlyList<string>?`): Service ids offered (filtered by economy policy service tiers).
- `RecipeIds` (`IReadOnlyList<string>?`): Crafting recipe ids offered.
- `PriceModifiers` (`IReadOnlyList<PriceModifierRuleDefinition>?`): Price modifier rules with token bindings bound at generation time.
- `IsFallback` (`bool`): Whether this archetype is only used when no normal archetype matches.
- `Version` (`int`): Content version.

### Properties

#### `public IReadOnlyList<string>? AnyBiomeIds { get; init; }`

Compatible biome ids.

#### `public IReadOnlyList<string>? EligibleEconomyArchetypeIds { get; init; }`

Compatible economy archetype ids.

#### `public IReadOnlyList<string>? EligibleEconomyTags { get; init; }`

Compatible economy archetype tags.

#### `public IReadOnlyList<FactionCategory>? EligibleFactionCategories { get; init; }`

Compatible controlling faction categories.

#### `public IReadOnlyList<string>? EligibleFactionTags { get; init; }`

Compatible controlling faction tags.

#### `public IReadOnlyList<int>? EligibleSettlementTiers { get; init; }`

Compatible settlement tiers (1..3).

#### `public IReadOnlyList<FactionCategory>? ExcludedFactionCategories { get; init; }`

Excluded controlling faction categories.

#### `public FencePolicyDefinition? Fence { get; init; }`

Fence/black-market policy.

#### `public MerchantHagglePolicyDefinition? Haggling { get; init; }`

Base haggling policy.

#### `public bool IsFallback { get; init; }`

Whether this archetype is only used when no normal archetype matches.

#### `public int MaxDangerTier { get; init; }`

Maximum overland danger tier (1..4).

#### `public MerchantType MerchantType { get; init; }`

Merchant type for the generated merchant.

#### `public int MinDangerTier { get; init; }`

Minimum overland danger tier (1..4).

#### `public IReadOnlyList<string>? NpcTemplateIds { get; init; }`

Compatible keeper NPC template ids.

#### `public ShopScheduleDefinition? OperatingHours { get; init; }`

Operating hours policy.

#### `public IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers { get; init; }`

Price modifier rules with token bindings bound at generation time.

#### `public IReadOnlyList<string>? RecipeIds { get; init; }`

Crafting recipe ids offered.

#### `public RestockScheduleDefinition? RestockSchedule { get; init; }`

Base restock schedule before economy interval multiplier.

#### `public int SchemaVersion { get; init; }`

Schema version.

#### `public IReadOnlyList<string>? ServiceIds { get; init; }`

Service ids offered (filtered by economy policy service tiers).

#### `public IReadOnlyList<string>? Specializations { get; init; }`

Merchant specialization labels.

#### `public IReadOnlyList<MerchantStockPoolEntryDefinition>? StockEntries { get; init; }`

Declarative stock pool entries.

#### `public IReadOnlyList<StockTableProfileDefinition>? StockProfiles { get; init; }`

Declarative category/rarity stock profiles.

#### `public IReadOnlyList<string>? Tags { get; init; }`

Archetype tags.

#### `public IReadOnlyList<string>? ThemeTags { get; init; }`

Compatible worldgen theme tags.

#### `public MerchantTradePolicyDefinition TradePolicy { get; init; }`

Base buy/sell trade policy before economy overrides.

#### `public int Version { get; init; }`

Content version.

#### `public MerchantWealthDefinition Wealth { get; init; }`

Base merchant wealth before tier/danger/economy scaling.

#### `public int Weight { get; init; }`

Relative selection weight.

## `MerchantAttitudeTier`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

NPC attitude bucket used for pricing and haggling modifiers.

### Values

#### `Hostile = 0`

Hostile NPC.

#### `Unfriendly = 1`

Unfriendly NPC.

#### `Indifferent = 2`

Indifferent NPC.

#### `Friendly = 3`

Friendly NPC.

#### `Helpful = 4`

Helpful NPC.

#### `Charmed = 5`

Charmed NPC (per SRD Charmed condition).

## `MerchantDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<MerchantDefinition>`

Complete structured merchant / shop definition.

### Constructors

#### `public MerchantDefinition(string Id, string Name, string Description, MerchantType MerchantType, MerchantWealthDefinition Wealth, MerchantTradePolicyDefinition TradePolicy, string? NameKey, string? DescriptionKey, int SchemaVersion, IReadOnlyList<string>? Specializations, string? NpcId, string? MonsterTemplateId, string? RegionId, string? SceneId, string? JurisdictionId, string? FactionId, SettlementSize? SettlementSize, IReadOnlyList<MerchantStockEntryDefinition>? StockEntries, IReadOnlyList<StockTableProfileDefinition>? StockProfiles, RestockScheduleDefinition? RestockSchedule, ShopScheduleDefinition? OperatingHours, MerchantHagglePolicyDefinition? Haggling, FencePolicyDefinition? Fence, IReadOnlyList<string>? ServiceIds, IReadOnlyList<string>? RecipeIds, string? EconomyPolicyId, IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers, IReadOnlyList<string>? Tags, IReadOnlyList<MerchantMigrationDefinition>? Migrations, int? X, int? Y, int? Z)`

Complete structured merchant / shop definition.

### Properties

#### `public string? DescriptionKey { get; init; }`

#### `public string? EconomyPolicyId { get; init; }`

#### `public string? FactionId { get; init; }`

#### `public FencePolicyDefinition? Fence { get; init; }`

#### `public MerchantHagglePolicyDefinition? Haggling { get; init; }`

#### `public string? JurisdictionId { get; init; }`

#### `public MerchantType MerchantType { get; init; }`

#### `public IReadOnlyList<MerchantMigrationDefinition>? Migrations { get; init; }`

#### `public string? MonsterTemplateId { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public string? NpcId { get; init; }`

#### `public ShopScheduleDefinition? OperatingHours { get; init; }`

#### `public IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers { get; init; }`

#### `public IReadOnlyList<string>? RecipeIds { get; init; }`

#### `public string? RegionId { get; init; }`

#### `public RestockScheduleDefinition? RestockSchedule { get; init; }`

#### `public string? SceneId { get; init; }`

#### `public int SchemaVersion { get; init; }`

#### `public IReadOnlyList<string>? ServiceIds { get; init; }`

#### `public SettlementSize? SettlementSize { get; init; }`

#### `public IReadOnlyList<string>? Specializations { get; init; }`

#### `public IReadOnlyList<MerchantStockEntryDefinition>? StockEntries { get; init; }`

#### `public IReadOnlyList<StockTableProfileDefinition>? StockProfiles { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public MerchantTradePolicyDefinition TradePolicy { get; init; }`

#### `public MerchantWealthDefinition Wealth { get; init; }`

#### `public int? X { get; init; }`

#### `public int? Y { get; init; }`

#### `public int? Z { get; init; }`

## `MerchantHagglePolicyDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MerchantHagglePolicyDefinition>`

Haggling parameters and reactions for a merchant.

### Constructors

#### `public MerchantHagglePolicyDefinition(bool AllowHaggling, int BaseDc, IReadOnlyList<string>? AllowedSkills, int MaxAttemptsPerVisit, double MaxDiscountPercent, double MaxSellBonusPercent, double SuccessDiscountStep, double FailureMarkupStep, bool RefuseTradeOnCriticalFail, int CooldownHours, int AttitudeDeltaOnFail, IReadOnlyList<EffectAction>? OnHaggleSuccessEffects, IReadOnlyList<EffectAction>? OnHaggleFailureEffects)`

Haggling parameters and reactions for a merchant.

### Properties

#### `public bool AllowHaggling { get; init; }`

#### `public IReadOnlyList<string>? AllowedSkills { get; init; }`

#### `public int AttitudeDeltaOnFail { get; init; }`

#### `public int BaseDc { get; init; }`

#### `public int CooldownHours { get; init; }`

#### `public double FailureMarkupStep { get; init; }`

#### `public int MaxAttemptsPerVisit { get; init; }`

#### `public double MaxDiscountPercent { get; init; }`

#### `public double MaxSellBonusPercent { get; init; }`

#### `public IReadOnlyList<EffectAction>? OnHaggleFailureEffects { get; init; }`

#### `public IReadOnlyList<EffectAction>? OnHaggleSuccessEffects { get; init; }`

#### `public bool RefuseTradeOnCriticalFail { get; init; }`

#### `public double SuccessDiscountStep { get; init; }`

## `MerchantMigrationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MerchantMigrationDefinition>`

Versioned migration record for a merchant definition.

### Constructors

#### `public MerchantMigrationDefinition(int FromVersion, int ToVersion, IReadOnlyDictionary<string, string>? MerchantIdRemaps, IReadOnlyDictionary<string, string>? ItemIdRemaps, IReadOnlyDictionary<string, string>? ServiceIdRemaps, IReadOnlyDictionary<string, string>? RecipeIdRemaps)`

Versioned migration record for a merchant definition.

### Properties

#### `public int FromVersion { get; init; }`

#### `public IReadOnlyDictionary<string, string>? ItemIdRemaps { get; init; }`

#### `public IReadOnlyDictionary<string, string>? MerchantIdRemaps { get; init; }`

#### `public IReadOnlyDictionary<string, string>? RecipeIdRemaps { get; init; }`

#### `public IReadOnlyDictionary<string, string>? ServiceIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `MerchantStockEntryDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MerchantStockEntryDefinition>`

Single structured stock entry in a merchant's inventory table.

### Constructors

#### `public MerchantStockEntryDefinition(string EntryId, string ItemId, int MinQuantity, int MaxQuantity, int Weight, bool Unique, bool Limited, int? InitialCharges, StockRestockBehavior RestockBehavior, double RestockChance, int RestockAmount, double? PriceMultiplierOverride, ConditionExpression? AvailabilityCondition, bool IsContraband, bool IsStolen)`

Single structured stock entry in a merchant's inventory table.

### Properties

#### `public ConditionExpression? AvailabilityCondition { get; init; }`

#### `public string EntryId { get; init; }`

#### `public int? InitialCharges { get; init; }`

#### `public bool IsContraband { get; init; }`

#### `public bool IsStolen { get; init; }`

#### `public string ItemId { get; init; }`

#### `public bool Limited { get; init; }`

#### `public int MaxQuantity { get; init; }`

#### `public int MinQuantity { get; init; }`

#### `public double? PriceMultiplierOverride { get; init; }`

#### `public int RestockAmount { get; init; }`

#### `public StockRestockBehavior RestockBehavior { get; init; }`

#### `public double RestockChance { get; init; }`

#### `public bool Unique { get; init; }`

#### `public int Weight { get; init; }`

## `MerchantStockPoolEntryDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MerchantStockPoolEntryDefinition>`

Declarative stock pool entry in a procedural merchant archetype.

### Constructors

#### `public MerchantStockPoolEntryDefinition(string EntryId, string? ItemId, IReadOnlyList<string>? ItemIds, int MinQuantity, int MaxQuantity, int Weight, int MinSettlementTier, int MaxSettlementTier, int MinDangerTier, int MaxDangerTier, bool Unique, bool Limited, StockRestockBehavior RestockBehavior, double RestockChance, int RestockAmount, double? PriceMultiplierOverride, bool IsContraband, bool IsStolen)`

Declarative stock pool entry in a procedural merchant archetype.

**Parameters:**

- `EntryId` (`string`): Stable entry id unique within the archetype.
- `ItemId` (`string?`): Fixed item id to stock, or null when rolling from `ItemIds`.
- `ItemIds` (`IReadOnlyList<string>?`): Candidate item ids rolled for this entry when `ItemId` is null.
- `MinQuantity` (`int`): Minimum rolled quantity at base tier.
- `MaxQuantity` (`int`): Maximum rolled quantity at base tier.
- `Weight` (`int`): Relative selection weight.
- `MinSettlementTier` (`int`): Minimum settlement tier (1..3) required for this entry.
- `MaxSettlementTier` (`int`): Maximum settlement tier (1..3) allowed for this entry.
- `MinDangerTier` (`int`): Minimum overland danger tier (1..4) required for this entry.
- `MaxDangerTier` (`int`): Maximum overland danger tier (1..4) allowed for this entry.
- `Unique` (`bool`): Whether the entry may only stock one item instance.
- `Limited` (`bool`): Whether the entry is limited stock.
- `RestockBehavior` (`StockRestockBehavior`): Restock behavior for this entry.
- `RestockChance` (`double`): Restock chance for Chance behavior.
- `RestockAmount` (`int`): Restock amount for Incremental behavior.
- `PriceMultiplierOverride` (`double?`): Optional per-entry price multiplier override.
- `IsContraband` (`bool`): Whether the stocked item is contraband.
- `IsStolen` (`bool`): Whether the stocked item is stolen goods.

### Properties

#### `public string EntryId { get; init; }`

Stable entry id unique within the archetype.

#### `public bool IsContraband { get; init; }`

Whether the stocked item is contraband.

#### `public bool IsStolen { get; init; }`

Whether the stocked item is stolen goods.

#### `public string? ItemId { get; init; }`

Fixed item id to stock, or null when rolling from `ItemIds`.

#### `public IReadOnlyList<string>? ItemIds { get; init; }`

Candidate item ids rolled for this entry when `ItemId` is null.

#### `public bool Limited { get; init; }`

Whether the entry is limited stock.

#### `public int MaxDangerTier { get; init; }`

Maximum overland danger tier (1..4) allowed for this entry.

#### `public int MaxQuantity { get; init; }`

Maximum rolled quantity at base tier.

#### `public int MaxSettlementTier { get; init; }`

Maximum settlement tier (1..3) allowed for this entry.

#### `public int MinDangerTier { get; init; }`

Minimum overland danger tier (1..4) required for this entry.

#### `public int MinQuantity { get; init; }`

Minimum rolled quantity at base tier.

#### `public int MinSettlementTier { get; init; }`

Minimum settlement tier (1..3) required for this entry.

#### `public double? PriceMultiplierOverride { get; init; }`

Optional per-entry price multiplier override.

#### `public int RestockAmount { get; init; }`

Restock amount for Incremental behavior.

#### `public StockRestockBehavior RestockBehavior { get; init; }`

Restock behavior for this entry.

#### `public double RestockChance { get; init; }`

Restock chance for Chance behavior.

#### `public bool Unique { get; init; }`

Whether the entry may only stock one item instance.

#### `public int Weight { get; init; }`

Relative selection weight.

## `MerchantTradePolicyDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MerchantTradePolicyDefinition>`

Buy/sell and stolen/contraband acceptance policy for a merchant.

### Constructors

#### `public MerchantTradePolicyDefinition(double BuyPriceMultiplier, double SellEquipmentFraction, double SellValuablesFraction, double SellMagicItemFraction, IReadOnlyList<string>? AcceptedItemTypes, IReadOnlyList<string>? RefusedItemTypes, IReadOnlyList<string>? AcceptedItemIds, IReadOnlyList<string>? RefusedItemIds, bool AcceptsStolenGoods, bool AcceptsContraband, bool ReportsStolenAttempt, int MinBuyValueCopper, int? MaxBuyValueCopper)`

Buy/sell and stolen/contraband acceptance policy for a merchant.

### Properties

#### `public IReadOnlyList<string>? AcceptedItemIds { get; init; }`

#### `public IReadOnlyList<string>? AcceptedItemTypes { get; init; }`

#### `public bool AcceptsContraband { get; init; }`

#### `public bool AcceptsStolenGoods { get; init; }`

#### `public double BuyPriceMultiplier { get; init; }`

#### `public int? MaxBuyValueCopper { get; init; }`

#### `public int MinBuyValueCopper { get; init; }`

#### `public IReadOnlyList<string>? RefusedItemIds { get; init; }`

#### `public IReadOnlyList<string>? RefusedItemTypes { get; init; }`

#### `public bool ReportsStolenAttempt { get; init; }`

#### `public double SellEquipmentFraction { get; init; }`

#### `public double SellMagicItemFraction { get; init; }`

#### `public double SellValuablesFraction { get; init; }`

## `MerchantType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

High-level merchant/shop archetype.

### Values

#### `GeneralStore = 0`

General goods store.

#### `Blacksmith = 1`

Weaponsmith / blacksmith.

#### `Armorer = 2`

Armorer.

#### `Apothecary = 3`

Apothecary / herbalist.

#### `Alchemist = 4`

Alchemist.

#### `ArcaneShop = 5`

Arcane curios and magic goods.

#### `Tavern = 6`

Tavern serving food and drink.

#### `Inn = 7`

Inn offering lodging and meals.

#### `Temple = 8`

Temple offering healing and spellcasting services.

#### `Stable = 9`

Stables and mounts.

#### `GuildQuartermaster = 10`

Guild quartermaster.

#### `TravelingMerchant = 11`

Traveling peddler or caravan merchant.

#### `Fence = 12`

Fence buying/laundering stolen or contraband goods.

#### `BlackMarket = 13`

Black market vendor.

#### `Trainer = 14`

Skill/proficiency/formula trainer.

#### `Artisan = 15`

Specialist artisan fulfilling commissions.

#### `Custom = 16`

Custom mod-defined merchant type.

## `MerchantWealthDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MerchantWealthDefinition>`

Merchant wealth budget configuration.

### Constructors

#### `public MerchantWealthDefinition(bool Unlimited, int StartingCopper, int? MaxCopper, int RestockCopperDelta, int? RestockTargetCopper)`

Merchant wealth budget configuration.

### Properties

#### `public int? MaxCopper { get; init; }`

#### `public int RestockCopperDelta { get; init; }`

#### `public int? RestockTargetCopper { get; init; }`

#### `public int StartingCopper { get; init; }`

#### `public bool Unlimited { get; init; }`

## `ModCompatibilityResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ModCompatibilityResult>`

Result of checking whether a Mod pack is compatible with a given Campaign or Generator Pack.

### Constructors

#### `public ModCompatibilityResult(bool IsCompatible, string? ErrorCode, string? Reason)`

Result of checking whether a Mod pack is compatible with a given Campaign or Generator Pack.

**Parameters:**

- `IsCompatible` (`bool`): True when the mod may be loaded with the campaign.
- `ErrorCode` (`string?`): Optional machine-readable incompatibility code.
- `Reason` (`string?`): Optional human-readable explanation when incompatible.

### Properties

#### `public string? ErrorCode { get; init; }`

Optional machine-readable incompatibility code.

#### `public bool IsCompatible { get; init; }`

True when the mod may be loaded with the campaign.

#### `public string? Reason { get; init; }`

Optional human-readable explanation when incompatible.

### Fields

#### `public static readonly ModCompatibilityResult Compatible`

Singleton compatible result.

## `ModMetadata`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ModMetadata>`

Mod-specific compatibility metadata inside pack.json (optional, allowed only when Kind == Mod).

### Constructors

#### `public ModMetadata(IReadOnlyList<WorldMode>? CompatibleWorldModes, IReadOnlyList<string>? TargetCampaignIds)`

Mod-specific compatibility metadata inside pack.json (optional, allowed only when Kind == Mod).

**Parameters:**

- `CompatibleWorldModes` (`IReadOnlyList<WorldMode>?`): Optional list of world modes this mod supports. When null or empty, compatible with all world modes unless restricted by target campaigns or campaign dependencies.
- `TargetCampaignIds` (`IReadOnlyList<string>?`): Optional list of campaign or generator pack IDs this mod targets. When non-empty, this mod is campaign-specific and may only load with one of the listed packs.

### Properties

#### `public IReadOnlyList<WorldMode>? CompatibleWorldModes { get; init; }`

Optional list of world modes this mod supports. When null or empty, compatible with all world modes unless restricted by target campaigns or campaign dependencies.

#### `public IReadOnlyList<string>? TargetCampaignIds { get; init; }`

Optional list of campaign or generator pack IDs this mod targets. When non-empty, this mod is campaign-specific and may only load with one of the listed packs.

## `MonsterActionMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MonsterActionMechanics>`

Structured mechanics for a monster action, including attacks, saves, conditions, and recharge.

### Constructors

#### `public MonsterActionMechanics(string Kind, int? AttackBonus, bool IsSpellAttack, int? ReachFeet, int? RangeNormalFeet, int? RangeLongFeet, IReadOnlyList<MonsterDamagePart>? Damage, Ability? SaveAbility, int? SaveDC, bool HalfDamageOnSuccess, IReadOnlyList<string>? Conditions, string? AreaShape, int? AreaSizeFeet, int? RechargeMin, int? RechargeMax, int? SpellSaveDC, int? SpellAttackBonus, string? Notes)`

Structured mechanics for a monster action, including attacks, saves, conditions, and recharge.

**Parameters:**

- `Kind` (`string`): Action kind token.
- `AttackBonus` (`int?`): Attack roll bonus.
- `IsSpellAttack` (`bool`): Whether the action uses a spell attack roll.
- `ReachFeet` (`int?`): Melee reach in feet.
- `RangeNormalFeet` (`int?`): Normal ranged range in feet.
- `RangeLongFeet` (`int?`): Long ranged range in feet.
- `Damage` (`IReadOnlyList<MonsterDamagePart>?`): Typed damage parts.
- `SaveAbility` (`Ability?`): Ability used for a saving throw, when applicable.
- `SaveDC` (`int?`): Saving throw DC.
- `HalfDamageOnSuccess` (`bool`): Whether a successful save halves damage.
- `Conditions` (`IReadOnlyList<string>?`): Condition ids applied by the action.
- `AreaShape` (`string?`): Area shape token.
- `AreaSizeFeet` (`int?`): Area size in feet.
- `RechargeMin` (`int?`): Minimum recharge threshold.
- `RechargeMax` (`int?`): Maximum recharge threshold.
- `SpellSaveDC` (`int?`): Spell save DC for spell-like actions.
- `SpellAttackBonus` (`int?`): Spell attack bonus for spell-like actions.
- `Notes` (`string?`): Optional implementation notes.

### Properties

#### `public string? AreaShape { get; init; }`

Area shape token.

#### `public int? AreaSizeFeet { get; init; }`

Area size in feet.

#### `public int? AttackBonus { get; init; }`

Attack roll bonus.

#### `public IReadOnlyList<string>? Conditions { get; init; }`

Condition ids applied by the action.

#### `public IReadOnlyList<MonsterDamagePart>? Damage { get; init; }`

Typed damage parts.

#### `public bool HalfDamageOnSuccess { get; init; }`

Whether a successful save halves damage.

#### `public bool IsSpellAttack { get; init; }`

Whether the action uses a spell attack roll.

#### `public string Kind { get; init; }`

Action kind token.

#### `public string? Notes { get; init; }`

Optional implementation notes.

#### `public int? RangeLongFeet { get; init; }`

Long ranged range in feet.

#### `public int? RangeNormalFeet { get; init; }`

Normal ranged range in feet.

#### `public int? ReachFeet { get; init; }`

Melee reach in feet.

#### `public int? RechargeMax { get; init; }`

Maximum recharge threshold.

#### `public int? RechargeMin { get; init; }`

Minimum recharge threshold.

#### `public Ability? SaveAbility { get; init; }`

Ability used for a saving throw, when applicable.

#### `public int? SaveDC { get; init; }`

Saving throw DC.

#### `public int? SpellAttackBonus { get; init; }`

Spell attack bonus for spell-like actions.

#### `public int? SpellSaveDC { get; init; }`

Spell save DC for spell-like actions.

## `MonsterDamagePart`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MonsterDamagePart>`

One typed damage component of a monster action.

### Constructors

#### `public MonsterDamagePart(string Dice, DamageType DamageType, bool RequiresAdvantage)`

One typed damage component of a monster action.

**Parameters:**

- `Dice` (`string`): Damage dice expression.
- `DamageType` (`DamageType`): Damage type dealt.
- `RequiresAdvantage` (`bool`): Whether the damage only applies when the attacker has advantage.

### Properties

#### `public DamageType DamageType { get; init; }`

Damage type dealt.

#### `public string Dice { get; init; }`

Damage dice expression.

#### `public bool RequiresAdvantage { get; init; }`

Whether the damage only applies when the attacker has advantage.

## `MonsterDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<MonsterDefinition>`

Monster/NPC definition

### Constructors

#### `public MonsterDefinition(string Id, string Name, string Description, Size Size, CreatureType Type, Alignment Alignment, int ArmorClass, int HitPoints, DiceExpression HitDice, int Speed, AbilityScores AbilityScores, IReadOnlyDictionary<Ability, int> SavingThrows, IReadOnlyDictionary<string, int> Skills, DamageResistances Resistances, DamageImmunities Immunities, ConditionImmunities ConditionImmunities, Senses Senses, IReadOnlyList<string> Languages, string ChallengeRating, IReadOnlyList<TraitDefinition> Traits, IReadOnlyList<ActionDefinition> Actions, IReadOnlyList<ActionDefinition>? Reactions, IReadOnlyList<ActionDefinition>? LegendaryActions, SpellcastingInfo? Spellcasting)`

Monster/NPC definition

**Parameters:**

- `Id` (`string`): Stable monster id.
- `Name` (`string`): Display name.
- `Description` (`string`): Flavor and rules description.
- `Size` (`Size`): Creature size category.
- `Type` (`CreatureType`): Creature type.
- `Alignment` (`Alignment`): Creature alignment.
- `ArmorClass` (`int`): Armor class.
- `HitPoints` (`int`): Average hit points.
- `HitDice` (`DiceExpression`): Hit dice expression.
- `Speed` (`int`): Walking speed in feet.
- `AbilityScores` (`AbilityScores`): Ability score block.
- `SavingThrows` (`IReadOnlyDictionary<Ability, int>`): Saving throw bonuses keyed by ability.
- `Skills` (`IReadOnlyDictionary<string, int>`): Skill bonuses keyed by skill id.
- `Resistances` (`DamageResistances`): Damage resistances.
- `Immunities` (`DamageImmunities`): Damage immunities.
- `ConditionImmunities` (`ConditionImmunities`): Condition immunities.
- `Senses` (`Senses`): Senses and passive perception.
- `Languages` (`IReadOnlyList<string>`): Language ids known by the creature.
- `ChallengeRating` (`string`): Challenge rating string.
- `Traits` (`IReadOnlyList<TraitDefinition>`): Creature traits.
- `Actions` (`IReadOnlyList<ActionDefinition>`): Available actions.
- `Reactions` (`IReadOnlyList<ActionDefinition>?`): Optional reactions.
- `LegendaryActions` (`IReadOnlyList<ActionDefinition>?`): Optional legendary actions.
- `Spellcasting` (`SpellcastingInfo?`): Optional innate or class spellcasting info.

### Properties

#### `public AbilityScores AbilityScores { get; init; }`

Ability score block.

#### `public IReadOnlyList<ActionDefinition> Actions { get; init; }`

Available actions.

#### `public Alignment Alignment { get; init; }`

Creature alignment.

#### `public int ArmorClass { get; init; }`

Armor class.

#### `public string ChallengeRating { get; init; }`

Challenge rating string.

#### `public ConditionImmunities ConditionImmunities { get; init; }`

Condition immunities.

#### `public DiceExpression HitDice { get; init; }`

Hit dice expression.

#### `public int HitPoints { get; init; }`

Average hit points.

#### `public DamageImmunities Immunities { get; init; }`

Damage immunities.

#### `public IReadOnlyList<string> Languages { get; init; }`

Language ids known by the creature.

#### `public IReadOnlyList<ActionDefinition>? LegendaryActions { get; init; }`

Optional legendary actions.

#### `public IReadOnlyList<ActionDefinition>? Reactions { get; init; }`

Optional reactions.

#### `public DamageResistances Resistances { get; init; }`

Damage resistances.

#### `public IReadOnlyDictionary<Ability, int> SavingThrows { get; init; }`

Saving throw bonuses keyed by ability.

#### `public Senses Senses { get; init; }`

Senses and passive perception.

#### `public Size Size { get; init; }`

Creature size category.

#### `public IReadOnlyDictionary<string, int> Skills { get; init; }`

Skill bonuses keyed by skill id.

#### `public int Speed { get; init; }`

Walking speed in feet.

#### `public SpellcastingInfo? Spellcasting { get; init; }`

Optional innate or class spellcasting info.

#### `public IReadOnlyList<TraitDefinition> Traits { get; init; }`

Creature traits.

#### `public CreatureType Type { get; init; }`

Creature type.

## `MonsterTraitMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<MonsterTraitMechanics>`

Structured mechanics for a trait, including skill/tool/language grants and inline choices.

### Constructors

#### `public MonsterTraitMechanics(string Kind, IReadOnlyList<string>? Tags, string? Trigger, string? Notes, IReadOnlyList<string>? SkillReferences, IReadOnlyList<string>? ToolReferences, int? ChoiceCount, string? ChoiceKind, string? ChoiceFilter, IReadOnlyList<string>? GrantedLanguages, ChoiceSpec? ChoiceSpec, IReadOnlyList<ChoiceSpec>? ChoiceSpecs, IReadOnlyList<string>? Effects)`

Structured mechanics for a trait, including skill/tool/language grants and inline choices.

**Parameters:**

- `Kind` (`string`): Mechanic kind token.
- `Tags` (`IReadOnlyList<string>?`): Optional mechanic tags.
- `Trigger` (`string?`): Optional trigger token.
- `Notes` (`string?`): Optional implementation notes.
- `SkillReferences` (`IReadOnlyList<string>?`): Optional allowed skill ids.
- `ToolReferences` (`IReadOnlyList<string>?`): Optional allowed tool ids or categories.
- `ChoiceCount` (`int?`): Optional number of choices.
- `ChoiceKind` (`string?`): Optional legacy choice kind token.
- `ChoiceFilter` (`string?`): Optional legacy choice filter token.
- `GrantedLanguages` (`IReadOnlyList<string>?`): Optional language ids granted by the trait.
- `ChoiceSpec` (`ChoiceSpec?`): Optional primary structured choice specification.
- `ChoiceSpecs` (`IReadOnlyList<ChoiceSpec>?`): Optional additional structured choice specifications.
- `Effects` (`IReadOnlyList<string>?`): Optional structured effect tokens.

### Properties

#### `public int? ChoiceCount { get; init; }`

Optional number of choices.

#### `public string? ChoiceFilter { get; init; }`

Optional legacy choice filter token.

#### `public string? ChoiceKind { get; init; }`

Optional legacy choice kind token.

#### `public ChoiceSpec? ChoiceSpec { get; init; }`

Optional primary structured choice specification.

#### `public IReadOnlyList<ChoiceSpec>? ChoiceSpecs { get; init; }`

Optional additional structured choice specifications.

#### `public IReadOnlyList<string>? Effects { get; init; }`

Optional structured effect tokens.

#### `public IReadOnlyList<string>? GrantedLanguages { get; init; }`

Optional language ids granted by the trait.

#### `public string Kind { get; init; }`

Mechanic kind token.

#### `public string? Notes { get; init; }`

Optional implementation notes.

#### `public IReadOnlyList<string>? SkillReferences { get; init; }`

Optional allowed skill ids.

#### `public IReadOnlyList<string>? Tags { get; init; }`

Optional mechanic tags.

#### `public IReadOnlyList<string>? ToolReferences { get; init; }`

Optional allowed tool ids or categories.

#### `public string? Trigger { get; init; }`

Optional trigger token.

## `NameCultureDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<NameCultureDefinition>`

Reusable cultural naming identity selected as a seeded roster per generated world. Name tables opt into one or more cultures through `CultureIds`.

### Constructors

#### `public NameCultureDefinition(string Id, string Name, string Description, int Weight, IReadOnlyList<string>? Tags, IReadOnlyList<string>? ThemeTags, IReadOnlyList<string>? AnyBiomeIds, IReadOnlyList<string>? SpeciesIds, IReadOnlyList<string>? FactionTags, bool IsFallback, int Version)`

Reusable cultural naming identity selected as a seeded roster per generated world. Name tables opt into one or more cultures through `CultureIds`.

### Properties

#### `public IReadOnlyList<string>? AnyBiomeIds { get; init; }`

#### `public IReadOnlyList<string>? FactionTags { get; init; }`

#### `public bool IsFallback { get; init; }`

#### `public IReadOnlyList<string>? SpeciesIds { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public IReadOnlyList<string>? ThemeTags { get; init; }`

#### `public int Version { get; init; }`

#### `public int Weight { get; init; }`

## `NamePattern`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<NamePattern>`

Pattern template combining `{poolId}` tokens for procedural name generation.

### Constructors

#### `public NamePattern(string Pattern, int Weight, int? MinLength, int? MaxLength)`

Pattern template combining `{poolId}` tokens for procedural name generation.

### Properties

#### `public int? MaxLength { get; init; }`

#### `public int? MinLength { get; init; }`

#### `public string Pattern { get; init; }`

#### `public int Weight { get; init; }`

## `NamePool`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<NamePool>`

Named pool of syllables, words, or fragments for procedural name generation.

### Constructors

#### `public NamePool(string PoolId, IReadOnlyList<WeightedNameEntry> Entries)`

Named pool of syllables, words, or fragments for procedural name generation.

### Properties

#### `public IReadOnlyList<WeightedNameEntry> Entries { get; init; }`

#### `public string PoolId { get; init; }`

## `NameTableCategory`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Category of procedural name generator table.

### Values

#### `Person = 0`

Personal / character names.

#### `Place = 1`

General geographic place names.

#### `Settlement = 2`

Settlement or town names.

#### `Region = 3`

Overland region names.

#### `Faction = 4`

Faction or guild names.

#### `Dungeon = 5`

Dungeon or ruin names.

#### `Item = 6`

Named magic or unique item names.

#### `Quest = 7`

Dynamic radiant quest titles.

#### `Tavern = 8`

Tavern or inn names.

#### `Custom = 9`

Custom mod-defined name category.

## `NameTableDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<NameTableDefinition>`

Top-level procedural name generator table definition.

### Constructors

#### `public NameTableDefinition(string Id, string Name, string Description, int SchemaVersion, NameTableCategory Category, IReadOnlyList<NamePool> Pools, IReadOnlyList<NamePattern> Patterns, IReadOnlyList<string>? SpeciesIds, IReadOnlyList<string>? RegionIds, IReadOnlyList<string>? FactionIds, IReadOnlyList<string>? CultureIds, NameUniquenessPolicy? UniquenessPolicy, IReadOnlyList<NameTableMigration>? Migrations, int Weight)`

Top-level procedural name generator table definition.

### Properties

#### `public NameTableCategory Category { get; init; }`

#### `public IReadOnlyList<string>? CultureIds { get; init; }`

#### `public IReadOnlyList<string>? FactionIds { get; init; }`

#### `public IReadOnlyList<NameTableMigration>? Migrations { get; init; }`

#### `public IReadOnlyList<NamePattern> Patterns { get; init; }`

#### `public IReadOnlyList<NamePool> Pools { get; init; }`

#### `public IReadOnlyList<string>? RegionIds { get; init; }`

#### `public int SchemaVersion { get; init; }`

#### `public IReadOnlyList<string>? SpeciesIds { get; init; }`

#### `public NameUniquenessPolicy? UniquenessPolicy { get; init; }`

#### `public int Weight { get; init; }`

## `NameTableMigration`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<NameTableMigration>`

Versioned migration record for name tables.

### Constructors

#### `public NameTableMigration(int FromVersion, int ToVersion, string? Notes, IReadOnlyDictionary<string, string>? TableIdRemaps)`

Versioned migration record for name tables.

### Properties

#### `public int FromVersion { get; init; }`

#### `public string? Notes { get; init; }`

#### `public IReadOnlyDictionary<string, string>? TableIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `NameUniquenessPolicy`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<NameUniquenessPolicy>`

Collision and formatting policy for generated names.

### Constructors

#### `public NameUniquenessPolicy(bool EnforceUniqueWithinScope, NameUniquenessScope Scope, int MaxCollisionRetries, string? CollisionSuffixPoolId, IReadOnlyList<string>? ForbiddenNames, bool TitleCase)`

Collision and formatting policy for generated names.

### Properties

#### `public string? CollisionSuffixPoolId { get; init; }`

#### `public bool EnforceUniqueWithinScope { get; init; }`

#### `public IReadOnlyList<string>? ForbiddenNames { get; init; }`

#### `public int MaxCollisionRetries { get; init; }`

#### `public NameUniquenessScope Scope { get; init; }`

#### `public bool TitleCase { get; init; }`

## `NameUniquenessScope`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Scope across which generated names must remain unique.

### Values

#### `None = 0`

No uniqueness enforcement.

#### `Region = 1`

Unique within the containing region.

#### `Campaign = 2`

Unique across the entire campaign.

#### `Global = 3`

Globally unique across all generated outputs.

## `NpcAbilityGenerationMethod`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Method used to generate ability scores for an NPC template.

### Values

#### `StandardArray = 0`

SRD standard array (15, 14, 13, 12, 10, 8).

#### `PointBuy = 1`

SRD 27-point buy.

#### `Fixed = 2`

Explicit fixed ability scores from the template.

## `NpcAttitude`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Default NPC attitude toward the party (aligns with SRD 5.2.1 Influence rules).

### Values

#### `Friendly = 0`

Friendly attitude (Advantage on Influence checks).

#### `Indifferent = 1`

Indifferent attitude (normal Influence checks).

#### `Hostile = 2`

Hostile attitude (Disadvantage on Influence checks).

## `NpcScheduleSlot`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<NpcScheduleSlot>`

Daily schedule slot for a generated NPC.

### Constructors

#### `public NpcScheduleSlot(int StartHour, int EndHour, string Activity, string LocationTag)`

Daily schedule slot for a generated NPC.

### Properties

#### `public string Activity { get; init; }`

#### `public int EndHour { get; init; }`

#### `public string LocationTag { get; init; }`

#### `public int StartHour { get; init; }`

## `NpcTemplateDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<NpcTemplateDefinition>`

Top-level procedural NPC template definition.

### Constructors

#### `public NpcTemplateDefinition(string Id, string Name, string Description, int SchemaVersion, NpcTemplateRole Role, IReadOnlyList<string> SpeciesIds, int MinLevel, int MaxLevel, NpcAttitude DefaultAttitude, IReadOnlyList<string>? ClassIds, IReadOnlyList<string>? BackgroundIds, IReadOnlyList<string>? AlignmentOptions, string? NameTableId, NpcAbilityGenerationMethod AbilityMethod, FixedAbilityBlock? FixedAbilities, IReadOnlyList<string>? SkillProficiencyIds, IReadOnlyList<string>? LanguageIds, IReadOnlyList<string>? FeatIds, IReadOnlyList<string>? SpellIds, IReadOnlyList<string>? StartingItemIds, string? LootTableId, int CurrencyCpMin, int CurrencyCpMax, string? FactionId, IReadOnlyList<string>? DispositionTags, IReadOnlyList<NpcScheduleSlot>? Schedule, IReadOnlyList<string>? DialogueIds, string? MerchantId, IReadOnlyList<string>? QuestTemplateIds, IReadOnlyList<string>? ServiceIds, bool ExportableToModPack, string? UniqueOverrideNpcId, IReadOnlyList<NpcTemplateMigration>? Migrations, IReadOnlyList<FactionCategory>? EligibleFactionCategories, IReadOnlyList<string>? EligibleFactionTags)`

Top-level procedural NPC template definition.

### Properties

#### `public NpcAbilityGenerationMethod AbilityMethod { get; init; }`

#### `public IReadOnlyList<string>? AlignmentOptions { get; init; }`

#### `public IReadOnlyList<string>? BackgroundIds { get; init; }`

#### `public IReadOnlyList<string>? ClassIds { get; init; }`

#### `public int CurrencyCpMax { get; init; }`

#### `public int CurrencyCpMin { get; init; }`

#### `public NpcAttitude DefaultAttitude { get; init; }`

#### `public IReadOnlyList<string>? DialogueIds { get; init; }`

#### `public IReadOnlyList<string>? DispositionTags { get; init; }`

#### `public IReadOnlyList<FactionCategory>? EligibleFactionCategories { get; init; }`

#### `public IReadOnlyList<string>? EligibleFactionTags { get; init; }`

#### `public bool ExportableToModPack { get; init; }`

#### `public string? FactionId { get; init; }`

#### `public IReadOnlyList<string>? FeatIds { get; init; }`

#### `public FixedAbilityBlock? FixedAbilities { get; init; }`

#### `public IReadOnlyList<string>? LanguageIds { get; init; }`

#### `public string? LootTableId { get; init; }`

#### `public int MaxLevel { get; init; }`

#### `public string? MerchantId { get; init; }`

#### `public IReadOnlyList<NpcTemplateMigration>? Migrations { get; init; }`

#### `public int MinLevel { get; init; }`

#### `public string? NameTableId { get; init; }`

#### `public IReadOnlyList<string>? QuestTemplateIds { get; init; }`

#### `public NpcTemplateRole Role { get; init; }`

#### `public IReadOnlyList<NpcScheduleSlot>? Schedule { get; init; }`

#### `public int SchemaVersion { get; init; }`

#### `public IReadOnlyList<string>? ServiceIds { get; init; }`

#### `public IReadOnlyList<string>? SkillProficiencyIds { get; init; }`

#### `public IReadOnlyList<string> SpeciesIds { get; init; }`

#### `public IReadOnlyList<string>? SpellIds { get; init; }`

#### `public IReadOnlyList<string>? StartingItemIds { get; init; }`

#### `public string? UniqueOverrideNpcId { get; init; }`

## `NpcTemplateMigration`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<NpcTemplateMigration>`

Versioned migration record for NPC templates.

### Constructors

#### `public NpcTemplateMigration(int FromVersion, int ToVersion, string? Notes, IReadOnlyDictionary<string, string>? TemplateIdRemaps)`

Versioned migration record for NPC templates.

### Properties

#### `public int FromVersion { get; init; }`

#### `public string? Notes { get; init; }`

#### `public IReadOnlyDictionary<string, string>? TemplateIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `NpcTemplateRole`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Functional role of a generated NPC template.

### Values

#### `Guard = 0`

Settlement or faction guard.

#### `Scout = 1`

Wilderness scout or ranger.

#### `Merchant = 2`

Shopkeeper or trader.

#### `Innkeeper = 3`

Tavern or inn host.

#### `Artisan = 4`

Craftsperson or smith.

#### `Scholar = 5`

Sage or researcher.

#### `Priest = 6`

Temple priest or healer.

#### `Bandit = 7`

Hostile outlaw or raider.

#### `Adventurer = 8`

Fellow adventurer or mercenary.

#### `Noble = 9`

Local noble or magistrate.

#### `Commoner = 10`

Everyday townsfolk.

#### `GuildAgent = 11`

Faction or guild representative.

#### `Fence = 12`

Black-market fence.

#### `Custom = 13`

Custom mod-defined role.

## `PackCompositionResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PackCompositionResult>`

Result of composing a pack load order into immutable effective GameContent.

### Constructors

#### `public PackCompositionResult(bool Success, GameContent? Content, IReadOnlyList<PackDescriptor> AppliedPacks, IReadOnlyList<PackConflictWarning> Warnings, IReadOnlyList<PackValidationError> Errors, string? LoadOrderFingerprint)`

Result of composing a pack load order into immutable effective GameContent.

### Properties

#### `public IReadOnlyList<PackDescriptor> AppliedPacks { get; init; }`

#### `public GameContent? Content { get; init; }`

#### `public IReadOnlyList<PackValidationError> Errors { get; init; }`

#### `public string? LoadOrderFingerprint { get; init; }`

#### `public bool Success { get; init; }`

#### `public IReadOnlyList<PackConflictWarning> Warnings { get; init; }`

## `PackConflictWarning`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PackConflictWarning>`

Non-blocking warning emitted when a later pack overrides or removes an earlier pack's record.

### Constructors

#### `public PackConflictWarning(string ContentType, string RecordId, string OverriddenPackId, string OverridingPackId, bool IsRemoval)`

Non-blocking warning emitted when a later pack overrides or removes an earlier pack's record.

### Properties

#### `public string ContentType { get; init; }`

#### `public bool IsRemoval { get; init; }`

#### `public string OverriddenPackId { get; init; }`

#### `public string OverridingPackId { get; init; }`

#### `public string RecordId { get; init; }`

## `PackDependency`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PackDependency>`

Dependency entry in a Content Pack manifest.

### Constructors

#### `public PackDependency(string Id, string? VersionRange)`

Dependency entry in a Content Pack manifest.

**Parameters:**

- `Id` (`string`): Required pack identifier.
- `VersionRange` (`string?`): Optional SemVer range (e.g. ">=1.0.0", "^1.0.0", "~1.2.0").

### Properties

#### `public string Id { get; init; }`

Required pack identifier.

#### `public string? VersionRange { get; init; }`

Optional SemVer range (e.g. ">=1.0.0", "^1.0.0", "~1.2.0").

## `PackDescriptor`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PackDescriptor>`

Lightweight discovered pack metadata registered without loading all content records.

### Constructors

#### `public PackDescriptor(ContentPackManifest Manifest, string SourcePath, PackSourceKind SourceKind, string ComputedHash, bool IsBuiltIn, bool IsCompiled)`

Lightweight discovered pack metadata registered without loading all content records.

### Properties

#### `public string ComputedHash { get; init; }`

#### `public string Id { get; }`

Gets the pack identifier.

#### `public bool IsBuiltIn { get; init; }`

#### `public bool IsCompiled { get; init; }`

#### `public PackKind Kind { get; }`

Gets the pack kind.

#### `public ContentPackManifest Manifest { get; init; }`

#### `public PackSourceKind SourceKind { get; init; }`

#### `public string SourcePath { get; init; }`

#### `public string Version { get; }`

Gets the pack SemVer string.

## `PackKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Category of a unified Content Pack.

### Values

#### `Base = 0`

Core SRD 5.2.1 foundation loaded first.

#### `Campaign = 1`

Playable campaign layered on top of Base Rules.

#### `Mod = 2`

Additive or override module layered on top of a Campaign.

## `PackSourceKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Storage backing for a discovered Content Pack.

### Values

#### `Directory = 0`

Loose directory on disk containing pack.json.

#### `Archive = 1`

.3drpgpack ZIP archive containing pack.json at root.

## `PackValidationError`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PackValidationError>`

Blocking validation error discovered while resolving or composing a pack stack.

### Constructors

#### `public PackValidationError(string Code, string Message, string? PackId)`

Blocking validation error discovered while resolving or composing a pack stack.

### Properties

#### `public string Code { get; init; }`

#### `public string Message { get; init; }`

#### `public string? PackId { get; init; }`

## `PriceModifierRuleDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PriceModifierRuleDefinition>`

Typed pricing modifier rule evaluated by the pricing pipeline.

### Constructors

#### `public PriceModifierRuleDefinition(string Id, string Name, PriceModifierScope Scope, double MultiplierDelta, int FlatCopperDelta, int Priority, IReadOnlyList<string>? RegionIds, IReadOnlyList<string>? FactionIds, IReadOnlyList<string>? ItemTypes, IReadOnlyList<string>? ItemTags, ConditionExpression? Condition, bool VisibleToPlayer, string? DisplayLabel, string? DisplayLabelKey)`

Typed pricing modifier rule evaluated by the pricing pipeline.

### Properties

#### `public ConditionExpression? Condition { get; init; }`

#### `public string? DisplayLabel { get; init; }`

#### `public string? DisplayLabelKey { get; init; }`

#### `public IReadOnlyList<string>? FactionIds { get; init; }`

#### `public int FlatCopperDelta { get; init; }`

#### `public string Id { get; init; }`

#### `public IReadOnlyList<string>? ItemTags { get; init; }`

#### `public IReadOnlyList<string>? ItemTypes { get; init; }`

#### `public double MultiplierDelta { get; init; }`

#### `public string Name { get; init; }`

#### `public int Priority { get; init; }`

#### `public IReadOnlyList<string>? RegionIds { get; init; }`

#### `public PriceModifierScope Scope { get; init; }`

#### `public bool VisibleToPlayer { get; init; }`

## `PriceModifierScope`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Scope of a pricing modifier rule.

### Values

#### `Buy = 0`

Applies when a player buys from a merchant.

#### `Sell = 1`

Applies when a player sells to a merchant.

#### `Service = 2`

Applies when a player purchases a service.

#### `All = 3`

Applies to buy, sell, and service quotes.

## `PrisonFacilityDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PrisonFacilityDefinition>`

Jail or prison facility definition for a jurisdiction.

### Constructors

#### `public PrisonFacilityDefinition(string Id, string Name, string SceneId, int Capacity, int SecurityLevel, string? WardenNpcId, int EscapeLockDc, int EscapeStealthDc, bool ConfiscatesInventory, string? EvidenceContainerTag, bool AllowBail, bool AllowPartyVisit, string? JailbreakCrimeId)`

Jail or prison facility definition for a jurisdiction.

### Properties

#### `public bool AllowBail { get; init; }`

#### `public bool AllowPartyVisit { get; init; }`

#### `public int Capacity { get; init; }`

#### `public bool ConfiscatesInventory { get; init; }`

#### `public int EscapeLockDc { get; init; }`

#### `public int EscapeStealthDc { get; init; }`

#### `public string? EvidenceContainerTag { get; init; }`

#### `public string Id { get; init; }`

#### `public string? JailbreakCrimeId { get; init; }`

#### `public string Name { get; init; }`

#### `public string SceneId { get; init; }`

#### `public int SecurityLevel { get; init; }`

#### `public string? WardenNpcId { get; init; }`

## `ProceduralSiteKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of procedural local site generated within a world region.

### Values

#### `Dungeon = 0`

Multi-room dungeon complex.

#### `Settlement = 1`

Town, village, or outpost settlement.

#### `Cave = 2`

Natural cavern system.

#### `Ruin = 3`

Ancient or ruined structure.

#### `Camp = 4`

Temporary or frontier camp.

#### `Shrine = 5`

Religious or arcane shrine.

#### `Landmark = 6`

Notable overland landmark.

#### `Custom = 7`

Custom mod-defined site kind.

## `ProceduralWorldExportRequest`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ProceduralWorldExportRequest>`

Input describing a generated procedural world to materialize as a standalone authored Campaign pack.

### Constructors

#### `public ProceduralWorldExportRequest(ProceduralWorldState WorldState, GameContent Content, string WorldName, string? PackId, string? PackVersion, string? SourceGeneratorPackId)`

Input describing a generated procedural world to materialize as a standalone authored Campaign pack.

**Parameters:**

- `WorldState` (`ProceduralWorldState`): Persisted procedural world state (seed, theme, preset, generation options).
- `Content` (`GameContent`): Composed GameContent containing base rules and generator pack content.
- `WorldName` (`string`): Player-facing world name for the exported pack and generated world.
- `PackId` (`string?`): Optional explicit pack id; derived deterministically from world name and seed when null.
- `PackVersion` (`string?`): Optional pack SemVer; defaults to "1.0.0".
- `SourceGeneratorPackId` (`string?`): Optional source Generator Pack id recorded as provenance metadata.

### Properties

#### `public GameContent Content { get; init; }`

Composed GameContent containing base rules and generator pack content.

#### `public string? PackId { get; init; }`

Optional explicit pack id; derived deterministically from world name and seed when null.

#### `public string? PackVersion { get; init; }`

Optional pack SemVer; defaults to "1.0.0".

#### `public string? SourceGeneratorPackId { get; init; }`

Optional source Generator Pack id recorded as provenance metadata.

#### `public string WorldName { get; init; }`

Player-facing world name for the exported pack and generated world.

#### `public ProceduralWorldState WorldState { get; init; }`

Persisted procedural world state (seed, theme, preset, generation options).

## `ProceduralWorldExportResult`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ProceduralWorldExportResult>`

Result of materializing and exporting a procedural world into a deterministic .3drpgpack archive.

### Constructors

#### `public ProceduralWorldExportResult(bool Success, byte[] ArchiveBytes, ContentPackManifest? Manifest, string? PackId, string? ArchiveHash, int SceneCount, int FactionCount, int JurisdictionCount, int EconomyPolicyCount, int MerchantCount, int DialogueCount, int WorldNpcCount, int EncounterTableCount, IReadOnlyList<string> Warnings, IReadOnlyList<PackValidationError> Errors)`

Result of materializing and exporting a procedural world into a deterministic .3drpgpack archive.

**Parameters:**

- `Success` (`bool`): Whether export completed successfully.
- `ArchiveBytes` (`byte[]`): Deterministic archive bytes (empty on failure).
- `Manifest` (`ContentPackManifest?`): Exported pack manifest (null on failure).
- `PackId` (`string?`): Resolved pack id.
- `ArchiveHash` (`string?`): Lowercase SHA-256 hex hash of `ArchiveBytes`.
- `SceneCount` (`int`): Number of exported scenes.
- `FactionCount` (`int`): Number of exported generated factions.
- `JurisdictionCount` (`int`): Number of exported generated jurisdictions.
- `EconomyPolicyCount` (`int`): Number of exported generated economy policies.
- `MerchantCount` (`int`): Number of exported generated merchants.
- `DialogueCount` (`int`): Number of exported generated dialogue graphs.
- `WorldNpcCount` (`int`): Number of generated NPCs declared in the synthesized world state.
- `EncounterTableCount` (`int`): Number of referenced encounter tables copied from source content.
- `Warnings` (`IReadOnlyList<string>`): Non-fatal generation warnings (for example deterministic fallback usage).
- `Errors` (`IReadOnlyList<PackValidationError>`): Blocking export errors.

### Properties

#### `public byte[] ArchiveBytes { get; init; }`

Deterministic archive bytes (empty on failure).

#### `public string? ArchiveHash { get; init; }`

Lowercase SHA-256 hex hash of `ArchiveBytes`.

#### `public int DialogueCount { get; init; }`

Number of exported generated dialogue graphs.

#### `public int EconomyPolicyCount { get; init; }`

Number of exported generated economy policies.

#### `public int EncounterTableCount { get; init; }`

Number of referenced encounter tables copied from source content.

#### `public IReadOnlyList<PackValidationError> Errors { get; init; }`

Blocking export errors.

#### `public int FactionCount { get; init; }`

Number of exported generated factions.

#### `public int JurisdictionCount { get; init; }`

Number of exported generated jurisdictions.

#### `public ContentPackManifest? Manifest { get; init; }`

Exported pack manifest (null on failure).

#### `public int MerchantCount { get; init; }`

Number of exported generated merchants.

#### `public string? PackId { get; init; }`

Resolved pack id.

#### `public int SceneCount { get; init; }`

Number of exported scenes.

#### `public bool Success { get; init; }`

Whether export completed successfully.

#### `public IReadOnlyList<string> Warnings { get; init; }`

Non-fatal generation warnings (for example deterministic fallback usage).

#### `public int WorldNpcCount { get; init; }`

Number of generated NPCs declared in the synthesized world state.

## `ProceduralWorldExporter`

- **Assembly:** `Engine.Core`
- **Kind:** `public static class`

Headless pure Engine.Core exporter that materializes a procedural world into a self-contained, editable authored Campaign .3drpgpack archive. Output is byte-for-byte deterministic.

### Methods

#### `public static ProceduralWorldExportResult Export(ProceduralWorldExportRequest request)`

Exports a procedural world into deterministic .3drpgpack archive bytes.

**Parameters:**

- `request` (`ProceduralWorldExportRequest`): Export request describing the world, content, name, and optional pack metadata.

**Returns:** Export result including archive bytes, manifest, hash, counts, warnings, and errors.

#### `public static ProceduralWorldExportResult ExportToFile(ProceduralWorldExportRequest request, string outputPath)`

Exports a procedural world and writes the deterministic .3drpgpack archive to disk.

**Parameters:**

- `request` (`ProceduralWorldExportRequest`): Export request.
- `outputPath` (`string`): Destination .3drpgpack path.

**Returns:** Export result including archive bytes, manifest, hash, counts, warnings, and errors.

## `PropertyAccessMode`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Access rule for a property or trespass zone.

### Values

#### `Public = 0`

Open to the public.

#### `RestrictedHours = 1`

Open during permitted hours, restricted otherwise.

#### `Private = 2`

Restricted to owners or those meeting access conditions.

#### `HighSecurity = 3`

Strictly guarded secure zone.

## `PropertyZoneDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PropertyZoneDefinition>`

Trespass and property ownership zone within a scene.

### Constructors

#### `public PropertyZoneDefinition(string Id, string Name, string SceneId, PropertyAccessMode AccessMode, string TrespassCrimeId, string? OwnerFactionId, string? OwnerNpcId, string? TheftCrimeId, ConditionExpression? AccessCondition)`

Trespass and property ownership zone within a scene.

### Properties

#### `public ConditionExpression? AccessCondition { get; init; }`

#### `public PropertyAccessMode AccessMode { get; init; }`

#### `public string Id { get; init; }`

#### `public string Name { get; init; }`

#### `public string? OwnerFactionId { get; init; }`

#### `public string? OwnerNpcId { get; init; }`

#### `public string SceneId { get; init; }`

#### `public string? TheftCrimeId { get; init; }`

#### `public string TrespassCrimeId { get; init; }`

## `QuestDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<QuestDefinition>`

Branching quest graph definition.

### Constructors

#### `public QuestDefinition(string Id, string Name, string Description, string EntryStageId, IReadOnlyList<QuestStageDefinition> Stages, string? LocalizationKey, ConditionExpression? EntryConditions, bool Repeatable, int? CooldownSeconds, int? ExpirySeconds, string? ChainNextQuestId)`

Branching quest graph definition.

### Properties

#### `public string? ChainNextQuestId { get; init; }`

#### `public int? CooldownSeconds { get; init; }`

#### `public ConditionExpression? EntryConditions { get; init; }`

#### `public string EntryStageId { get; init; }`

#### `public int? ExpirySeconds { get; init; }`

#### `public string? LocalizationKey { get; init; }`

#### `public bool Repeatable { get; init; }`

#### `public IReadOnlyList<QuestStageDefinition> Stages { get; init; }`

## `QuestExpiryBehavior`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

What happens when a timed radiant quest exceeds its time limit.

### Values

#### `None = 0`

No expiry behavior.

#### `Fail = 1`

Marks the quest as failed.

#### `Expire = 2`

Marks the quest as expired without failure penalties.

#### `Reassign = 3`

Expires and allows re-offering/reassignment.

## `QuestObjectiveDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestObjectiveDefinition>`

Objective tracked inside a quest stage.

### Constructors

#### `public QuestObjectiveDefinition(string Id, string Description, QuestObjectiveKind Kind, string? LocalizationKey, string? TargetId, int RequiredCount, bool Optional, bool Blocking)`

Objective tracked inside a quest stage.

### Properties

#### `public bool Blocking { get; init; }`

#### `public string Description { get; init; }`

#### `public string Id { get; init; }`

#### `public QuestObjectiveKind Kind { get; init; }`

#### `public string? LocalizationKey { get; init; }`

#### `public bool Optional { get; init; }`

#### `public int RequiredCount { get; init; }`

#### `public string? TargetId { get; init; }`

## `QuestObjectiveKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Event hook kind tracked by a quest objective.

### Values

#### `Kill = 0`

Defeat a target monster id.

#### `Visit = 1`

Enter or discover a target scene id.

#### `Collect = 2`

Obtain a target item id.

#### `Deliver = 3`

Deliver a target item id to an NPC.

#### `Interact = 4`

Interact with a world object or trigger id.

#### `DialogueChoice = 5`

Select a specific dialogue choice id.

#### `SkillCheck = 6`

Pass a skill check.

#### `WorldFlag = 7`

Set or satisfy a world-state flag.

#### `Custom = 8`

Custom objective progressed explicitly via effects.

## `QuestOutcome`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Terminal outcome of a quest stage.

### Values

#### `Completed = 0`

Quest completed successfully.

#### `Failed = 1`

Quest failed.

#### `Expired = 2`

Quest expired before completion.

## `QuestRewardDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestRewardDefinition>`

Structured rewards granted when reaching a quest stage or outcome.

### Constructors

#### `public QuestRewardDefinition(int Xp, int Gold, int Silver, int Copper, IReadOnlyList<string>? ItemIds, IReadOnlyDictionary<string, int>? FactionReputation)`

Structured rewards granted when reaching a quest stage or outcome.

### Properties

#### `public int Copper { get; init; }`

#### `public IReadOnlyDictionary<string, int>? FactionReputation { get; init; }`

#### `public int Gold { get; init; }`

#### `public IReadOnlyList<string>? ItemIds { get; init; }`

#### `public int Silver { get; init; }`

#### `public int Xp { get; init; }`

## `QuestStageDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestStageDefinition>`

Single stage or terminal outcome node in a quest graph.

### Constructors

#### `public QuestStageDefinition(string Id, string Name, string Description, string? LocalizationKey, bool IsTerminal, QuestOutcome? Outcome, IReadOnlyList<QuestObjectiveDefinition>? Objectives, IReadOnlyList<QuestTransitionDefinition>? Transitions, IReadOnlyList<EffectAction>? OnEnterEffects, QuestRewardDefinition? Rewards, string? LocationSceneId)`

Single stage or terminal outcome node in a quest graph.

### Properties

#### `public string Description { get; init; }`

#### `public string Id { get; init; }`

#### `public bool IsTerminal { get; init; }`

#### `public string? LocalizationKey { get; init; }`

#### `public string? LocationSceneId { get; init; }`

#### `public string Name { get; init; }`

#### `public IReadOnlyList<QuestObjectiveDefinition>? Objectives { get; init; }`

#### `public IReadOnlyList<EffectAction>? OnEnterEffects { get; init; }`

#### `public QuestOutcome? Outcome { get; init; }`

#### `public QuestRewardDefinition? Rewards { get; init; }`

#### `public IReadOnlyList<QuestTransitionDefinition>? Transitions { get; init; }`

## `QuestTargetKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Target domain bound by a quest template selector.

### Values

#### `Monster = 0`

Specific monster definition(s).

#### `MonsterType = 1`

Monsters matching a creature type or CR range.

#### `Npc = 2`

Hand-crafted NPC id from world state.

#### `NpcTemplate = 3`

Procedurally instantiated NPC template.

#### `Item = 4`

Specific item definition(s).

#### `Region = 5`

Overland region.

#### `Poi = 6`

Point of interest.

#### `Site = 7`

Local dungeon/ruin/settlement site.

#### `Merchant = 8`

Merchant definition.

#### `Faction = 9`

Faction or guild definition.

## `QuestTargetSelector`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestTargetSelector>`

Target selector binding a radiant quest slot to world entities or generated targets.

### Constructors

#### `public QuestTargetSelector(string SlotId, QuestTargetKind TargetKind, IReadOnlyList<string>? MonsterIds, IReadOnlyList<string>? MonsterTypes, double? MinCr, double? MaxCr, IReadOnlyList<string>? RegionIds, IReadOnlyList<ProceduralSiteKind>? SiteKinds, IReadOnlyList<string>? NpcIds, IReadOnlyList<string>? NpcTemplateIds, IReadOnlyList<string>? ItemIds, IReadOnlyList<string>? MerchantIds, IReadOnlyList<string>? FactionIds, bool CanGenerateIfMissing, string? FallbackSceneId)`

Target selector binding a radiant quest slot to world entities or generated targets.

### Properties

#### `public bool CanGenerateIfMissing { get; init; }`

#### `public IReadOnlyList<string>? FactionIds { get; init; }`

#### `public string? FallbackSceneId { get; init; }`

#### `public IReadOnlyList<string>? ItemIds { get; init; }`

#### `public double? MaxCr { get; init; }`

#### `public IReadOnlyList<string>? MerchantIds { get; init; }`

#### `public double? MinCr { get; init; }`

#### `public IReadOnlyList<string>? MonsterIds { get; init; }`

#### `public IReadOnlyList<string>? MonsterTypes { get; init; }`

#### `public IReadOnlyList<string>? NpcIds { get; init; }`

#### `public IReadOnlyList<string>? NpcTemplateIds { get; init; }`

#### `public IReadOnlyList<string>? RegionIds { get; init; }`

#### `public IReadOnlyList<ProceduralSiteKind>? SiteKinds { get; init; }`

#### `public string SlotId { get; init; }`

#### `public QuestTargetKind TargetKind { get; init; }`

## `QuestTemplateCategory`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

High-level radiant quest template category.

### Values

#### `Bounty = 0`

Hunt or defeat specific creatures.

#### `ClearSite = 1`

Clear hostiles from a generated or hand-crafted site.

#### `Fetch = 2`

Retrieve specific items or relics.

#### `Delivery = 3`

Deliver goods or messages to an NPC or settlement.

#### `Escort = 4`

Escort an NPC safely along a route.

#### `Defend = 5`

Defend a site or NPC against waves or threats.

#### `Investigation = 6`

Investigate clues, discoveries, or anomalies.

#### `Exploration = 7`

Explore and discover a region or point of interest.

#### `Crafting = 8`

Craft or commission an item via a crafting recipe.

#### `FactionTask = 9`

Faction-sponsored assignment or contract.

#### `Custom = 10`

Custom mod-defined quest category.

## `QuestTemplateDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<QuestTemplateDefinition>`

Top-level radiant quest template definition.

### Constructors

#### `public QuestTemplateDefinition(string Id, string Name, string Description, int SchemaVersion, QuestTemplateCategory Category, int MinLevel, int MaxLevel, int Weight, IReadOnlyList<QuestTargetSelector> TargetSelectors, IReadOnlyList<QuestTemplateObjective> Objectives, QuestTemplateReward Rewards, string TitleTemplate, IReadOnlyList<string>? ThemeTags, IReadOnlyList<string>? WorldgenThemeIds, bool Repeatable, int CooldownHours, int? TimeLimitHours, QuestExpiryBehavior ExpiryBehavior, IReadOnlyList<ConditionExpression>? Preconditions, IReadOnlyList<string>? PrerequisiteQuestIds, IReadOnlyList<string>? PrerequisiteTemplateIds, IReadOnlyList<string>? FollowUpTemplateIds, string? SummaryTemplate, string? OfferDialogueTemplate, string? CompletionDialogueTemplate, string? NameTableId, IReadOnlyList<QuestTemplateMigration>? Migrations)`

Top-level radiant quest template definition.

### Properties

#### `public QuestTemplateCategory Category { get; init; }`

#### `public string? CompletionDialogueTemplate { get; init; }`

#### `public int CooldownHours { get; init; }`

#### `public QuestExpiryBehavior ExpiryBehavior { get; init; }`

#### `public IReadOnlyList<string>? FollowUpTemplateIds { get; init; }`

#### `public int MaxLevel { get; init; }`

#### `public IReadOnlyList<QuestTemplateMigration>? Migrations { get; init; }`

#### `public int MinLevel { get; init; }`

#### `public string? NameTableId { get; init; }`

#### `public IReadOnlyList<QuestTemplateObjective> Objectives { get; init; }`

#### `public string? OfferDialogueTemplate { get; init; }`

#### `public IReadOnlyList<ConditionExpression>? Preconditions { get; init; }`

#### `public IReadOnlyList<string>? PrerequisiteQuestIds { get; init; }`

#### `public IReadOnlyList<string>? PrerequisiteTemplateIds { get; init; }`

#### `public bool Repeatable { get; init; }`

#### `public QuestTemplateReward Rewards { get; init; }`

#### `public int SchemaVersion { get; init; }`

#### `public string? SummaryTemplate { get; init; }`

#### `public IReadOnlyList<QuestTargetSelector> TargetSelectors { get; init; }`

#### `public IReadOnlyList<string>? ThemeTags { get; init; }`

#### `public int? TimeLimitHours { get; init; }`

#### `public string TitleTemplate { get; init; }`

#### `public int Weight { get; init; }`

#### `public IReadOnlyList<string>? WorldgenThemeIds { get; init; }`

## `QuestTemplateFactionReputationDelta`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestTemplateFactionReputationDelta>`

Faction reputation change granted on radiant quest completion.

### Constructors

#### `public QuestTemplateFactionReputationDelta(string FactionId, int Delta)`

Faction reputation change granted on radiant quest completion.

### Properties

#### `public int Delta { get; init; }`

#### `public string FactionId { get; init; }`

## `QuestTemplateMigration`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestTemplateMigration>`

Versioned migration record for quest templates.

### Constructors

#### `public QuestTemplateMigration(int FromVersion, int ToVersion, string? Notes, IReadOnlyDictionary<string, string>? TemplateIdRemaps)`

Versioned migration record for quest templates.

### Properties

#### `public int FromVersion { get; init; }`

#### `public string? Notes { get; init; }`

#### `public IReadOnlyDictionary<string, string>? TemplateIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `QuestTemplateObjective`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestTemplateObjective>`

Objective entry inside a radiant quest template.

### Constructors

#### `public QuestTemplateObjective(string Id, QuestTemplateObjectiveType ObjectiveType, string TargetSlotId, int CountMin, int CountMax, string TextTemplate, bool Optional, string? DescriptionTemplate, string? CraftingRecipeId, string? DeliveryItemId, int DeliveryQuantity, bool DeliveryGrantOnAccept, string? DeliverySource)`

Objective entry inside a radiant quest template.

### Properties

#### `public int CountMax { get; init; }`

#### `public int CountMin { get; init; }`

#### `public string? CraftingRecipeId { get; init; }`

#### `public bool DeliveryGrantOnAccept { get; init; }`

#### `public string? DeliveryItemId { get; init; }`

#### `public int DeliveryQuantity { get; init; }`

#### `public string? DeliverySource { get; init; }`

#### `public string? DescriptionTemplate { get; init; }`

#### `public string Id { get; init; }`

#### `public QuestTemplateObjectiveType ObjectiveType { get; init; }`

#### `public bool Optional { get; init; }`

#### `public string TargetSlotId { get; init; }`

#### `public string TextTemplate { get; init; }`

## `QuestTemplateObjectiveType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Objective verb for radiant quest templates.

### Values

#### `Kill = 0`

Defeat target creatures.

#### `Clear = 1`

Clear all hostiles from a site.

#### `Collect = 2`

Acquire target items.

#### `Visit = 3`

Travel to and visit a region or site.

#### `Deliver = 4`

Deliver an item to a target NPC or merchant.

#### `Escort = 5`

Escort a target NPC.

#### `Defend = 6`

Defend a target NPC or location.

#### `Investigate = 7`

Investigate a location or clue.

#### `Survive = 8`

Survive for a duration or number of encounters.

#### `Craft = 9`

Craft a required item.

#### `Talk = 10`

Speak with a target NPC.

## `QuestTemplateReward`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestTemplateReward>`

Structured reward bundle for a radiant quest template.

### Constructors

#### `public QuestTemplateReward(int XpMin, int XpMax, int CurrencyCpMin, int CurrencyCpMax, IReadOnlyList<string>? LootTableIds, IReadOnlyList<string>? GuaranteedItemIds, IReadOnlyList<QuestTemplateFactionReputationDelta>? FactionReputationChanges, IReadOnlyList<string>? UnlockQuestTemplateIds, IReadOnlyList<EffectAction>? Effects)`

Structured reward bundle for a radiant quest template.

### Properties

#### `public int CurrencyCpMax { get; init; }`

#### `public int CurrencyCpMin { get; init; }`

#### `public IReadOnlyList<EffectAction>? Effects { get; init; }`

#### `public IReadOnlyList<QuestTemplateFactionReputationDelta>? FactionReputationChanges { get; init; }`

#### `public IReadOnlyList<string>? GuaranteedItemIds { get; init; }`

#### `public IReadOnlyList<string>? LootTableIds { get; init; }`

#### `public IReadOnlyList<string>? UnlockQuestTemplateIds { get; init; }`

#### `public int XpMax { get; init; }`

#### `public int XpMin { get; init; }`

## `QuestTransitionDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<QuestTransitionDefinition>`

Outgoing transition from a quest stage to another stage.

### Constructors

#### `public QuestTransitionDefinition(string ToStageId, ConditionExpression? Condition, IReadOnlyList<EffectAction>? Effects)`

Outgoing transition from a quest stage to another stage.

### Properties

#### `public ConditionExpression? Condition { get; init; }`

#### `public IReadOnlyList<EffectAction>? Effects { get; init; }`

#### `public string ToStageId { get; init; }`

## `Range`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<Range>`

Spell or ability range descriptor.

### Constructors

#### `public Range(RangeType Type, int Value)`

Spell or ability range descriptor.

**Parameters:**

- `Type` (`RangeType`): Range category.
- `Value` (`int`): Distance in feet or miles when applicable.

### Properties

#### `public RangeType Type { get; init; }`

Range category.

#### `public int Value { get; init; }`

Distance in feet or miles when applicable.

## `RangeType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Range category.

### Values

#### `Self = 0`

Affects the caster only.

#### `Touch = 1`

Requires touching the target.

#### `Feet = 2`

Distance in feet.

#### `Miles = 3`

Distance in miles.

#### `Sight = 4`

Any target the caster can see.

#### `Unlimited = 5`

No range limit.

#### `Special = 6`

Special or narrative range.

## `Rarity`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Item rarity category.

### Values

#### `Common = 0`

Common item.

#### `Uncommon = 1`

Uncommon item.

#### `Rare = 2`

Rare item.

#### `VeryRare = 3`

Very rare item.

#### `Legendary = 4`

Legendary item.

#### `Artifact = 5`

Artifact.

#### `Varies = 6`

Rarity varies by item or setting.

## `RecipeIngredientDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RecipeIngredientDefinition>`

Required ingredient for a crafting recipe or commission.

### Constructors

#### `public RecipeIngredientDefinition(string ItemId, int Quantity, bool Consumed)`

Required ingredient for a crafting recipe or commission.

### Properties

#### `public bool Consumed { get; init; }`

#### `public string ItemId { get; init; }`

#### `public int Quantity { get; init; }`

## `RecipeMigrationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RecipeMigrationDefinition>`

Versioned migration record for a crafting recipe definition.

### Constructors

#### `public RecipeMigrationDefinition(int FromVersion, int ToVersion, IReadOnlyDictionary<string, string>? RecipeIdRemaps, IReadOnlyDictionary<string, string>? ItemIdRemaps)`

Versioned migration record for a crafting recipe definition.

### Properties

#### `public int FromVersion { get; init; }`

#### `public IReadOnlyDictionary<string, string>? ItemIdRemaps { get; init; }`

#### `public IReadOnlyDictionary<string, string>? RecipeIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `RegionGenerationRules`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RegionGenerationRules>`

Overland region and chunk connectivity rules.

### Constructors

#### `public RegionGenerationRules(int ChunkWidth, int ChunkHeight, int MinRegions, int MaxRegions, int MinRoutesPerRegion, int MaxRoutesPerRegion, bool RequireWaypointConnectivity, bool AllowHandCraftedOverrides)`

Overland region and chunk connectivity rules.

### Properties

#### `public bool AllowHandCraftedOverrides { get; init; }`

#### `public int ChunkHeight { get; init; }`

#### `public int ChunkWidth { get; init; }`

#### `public int MaxRegions { get; init; }`

#### `public int MaxRoutesPerRegion { get; init; }`

#### `public int MinRegions { get; init; }`

#### `public int MinRoutesPerRegion { get; init; }`

#### `public bool RequireWaypointConnectivity { get; init; }`

## `ReputationPriceModifierDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ReputationPriceModifierDefinition>`

Pricing multiplier adjustment tied to a faction reputation tier.

### Constructors

#### `public ReputationPriceModifierDefinition(string ReputationTierId, string? FactionId, double BuyMultiplierDelta, double SellMultiplierDelta, double ServiceMultiplierDelta)`

Pricing multiplier adjustment tied to a faction reputation tier.

### Properties

#### `public double BuyMultiplierDelta { get; init; }`

#### `public string? FactionId { get; init; }`

#### `public string ReputationTierId { get; init; }`

#### `public double SellMultiplierDelta { get; init; }`

#### `public double ServiceMultiplierDelta { get; init; }`

## `RestockScheduleDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RestockScheduleDefinition>`

Restock schedule rules for a merchant.

### Constructors

#### `public RestockScheduleDefinition(RestockScheduleMode Mode, int IntervalHours, string? TriggerEventKey, ConditionExpression? RestockCondition, bool ClearPlayerSoldItemsOnRestock)`

Restock schedule rules for a merchant.

### Properties

#### `public bool ClearPlayerSoldItemsOnRestock { get; init; }`

#### `public int IntervalHours { get; init; }`

#### `public RestockScheduleMode Mode { get; init; }`

#### `public ConditionExpression? RestockCondition { get; init; }`

#### `public string? TriggerEventKey { get; init; }`

## `RestockScheduleMode`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Schedule cadence for merchant restocking.

### Values

#### `Never = 0`

Never restocks.

#### `DailyDawn = 1`

Restocks each day at dawn.

#### `OnLongRest = 2`

Restocks when the party finishes a Long Rest.

#### `IntervalHours = 3`

Restocks every N in-game hours.

#### `IntervalDays = 4`

Restocks every N in-game days.

#### `OnWorldEvent = 5`

Restocks when a specific world event triggers.

## `RuleVariantDefaults`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<RuleVariantDefaults>`

Campaign default rule variant toggles.

### Constructors

#### `public RuleVariantDefaults(bool MulticlassingEnabled, bool MilestoneLeveling, bool EncumbranceVariant, bool WeightlessCoins)`

Campaign default rule variant toggles.

**Parameters:**

- `MulticlassingEnabled` (`bool`): Whether multiclassing is enabled by default.
- `MilestoneLeveling` (`bool`): Whether milestone leveling is enabled by default.
- `EncumbranceVariant` (`bool`): Whether variant encumbrance is enabled by default.
- `WeightlessCoins` (`bool`): Whether coins are weightless by default.

### Properties

#### `public bool EncumbranceVariant { get; init; }`

Whether variant encumbrance is enabled by default.

#### `public bool MilestoneLeveling { get; init; }`

Whether milestone leveling is enabled by default.

#### `public bool MulticlassingEnabled { get; init; }`

Whether multiclassing is enabled by default.

#### `public bool WeightlessCoins { get; init; }`

Whether coins are weightless by default.

## `SaveEffect`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Damage or effect outcome on a saving throw.

### Values

#### `None = 0`

No special save modifier.

#### `HalfDamage = 1`

Half damage on a successful save.

#### `NoEffect = 2`

No damage or effect on a successful save.

#### `Custom = 3`

Custom outcome handled by rules code.

## `SavingThrowInfo`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SavingThrowInfo>`

Saving throw outcome rules for a damaging effect.

### Constructors

#### `public SavingThrowInfo(Ability Ability, SaveEffect OnSuccess, SaveEffect OnFailure)`

Saving throw outcome rules for a damaging effect.

**Parameters:**

- `Ability` (`Ability`): Ability used for the save.
- `OnSuccess` (`SaveEffect`): Effect applied when the save succeeds.
- `OnFailure` (`SaveEffect`): Effect applied when the save fails.

### Properties

#### `public Ability Ability { get; init; }`

Ability used for the save.

#### `public SaveEffect OnFailure { get; init; }`

Effect applied when the save fails.

#### `public SaveEffect OnSuccess { get; init; }`

Effect applied when the save succeeds.

## `SceneDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<SceneDefinition>`

3D-native scene definition composed of elevation layers, terrain, lights, doors, traps, and triggers.

### Constructors

#### `public SceneDefinition(string Id, string Name, string Description, int Width, int Height, IReadOnlyList<SceneElevationLayer> Layers, IReadOnlyDictionary<string, string> TerrainLegend, IReadOnlyList<SceneLight> Lights, IReadOnlyList<SceneDoor> Doors, IReadOnlyList<string> TrapIds, string? EncounterTableId, IReadOnlyList<SceneTrigger> Triggers, IReadOnlyList<SceneTrapPlacement>? TrapPlacements, IReadOnlyList<VerticalConnector>? VerticalConnectors, IReadOnlyDictionary<string, TerrainRuleDefinition>? TerrainRules)`

3D-native scene definition composed of elevation layers, terrain, lights, doors, traps, and triggers.

**Parameters:**

- `Id` (`string`): Stable scene id.
- `Name` (`string`): Display name.
- `Description` (`string`): Scene description.
- `Width` (`int`): Grid width in cells.
- `Height` (`int`): Grid height in cells.
- `Layers` (`IReadOnlyList<SceneElevationLayer>`): Elevation layers that make up the scene.
- `TerrainLegend` (`IReadOnlyDictionary<string, string>`): Terrain token to terrain name mapping.
- `Lights` (`IReadOnlyList<SceneLight>`): Placed light sources.
- `Doors` (`IReadOnlyList<SceneDoor>`): Placed doors.
- `TrapIds` (`IReadOnlyList<string>`): Trap content ids referenced by the scene.
- `EncounterTableId` (`string?`): Optional encounter table id for the scene.
- `Triggers` (`IReadOnlyList<SceneTrigger>`): Event-driven scene triggers.
- `TrapPlacements` (`IReadOnlyList<SceneTrapPlacement>?`): Optional explicit trap placements.
- `VerticalConnectors` (`IReadOnlyList<VerticalConnector>?`): Optional vertical connectors between elevation layers.
- `TerrainRules` (`IReadOnlyDictionary<string, TerrainRuleDefinition>?`): Optional movement/sight/concealment rules keyed by terrain token.

### Properties

#### `public IReadOnlyList<SceneDoor> Doors { get; init; }`

Placed doors.

#### `public string? EncounterTableId { get; init; }`

Optional encounter table id for the scene.

#### `public int Height { get; init; }`

Grid height in cells.

#### `public IReadOnlyList<SceneElevationLayer> Layers { get; init; }`

Elevation layers that make up the scene.

#### `public IReadOnlyList<SceneLight> Lights { get; init; }`

Placed light sources.

#### `public IReadOnlyDictionary<string, string> TerrainLegend { get; init; }`

Terrain token to terrain name mapping.

#### `public IReadOnlyDictionary<string, TerrainRuleDefinition>? TerrainRules { get; init; }`

Optional movement/sight/concealment rules keyed by terrain token.

#### `public IReadOnlyList<string> TrapIds { get; init; }`

Trap content ids referenced by the scene.

#### `public IReadOnlyList<SceneTrapPlacement>? TrapPlacements { get; init; }`

Optional explicit trap placements.

#### `public IReadOnlyList<SceneTrigger> Triggers { get; init; }`

Event-driven scene triggers.

#### `public IReadOnlyList<VerticalConnector>? VerticalConnectors { get; init; }`

Optional vertical connectors between elevation layers.

#### `public int Width { get; init; }`

Grid width in cells.

### Methods

#### `public int GetCeilingHeightFeet(int z)`

Gets the ceiling height in feet for layer `z`.

**Parameters:**

- `z` (`int`): Vertical elevation layer index.

**Returns:** Ceiling height in feet.

#### `public IReadOnlyList<VerticalConnector> GetConnectorsFrom(GridPosition from)`

Returns all vertical connectors traversable starting from `from`.

**Parameters:**

- `from` (`GridPosition`): Origin 3D position.

**Returns:** Traversable connectors.

#### `public int GetElevationFeet(int x, int y, int z)`

Resolves exact floor elevation in feet for cell (`x`, `y`, `z`).

**Parameters:**

- `x` (`int`): Grid X coordinate.
- `y` (`int`): Grid Y coordinate.
- `z` (`int`): Vertical elevation layer index.

**Returns:** Elevation in feet.

#### `public SceneElevationLayer? GetLayer(int z)`

Gets the elevation layer at vertical level `z`, or null if absent.

**Parameters:**

- `z` (`int`): Vertical elevation layer index.

**Returns:** Matching elevation layer, or null.

#### `public IReadOnlyList<string> GetTerrainRows(int z)`

Gets the terrain rows for layer `z`, or an empty list if absent.

**Parameters:**

- `z` (`int`): Vertical elevation layer index.

**Returns:** Terrain rows for the layer.

### Fields

#### `public const int DefaultLayerHeightFeet = 10`

Default vertical spacing in feet between adjacent elevation layers.

## `SceneDoor`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SceneDoor>`

A door placed on a 3D scene grid cell.

### Constructors

#### `public SceneDoor(string Id, int X, int Y, bool Secret, bool Locked, int? DetectionDC, int? UnlockDC, int Z)`

A door placed on a 3D scene grid cell.

**Parameters:**

- `Id` (`string`): Unique door id within the scene.
- `X` (`int`): Grid X coordinate.
- `Y` (`int`): Grid Y coordinate.
- `Secret` (`bool`): Whether the door is secret.
- `Locked` (`bool`): Whether the door starts locked.
- `DetectionDC` (`int?`): Optional Perception DC to discover a secret door.
- `UnlockDC` (`int?`): Optional Thieves' Tools DC to unlock the door.
- `Z` (`int`): Vertical elevation layer index.

### Properties

#### `public int? DetectionDC { get; init; }`

Optional Perception DC to discover a secret door.

#### `public string Id { get; init; }`

Unique door id within the scene.

#### `public bool Locked { get; init; }`

Whether the door starts locked.

#### `public bool Secret { get; init; }`

Whether the door is secret.

#### `public int? UnlockDC { get; init; }`

Optional Thieves' Tools DC to unlock the door.

#### `public int X { get; init; }`

Grid X coordinate.

#### `public int Y { get; init; }`

Grid Y coordinate.

#### `public int Z { get; init; }`

Vertical elevation layer index.

## `SceneElevationLayer`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SceneElevationLayer>`

One horizontal 2D slice at a discrete vertical level Z within a 3D-native scene.

### Constructors

#### `public SceneElevationLayer(int Z, int ElevationFeet, int CeilingHeightFeet, IReadOnlyList<string> TerrainRows, IReadOnlyList<CellHeightOffset>? HeightOffsets)`

One horizontal 2D slice at a discrete vertical level Z within a 3D-native scene.

**Parameters:**

- `Z` (`int`): Vertical elevation layer index (0 = ground, positive = up, negative = down).
- `ElevationFeet` (`int`): Canonical floor elevation in feet.
- `CeilingHeightFeet` (`int`): Clear ceiling height in feet for this layer.
- `TerrainRows` (`IReadOnlyList<string>`): 2D terrain character grid for this layer.
- `HeightOffsets` (`IReadOnlyList<CellHeightOffset>?`): Optional per-cell height offsets in feet.

### Properties

#### `public int CeilingHeightFeet { get; init; }`

Clear ceiling height in feet for this layer.

#### `public int ElevationFeet { get; init; }`

Canonical floor elevation in feet.

#### `public IReadOnlyList<CellHeightOffset>? HeightOffsets { get; init; }`

Optional per-cell height offsets in feet.

#### `public IReadOnlyList<string> TerrainRows { get; init; }`

2D terrain character grid for this layer.

#### `public int Z { get; init; }`

Vertical elevation layer index (0 = ground, positive = up, negative = down).

## `SceneLight`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SceneLight>`

A light source placed on a 3D scene grid cell.

### Constructors

#### `public SceneLight(string LightSourceId, int X, int Y, int Z, bool IsLit)`

A light source placed on a 3D scene grid cell.

**Parameters:**

- `LightSourceId` (`string`): Light source content id.
- `X` (`int`): Grid X coordinate.
- `Y` (`int`): Grid Y coordinate.
- `Z` (`int`): Vertical elevation layer index.
- `IsLit` (`bool`): Whether the light is initially lit.

### Properties

#### `public bool IsLit { get; init; }`

Whether the light is initially lit.

#### `public string LightSourceId { get; init; }`

Light source content id.

#### `public int X { get; init; }`

Grid X coordinate.

#### `public int Y { get; init; }`

Grid Y coordinate.

#### `public int Z { get; init; }`

Vertical elevation layer index.

## `SceneTrapPlacement`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SceneTrapPlacement>`

Placement of a trap on a 3D scene grid cell.

### Constructors

#### `public SceneTrapPlacement(string TrapId, int X, int Y, int Z)`

Placement of a trap on a 3D scene grid cell.

**Parameters:**

- `TrapId` (`string`): Trap content id.
- `X` (`int`): Grid X coordinate.
- `Y` (`int`): Grid Y coordinate.
- `Z` (`int`): Vertical elevation layer index.

### Properties

#### `public string TrapId { get; init; }`

Trap content id.

#### `public int X { get; init; }`

Grid X coordinate.

#### `public int Y { get; init; }`

Grid Y coordinate.

#### `public int Z { get; init; }`

Vertical elevation layer index.

## `SceneTrigger`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SceneTrigger>`

Event-driven scene trigger that applies an effect when its event occurs.

### Constructors

#### `public SceneTrigger(string Id, string Event, string Effect, string? Condition, int? X, int? Y, int? Z)`

Event-driven scene trigger that applies an effect when its event occurs.

**Parameters:**

- `Id` (`string`): Unique trigger id within the scene.
- `Event` (`string`): Event token that activates the trigger.
- `Effect` (`string`): Effect token applied by the trigger.
- `Condition` (`string?`): Optional condition expression for the trigger.
- `X` (`int?`): Optional grid X coordinate.
- `Y` (`int?`): Optional grid Y coordinate.
- `Z` (`int?`): Optional vertical elevation layer index.

### Properties

#### `public string? Condition { get; init; }`

Optional condition expression for the trigger.

#### `public string Effect { get; init; }`

Effect token applied by the trigger.

#### `public string Event { get; init; }`

Event token that activates the trigger.

#### `public string Id { get; init; }`

Unique trigger id within the scene.

#### `public int? X { get; init; }`

Optional grid X coordinate.

#### `public int? Y { get; init; }`

Optional grid Y coordinate.

#### `public int? Z { get; init; }`

Optional vertical elevation layer index.

## `School`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Magic school of a spell.

### Values

#### `Abjuration = 0`

Protective and warding magic.

#### `Conjuration = 1`

Summoning and teleportation magic.

#### `Divination = 2`

Knowledge and foresight magic.

#### `Enchantment = 3`

Mind-affecting magic.

#### `Evocation = 4`

Elemental and energy magic.

#### `Illusion = 5`

Sensory and deceptive magic.

#### `Necromancy = 6`

Life, death, and undead magic.

#### `Transmutation = 7`

Transformation magic.

## `SemVer`

- **Assembly:** `Engine.Core`
- **Kind:** `public struct`
- **Implements:** `IComparable<SemVer>`, `IEquatable<SemVer>`

Lightweight SemVer 2.0 parser and range evaluator for pack version and dependency checks.

### Constructors

#### `public SemVer(int Major, int Minor, int Patch, string? PreRelease)`

Lightweight SemVer 2.0 parser and range evaluator for pack version and dependency checks.

### Properties

#### `public int Major { get; init; }`

#### `public int Minor { get; init; }`

#### `public int Patch { get; init; }`

#### `public string? PreRelease { get; init; }`

### Methods

#### `public int CompareTo(SemVer other)`

_Documentation inherited from a base type or interface._

#### `public bool Satisfies(string? range)`

Checks whether this version satisfies a SemVer range expression.

**Parameters:**

- `range` (`string?`): Optional SemVer range (e.g. >=1.0.0, ^1.0.0, ~1.2.0).

**Returns:** True if the version satisfies the range.

#### `public static bool TryParse(string? raw, out SemVer version)`

Tries to parse a SemVer string.

**Parameters:**

- `raw` (`string?`): Raw SemVer string.
- `version` (`SemVer`): Parsed semantic version.

**Returns:** True if parsing succeeded.

## `Senses`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<Senses>`

Passive and special senses of a creature.

### Constructors

#### `public Senses(int PassivePerception, int? Darkvision, int? Blindsight, int? Truesight)`

Passive and special senses of a creature.

**Parameters:**

- `PassivePerception` (`int`): Passive Perception score.
- `Darkvision` (`int?`): Darkvision range in feet.
- `Blindsight` (`int?`): Blindsight range in feet.
- `Truesight` (`int?`): Truesight range in feet.

### Properties

#### `public int? Blindsight { get; init; }`

Blindsight range in feet.

#### `public int? Darkvision { get; init; }`

Darkvision range in feet.

#### `public int PassivePerception { get; init; }`

Passive Perception score.

#### `public int? Truesight { get; init; }`

Truesight range in feet.

## `ServiceCategory`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Category of an SRD or custom service.

### Values

#### `Spellcasting = 0`

Spellcasting service (SRD table or custom).

#### `Hireling = 1`

Skilled or untrained hireling.

#### `Messenger = 2`

Messenger / courier.

#### `Lodging = 3`

Inn lodging.

#### `Lifestyle = 4`

Lifestyle upkeep.

#### `FoodAndDrink = 5`

Food and drink.

#### `Repair = 6`

Item repair service.

#### `Healing = 7`

Mundane or magical healing / rest service.

#### `Identification = 8`

Item appraisal or magical identification.

#### `Training = 9`

Downtime training service.

#### `GuildService = 10`

Guild-specific member service.

#### `Transport = 11`

Mount, coach, ship, or passage transport.

#### `Laundering = 12`

Fence item laundering service.

#### `Custom = 13`

Custom mod service.

## `ServiceCostUnit`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Unit of pricing for a service definition.

### Values

#### `Flat = 0`

Single flat fee.

#### `PerDay = 1`

Fee per day.

#### `PerMile = 2`

Fee per mile.

#### `PerHour = 3`

Fee per hour.

#### `PerItemValueFraction = 4`

Fee as a fraction of target item value.

#### `PerSpellLevel = 5`

Fee derived from spell level table.

## `ServiceDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<ServiceDefinition>`

Structured definition for an SRD or custom service (spellcasting, hirelings, lodging, repairs, training, etc.).

### Constructors

#### `public ServiceDefinition(string Id, string Name, string Description, ServiceCategory Category, int BaseCostCopper, ServiceCostUnit CostUnit, string? NameKey, string? DescriptionKey, int SchemaVersion, double? ItemValueCostFraction, double? SpellComponentCostMultiplier, SpellcastingServiceDefinition? Spellcasting, TrainingServiceDefinition? Training, double DurationHours, double CooldownHours, int? MaxUsesPerCharacter, SettlementSize? MinSettlementSize, string? RequiredFactionId, int? MinReputationScore, string? RequiredGuildRankId, string? RequiredSkillId, int? RequiredSkillDc, ConditionExpression? AvailabilityCondition, IReadOnlyList<EffectAction>? Effects, IReadOnlyList<string>? Tags, IReadOnlyList<ServiceMigrationDefinition>? Migrations)`

Structured definition for an SRD or custom service (spellcasting, hirelings, lodging, repairs, training, etc.).

### Properties

#### `public ConditionExpression? AvailabilityCondition { get; init; }`

#### `public int BaseCostCopper { get; init; }`

#### `public ServiceCategory Category { get; init; }`

#### `public double CooldownHours { get; init; }`

#### `public ServiceCostUnit CostUnit { get; init; }`

#### `public string? DescriptionKey { get; init; }`

#### `public double DurationHours { get; init; }`

#### `public IReadOnlyList<EffectAction>? Effects { get; init; }`

#### `public double? ItemValueCostFraction { get; init; }`

#### `public int? MaxUsesPerCharacter { get; init; }`

#### `public IReadOnlyList<ServiceMigrationDefinition>? Migrations { get; init; }`

#### `public int? MinReputationScore { get; init; }`

#### `public SettlementSize? MinSettlementSize { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public string? RequiredFactionId { get; init; }`

#### `public string? RequiredGuildRankId { get; init; }`

#### `public int? RequiredSkillDc { get; init; }`

#### `public string? RequiredSkillId { get; init; }`

#### `public int SchemaVersion { get; init; }`

#### `public double? SpellComponentCostMultiplier { get; init; }`

#### `public SpellcastingServiceDefinition? Spellcasting { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public TrainingServiceDefinition? Training { get; init; }`

## `ServiceMigrationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ServiceMigrationDefinition>`

Versioned migration record for a service definition.

### Constructors

#### `public ServiceMigrationDefinition(int FromVersion, int ToVersion, IReadOnlyDictionary<string, string>? ServiceIdRemaps)`

Versioned migration record for a service definition.

### Properties

#### `public int FromVersion { get; init; }`

#### `public IReadOnlyDictionary<string, string>? ServiceIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `SettlementSize`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Settlement scale controlling service and stock availability.

### Values

#### `Outpost = 0`

Frontier outpost or camp.

#### `Hamlet = 1`

Small hamlet.

#### `Village = 2`

Rural village.

#### `Town = 3`

Regional town.

#### `City = 4`

Major city.

#### `Metropolis = 5`

Great metropolis.

#### `Traveling = 6`

Itinerant / traveling.

## `ShopScheduleDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ShopScheduleDefinition>`

Shop hours and access gate rules.

### Constructors

#### `public ShopScheduleDefinition(bool AlwaysOpen, int OpenHour, int CloseHour, IReadOnlyList<string>? ClosedDays, ConditionExpression? AccessCondition, string? RequiredFactionId, int? MinReputationScore, string? RequiredGuildRankId, string? GreetingDialogueId, string? ClosedDialogueId)`

Shop hours and access gate rules.

### Properties

#### `public ConditionExpression? AccessCondition { get; init; }`

#### `public bool AlwaysOpen { get; init; }`

#### `public int CloseHour { get; init; }`

#### `public IReadOnlyList<string>? ClosedDays { get; init; }`

#### `public string? ClosedDialogueId { get; init; }`

#### `public string? GreetingDialogueId { get; init; }`

#### `public int? MinReputationScore { get; init; }`

#### `public int OpenHour { get; init; }`

#### `public string? RequiredFactionId { get; init; }`

#### `public string? RequiredGuildRankId { get; init; }`

## `SiteTemplate`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SiteTemplate>`

Procedural site template (dungeon, settlement, ruin, cave, etc.).

### Constructors

#### `public SiteTemplate(string Id, string Name, ProceduralSiteKind SiteKind, int MinRooms, int MaxRooms, int MinRoomSize, int MaxRoomSize, int CorridorWidth, int ElevationLayers, bool AllowLockedDoors, bool AllowSecretDoors, IReadOnlyList<string>? BiomeIds, IReadOnlyList<string>? TrapIds, IReadOnlyList<string>? LightSourceIds, IReadOnlyList<string>? HazardIds, IReadOnlyList<string>? EncounterTableIds, IReadOnlyList<string>? LootTableIds, IReadOnlyList<string>? NpcTemplateIds, IReadOnlyList<string>? MerchantIds, string? NameTableId, string? FallbackSceneId)`

Procedural site template (dungeon, settlement, ruin, cave, etc.).

### Properties

#### `public bool AllowLockedDoors { get; init; }`

#### `public bool AllowSecretDoors { get; init; }`

#### `public IReadOnlyList<string>? BiomeIds { get; init; }`

#### `public int CorridorWidth { get; init; }`

#### `public int ElevationLayers { get; init; }`

#### `public IReadOnlyList<string>? EncounterTableIds { get; init; }`

#### `public string? FallbackSceneId { get; init; }`

#### `public IReadOnlyList<string>? HazardIds { get; init; }`

#### `public string Id { get; init; }`

#### `public IReadOnlyList<string>? LightSourceIds { get; init; }`

#### `public IReadOnlyList<string>? LootTableIds { get; init; }`

#### `public int MaxRoomSize { get; init; }`

#### `public int MaxRooms { get; init; }`

#### `public IReadOnlyList<string>? MerchantIds { get; init; }`

#### `public int MinRoomSize { get; init; }`

#### `public int MinRooms { get; init; }`

#### `public string Name { get; init; }`

#### `public string? NameTableId { get; init; }`

#### `public IReadOnlyList<string>? NpcTemplateIds { get; init; }`

#### `public ProceduralSiteKind SiteKind { get; init; }`

#### `public IReadOnlyList<string>? TrapIds { get; init; }`

## `Size`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Creature size category.

### Values

#### `Tiny = 0`

Smaller than 2 feet.

#### `Small = 1`

2 to 4 feet.

#### `Medium = 2`

4 to 8 feet.

#### `Large = 3`

8 to 16 feet.

#### `Huge = 4`

16 to 32 feet.

#### `Gargantuan = 5`

32 feet or larger.

## `SpeciesDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<SpeciesDefinition>`

Species definition (Human, Elf, etc.)

### Constructors

#### `public SpeciesDefinition(string Id, string Name, string Description, IReadOnlyDictionary<Ability, int> AbilityScoreIncreases, int Speed, Size Size, IReadOnlyList<string> Languages, IReadOnlyList<TraitDefinition> Traits, IReadOnlyList<LineageDefinition>? Lineages)`

Species definition (Human, Elf, etc.)

**Parameters:**

- `Id` (`string`): Stable species id.
- `Name` (`string`): Display name.
- `Description` (`string`): Player-facing description.
- `AbilityScoreIncreases` (`IReadOnlyDictionary<Ability, int>`): Ability score increases granted by the species.
- `Speed` (`int`): Walking speed in feet.
- `Size` (`Size`): Creature size category.
- `Languages` (`IReadOnlyList<string>`): Language ids known by default.
- `Traits` (`IReadOnlyList<TraitDefinition>`): Species traits.
- `Lineages` (`IReadOnlyList<LineageDefinition>?`): Optional selectable lineages.

### Properties

#### `public IReadOnlyDictionary<Ability, int> AbilityScoreIncreases { get; init; }`

Ability score increases granted by the species.

#### `public IReadOnlyList<string> Languages { get; init; }`

Language ids known by default.

#### `public IReadOnlyList<LineageDefinition>? Lineages { get; init; }`

Optional selectable lineages.

#### `public Size Size { get; init; }`

Creature size category.

#### `public int Speed { get; init; }`

Walking speed in feet.

#### `public IReadOnlyList<TraitDefinition> Traits { get; init; }`

Species traits.

## `SpellDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<SpellDefinition>`

Spell definition

### Constructors

#### `public SpellDefinition(string Id, string Name, string Description, int Level, School School, CastingTime CastingTime, Range Range, Components Components, Duration Duration, bool Concentration, bool Ritual, IReadOnlyList<string> Classes, SpellEffect Effect, string? HigherLevels, SpellMechanics? Mechanics)`

Spell definition

**Parameters:**

- `Id` (`string`): Stable spell id.
- `Name` (`string`): Display name.
- `Description` (`string`): Rules text.
- `Level` (`int`): Spell level (0 for cantrips).
- `School` (`School`): Magic school.
- `CastingTime` (`CastingTime`): Casting time cost.
- `Range` (`Range`): Range descriptor.
- `Components` (`Components`): Required components.
- `Duration` (`Duration`): Duration descriptor.
- `Concentration` (`bool`): Whether the spell requires concentration.
- `Ritual` (`bool`): Whether the spell can be cast as a ritual.
- `Classes` (`IReadOnlyList<string>`): Class ids that can cast the spell.
- `Effect` (`SpellEffect`): Legacy primary spell effect payload.
- `HigherLevels` (`string?`): Optional upcast scaling text.
- `Mechanics` (`SpellMechanics?`): Optional structured targeting/resolution/effects mechanics.

### Properties

#### `public CastingTime CastingTime { get; init; }`

Casting time cost.

#### `public IReadOnlyList<string> Classes { get; init; }`

Class ids that can cast the spell.

#### `public Components Components { get; init; }`

Required components.

#### `public bool Concentration { get; init; }`

Whether the spell requires concentration.

#### `public Duration Duration { get; init; }`

Duration descriptor.

#### `public SpellEffect Effect { get; init; }`

Legacy primary spell effect payload.

#### `public string? HigherLevels { get; init; }`

Optional upcast scaling text.

#### `public int Level { get; init; }`

Spell level (0 for cantrips).

#### `public SpellMechanics? Mechanics { get; init; }`

Optional structured targeting/resolution/effects mechanics.

#### `public Range Range { get; init; }`

Range descriptor.

#### `public bool Ritual { get; init; }`

Whether the spell can be cast as a ritual.

#### `public School School { get; init; }`

Magic school.

## `SpellEffect`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SpellEffect>`

Legacy spell effect payload pairing a coarse effect type with typed data.

### Constructors

#### `public SpellEffect(EffectType Type, object Data)`

Legacy spell effect payload pairing a coarse effect type with typed data.

**Parameters:**

- `Type` (`EffectType`): Effect category.
- `Data` (`object`): Type-specific effect payload such as `DamageEffect`.

### Properties

#### `public object Data { get; init; }`

Type-specific effect payload such as `DamageEffect`.

#### `public EffectType Type { get; init; }`

Effect category.

## `SpellMechanics`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SpellMechanics>`

Structured mechanical definition of a spell's targeting, resolution, and effects.

### Constructors

#### `public SpellMechanics(SpellTargeting Targeting, SpellResolution Resolution, IReadOnlyList<StructuredSpellEffect> Effects, bool Unsupported, string? UnsupportedReason)`

Structured mechanical definition of a spell's targeting, resolution, and effects.

**Parameters:**

- `Targeting` (`SpellTargeting`): Targeting specification.
- `Resolution` (`SpellResolution`): Resolution specification.
- `Effects` (`IReadOnlyList<StructuredSpellEffect>`): Ordered effect entries.
- `Unsupported` (`bool`): Whether the spell uses mechanics the runtime cannot execute.
- `UnsupportedReason` (`string?`): Reason the spell is marked unsupported.

### Properties

#### `public IReadOnlyList<StructuredSpellEffect> Effects { get; init; }`

Ordered effect entries.

#### `public SpellResolution Resolution { get; init; }`

Resolution specification.

#### `public SpellTargeting Targeting { get; init; }`

Targeting specification.

#### `public bool Unsupported { get; init; }`

Whether the spell uses mechanics the runtime cannot execute.

#### `public string? UnsupportedReason { get; init; }`

Reason the spell is marked unsupported.

## `SpellResolution`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SpellResolution>`

Structured resolution rules for a spell.

### Constructors

#### `public SpellResolution(SpellResolutionKind Kind, Ability? SaveAbility, string? AttackType, bool HalfOnSuccess, string? CheckSkill)`

Structured resolution rules for a spell.

**Parameters:**

- `Kind` (`SpellResolutionKind`): Resolution mode.
- `SaveAbility` (`Ability?`): Ability used for the saving throw, when applicable.
- `AttackType` (`string?`): Attack type token (melee or ranged), when applicable.
- `HalfOnSuccess` (`bool`): Whether a successful save halves damage.
- `CheckSkill` (`string?`): Skill id used for ability-check resolution, when applicable.

### Properties

#### `public string? AttackType { get; init; }`

Attack type token (melee or ranged), when applicable.

#### `public string? CheckSkill { get; init; }`

Skill id used for ability-check resolution, when applicable.

#### `public bool HalfOnSuccess { get; init; }`

Whether a successful save halves damage.

#### `public SpellResolutionKind Kind { get; init; }`

Resolution mode.

#### `public Ability? SaveAbility { get; init; }`

Ability used for the saving throw, when applicable.

## `SpellResolutionKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Resolution mode of a spell.

### Values

#### `Automatic = 0`

Resolves without an attack roll or save.

#### `AttackRoll = 1`

Resolves with a spell attack roll.

#### `SavingThrow = 2`

Targets make a saving throw.

#### `AbilityCheck = 3`

Resolves with an ability check.

## `SpellTargetKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Target category of a spell.

### Values

#### `Self = 0`

The caster only.

#### `SingleCreature = 1`

One creature.

#### `MultipleCreatures = 2`

Multiple creatures.

#### `Area = 3`

An area of effect.

#### `Touch = 4`

A touched creature or object.

#### `Object = 5`

An unattended object.

#### `Location = 6`

A chosen point or location.

## `SpellTargeting`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SpellTargeting>`

Structured targeting specification for a spell.

### Constructors

#### `public SpellTargeting(SpellTargetKind Kind, string? Shape, int? SizeFeet, bool CanTargetSelf, string? TargetFilter, int? MaxTargets)`

Structured targeting specification for a spell.

**Parameters:**

- `Kind` (`SpellTargetKind`): Target category.
- `Shape` (`string?`): Optional area shape token (sphere, cone, cube, line, ...).
- `SizeFeet` (`int?`): Optional area size in feet.
- `CanTargetSelf` (`bool`): Whether the caster may include themselves.
- `TargetFilter` (`string?`): Optional target filter token.
- `MaxTargets` (`int?`): Optional maximum number of targets.

### Properties

#### `public bool CanTargetSelf { get; init; }`

Whether the caster may include themselves.

#### `public SpellTargetKind Kind { get; init; }`

Target category.

#### `public int? MaxTargets { get; init; }`

Optional maximum number of targets.

#### `public string? Shape { get; init; }`

Optional area shape token (sphere, cone, cube, line, ...).

#### `public int? SizeFeet { get; init; }`

Optional area size in feet.

#### `public string? TargetFilter { get; init; }`

Optional target filter token.

## `SpellcastingInfo`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SpellcastingInfo>`

Spellcasting information for a class

### Constructors

#### `public SpellcastingInfo(Ability SpellcastingAbility, bool PreparesSpells, int CantripsKnownAtLevel1, IReadOnlyDictionary<int, int> SpellsKnownByLevel, IReadOnlyDictionary<int, IReadOnlyDictionary<int, int>> SpellSlotsByLevel, IReadOnlyDictionary<int, int>? CantripsKnownByLevel, IReadOnlyDictionary<int, int>? InvocationsKnownByLevel)`

Spellcasting information for a class

**Parameters:**

- `SpellcastingAbility` (`Ability`): Ability used for spell attacks and save DCs.
- `PreparesSpells` (`bool`): Whether the class prepares spells (wizard/cleric) rather than knowing them (sorcerer).
- `CantripsKnownAtLevel1` (`int`): Number of cantrips known at class level 1.
- `SpellsKnownByLevel` (`IReadOnlyDictionary<int, int>`): Known or prepared spell count keyed by class level.
- `SpellSlotsByLevel` (`IReadOnlyDictionary<int, IReadOnlyDictionary<int, int>>`): Spell slots keyed by class level and then spell level.
- `CantripsKnownByLevel` (`IReadOnlyDictionary<int, int>?`): Optional cantrips-known progression keyed by class level.
- `InvocationsKnownByLevel` (`IReadOnlyDictionary<int, int>?`): Optional invocation quota progression keyed by class level (warlock).

### Properties

#### `public int CantripsKnownAtLevel1 { get; init; }`

Number of cantrips known at class level 1.

#### `public IReadOnlyDictionary<int, int>? CantripsKnownByLevel { get; init; }`

Optional cantrips-known progression keyed by class level.

#### `public IReadOnlyDictionary<int, int>? InvocationsKnownByLevel { get; init; }`

Optional invocation quota progression keyed by class level (warlock).

#### `public bool PreparesSpells { get; init; }`

Whether the class prepares spells (wizard/cleric) rather than knowing them (sorcerer).

#### `public IReadOnlyDictionary<int, IReadOnlyDictionary<int, int>> SpellSlotsByLevel { get; init; }`

Spell slots keyed by class level and then spell level.

#### `public Ability SpellcastingAbility { get; init; }`

Ability used for spell attacks and save DCs.

#### `public IReadOnlyDictionary<int, int> SpellsKnownByLevel { get; init; }`

Known or prepared spell count keyed by class level.

## `SpellcastingServiceDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SpellcastingServiceDefinition>`

Spellcasting-specific metadata for a service definition.

### Constructors

#### `public SpellcastingServiceDefinition(int SpellLevel, string? SpellId, SettlementSize? MinSettlementSize, bool RequiresMaterialComponents, int ConsumedComponentCostCopper, int CastingTimeMinutes)`

Spellcasting-specific metadata for a service definition.

### Properties

#### `public int CastingTimeMinutes { get; init; }`

#### `public int ConsumedComponentCostCopper { get; init; }`

#### `public SettlementSize? MinSettlementSize { get; init; }`

#### `public bool RequiresMaterialComponents { get; init; }`

#### `public string? SpellId { get; init; }`

#### `public int SpellLevel { get; init; }`

## `SpellcastingServiceTierDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SpellcastingServiceTierDefinition>`

Single spell-level entry in the SRD spellcasting service pricing/availability table.

### Constructors

#### `public SpellcastingServiceTierDefinition(int SpellLevel, int BaseCostCopper, SettlementSize MinSettlementSize, string? Notes)`

Single spell-level entry in the SRD spellcasting service pricing/availability table.

### Properties

#### `public int BaseCostCopper { get; init; }`

#### `public SettlementSize MinSettlementSize { get; init; }`

#### `public string? Notes { get; init; }`

#### `public int SpellLevel { get; init; }`

## `StockRestockBehavior`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

How a stock entry replenishes when a merchant restocks.

### Values

#### `Full = 0`

Restock fully to rolled/max quantity.

#### `Incremental = 1`

Add a fixed increment up to max quantity.

#### `None = 2`

Never restock once depleted.

#### `Chance = 3`

Restock probabilistically using RestockChance.

## `StockTableProfileDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<StockTableProfileDefinition>`

Procedural stock generation profile for a merchant.

### Constructors

#### `public StockTableProfileDefinition(string ProfileId, int MinRolls, int MaxRolls, IReadOnlyList<string>? Categories, IReadOnlyList<string>? Rarities, int? MinLevel, int? MaxLevel, int? BudgetCopper, IReadOnlyList<string>? Tags, IReadOnlyList<string>? AllowedItemIds, IReadOnlyList<string>? ExcludedItemIds, string? LootTableId)`

Procedural stock generation profile for a merchant.

### Properties

#### `public IReadOnlyList<string>? AllowedItemIds { get; init; }`

#### `public int? BudgetCopper { get; init; }`

#### `public IReadOnlyList<string>? Categories { get; init; }`

#### `public IReadOnlyList<string>? ExcludedItemIds { get; init; }`

#### `public string? LootTableId { get; init; }`

#### `public int? MaxLevel { get; init; }`

#### `public int MaxRolls { get; init; }`

#### `public int? MinLevel { get; init; }`

#### `public int MinRolls { get; init; }`

#### `public string ProfileId { get; init; }`

#### `public IReadOnlyList<string>? Rarities { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

## `StructuredSpellEffect`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<StructuredSpellEffect>`

One structured spell effect entry (damage, healing, condition, or utility).

### Constructors

#### `public StructuredSpellEffect(string Kind, string? Dice, DamageType? DamageType, string? ConditionId, string? ScalingDice, int? ScalingBaseLevel, string? Ability, string? UtilityTag, string? Notes)`

One structured spell effect entry (damage, healing, condition, or utility).

**Parameters:**

- `Kind` (`string`): Effect kind token.
- `Dice` (`string?`): Optional dice expression for the effect.
- `DamageType` (`DamageType?`): Optional damage type for damage effects.
- `ConditionId` (`string?`): Optional condition id applied by the effect.
- `ScalingDice` (`string?`): Optional per-slot upcast dice or scaling expression.
- `ScalingBaseLevel` (`int?`): Optional base spell level for scaling calculations.
- `Ability` (`string?`): Optional ability token used by the effect.
- `UtilityTag` (`string?`): Optional utility tag describing non-numeric behavior.
- `Notes` (`string?`): Optional implementation notes.

### Properties

#### `public string? Ability { get; init; }`

Optional ability token used by the effect.

#### `public string? ConditionId { get; init; }`

Optional condition id applied by the effect.

#### `public DamageType? DamageType { get; init; }`

Optional damage type for damage effects.

#### `public string? Dice { get; init; }`

Optional dice expression for the effect.

#### `public string Kind { get; init; }`

Effect kind token.

#### `public string? Notes { get; init; }`

Optional implementation notes.

#### `public int? ScalingBaseLevel { get; init; }`

Optional base spell level for scaling calculations.

#### `public string? ScalingDice { get; init; }`

Optional per-slot upcast dice or scaling expression.

#### `public string? UtilityTag { get; init; }`

Optional utility tag describing non-numeric behavior.

## `SubclassDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SubclassDefinition>`

Subclass (Martial Archetype, Arcane Tradition, etc.)

### Constructors

#### `public SubclassDefinition(string Id, string Name, string Description, int AvailableAtLevel, IReadOnlyDictionary<int, ClassLevelFeatures> LevelFeatures, IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>? ChoiceOptionSets)`

Subclass (Martial Archetype, Arcane Tradition, etc.)

**Parameters:**

- `Id` (`string`): Stable subclass id.
- `Name` (`string`): Display name.
- `Description` (`string`): Player-facing description.
- `AvailableAtLevel` (`int`): Class level at which the subclass is chosen.
- `LevelFeatures` (`IReadOnlyDictionary<int, ClassLevelFeatures>`): Subclass features keyed by class level.
- `ChoiceOptionSets` (`IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>?`): Optional named option sets used by subclass choices.

### Properties

#### `public int AvailableAtLevel { get; init; }`

Class level at which the subclass is chosen.

#### `public IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>? ChoiceOptionSets { get; init; }`

Optional named option sets used by subclass choices.

#### `public string Description { get; init; }`

Player-facing description.

#### `public string Id { get; init; }`

Stable subclass id.

#### `public IReadOnlyDictionary<int, ClassLevelFeatures> LevelFeatures { get; init; }`

Subclass features keyed by class level.

#### `public string Name { get; init; }`

Display name.

## `TerrainPaletteEntry`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<TerrainPaletteEntry>`

Terrain tile palette entry for a worldgen theme.

### Constructors

#### `public TerrainPaletteEntry(string Symbol, string TerrainType, bool Walkable, int ElevationDelta, string? LightSourceId, IReadOnlyList<string>? Tags)`

Terrain tile palette entry for a worldgen theme.

### Properties

#### `public int ElevationDelta { get; init; }`

#### `public string? LightSourceId { get; init; }`

#### `public string Symbol { get; init; }`

#### `public IReadOnlyList<string>? Tags { get; init; }`

#### `public string TerrainType { get; init; }`

#### `public bool Walkable { get; init; }`

## `TerrainRuleDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<TerrainRuleDefinition>`

Movement, sight, and concealment rules for one scene terrain token.

### Constructors

#### `public TerrainRuleDefinition(bool BlocksMovement, bool BlocksSight, bool ProvidesConcealment)`

Movement, sight, and concealment rules for one scene terrain token.

**Parameters:**

- `BlocksMovement` (`bool`): Whether creatures cannot enter the cell.
- `BlocksSight` (`bool`): Whether the cell blocks line-of-sight rays.
- `ProvidesConcealment` (`bool`): Whether a creature in the cell can use the Hide action.

### Properties

#### `public bool BlocksMovement { get; init; }`

Whether creatures cannot enter the cell.

#### `public bool BlocksSight { get; init; }`

Whether the cell blocks line-of-sight rays.

#### `public bool ProvidesConcealment { get; init; }`

Whether a creature in the cell can use the Hide action.

## `ToolProficiencyReference`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ToolProficiencyReference>`

Structured tool proficiency grant or choice reference.

### Constructors

#### `public ToolProficiencyReference(string? ToolId, string? Category, IReadOnlyList<string>? AnyCategory, int? Choose)`

Structured tool proficiency grant or choice reference.

**Parameters:**

- `ToolId` (`string?`): Specific tool item/proficiency id.
- `Category` (`string?`): Tool category when choosing from one category.
- `AnyCategory` (`IReadOnlyList<string>?`): Tool categories when choosing from any listed category.
- `Choose` (`int?`): Number of choices granted.

### Properties

#### `public IReadOnlyList<string>? AnyCategory { get; init; }`

Tool categories when choosing from any listed category.

#### `public string? Category { get; init; }`

Tool category when choosing from one category.

#### `public int? Choose { get; init; }`

Number of choices granted.

#### `public string? ToolId { get; init; }`

Specific tool item/proficiency id.

## `TrainingServiceDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<TrainingServiceDefinition>`

Training-specific metadata for a service definition.

### Constructors

#### `public TrainingServiceDefinition(TrainingType TrainingType, string TargetId, int RequiredDays, int CostPerDayCopper, string? RequiredAbilityCheckSkillId, int? AbilityCheckDc, int MinLevel, int? MaxLevel)`

Training-specific metadata for a service definition.

### Properties

#### `public int? AbilityCheckDc { get; init; }`

#### `public int CostPerDayCopper { get; init; }`

#### `public int? MaxLevel { get; init; }`

#### `public int MinLevel { get; init; }`

#### `public string? RequiredAbilityCheckSkillId { get; init; }`

#### `public int RequiredDays { get; init; }`

#### `public string TargetId { get; init; }`

#### `public TrainingType TrainingType { get; init; }`

## `TrainingType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Type of progression granted by a training service.

### Values

#### `SkillProficiency = 0`

Grants a skill proficiency.

#### `ToolProficiency = 1`

Grants a tool proficiency (item id).

#### `Language = 2`

Grants a language.

#### `WeaponProficiency = 3`

Grants a weapon proficiency.

#### `ArmorProficiency = 4`

Grants an armor proficiency.

#### `SpellFormula = 5`

Teaches a spell formula or scroll copy.

#### `Feat = 6`

Grants a feat where campaign rules allow.

#### `GuildRank = 7`

Advances or unlocks a guild rank.

#### `Custom = 8`

Custom training grant.

## `TraitDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<TraitDefinition>`

Species, lineage, or monster trait definition.

### Constructors

#### `public TraitDefinition(string Id, string Name, string Description, TraitType Type, object? Data, MonsterTraitMechanics? Mechanics)`

Species, lineage, or monster trait definition.

**Parameters:**

- `Id` (`string`): Stable trait id.
- `Name` (`string`): Display name.
- `Description` (`string`): Player-facing description.
- `Type` (`TraitType`): Trait category.
- `Data` (`object?`): Optional legacy type-specific payload.
- `Mechanics` (`MonsterTraitMechanics?`): Optional structured trait mechanics.

### Properties

#### `public object? Data { get; init; }`

Optional legacy type-specific payload.

#### `public string Description { get; init; }`

Player-facing description.

#### `public string Id { get; init; }`

Stable trait id.

#### `public MonsterTraitMechanics? Mechanics { get; init; }`

Optional structured trait mechanics.

#### `public string Name { get; init; }`

Display name.

#### `public TraitType Type { get; init; }`

Trait category.

## `TraitType`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Category of a trait definition.

### Values

#### `Passive = 0`

Always-active passive trait.

#### `Active = 1`

Activated trait.

#### `SpellLike = 2`

Innate spell-like trait.

#### `Language = 3`

Trait that grants a language choice.

#### `SkillProficiency = 4`

Trait that grants skill proficiency or expertise.

#### `ToolProficiency = 5`

Trait that grants tool proficiency.

#### `WeaponProficiency = 6`

Trait that grants weapon proficiency.

#### `ArmorProficiency = 7`

Trait that grants armor training.

## `TrapDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<TrapDefinition>`

Trap definition with trigger, detection/disarm DCs, and effects.

### Constructors

#### `public TrapDefinition(string Id, string Name, string Description, string Trigger, int PassivePerceptionDC, int DetectionDC, int DisarmDC, string DisarmSkill, IReadOnlyList<string> Effects, string ResetMode, bool Hidden)`

Trap definition with trigger, detection/disarm DCs, and effects.

**Parameters:**

- `Id` (`string`): Stable trap id.
- `Name` (`string`): Display name.
- `Description` (`string`): Rules text.
- `Trigger` (`string`): Trigger token (for example enter-cell or open-door).
- `PassivePerceptionDC` (`int`): Passive Perception DC to notice signs of the trap.
- `DetectionDC` (`int`): Active search DC to detect the trap.
- `DisarmDC` (`int`): DC to disarm the trap.
- `DisarmSkill` (`string`): Skill id used to disarm the trap.
- `Effects` (`IReadOnlyList<string>`): Structured effect tokens applied when triggered.
- `ResetMode` (`string`): Reset behavior token (none, short-rest, long-rest, manual, ...).
- `Hidden` (`bool`): Whether the trap starts hidden.

### Properties

#### `public int DetectionDC { get; init; }`

Active search DC to detect the trap.

#### `public int DisarmDC { get; init; }`

DC to disarm the trap.

#### `public string DisarmSkill { get; init; }`

Skill id used to disarm the trap.

#### `public IReadOnlyList<string> Effects { get; init; }`

Structured effect tokens applied when triggered.

#### `public bool Hidden { get; init; }`

Whether the trap starts hidden.

#### `public int PassivePerceptionDC { get; init; }`

Passive Perception DC to notice signs of the trap.

#### `public string ResetMode { get; init; }`

Reset behavior token (none, short-rest, long-rest, manual, ...).

#### `public string Trigger { get; init; }`

Trigger token (for example enter-cell or open-door).

## `TrialMode`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Trial resolution mode supported by a jurisdiction.

### Values

#### `SimplifiedFine = 0`

Immediate fine, restitution, or brief lockup without formal trial.

#### `MagistrateHearing = 1`

Summary hearing before a magistrate or captain.

#### `FormalTrial = 2`

Full structured trial weighing evidence, witnesses, and defense checks.

#### `FactionTribunal = 3`

Internal tribunal conducted by the controlling faction.

## `TrialProcedureDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<TrialProcedureDefinition>`

Trial procedure and evidence-weighing parameters for a jurisdiction.

### Constructors

#### `public TrialProcedureDefinition(TrialMode Mode, int BaseDefenseDc, string? MagistrateNpcId, string? TrialSceneId, string? TrialDialogueId, IReadOnlyList<string>? DefenseSkillIds, int EvidenceDcModifierPerPoint, bool AllowLegalAdvocate, bool AllowAppeal, int MaxDetentionHoursBeforeTrial)`

Trial procedure and evidence-weighing parameters for a jurisdiction.

### Properties

#### `public bool AllowAppeal { get; init; }`

#### `public bool AllowLegalAdvocate { get; init; }`

#### `public int BaseDefenseDc { get; init; }`

#### `public IReadOnlyList<string>? DefenseSkillIds { get; init; }`

#### `public int EvidenceDcModifierPerPoint { get; init; }`

#### `public string? MagistrateNpcId { get; init; }`

#### `public int MaxDetentionHoursBeforeTrial { get; init; }`

#### `public TrialMode Mode { get; init; }`

#### `public string? TrialDialogueId { get; init; }`

#### `public string? TrialSceneId { get; init; }`

## `VerticalConnector`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<VerticalConnector>`

Explicit 3D transition connecting two cells across elevation layers.

### Constructors

#### `public VerticalConnector(string Id, VerticalConnectorKind Kind, GridPosition From, GridPosition To, bool Bidirectional, int? ClimbDC)`

Explicit 3D transition connecting two cells across elevation layers.

**Parameters:**

- `Id` (`string`): Unique connector id within the scene.
- `Kind` (`VerticalConnectorKind`): Connector kind.
- `From` (`GridPosition`): Source 3D grid position.
- `To` (`GridPosition`): Destination 3D grid position.
- `Bidirectional` (`bool`): Whether creatures can traverse from `To` back to `From`.
- `ClimbDC` (`int?`): Optional Athletics DC when climbing.

### Properties

#### `public bool Bidirectional { get; init; }`

Whether creatures can traverse from `To` back to `From`.

#### `public int? ClimbDC { get; init; }`

Optional Athletics DC when climbing.

#### `public GridPosition From { get; init; }`

Source 3D grid position.

#### `public string Id { get; init; }`

Unique connector id within the scene.

#### `public VerticalConnectorKind Kind { get; init; }`

Connector kind.

#### `public GridPosition To { get; init; }`

Destination 3D grid position.

## `VerticalConnectorKind`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Kind of 3D vertical traversal link between elevation layers.

### Values

#### `Stairs = 0`

Stairs connecting two layers.

#### `Ramp = 1`

Sloped ramp connecting two layers.

#### `Ladder = 2`

Vertical ladder requiring climbing.

#### `Ledge = 3`

Climbable ledge or drop-off.

#### `Pit = 4`

Pit drop between layers.

#### `Chute = 5`

One-way chute or slide between layers.

## `WantedGuardResponse`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Authority behavioral response at a given wanted tier.

### Values

#### `Ignore = 0`

Authorities ignore the character.

#### `Monitor = 1`

Authorities observe and keep watch.

#### `Question = 2`

Authorities stop and question or inspect the character.

#### `FineOrArrest = 3`

Authorities demand fine payment or surrender for arrest.

#### `Subdue = 4`

Authorities prioritize nonlethal takedown and capture.

#### `AttackOnSight = 5`

Authorities attack the character on sight.

## `WantedScaleDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WantedScaleDefinition>`

Contiguous heat scale and wanted tiers for a jurisdiction.

### Constructors

#### `public WantedScaleDefinition(int MinHeat, int MaxHeat, IReadOnlyList<WantedTierDefinition> Tiers, int MaxCriminalHistory)`

Contiguous heat scale and wanted tiers for a jurisdiction.

### Properties

#### `public int MaxCriminalHistory { get; init; }`

#### `public int MaxHeat { get; init; }`

#### `public int MinHeat { get; init; }`

#### `public IReadOnlyList<WantedTierDefinition> Tiers { get; init; }`

## `WantedTierDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WantedTierDefinition>`

Named wanted tier within a jurisdiction's heat scale.

### Constructors

#### `public WantedTierDefinition(string Id, string Name, int MinHeat, int MaxHeat, WantedGuardResponse GuardResponse, string? NameKey, int PriceModifierPercent, bool VendorAccess, bool DialogueBlocked, bool PostsWarrants, string? NoticeKey)`

Named wanted tier within a jurisdiction's heat scale.

### Properties

#### `public bool DialogueBlocked { get; init; }`

#### `public WantedGuardResponse GuardResponse { get; init; }`

#### `public string Id { get; init; }`

#### `public int MaxHeat { get; init; }`

#### `public int MinHeat { get; init; }`

#### `public string Name { get; init; }`

#### `public string? NameKey { get; init; }`

#### `public string? NoticeKey { get; init; }`

#### `public bool PostsWarrants { get; init; }`

#### `public int PriceModifierPercent { get; init; }`

#### `public bool VendorAccess { get; init; }`

## `WeaponMasteryProperty`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Weapon mastery property granted by a weapon.

### Values

#### `Cleave = 0`

Cleave.

#### `Graze = 1`

Graze.

#### `Nick = 2`

Nick.

#### `Push = 3`

Push.

#### `Sap = 4`

Sap.

#### `Slow = 5`

Slow.

#### `Topple = 6`

Topple.

#### `Vex = 7`

Vex.

## `WeaponProperty`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Weapon property token.

### Values

#### `Light = 0`

Light weapon.

#### `Heavy = 1`

Heavy weapon.

#### `Finesse = 2`

Finesse weapon.

#### `Reach = 3`

Reach weapon.

#### `Thrown = 4`

Thrown weapon.

#### `TwoHanded = 5`

Two-handed weapon.

#### `Versatile = 6`

Versatile weapon.

#### `Loading = 7`

Loading weapon.

#### `Ammunition = 8`

Ammunition weapon.

#### `Special = 9`

Special weapon property.

#### `FinesseLight = 10`

Combined finesse and light property.

#### `LightThrown = 11`

Combined light and thrown property.

## `WeightedNameEntry`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WeightedNameEntry>`

Weighted text entry inside a name pool.

### Constructors

#### `public WeightedNameEntry(string Text, int Weight)`

Weighted text entry inside a name pool.

### Properties

#### `public string Text { get; init; }`

#### `public int Weight { get; init; }`

## `WeightedTerrainSymbol`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WeightedTerrainSymbol>`

Weighted terrain symbol reference within a biome.

### Constructors

#### `public WeightedTerrainSymbol(string Symbol, int Weight)`

Weighted terrain symbol reference within a biome.

### Properties

#### `public string Symbol { get; init; }`

#### `public int Weight { get; init; }`

## `WitnessReportingPolicyDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WitnessReportingPolicyDefinition>`

Witness perception, reporting delay, rumor propagation, and evidence thresholds.

### Constructors

#### `public WitnessReportingPolicyDefinition(int BasePerceptionRangeFeet, int ShoutAlarmRangeFeet, int BaseReportDelayMinutes, int RumorSpreadIntervalMinutes, int MaxRumorHops, int MinConfidenceToReport, int EvidenceWeightThreshold, int DisguiseDeceptionDc, int IntimidationSuppressDc, bool AllowAnonymousTips)`

Witness perception, reporting delay, rumor propagation, and evidence thresholds.

### Properties

#### `public bool AllowAnonymousTips { get; init; }`

#### `public int BasePerceptionRangeFeet { get; init; }`

#### `public int BaseReportDelayMinutes { get; init; }`

#### `public int DisguiseDeceptionDc { get; init; }`

#### `public int EvidenceWeightThreshold { get; init; }`

#### `public int IntimidationSuppressDc { get; init; }`

#### `public int MaxRumorHops { get; init; }`

#### `public int MinConfidenceToReport { get; init; }`

#### `public int RumorSpreadIntervalMinutes { get; init; }`

#### `public int ShoutAlarmRangeFeet { get; init; }`

## `WorldCounterDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldCounterDefinition>`

Declared integer world-state counter definition.

### Constructors

#### `public WorldCounterDefinition(string Key, int DefaultValue, string? Description, int? MinValue, int? MaxValue, WorldStateVisibility Visibility)`

Declared integer world-state counter definition.

### Properties

#### `public int DefaultValue { get; init; }`

#### `public string? Description { get; init; }`

#### `public string Key { get; init; }`

#### `public int? MaxValue { get; init; }`

#### `public int? MinValue { get; init; }`

#### `public WorldStateVisibility Visibility { get; init; }`

## `WorldDiscoveryDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldDiscoveryDefinition>`

Declared discovery marker definition.

### Constructors

#### `public WorldDiscoveryDefinition(string Id, string Name, string? Description)`

Declared discovery marker definition.

### Properties

#### `public string? Description { get; init; }`

#### `public string Id { get; init; }`

#### `public string Name { get; init; }`

## `WorldFactionDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldFactionDefinition>`

Declared faction definition for world reputation tracking.

### Constructors

#### `public WorldFactionDefinition(string Id, string Name, int DefaultReputation, string? Description, int? MinReputation, int? MaxReputation)`

Declared faction definition for world reputation tracking.

### Properties

#### `public int DefaultReputation { get; init; }`

#### `public string? Description { get; init; }`

#### `public string Id { get; init; }`

#### `public int? MaxReputation { get; init; }`

#### `public int? MinReputation { get; init; }`

#### `public string Name { get; init; }`

## `WorldFlagDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldFlagDefinition>`

Declared boolean world-state flag definition.

### Constructors

#### `public WorldFlagDefinition(string Key, bool DefaultValue, string? Description, WorldStateVisibility Visibility)`

Declared boolean world-state flag definition.

### Properties

#### `public bool DefaultValue { get; init; }`

#### `public string? Description { get; init; }`

#### `public string Key { get; init; }`

#### `public WorldStateVisibility Visibility { get; init; }`

## `WorldMode`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

World generation / authoring mode for a Campaign pack.

### Values

#### `Authored = 0`

Hand-authored scenes and world state only.

#### `Procedural = 1`

On-the-fly procedurally generated world.

#### `Hybrid = 2`

Hand-authored core scenes combined with procedural regions.

## `WorldNpcDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldNpcDefinition>`

Declared NPC definition for dialogue, attitude, and scene placement.

### Constructors

#### `public WorldNpcDefinition(string Id, string Name, NpcAttitude DefaultAttitude, string? Title, string? FactionId, string? SceneId, string? DefaultDialogueId, int? X, int? Y, int? Z)`

Declared NPC definition for dialogue, attitude, and scene placement.

### Properties

#### `public NpcAttitude DefaultAttitude { get; init; }`

#### `public string? DefaultDialogueId { get; init; }`

#### `public string? FactionId { get; init; }`

#### `public string Id { get; init; }`

#### `public string Name { get; init; }`

#### `public string? SceneId { get; init; }`

#### `public string? Title { get; init; }`

#### `public int? X { get; init; }`

#### `public int? Y { get; init; }`

#### `public int? Z { get; init; }`

## `WorldRegionDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldRegionDefinition>`

Declared region state machine definition.

### Constructors

#### `public WorldRegionDefinition(string Id, string Name, string DefaultState, IReadOnlyList<string>? AllowedStates, IReadOnlyList<string>? SceneIds)`

Declared region state machine definition.

### Properties

#### `public IReadOnlyList<string>? AllowedStates { get; init; }`

#### `public string DefaultState { get; init; }`

#### `public string Id { get; init; }`

#### `public string Name { get; init; }`

#### `public IReadOnlyList<string>? SceneIds { get; init; }`

## `WorldStateCatalogDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<WorldStateCatalogDefinition>`

Structured catalog declaring namespaced world-state keys, factions, NPCs, regions, discoveries, and migrations.

### Constructors

#### `public WorldStateCatalogDefinition(string Id, string Name, string Description, string Namespace, IReadOnlyList<WorldFlagDefinition> Flags, IReadOnlyList<WorldCounterDefinition> Counters, IReadOnlyList<WorldVariableDefinition> Variables, IReadOnlyList<WorldFactionDefinition> Factions, IReadOnlyList<WorldNpcDefinition> Npcs, IReadOnlyList<WorldRegionDefinition> Regions, int Version, IReadOnlyList<WorldDiscoveryDefinition>? Discoveries, IReadOnlyList<WorldStateMigrationDefinition>? Migrations)`

Structured catalog declaring namespaced world-state keys, factions, NPCs, regions, discoveries, and migrations.

### Properties

#### `public IReadOnlyList<WorldCounterDefinition> Counters { get; init; }`

#### `public IReadOnlyList<WorldDiscoveryDefinition>? Discoveries { get; init; }`

#### `public IReadOnlyList<WorldFactionDefinition> Factions { get; init; }`

#### `public IReadOnlyList<WorldFlagDefinition> Flags { get; init; }`

#### `public IReadOnlyList<WorldStateMigrationDefinition>? Migrations { get; init; }`

#### `public string Namespace { get; init; }`

#### `public IReadOnlyList<WorldNpcDefinition> Npcs { get; init; }`

#### `public IReadOnlyList<WorldRegionDefinition> Regions { get; init; }`

#### `public IReadOnlyList<WorldVariableDefinition> Variables { get; init; }`

#### `public int Version { get; init; }`

## `WorldStateMigrationDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldStateMigrationDefinition>`

Key migration/remapping rule for renamed world-state keys across content versions.

### Constructors

#### `public WorldStateMigrationDefinition(int FromVersion, int ToVersion, IReadOnlyDictionary<string, string> KeyRemaps)`

Key migration/remapping rule for renamed world-state keys across content versions.

### Properties

#### `public int FromVersion { get; init; }`

#### `public IReadOnlyDictionary<string, string> KeyRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

## `WorldStateVisibility`

- **Assembly:** `Engine.Core`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Visibility scope for a world-state entry or event.

### Values

#### `Public = 0`

Visible to all players in the campaign.

#### `Party = 1`

Visible to active party members.

#### `Hidden = 2`

Hidden from players; used only for server-side rules and triggers.

## `WorldVariableDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldVariableDefinition>`

Declared string/enum world-state variable definition.

### Constructors

#### `public WorldVariableDefinition(string Key, string DefaultValue, string? Description, IReadOnlyList<string>? AllowedValues, WorldStateVisibility Visibility)`

Declared string/enum world-state variable definition.

### Properties

#### `public IReadOnlyList<string>? AllowedValues { get; init; }`

#### `public string DefaultValue { get; init; }`

#### `public string? Description { get; init; }`

#### `public string Key { get; init; }`

#### `public WorldStateVisibility Visibility { get; init; }`

## `WorldgenPresetDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldgenPresetDefinition>`

Named worldgen preset offered by a procedural or hybrid campaign.

### Constructors

#### `public WorldgenPresetDefinition(string Id, string Name, string Description, string ThemeId, ulong? Seed)`

Named worldgen preset offered by a procedural or hybrid campaign.

**Parameters:**

- `Id` (`string`): Preset identifier.
- `Name` (`string`): Display name.
- `Description` (`string`): Short description.
- `ThemeId` (`string`): WorldgenThemeDefinition id.
- `Seed` (`ulong?`): Optional fixed seed; null means random seed on creation.

### Properties

#### `public string Description { get; init; }`

Short description.

#### `public string Id { get; init; }`

Preset identifier.

#### `public string Name { get; init; }`

Display name.

#### `public ulong? Seed { get; init; }`

Optional fixed seed; null means random seed on creation.

#### `public string ThemeId { get; init; }`

WorldgenThemeDefinition id.

## `WorldgenThemeDefinition`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Base type:** `ContentDefinition`
- **Implements:** `IEquatable<ContentDefinition>`, `IEquatable<WorldgenThemeDefinition>`

Top-level worldgen theme definition for ProceduralRules.

### Constructors

#### `public WorldgenThemeDefinition(string Id, string Name, string Description, int SchemaVersion, IReadOnlyList<TerrainPaletteEntry> TerrainPalette, IReadOnlyList<BiomeDefinition> Biomes, IReadOnlyList<SiteTemplate> SiteTemplates, GenerationBudget Budget, IReadOnlyList<string>? ThemeTags, string? DefaultNameTableId, string? DefaultFallbackSceneId, RegionGenerationRules? RegionRules, IReadOnlyList<GenerationTriggerRule>? Triggers, IReadOnlyList<WorldgenThemeMigration>? Migrations)`

Top-level worldgen theme definition for ProceduralRules.

### Properties

#### `public IReadOnlyList<BiomeDefinition> Biomes { get; init; }`

#### `public GenerationBudget Budget { get; init; }`

#### `public string? DefaultFallbackSceneId { get; init; }`

#### `public string? DefaultNameTableId { get; init; }`

#### `public IReadOnlyList<WorldgenThemeMigration>? Migrations { get; init; }`

#### `public RegionGenerationRules? RegionRules { get; init; }`

#### `public int SchemaVersion { get; init; }`

#### `public IReadOnlyList<SiteTemplate> SiteTemplates { get; init; }`

#### `public IReadOnlyList<TerrainPaletteEntry> TerrainPalette { get; init; }`

#### `public IReadOnlyList<string>? ThemeTags { get; init; }`

#### `public IReadOnlyList<GenerationTriggerRule>? Triggers { get; init; }`

## `WorldgenThemeMigration`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<WorldgenThemeMigration>`

Versioned migration record for worldgen themes.

### Constructors

#### `public WorldgenThemeMigration(int FromVersion, int ToVersion, string? Notes, IReadOnlyDictionary<string, string>? ThemeIdRemaps)`

Versioned migration record for worldgen themes.

### Properties

#### `public int FromVersion { get; init; }`

#### `public string? Notes { get; init; }`

#### `public IReadOnlyDictionary<string, string>? ThemeIdRemaps { get; init; }`

#### `public int ToVersion { get; init; }`

