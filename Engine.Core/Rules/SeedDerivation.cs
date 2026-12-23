// <copyright file="SeedDerivation.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Pure, platform-independent hierarchical child-seed derivation for procedural world generation.
/// </summary>
public static class SeedDerivation
{
    private const string DerivationVersion = "v1";

    /// <summary>
    /// Derives a deterministic 64-bit child seed from a world seed, canonical scope key, and attempt counter
    /// using SHA-256 over UTF-8 <c>"v1|{worldSeed}|{scopeKey}|{attempt}"</c> truncated to little-endian <see cref="ulong"/>.
    /// </summary>
    /// <param name="worldSeed">Master world seed.</param>
    /// <param name="scopeKey">Canonical slash-delimited scope key.</param>
    /// <param name="attempt">Non-negative generation attempt counter.</param>
    /// <returns>Deterministic 64-bit child seed.</returns>
    public static ulong DeriveSeed(ulong worldSeed, string scopeKey, int attempt = 0)
    {
        if (string.IsNullOrWhiteSpace(scopeKey))
        {
            throw new ArgumentException("Scope key cannot be null or whitespace.", nameof(scopeKey));
        }

        if (attempt < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(attempt), "Attempt counter cannot be negative.");
        }

        var normalizedScope = scopeKey.Trim();
        var payload = string.Create(
            CultureInfo.InvariantCulture,
            $"{DerivationVersion}|{worldSeed}|{normalizedScope}|{attempt}");
        var bytes = Encoding.UTF8.GetBytes(payload);
        var hash = SHA256.HashData(bytes);
        return BinaryPrimitives.ReadUInt64LittleEndian(hash.AsSpan(0, sizeof(ulong)));
    }

    /// <summary>
    /// Derives an independent, order-invariant <see cref="RngState"/> stream for the given scope and attempt.
    /// </summary>
    /// <param name="worldSeed">Master world seed.</param>
    /// <param name="scopeKey">Canonical slash-delimited scope key.</param>
    /// <param name="attempt">Non-negative generation attempt counter.</param>
    /// <returns>Fresh deterministic <see cref="RngState"/> with counter 0.</returns>
    public static RngState DeriveRng(ulong worldSeed, string scopeKey, int attempt = 0)
    {
        return RngState.Create(DeriveSeed(worldSeed, scopeKey, attempt));
    }

    /// <summary>Gets the canonical scope key for overland world generation.</summary>
    /// <returns>Canonical overland scope key.</returns>
    public static string OverlandScope() => "world/overland";

    /// <summary>Gets the canonical scope key for an overland chunk at (<paramref name="chunkX"/>, <paramref name="chunkY"/>).</summary>
    /// <param name="chunkX">Chunk X coordinate.</param>
    /// <param name="chunkY">Chunk Y coordinate.</param>
    /// <returns>Canonical chunk scope key.</returns>
    public static string ChunkScope(int chunkX, int chunkY) =>
        string.Create(CultureInfo.InvariantCulture, $"chunk/{chunkX},{chunkY}");

    /// <summary>Gets the canonical scope key for a site subsystem (e.g. layout, encounters, npcs, loot).</summary>
    /// <param name="siteId">Stable site identifier.</param>
    /// <param name="subsystem">Subsystem name (e.g. "layout", "encounters", "npcs", "loot").</param>
    /// <returns>Canonical site subsystem scope key.</returns>
    public static string SiteScope(string siteId, string subsystem)
    {
        if (string.IsNullOrWhiteSpace(siteId))
        {
            throw new ArgumentException("Site id cannot be null or whitespace.", nameof(siteId));
        }

        if (string.IsNullOrWhiteSpace(subsystem))
        {
            throw new ArgumentException("Subsystem cannot be null or whitespace.", nameof(subsystem));
        }

        return $"site/{siteId.Trim()}/{subsystem.Trim()}";
    }

    /// <summary>Gets the canonical scope key for a generated quest.</summary>
    /// <param name="questId">Stable quest identifier.</param>
    /// <returns>Canonical quest scope key.</returns>
    public static string QuestScope(string questId)
    {
        if (string.IsNullOrWhiteSpace(questId))
        {
            throw new ArgumentException("Quest id cannot be null or whitespace.", nameof(questId));
        }

        return $"quest/{questId.Trim()}";
    }
}
