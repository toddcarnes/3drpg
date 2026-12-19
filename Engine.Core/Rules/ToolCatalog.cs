// <copyright file="ToolCatalog.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

/// <summary>
/// Stable tool category identifiers shared by item content, proficiency references, and validation.
/// </summary>
public static class ToolCategories
{
    /// <summary>Artisan's Tools category.</summary>
    public const string ArtisansTools = "ArtisansTools";

    /// <summary>Musical Instrument category.</summary>
    public const string MusicalInstrument = "MusicalInstrument";

    /// <summary>Gaming Set category.</summary>
    public const string GamingSet = "GamingSet";

    /// <summary>Other tools and kits category.</summary>
    public const string Tools = "Tools";

    /// <summary>Gets all valid tool category identifiers.</summary>
    public static IReadOnlySet<string> All { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        ArtisansTools,
        MusicalInstrument,
        GamingSet,
        Tools,
    };

    /// <summary>
    /// Checks whether a category identifier is a known tool category.
    /// </summary>
    /// <param name="category">Category identifier to check.</param>
    /// <returns>True when the category is valid.</returns>
    public static bool IsValid(string? category)
        => category is not null && All.Contains(category);
}
