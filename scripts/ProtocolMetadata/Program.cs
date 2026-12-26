using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Engine.Protocol;
using MessagePack;

var root = Directory.GetCurrentDirectory();
string? outputPath = null;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--root" && i + 1 < args.Length)
    {
        root = args[++i];
    }
    else if (args[i] == "--output" && i + 1 < args.Length)
    {
        outputPath = args[++i];
    }
}

var protocolAssembly = typeof(ProtocolSchema).Assembly;
var xmlCandidates = new[]
{
    Path.Combine(Path.GetDirectoryName(protocolAssembly.Location) ?? string.Empty, "Engine.Protocol.xml"),
    Path.Combine(root, "Engine.Protocol", "bin", "Release", "net8.0", "Engine.Protocol.xml"),
    Path.Combine(root, "Engine.Protocol", "bin", "Debug", "net8.0", "Engine.Protocol.xml"),
};
var xmlPath = xmlCandidates.FirstOrDefault(File.Exists)
    ?? throw new FileNotFoundException("Engine.Protocol.xml not found next to Engine.Protocol.dll or in its build output.");
var docs = LoadXmlDocs(xmlPath);

var dtoTypes = protocolAssembly.GetTypes()
    .Where(t => t.GetCustomAttribute<MessagePackObjectAttribute>() is not null)
    .OrderBy(t => t.FullName, StringComparer.Ordinal)
    .ToArray();
var publicEnumTypes = protocolAssembly.GetTypes()
    .Where(t => t.IsEnum && t.IsPublic)
    .OrderBy(t => t.FullName, StringComparer.Ordinal)
    .ToArray();

var nullability = new NullabilityInfoContext();

var dtos = dtoTypes.Select(t => new
{
    name = t.Name,
    fullName = t.FullName,
    isPublic = t.IsPublic,
    hasMessagePackObject = true,
    description = GetDoc(docs, "T:" + t.FullName),
    members = GetDtoMembers(t, nullability, docs),
}).ToArray();

var protocolEnums = publicEnumTypes.Select(t => new
{
    name = t.Name,
    fullName = t.FullName,
    isHandshake = t.Name.StartsWith("Handshake", StringComparison.Ordinal),
    description = GetDoc(docs, "T:" + t.FullName),
    values = GetEnumValues(t),
}).ToArray();

var sourceEnumMap = new Dictionary<string, Type>(StringComparer.Ordinal)
{
    ["LobbyRole"] = typeof(Engine.Core.Domain.LobbyRole),
    ["LobbyVisibility"] = typeof(Engine.Core.Domain.LobbyVisibility),
    ["LobbyStatus"] = typeof(Engine.Core.Domain.LobbyStatus),
    ["LobbyChatChannel"] = typeof(Engine.Server.LobbyChatChannel),
    ["CreationStep"] = typeof(Engine.Core.Domain.CreationStep),
    ["CreationChoiceKind"] = typeof(Engine.Core.Domain.CreationChoiceKind),
    ["AbilityScoreMethod"] = typeof(Engine.Core.Domain.AbilityScoreMethod),
    ["WorldSize"] = typeof(Engine.Core.Domain.WorldSize),
    ["EquipmentSlot"] = typeof(Engine.Core.Domain.EquipmentSlot),
    ["RestKind"] = typeof(Engine.Core.Domain.RestKind),
    ["CombatPhase"] = typeof(Engine.Core.Domain.CombatPhase),
    ["CombatActionKind"] = typeof(Engine.Core.Domain.CombatActionKind),
    ["CombatTriggerKind"] = typeof(Engine.Core.Domain.CombatTriggerKind),
    ["CombatTriggerSubject"] = typeof(Engine.Core.Domain.CombatTriggerSubject),
    ["CombatAttackOutcome"] = typeof(Engine.Core.Domain.CombatAttackOutcome),
    ["PendingReactionKind"] = typeof(Engine.Core.Domain.PendingReactionKind),
    ["SpellCastSourceKind"] = typeof(Engine.Core.Rules.SpellCastSourceKind),
    ["DurationType"] = typeof(Engine.Core.Domain.DurationType),
    ["DurationBoundary"] = typeof(Engine.Core.Domain.DurationBoundary),
};

var wireEnums = ProtocolSchema.WireEnumContracts
    .OrderBy(c => c.Name, StringComparer.Ordinal)
    .Select(contract =>
    {
        var contractValues = contract.Values
            .OrderBy(v => v.Value)
            .ThenBy(v => v.Name, StringComparer.Ordinal)
            .Select(v => new EnumValue(v.Name, v.Value))
            .ToArray();
        sourceEnumMap.TryGetValue(contract.Name, out var sourceType);
        var sourceValues = sourceType is null ? null : GetEnumValues(sourceType);
        var matches = sourceValues is not null
            && sourceValues.Length == contractValues.Length
            && sourceValues.Zip(contractValues).All(pair =>
                pair.First.Name == pair.Second.Name && pair.First.Value == pair.Second.Value);
        return new
        {
            name = contract.Name,
            sourceEnum = sourceType?.FullName,
            contractValues,
            sourceValues,
            matches,
        };
    })
    .ToArray();

var manifest = ProtocolSchema.Manifest;
var manifestLines = manifest.Split('\n');
var manifestDtoTypes = manifestLines
    .Where(line => line.StartsWith("dto ", StringComparison.Ordinal))
    .Select(line => line["dto ".Length..])
    .ToArray();
var manifestEnumTypes = manifestLines
    .Where(line => line.StartsWith("enum ", StringComparison.Ordinal))
    .Select(line =>
    {
        var body = line["enum ".Length..];
        var colon = body.IndexOf(" : ", StringComparison.Ordinal);
        return colon >= 0 ? body[..colon] : body;
    })
    .ToArray();
var manifestWireEnums = manifestLines
    .Where(line => line.StartsWith("wire-enum ", StringComparison.Ordinal))
    .Select(line => line["wire-enum ".Length..])
    .ToArray();

var registeredTypeNames = ProtocolPacketCodec.RegisteredTypeNames
    .OrderBy(n => n, StringComparer.Ordinal)
    .ToArray();

var handshakeTypeNames = new[]
{
    typeof(HandshakeMessage),
    typeof(HandshakeHello),
    typeof(HandshakeWelcome),
    typeof(HandshakeRejected),
}.Select(t => t.Name).ToArray();

var handshakeMessageShapes = new[]
{
    typeof(HandshakeHello),
    typeof(HandshakeWelcome),
    typeof(HandshakeRejected),
}.Select(t => new
{
    name = t.Name,
    baseType = t.BaseType?.Name,
    hasMessagePackObject = t.GetCustomAttribute<MessagePackObjectAttribute>() is not null,
    kind = t == typeof(HandshakeHello) ? HandshakeProtocol.HelloKind
        : t == typeof(HandshakeWelcome) ? HandshakeProtocol.WelcomeKind
        : HandshakeProtocol.RejectedKind,
    properties = t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(p => p.Name != "Kind")
        .Select(p => new
        {
            name = p.Name,
            type = FormatCSharpType(p.PropertyType, nullability.Create(p)),
        })
        .ToArray(),
}).ToArray();

var exceptionType = typeof(ProtocolHandshakeException);
var exceptionContract = new
{
    baseType = exceptionType.BaseType?.FullName,
    properties = exceptionType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Select(p => new
        {
            name = p.Name,
            type = FormatCSharpType(p.PropertyType, nullability.Create(p)),
        })
        .ToArray(),
};

var codecMethods = typeof(HandshakeCodec)
    .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
    .OrderBy(m => m.Name, StringComparer.Ordinal)
    .Select(m => new
    {
        name = m.Name,
        returnType = FormatTypeName(m.ReturnType),
        parameters = m.GetParameters().Select(p => FormatTypeName(p.ParameterType)).ToArray(),
    })
    .ToArray();

var metadata = new
{
    revision = ProtocolVersion.Revision,
    fingerprint = ProtocolVersion.SchemaFingerprint,
    protocolSchemaFingerprint = ProtocolSchema.Fingerprint,
    manifestFormat = ProtocolSchema.ManifestFormat,
    manifest = new
    {
        hasCarriageReturn = manifest.Contains('\r'),
        startsWithFormat = manifest.StartsWith(ProtocolSchema.ManifestFormat + "\n", StringComparison.Ordinal),
        endsWithNewline = manifest.EndsWith('\n'),
        hashMatchesFingerprint = ProtocolSchema.HashManifest(manifest) == ProtocolSchema.Fingerprint,
        buildManifestMatches = ProtocolSchema.BuildManifest() == manifest,
        computedFingerprintMatches = ProtocolSchema.ComputeFingerprint(dtoTypes, publicEnumTypes, ProtocolSchema.WireEnumContracts) == ProtocolSchema.Fingerprint,
        containsWireMessage = manifestDtoTypes.Contains("Engine.Protocol.WireMessage"),
        dtoTypes = manifestDtoTypes,
        enumTypes = manifestEnumTypes,
        wireEnums = manifestWireEnums,
        handshakeDtos = manifestDtoTypes.Where(n => n.Contains("Handshake", StringComparison.Ordinal)).ToArray(),
    },
    dtos,
    protocolEnums,
    wireEnums,
    registeredTypeNames,
    handshake = new
    {
        typeNames = handshakeTypeNames,
        messageShapes = handshakeMessageShapes,
        inDtoTypes = dtos.Select(d => d.name).Where(n => handshakeTypeNames.Contains(n)).ToArray(),
        inRegisteredTypes = registeredTypeNames.Where(n => n.Contains("Handshake", StringComparison.Ordinal)).ToArray(),
        inManifestDtos = manifestDtoTypes.Where(n => n.Contains("Handshake", StringComparison.Ordinal)).ToArray(),
        codecMethods,
        decodeStatusValues = GetEnumValues(typeof(HandshakeDecodeStatus)),
        constants = new
        {
            magic = HandshakeProtocol.Magic,
            bootstrapVersion = HandshakeProtocol.BootstrapVersion,
            maxFrameBytes = HandshakeProtocol.MaxFrameBytes,
            helloKind = HandshakeProtocol.HelloKind,
            welcomeKind = HandshakeProtocol.WelcomeKind,
            rejectedKind = HandshakeProtocol.RejectedKind,
            maxMapEntries = HandshakeProtocol.MaxMapEntries,
            maxClientKindLength = HandshakeProtocol.MaxClientKindLength,
            maxClientNameLength = HandshakeProtocol.MaxClientNameLength,
            maxClientVersionLength = HandshakeProtocol.MaxClientVersionLength,
            maxServerVersionLength = HandshakeProtocol.MaxServerVersionLength,
            maxRejectionMessageLength = HandshakeProtocol.MaxRejectionMessageLength,
            maxCapabilityTokenLength = HandshakeProtocol.MaxCapabilityTokenLength,
            maxCapabilityValueLength = HandshakeProtocol.MaxCapabilityValueLength,
            maxCapabilityEntries = HandshakeProtocol.MaxCapabilityEntries,
            maxLimitEntries = HandshakeProtocol.MaxLimitEntries,
            maxErrorCodeLength = HandshakeProtocol.MaxErrorCodeLength,
            maxFrameBytesLimitKey = HandshakeProtocol.MaxFrameBytesLimitKey,
            defaultTimeoutSeconds = HandshakeProtocol.DefaultTimeout.TotalSeconds,
        },
        errorCodes = new
        {
            protocolRevisionMismatch = HandshakeErrorCodes.ProtocolRevisionMismatch,
            protocolSchemaMismatch = HandshakeErrorCodes.ProtocolSchemaMismatch,
            handshakeRequired = HandshakeErrorCodes.HandshakeRequired,
            malformedHandshake = HandshakeErrorCodes.MalformedHandshake,
            handshakeTooLarge = HandshakeErrorCodes.HandshakeTooLarge,
            handshakeTimeout = HandshakeErrorCodes.HandshakeTimeout,
            unsupportedBootstrapVersion = HandshakeErrorCodes.UnsupportedBootstrapVersion,
            legacyServerResponse = HandshakeErrorCodes.LegacyServerResponse,
            handshakeFailed = HandshakeErrorCodes.HandshakeFailed,
        },
        exception = exceptionContract,
    },
};

var options = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
};
var json = JsonSerializer.Serialize(metadata, options);
if (outputPath is null)
{
    Console.WriteLine(json);
}
else
{
    File.WriteAllText(outputPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
}

static EnumValue[] GetEnumValues(Type enumType)
    => Enum.GetNames(enumType)
        .Select(name => new EnumValue(
            name,
            Convert.ToInt64(Enum.Parse(enumType, name, ignoreCase: false), CultureInfo.InvariantCulture)))
        .OrderBy(v => v.Value)
        .ThenBy(v => v.Name, StringComparer.Ordinal)
        .ToArray();

static DtoMember[] GetDtoMembers(Type type, NullabilityInfoContext nullability, IReadOnlyDictionary<string, string> docs)
{
    var members = new List<DtoMember>();
    const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    foreach (var property in type.GetProperties(flags))
    {
        var key = property.GetCustomAttribute<KeyAttribute>();
        if (key is null)
        {
            continue;
        }

        members.Add(new DtoMember(
            key.IntKey,
            key.StringKey,
            "property",
            property.Name,
            FormatCSharpType(property.PropertyType, nullability.Create(property)),
            GetDoc(docs, "P:" + type.FullName + "." + property.Name)));
    }

    foreach (var field in type.GetFields(flags))
    {
        var key = field.GetCustomAttribute<KeyAttribute>();
        if (key is null)
        {
            continue;
        }

        members.Add(new DtoMember(
            key.IntKey,
            key.StringKey,
            "field",
            field.Name,
            FormatCSharpType(field.FieldType, nullability.Create(field)),
            GetDoc(docs, "F:" + type.FullName + "." + field.Name)));
    }

    return members
        .OrderBy(m => m.Key ?? int.MaxValue)
        .ThenBy(m => m.Name, StringComparer.Ordinal)
        .ToArray();
}

static Dictionary<string, string> LoadXmlDocs(string path)
{
    var result = new Dictionary<string, string>(StringComparer.Ordinal);
    var document = XDocument.Load(path);
    foreach (var member in document.Descendants("member"))
    {
        var name = (string?)member.Attribute("name");
        var summary = member.Element("summary");
        if (name is null || summary is null)
        {
            continue;
        }

        var builder = new StringBuilder();
        AppendSummaryNode(builder, summary);
        result[name] = Regex.Replace(builder.ToString(), "\\s+", " ").Trim();
    }

    return result;
}

static void AppendSummaryNode(StringBuilder builder, XNode node)
{
    switch (node)
    {
        case XText text:
            builder.Append(text.Value);
            break;
        case XElement element when element.Name.LocalName == "c":
            builder.Append('`').Append(element.Value).Append('`');
            break;
        case XElement element when element.Name.LocalName == "see":
            var cref = (string?)element.Attribute("cref");
            if (!string.IsNullOrEmpty(cref))
            {
                builder.Append('`').Append(cref.Split('.')[^1]).Append('`');
            }
            else
            {
                foreach (var child in element.Nodes())
                {
                    AppendSummaryNode(builder, child);
                }
            }

            break;
        case XElement element:
            foreach (var child in element.Nodes())
            {
                AppendSummaryNode(builder, child);
            }

            break;
    }
}

static string GetDoc(IReadOnlyDictionary<string, string> docs, string key)
    => docs.TryGetValue(key, out var value) ? value : string.Empty;

static string FormatCSharpType(Type type, NullabilityInfo? nullability)
{
    var underlying = Nullable.GetUnderlyingType(type);
    if (underlying is not null)
    {
        return FormatCSharpType(underlying, nullability) + "?";
    }

    if (type.IsArray)
    {
        var rank = type.GetArrayRank();
        var suffix = rank == 1 ? "[]" : "[" + new string(',', rank - 1) + "]";
        var element = type.GetElementType()!;
        var elementText = FormatCSharpType(element, nullability?.ElementType);
        return elementText + suffix + NullableSuffix(type, nullability);
    }

    if (type.IsGenericType)
    {
        var definition = type.GetGenericTypeDefinition();
        var name = definition.Name;
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        if (tick >= 0)
        {
            name = name[..tick];
        }

        var arguments = type.GetGenericArguments();
        var argumentTexts = arguments.Select((argument, index) =>
            FormatCSharpType(
                argument,
                nullability is not null && index < nullability.GenericTypeArguments.Length
                    ? nullability.GenericTypeArguments[index]
                    : null));
        return name + "<" + string.Join(", ", argumentTexts) + ">" + NullableSuffix(type, nullability);
    }

    return FormatTypeName(type) + NullableSuffix(type, nullability);
}

static string NullableSuffix(Type type, NullabilityInfo? nullability)
{
    if (type.IsValueType || nullability is null)
    {
        return string.Empty;
    }

    return nullability.ReadState == NullabilityState.Nullable || nullability.WriteState == NullabilityState.Nullable
        ? "?"
        : string.Empty;
}

static string FormatTypeName(Type type)
{
    if (type.IsArray)
    {
        var rank = type.GetArrayRank();
        return FormatTypeName(type.GetElementType()!) + (rank == 1 ? "[]" : "[" + new string(',', rank - 1) + "]");
    }

    if (type.IsGenericType)
    {
        var definition = type.GetGenericTypeDefinition();
        var genericName = definition.FullName ?? definition.Name;
        var tick = genericName.IndexOf('`', StringComparison.Ordinal);
        if (tick >= 0)
        {
            genericName = genericName[..tick];
        }

        var arguments = type.GetGenericArguments().Select(FormatTypeName);
        return genericName.Replace('+', '.') + "<" + string.Join(", ", arguments) + ">";
    }

    return type.FullName switch
    {
        "System.String" => "string",
        "System.Boolean" => "bool",
        "System.Int32" => "int",
        "System.Int64" => "long",
        "System.UInt32" => "uint",
        "System.UInt64" => "ulong",
        "System.Int16" => "short",
        "System.UInt16" => "ushort",
        "System.Byte" => "byte",
        "System.SByte" => "sbyte",
        "System.Double" => "double",
        "System.Single" => "float",
        "System.Decimal" => "decimal",
        "System.Char" => "char",
        "System.Object" => "object",
        "System.Guid" => "Guid",
        _ => type.Name,
    };
}

internal sealed record EnumValue(string Name, long Value);

internal sealed record DtoMember(int? Key, string? KeyString, string Kind, string Name, string Type, string Description);
