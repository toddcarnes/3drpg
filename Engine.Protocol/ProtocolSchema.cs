// <copyright file="ProtocolSchema.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MessagePack;

/// <summary>One named value in an external wire-enum contract carried in protocol int fields.</summary>
/// <param name="Name">Enum member name.</param>
/// <param name="Value">Wire integer value.</param>
public sealed record ProtocolEnumValue(string Name, long Value);

/// <summary>Canonical wire-enum contract for an enum that is not declared in Engine.Protocol but is carried in protocol int fields.</summary>
public sealed class ProtocolEnumContract
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProtocolEnumContract"/> class.
    /// </summary>
    /// <param name="name">Contract/enum name used in the protocol guide and schema manifest.</param>
    /// <param name="values">Member names and integer wire values.</param>
    public ProtocolEnumContract(string name, IEnumerable<ProtocolEnumValue> values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(values);
        this.Name = name;
        this.Values = values.ToArray();
    }

    /// <summary>Gets contract/enum name.</summary>
    public string Name { get; }

    /// <summary>Gets member names and integer wire values.</summary>
    public IReadOnlyList<ProtocolEnumValue> Values { get; }
}

/// <summary>
/// Deterministic protocol-contract schema metadata. The schema fingerprint covers every protocol DTO key/type layout,
/// Engine.Protocol enum wire values, and canonical wire-enum contracts for enum-like int fields.
/// </summary>
public static class ProtocolSchema
{
    /// <summary>Schema manifest format identifier.</summary>
    public const string ManifestFormat = "3drpg.protocol-schema/1";

    private static readonly Lazy<string> DefaultManifest = new(BuildDefaultManifest);
    private static readonly Lazy<string> DefaultFingerprint = new(() => HashManifest(DefaultManifest.Value));

    /// <summary>Gets the canonical manifest for the current Engine.Protocol assembly.</summary>
    public static string Manifest => DefaultManifest.Value;

    /// <summary>Gets the deterministic lowercase-hex SHA-256 schema fingerprint for the current Engine.Protocol assembly.</summary>
    public static string Fingerprint => DefaultFingerprint.Value;

    /// <summary>Gets the canonical external wire-enum contracts carried in protocol int fields.</summary>
    public static IReadOnlyList<ProtocolEnumContract> WireEnumContracts { get; } = ProtocolWireEnums.Contracts;

    /// <summary>
    /// Builds the canonical schema manifest for the current Engine.Protocol assembly.
    /// </summary>
    /// <returns>Canonical manifest text with LF line endings.</returns>
    public static string BuildManifest()
        => BuildManifest(GetDefaultDtoTypes(), GetProtocolEnumTypes(), WireEnumContracts);

    /// <summary>
    /// Builds a canonical schema manifest for explicit protocol types and wire-enum contracts.
    /// </summary>
    /// <param name="dtoTypes">MessagePack DTO types to include.</param>
    /// <param name="enumTypes">Protocol-declared enum types to include.</param>
    /// <param name="wireEnumContracts">External wire-enum contracts; null uses the built-in contracts.</param>
    /// <returns>Canonical manifest text with LF line endings.</returns>
    public static string BuildManifest(
        IEnumerable<Type> dtoTypes,
        IEnumerable<Type> enumTypes,
        IEnumerable<ProtocolEnumContract>? wireEnumContracts = null)
    {
        ArgumentNullException.ThrowIfNull(dtoTypes);
        ArgumentNullException.ThrowIfNull(enumTypes);
        var contracts = (wireEnumContracts ?? WireEnumContracts).ToArray();
        var builder = new StringBuilder();
        builder.Append(ManifestFormat).Append('\n');

        foreach (var dto in dtoTypes.Distinct().OrderBy(t => t.FullName ?? t.Name, StringComparer.Ordinal))
        {
            AppendDto(builder, dto);
        }

        foreach (var enumType in enumTypes.Distinct().OrderBy(t => t.FullName ?? t.Name, StringComparer.Ordinal))
        {
            AppendEnum(builder, enumType);
        }

        foreach (var contract in contracts.OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            builder.Append("wire-enum ").Append(contract.Name).Append('\n');
            foreach (var value in contract.Values.OrderBy(v => v.Value).ThenBy(v => v.Name, StringComparer.Ordinal))
            {
                builder.Append("value ")
                    .Append(value.Value.ToString(CultureInfo.InvariantCulture))
                    .Append(' ')
                    .Append(value.Name)
                    .Append('\n');
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Computes the lowercase-hex SHA-256 fingerprint of a canonical manifest.
    /// </summary>
    /// <param name="manifest">Canonical manifest text.</param>
    /// <returns>Lowercase-hex SHA-256 digest.</returns>
    public static string HashManifest(string manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(manifest));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Computes a deterministic lowercase-hex SHA-256 schema fingerprint for explicit protocol types and wire-enum contracts.
    /// </summary>
    /// <param name="dtoTypes">MessagePack DTO types to include.</param>
    /// <param name="enumTypes">Protocol-declared enum types to include.</param>
    /// <param name="wireEnumContracts">External wire-enum contracts; null uses the built-in contracts.</param>
    /// <returns>Lowercase-hex SHA-256 digest.</returns>
    public static string ComputeFingerprint(
        IEnumerable<Type> dtoTypes,
        IEnumerable<Type> enumTypes,
        IEnumerable<ProtocolEnumContract>? wireEnumContracts = null)
        => HashManifest(BuildManifest(dtoTypes, enumTypes, wireEnumContracts));

    private static string BuildDefaultManifest()
        => BuildManifest(GetDefaultDtoTypes(), GetProtocolEnumTypes(), WireEnumContracts);

    private static IReadOnlyList<Type> GetDefaultDtoTypes()
        => typeof(ProtocolSchema).Assembly
            .GetTypes()
            .Where(t => t.GetCustomAttribute<MessagePackObjectAttribute>() is not null)
            .ToArray();

    private static IReadOnlyList<Type> GetProtocolEnumTypes()
        => typeof(ProtocolSchema).Assembly
            .GetTypes()
            .Where(t => t.IsEnum && t.IsPublic)
            .ToArray();

    private static void AppendDto(StringBuilder builder, Type type)
    {
        builder.Append("dto ").Append(FormatTypeName(type)).Append('\n');
        var members = new List<(string Key, string Kind, string Name, string MemberType)>();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        foreach (var property in type.GetProperties(flags))
        {
            var key = property.GetCustomAttribute<KeyAttribute>();
            if (key is not null)
            {
                members.Add((FormatKey(key), "property", property.Name, FormatTypeName(property.PropertyType)));
            }
        }

        foreach (var field in type.GetFields(flags))
        {
            var key = field.GetCustomAttribute<KeyAttribute>();
            if (key is not null)
            {
                members.Add((FormatKey(key), "field", field.Name, FormatTypeName(field.FieldType)));
            }
        }

        foreach (var member in members.OrderBy(m => m.Key, StringComparer.Ordinal).ThenBy(m => m.Name, StringComparer.Ordinal))
        {
            builder.Append("key ")
                .Append(member.Key)
                .Append(' ')
                .Append(member.Kind)
                .Append(' ')
                .Append(member.Name)
                .Append(' ')
                .Append(member.MemberType)
                .Append('\n');
        }
    }

    private static void AppendEnum(StringBuilder builder, Type type)
    {
        if (!type.IsEnum)
        {
            throw new ArgumentException($"Type '{type.FullName}' is not an enum.", nameof(type));
        }

        builder.Append("enum ")
            .Append(FormatTypeName(type))
            .Append(" : ")
            .Append(FormatTypeName(Enum.GetUnderlyingType(type)))
            .Append('\n');
        var values = new List<(string Name, long Value)>();
        foreach (var name in Enum.GetNames(type))
        {
            var raw = Enum.Parse(type, name, ignoreCase: false);
            values.Add((name, Convert.ToInt64(raw, CultureInfo.InvariantCulture)));
        }

        foreach (var value in values.OrderBy(v => v.Value).ThenBy(v => v.Name, StringComparer.Ordinal))
        {
            builder.Append("value ")
                .Append(value.Value.ToString(CultureInfo.InvariantCulture))
                .Append(' ')
                .Append(value.Name)
                .Append('\n');
        }
    }

    private static string FormatKey(KeyAttribute key)
    {
        if (key.IntKey is { } intKey)
        {
            return intKey.ToString("D10", CultureInfo.InvariantCulture);
        }

        return key.StringKey is not null ? "str:" + key.StringKey : "?";
    }

    private static string FormatTypeName(Type type)
    {
        if (type.IsArray)
        {
            var rank = type.GetArrayRank();
            var suffix = rank == 1 ? "[]" : "[" + new string(',', rank - 1) + "]";
            return FormatTypeName(type.GetElementType()!) + suffix;
        }

        if (type.IsByRef)
        {
            return FormatTypeName(type.GetElementType()!) + "&";
        }

        if (type.IsPointer)
        {
            return FormatTypeName(type.GetElementType()!) + "*";
        }

        if (type.IsGenericParameter)
        {
            return type.Name;
        }

        if (type.IsGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            var name = FormatNamedTypeName(definition);
            var arguments = string.Join(",", type.GetGenericArguments().Select(FormatTypeName));
            return name + "<" + arguments + ">";
        }

        return FormatNamedTypeName(type);
    }

    private static string FormatNamedTypeName(Type type)
    {
        var name = type.FullName ?? type.Name;
        if (type.IsGenericType)
        {
            var tick = name.IndexOf('`', StringComparison.Ordinal);
            if (tick >= 0)
            {
                name = name[..tick];
            }
        }

        return name.Replace('+', '.');
    }
}

/// <summary>Protocol contract version shared by clients and servers.</summary>
public static class ProtocolVersion
{
    /// <summary>Current monotonic protocol revision. Bump on any wire-visible contract change.</summary>
    public const int Revision = 1;

    /// <summary>Current deterministic lowercase-hex schema fingerprint.</summary>
    public static string SchemaFingerprint => ProtocolSchema.Fingerprint;
}
