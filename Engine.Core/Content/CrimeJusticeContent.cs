// <copyright file="CrimeJusticeContent.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

/// <summary>Category of a data-driven crime definition.</summary>
public enum CrimeCategory
{
    /// <summary>Unauthorized taking of owned property.</summary>
    Theft,

    /// <summary>Stealing from a creature's person.</summary>
    Pickpocket,

    /// <summary>Breaking and entering a secured structure or container.</summary>
    Burglary,

    /// <summary>Unauthorized presence in a restricted or private zone.</summary>
    Trespass,

    /// <summary>Unlawful nonlethal or harmful physical attack.</summary>
    Assault,

    /// <summary>Lethal-intent attack that fails to kill the victim.</summary>
    AttemptedMurder,

    /// <summary>Unlawful killing of a protected creature.</summary>
    Murder,

    /// <summary>Intentional destruction or defacement of property.</summary>
    Vandalism,

    /// <summary>Clandestine transport or trade of banned or untaxed goods.</summary>
    Smuggling,

    /// <summary>Possession of illegal or restricted items.</summary>
    Contraband,

    /// <summary>Deceptive financial or contractual misconduct.</summary>
    Fraud,

    /// <summary>Posing as an authority figure or another identity.</summary>
    Impersonation,

    /// <summary>Unlawful hunting or harvesting in protected lands.</summary>
    Poaching,

    /// <summary>Public disorder, brawling, or alarm-raising misconduct.</summary>
    DisturbingPeace,

    /// <summary>Offering illicit payment to subvert an official.</summary>
    Bribery,

    /// <summary>Escaping lawful detention or prison.</summary>
    Jailbreak,

    /// <summary>Assisting a prisoner in escaping lawful custody.</summary>
    AidingEscape,

    /// <summary>Fleeing or fighting lawful detention.</summary>
    ResistingArrest,

    /// <summary>Planting evidence or fabricating a criminal charge.</summary>
    FalseAccusation,

    /// <summary>Custom mod-defined crime category.</summary>
    Custom,
}

/// <summary>Severity tier of a crime.</summary>
public enum CrimeSeverity
{
    /// <summary>Minor violation typically resolved by warning or small fine.</summary>
    Infraction,

    /// <summary>Moderate offense carrying fines, restitution, or short detention.</summary>
    Misdemeanor,

    /// <summary>Serious offense carrying high bounty, jail time, or formal trial.</summary>
    Felony,

    /// <summary>Gravest offense carrying extreme bounty, exile, or capital sentencing.</summary>
    Capital,
}

/// <summary>Priority with which witnesses and guards report a crime.</summary>
public enum CrimeReportingPriority
{
    /// <summary>Reported casually or only when convenient.</summary>
    Low,

    /// <summary>Reported to the nearest authority within normal delay.</summary>
    Normal,

    /// <summary>Actively reported with urgency and shout alarms.</summary>
    High,

    /// <summary>Immediate alarm and emergency backup escalation.</summary>
    Emergency,
}

/// <summary>Victim or ownership scope to which a crime applies.</summary>
public enum CrimeVictimScope
{
    /// <summary>Applies regardless of victim classification.</summary>
    Any,

    /// <summary>Applies to citizens and residents.</summary>
    Citizen,

    /// <summary>Applies specifically to guards, magistrates, or officials.</summary>
    Authority,

    /// <summary>Applies to members of the controlling faction.</summary>
    FactionMember,

    /// <summary>Applies to the legal owner of an item or container.</summary>
    PropertyOwner,

    /// <summary>Applies to civic or public property.</summary>
    PublicProperty,

    /// <summary>Applies inside a designated restricted zone.</summary>
    RestrictedZone,
}

/// <summary>Legal or mitigating justification kind for an apparent offense.</summary>
public enum CrimeJustificationKind
{
    /// <summary>Acted in defense against an unlawful attack.</summary>
    SelfDefense,

    /// <summary>Acted to protect another threatened creature.</summary>
    DefenseOfOthers,

    /// <summary>Acted under lawful warrant, rank, or deputized authority.</summary>
    LawfulAuthority,

    /// <summary>Acted with the property owner's explicit consent.</summary>
    OwnerConsent,

    /// <summary>Unintended or accidental harm without criminal intent.</summary>
    Accidental,

    /// <summary>Compelled by charm, domination, or magical coercion.</summary>
    MindControl,

    /// <summary>Custom mod-defined justification.</summary>
    Custom,
}

/// <summary>Geographic or political scope of a legal jurisdiction.</summary>
public enum JurisdictionScope
{
    /// <summary>Small village or hamlet.</summary>
    Settlement,

    /// <summary>Chartered town.</summary>
    Town,

    /// <summary>Major walled city or metropolis.</summary>
    City,

    /// <summary>Broader frontier or provincial region.</summary>
    Region,

    /// <summary>Territory governed directly by a faction or guild.</summary>
    FactionTerritory,

    /// <summary>Military garrison, fort, or watchtower outpost.</summary>
    Outpost,

    /// <summary>Custom mod-defined jurisdiction scope.</summary>
    Custom,
}

/// <summary>Authority behavioral response at a given wanted tier.</summary>
public enum WantedGuardResponse
{
    /// <summary>Authorities ignore the character.</summary>
    Ignore,

    /// <summary>Authorities observe and keep watch.</summary>
    Monitor,

    /// <summary>Authorities stop and question or inspect the character.</summary>
    Question,

    /// <summary>Authorities demand fine payment or surrender for arrest.</summary>
    FineOrArrest,

    /// <summary>Authorities prioritize nonlethal takedown and capture.</summary>
    Subdue,

    /// <summary>Authorities attack the character on sight.</summary>
    AttackOnSight,
}

/// <summary>Enforcement status of a crime within a jurisdiction's legal code.</summary>
public enum LawEnforcementStatus
{
    /// <summary>Act is illegal and prosecuted under normal penalties.</summary>
    Illegal,

    /// <summary>Act is illegal unless a permit or exception condition is met.</summary>
    Restricted,

    /// <summary>Act is permitted and not prosecuted in this jurisdiction.</summary>
    Permitted,

    /// <summary>Act is treated as a capital offense in this jurisdiction.</summary>
    CapitalOffense,
}

/// <summary>Contraband legality classification for items or tags.</summary>
public enum ContrabandLegality
{
    /// <summary>Possession is unconditionally banned.</summary>
    Banned,

    /// <summary>Possession requires satisfying the permit condition.</summary>
    PermitRequired,

    /// <summary>Possession is legal when taxed/declared, illegal if smuggled.</summary>
    Taxed,

    /// <summary>Flagged only when bearing a stolen ownership marker.</summary>
    StolenOnly,
}

/// <summary>Access rule for a property or trespass zone.</summary>
public enum PropertyAccessMode
{
    /// <summary>Open to the public.</summary>
    Public,

    /// <summary>Open during permitted hours, restricted otherwise.</summary>
    RestrictedHours,

    /// <summary>Restricted to owners or those meeting access conditions.</summary>
    Private,

    /// <summary>Strictly guarded secure zone.</summary>
    HighSecurity,
}

/// <summary>Functional role of an authority or guard template.</summary>
public enum AuthorityRole
{
    /// <summary>Roving street or road patrol guard.</summary>
    PatrolGuard,

    /// <summary>Gate or checkpoint inspector.</summary>
    CheckpointSentry,

    /// <summary>Crime-scene and evidence investigator.</summary>
    Investigator,

    /// <summary>Jail or prison warden.</summary>
    Warden,

    /// <summary>Commanding watch captain.</summary>
    Captain,

    /// <summary>Presiding judge or magistrate.</summary>
    Magistrate,

    /// <summary>Licensed bounty hunter pursuing wanted fugitives.</summary>
    BountyHunter,
}

/// <summary>Trial resolution mode supported by a jurisdiction.</summary>
public enum TrialMode
{
    /// <summary>Immediate fine, restitution, or brief lockup without formal trial.</summary>
    SimplifiedFine,

    /// <summary>Summary hearing before a magistrate or captain.</summary>
    MagistrateHearing,

    /// <summary>Full structured trial weighing evidence, witnesses, and defense checks.</summary>
    FormalTrial,

    /// <summary>Internal tribunal conducted by the controlling faction.</summary>
    FactionTribunal,
}

/// <summary>How a quest hooks into a jurisdiction's justice system.</summary>
public enum JurisdictionQuestHookKind
{
    /// <summary>Bounty contract issued by the jurisdiction.</summary>
    BountyContract,

    /// <summary>Amnesty task to clear active heat or wanted status.</summary>
    Amnesty,

    /// <summary>Formal pardon quest.</summary>
    Pardon,

    /// <summary>Jailbreak or prisoner rescue quest.</summary>
    Jailbreak,

    /// <summary>Investigation or false-accusation clearing quest.</summary>
    Investigation,
}

/// <summary>Aggravating factor that escalates a crime's bounty, heat, or severity.</summary>
public sealed record CrimeAggravatorDefinition(
    string Id,
    string Name,
    string Description,
    ConditionExpression? Condition = null,
    double BountyMultiplier = 1.0,
    int HeatBonus = 0,
    int SeveritySteps = 0);

/// <summary>Justification or mitigating factor for an apparent crime.</summary>
public sealed record CrimeJustificationDefinition(
    string Id,
    string Name,
    string Description,
    CrimeJustificationKind Kind,
    ConditionExpression? Condition = null,
    bool NegatesCrime = false,
    int SeverityReductionSteps = 0,
    double BountyMultiplier = 1.0);

/// <summary>Repeat-offender escalation rules for a crime.</summary>
public sealed record CrimeRepeatPolicyDefinition(
    int LookbackDays,
    int MaxStacks,
    int BountyEscalationPercentPerStack,
    int HeatBonusPerStack = 0,
    int? SeverityEscalationAfterStacks = null);

/// <summary>Default sentencing and penalty parameters for a crime.</summary>
public sealed record CrimePenaltyDefinition(
    int FineCopper,
    int JailHours,
    double RestitutionMultiplier = 1.0,
    int CommunityServiceHours = 0,
    bool ConfiscateStolenItems = true,
    bool ConfiscateContraband = true,
    int ExileDays = 0,
    int ReputationPenalty = 0,
    IReadOnlyList<EffectAction>? OnConvictionEffects = null);

/// <summary>Dialogue, quest, and localization notice hooks for a crime.</summary>
public sealed record CrimeStoryHooksDefinition(
    string? DialogueId = null,
    string? QuestId = null,
    string? NoticeKey = null);

/// <summary>Save migration record for renamed crime identifiers.</summary>
public sealed record CrimeMigrationDefinition(
    int FromVersion,
    int ToVersion,
    IReadOnlyDictionary<string, string>? CrimeIdRemaps = null);

/// <summary>Complete structured definition of a crime.</summary>
public sealed record CrimeDefinition(
    string Id,
    string Name,
    string Description,
    CrimeCategory Category,
    CrimeSeverity Severity,
    int BaseBountyCopper,
    int BaseHeat,
    CrimeReportingPriority ReportingPriority,
    CrimeVictimScope VictimScope,
    CrimePenaltyDefinition DefaultPenalties,
    string? NameKey = null,
    string? DescriptionKey = null,
    int BaseReputationPenalty = 0,
    int BaseJailHours = 0,
    bool RequiresWitness = true,
    int MinWitnessCount = 1,
    int MinEvidenceWeight = 1,
    bool CanBeDiscoveredLater = true,
    string? NonlethalAlternativeCrimeId = null,
    IReadOnlyList<CrimeAggravatorDefinition>? Aggravators = null,
    IReadOnlyList<CrimeJustificationDefinition>? Justifications = null,
    CrimeRepeatPolicyDefinition? RepeatOffense = null,
    CrimeStoryHooksDefinition? Hooks = null,
    IReadOnlyList<string>? Tags = null,
    int Version = 1,
    IReadOnlyList<CrimeMigrationDefinition>? Migrations = null) : ContentDefinition(Id, Name, Description);

/// <summary>Named wanted tier within a jurisdiction's heat scale.</summary>
public sealed record WantedTierDefinition(
    string Id,
    string Name,
    int MinHeat,
    int MaxHeat,
    WantedGuardResponse GuardResponse,
    string? NameKey = null,
    int PriceModifierPercent = 0,
    bool VendorAccess = true,
    bool DialogueBlocked = false,
    bool PostsWarrants = false,
    string? NoticeKey = null);

/// <summary>Contiguous heat scale and wanted tiers for a jurisdiction.</summary>
public sealed record WantedScaleDefinition(
    int MinHeat,
    int MaxHeat,
    IReadOnlyList<WantedTierDefinition> Tiers,
    int MaxCriminalHistory = 100);

/// <summary>Heat, bounty, witness memory, and cold-case decay/forgiveness policy.</summary>
public sealed record CrimeDecayPolicyDefinition(
    int HeatDecayPerDay,
    double OutOfRegionDecayMultiplier,
    int BountyDecayPerDayCopper,
    int WitnessMemoryFadeDays,
    int ColdCaseDays,
    int MinDaysBeforeDecay = 1,
    bool ClearOnSentenceServed = true,
    bool ClearOnFinePaid = true,
    bool AllowBribeClearance = false,
    double BribeMultiplier = 1.5);

/// <summary>Per-jurisdiction legal code entry binding a crime definition to local rules.</summary>
public sealed record JurisdictionLawEntryDefinition(
    string CrimeId,
    LawEnforcementStatus LegalStatus,
    int? BountyOverrideCopper = null,
    int? HeatOverride = null,
    int? JailHoursOverride = null,
    bool AllowBail = true,
    double BailMultiplier = 1.5,
    bool RequiresTrial = false,
    ConditionExpression? Condition = null);

/// <summary>Contraband and stolen-item inspection rule within a jurisdiction.</summary>
public sealed record ContrabandRuleDefinition(
    string Id,
    string Name,
    ContrabandLegality Legality,
    string CrimeId,
    IReadOnlyList<string>? ItemIds = null,
    IReadOnlyList<string>? ItemTags = null,
    ConditionExpression? PermitCondition = null,
    int FenceMarkupPercent = 0,
    bool ConfiscateOnInspection = true);

/// <summary>Trespass and property ownership zone within a scene.</summary>
public sealed record PropertyZoneDefinition(
    string Id,
    string Name,
    string SceneId,
    PropertyAccessMode AccessMode,
    string TrespassCrimeId,
    string? OwnerFactionId = null,
    string? OwnerNpcId = null,
    string? TheftCrimeId = null,
    ConditionExpression? AccessCondition = null);

/// <summary>Witness perception, reporting delay, rumor propagation, and evidence thresholds.</summary>
public sealed record WitnessReportingPolicyDefinition(
    int BasePerceptionRangeFeet,
    int ShoutAlarmRangeFeet,
    int BaseReportDelayMinutes,
    int RumorSpreadIntervalMinutes,
    int MaxRumorHops,
    int MinConfidenceToReport,
    int EvidenceWeightThreshold,
    int DisguiseDeceptionDc = 13,
    int IntimidationSuppressDc = 13,
    bool AllowAnonymousTips = true);

/// <summary>Guard, patrol, investigator, or magistrate authority template.</summary>
public sealed record AuthorityGuardTemplateDefinition(
    string Id,
    string Name,
    AuthorityRole Role,
    IReadOnlyList<string>? NpcIds = null,
    string? MonsterTemplateId = null,
    IReadOnlyList<string>? ScheduleTags = null,
    IReadOnlyList<string>? PatrolSceneIds = null,
    bool PreferNonlethalCapture = true,
    bool Corruptible = false,
    string? BribeSkillId = null,
    int BribeDc = 15,
    int AlertEscalationMinutes = 10,
    int BackupCount = 2,
    string? ConfrontationDialogueId = null);

/// <summary>Jail or prison facility definition for a jurisdiction.</summary>
public sealed record PrisonFacilityDefinition(
    string Id,
    string Name,
    string SceneId,
    int Capacity,
    int SecurityLevel,
    string? WardenNpcId = null,
    int EscapeLockDc = 15,
    int EscapeStealthDc = 14,
    bool ConfiscatesInventory = true,
    string? EvidenceContainerTag = null,
    bool AllowBail = true,
    bool AllowPartyVisit = true,
    string? JailbreakCrimeId = null);

/// <summary>Trial procedure and evidence-weighing parameters for a jurisdiction.</summary>
public sealed record TrialProcedureDefinition(
    TrialMode Mode,
    int BaseDefenseDc,
    string? MagistrateNpcId = null,
    string? TrialSceneId = null,
    string? TrialDialogueId = null,
    IReadOnlyList<string>? DefenseSkillIds = null,
    int EvidenceDcModifierPerPoint = 2,
    bool AllowLegalAdvocate = true,
    bool AllowAppeal = true,
    int MaxDetentionHoursBeforeTrial = 24);

/// <summary>Inter-jurisdiction record-sharing and extradition agreement.</summary>
public sealed record JurisdictionAgreementDefinition(
    string TargetJurisdictionId,
    bool SharesWantedRecords,
    bool ExtraditionEnabled,
    CrimeSeverity MinSeverityForExtradition = CrimeSeverity.Felony,
    int SyncDelayHours = 24,
    ConditionExpression? Condition = null);

/// <summary>Quest hook tied to a jurisdiction's justice system.</summary>
public sealed record JurisdictionQuestHookDefinition(
    string QuestId,
    JurisdictionQuestHookKind HookKind,
    string? MinWantedTierId = null);

/// <summary>Save migration record for renamed jurisdiction, wanted tier, or crime identifiers.</summary>
public sealed record JurisdictionMigrationDefinition(
    int FromVersion,
    int ToVersion,
    IReadOnlyDictionary<string, string>? JurisdictionIdRemaps = null,
    IReadOnlyDictionary<string, string>? WantedTierIdRemaps = null,
    IReadOnlyDictionary<string, string>? CrimeIdRemaps = null);

/// <summary>Complete structured definition of a legal jurisdiction, authority network, and legal code.</summary>
public sealed record JurisdictionDefinition(
    string Id,
    string Name,
    string Description,
    JurisdictionScope Scope,
    string ControllingFactionId,
    WantedScaleDefinition WantedScale,
    CrimeDecayPolicyDefinition DecayPolicy,
    IReadOnlyList<JurisdictionLawEntryDefinition> LegalCode,
    WitnessReportingPolicyDefinition WitnessRules,
    TrialProcedureDefinition TrialProcedure,
    string? NameKey = null,
    string? DescriptionKey = null,
    IReadOnlyList<string>? RegionIds = null,
    IReadOnlyList<string>? SceneIds = null,
    IReadOnlyList<ContrabandRuleDefinition>? ContrabandRules = null,
    IReadOnlyList<PropertyZoneDefinition>? PropertyZones = null,
    IReadOnlyList<AuthorityGuardTemplateDefinition>? Authorities = null,
    IReadOnlyList<PrisonFacilityDefinition>? Prisons = null,
    IReadOnlyList<JurisdictionAgreementDefinition>? InterJurisdictionAgreements = null,
    IReadOnlyList<JurisdictionQuestHookDefinition>? QuestHooks = null,
    IReadOnlyList<string>? Tags = null,
    int Version = 1,
    IReadOnlyList<JurisdictionMigrationDefinition>? Migrations = null) : ContentDefinition(Id, Name, Description);