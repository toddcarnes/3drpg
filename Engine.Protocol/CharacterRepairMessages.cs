// <copyright file="CharacterRepairMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Client request to audit and start repairing an incomplete Vault character.</summary>
[MessagePackObject]
public sealed class StartCharacterRepairRequest
{
    /// <summary>Gets or sets owning player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets Vault character id (or campaign character id when GameId is specified).</summary>
    [Key(1)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets optional active campaign game id when repairing a character in a loaded session.</summary>
    [Key(2)]
    public Guid? GameId { get; set; }
}

/// <summary>Client request submitting one missing choice during character repair.</summary>
[MessagePackObject]
public sealed class SubmitCharacterRepairChoiceRequest
{
    /// <summary>Gets or sets owning player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets Vault character id.</summary>
    [Key(1)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets missing choice key.</summary>
    [Key(2)]
    public string ChoiceKey { get; set; } = string.Empty;

    /// <summary>Gets or sets selected option ids.</summary>
    [Key(3)]
    public string[] Ids { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets optional active campaign game id when repairing a character in a loaded session.</summary>
    [Key(4)]
    public Guid? GameId { get; set; }
}

/// <summary>Server response describing either the next required repair choice or repair completion.</summary>
[MessagePackObject]
public sealed class CharacterRepairStepResponse
{
    /// <summary>Gets or sets Vault character id.</summary>
    [Key(0)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets character name.</summary>
    [Key(1)]
    public string CharacterName { get; set; } = string.Empty;

    /// <summary>Gets or sets whether repair is complete and saved.</summary>
    [Key(2)]
    public bool IsComplete { get; set; }

    /// <summary>Gets or sets summaries of deterministic grants automatically restored.</summary>
    [Key(3)]
    public string[] AutoAppliedSummaries { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets current choice key when not yet complete.</summary>
    [Key(4)]
    public string? ChoiceKey { get; set; }

    /// <summary>Gets or sets current choice title.</summary>
    [Key(5)]
    public string? ChoiceTitle { get; set; }

    /// <summary>Gets or sets current choice kind.</summary>
    [Key(6)]
    public string? ChoiceKind { get; set; }

    /// <summary>Gets or sets client-facing prompt text.</summary>
    [Key(7)]
    public string? Prompt { get; set; }

    /// <summary>Gets or sets minimum selections required.</summary>
    [Key(8)]
    public int MinSelections { get; set; }

    /// <summary>Gets or sets maximum selections allowed.</summary>
    [Key(9)]
    public int MaxSelections { get; set; }

    /// <summary>Gets or sets remaining missing choice count including the current one.</summary>
    [Key(10)]
    public int RemainingChoices { get; set; }

    /// <summary>Gets or sets selectable options for the current missing choice.</summary>
    [Key(11)]
    public CreationOptionMessage[] Options { get; set; } = Array.Empty<CreationOptionMessage>();
}
