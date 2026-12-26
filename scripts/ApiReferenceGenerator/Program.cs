using System.Globalization;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var root = Directory.GetCurrentDirectory();
var outputPath = Path.Combine(root, "docs", "api");
var check = false;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--root" when i + 1 < args.Length:
            root = Path.GetFullPath(args[++i]);
            outputPath = Path.Combine(root, "docs", "api");
            break;
        case "--output" when i + 1 < args.Length:
            outputPath = Path.GetFullPath(args[++i]);
            break;
        case "--check":
            check = true;
            break;
        default:
            throw new ArgumentException($"Unrecognized argument '{args[i]}'.");
    }
}

var assemblyInputs = new[]
{
    ("Engine.Core", typeof(Engine.Core.Content.ContentDefinition).Assembly),
    ("Engine.Protocol", typeof(Engine.Protocol.ProtocolSchema).Assembly),
    ("Engine.Server", typeof(Engine.Server.GameServerRuntime).Assembly),
};

var assemblyDocs = new Dictionary<string, IReadOnlyDictionary<string, DocComment>>(StringComparer.Ordinal);
foreach (var (name, assembly) in assemblyInputs)
{
    var xmlPath = FindXmlDocPath(root, name, assembly);
    assemblyDocs[name] = LoadDocs(xmlPath);
}

var typesByNamespace = new SortedDictionary<string, List<TypeEntry>>(StringComparer.Ordinal);
foreach (var (assemblyName, assembly) in assemblyInputs)
{
    var docs = assemblyDocs[assemblyName];
    foreach (var type in assembly.GetExportedTypes()
        .Where(t => !t.IsNested || t.IsNestedPublic)
        .OrderBy(t => GetTypeDocName(t), StringComparer.Ordinal))
    {
        if (type.Namespace is null || type.IsSpecialName || type.Name.Contains('<', StringComparison.Ordinal))
        {
            continue;
        }

        var ns = type.Namespace;
        if (!typesByNamespace.TryGetValue(ns, out var entries))
        {
            entries = new List<TypeEntry>();
            typesByNamespace[ns] = entries;
        }

        entries.Add(new TypeEntry(assemblyName, type, docs));
    }
}

var files = new Dictionary<string, string>(StringComparer.Ordinal);
var namespaceSummaries = new List<(string Namespace, string FileName, int TypeCount)>();

foreach (var (ns, entries) in typesByNamespace)
{
    var fileName = ns + ".md";
    namespaceSummaries.Add((ns, fileName, entries.Count));
    files[fileName] = GenerateNamespacePage(ns, entries);
}

files["README.md"] = GenerateIndexPage(namespaceSummaries);

if (check)
{
    var failures = new List<string>();
    var expectedFiles = new HashSet<string>(files.Keys, StringComparer.Ordinal);
    if (Directory.Exists(outputPath))
    {
        foreach (var existing in Directory.GetFiles(outputPath, "*.md", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(existing);
            if (!expectedFiles.Contains(name))
            {
                failures.Add($"Unexpected file in generated API reference: {name}");
            }
        }
    }
    else
    {
        failures.Add($"Generated API reference directory does not exist: {outputPath}");
    }

    foreach (var (fileName, expected) in files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
    {
        var path = Path.Combine(outputPath, fileName);
        if (!File.Exists(path))
        {
            failures.Add($"Missing generated API reference file: {fileName}");
            continue;
        }

        var actual = NormalizeNewLines(File.ReadAllText(path, Encoding.UTF8));
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            failures.Add($"Out-of-date generated API reference file: {fileName}");
        }
    }

    if (failures.Count > 0)
    {
        foreach (var failure in failures)
        {
            Console.Error.WriteLine(failure);
        }

        Console.Error.WriteLine("Engine API reference check FAILED. Regenerate with: pwsh ./scripts/generate-api-reference.ps1");
        return 1;
    }

    Console.WriteLine($"Engine API reference check PASSED: {files.Count} generated documents match XML documentation.");
    return 0;
}

Directory.CreateDirectory(outputPath);
foreach (var stale in Directory.GetFiles(outputPath, "*.md", SearchOption.TopDirectoryOnly))
{
    var name = Path.GetFileName(stale);
    if (!files.ContainsKey(name))
    {
        File.Delete(stale);
    }
}

var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
foreach (var (fileName, content) in files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
{
    File.WriteAllText(Path.Combine(outputPath, fileName), content, utf8NoBom);
}

Console.WriteLine($"Generated Engine API reference: {files.Count} documents in {outputPath}");
return 0;

static string FindXmlDocPath(string projectRoot, string assemblyName, Assembly assembly)
{
    var candidates = new List<string>();
    var assemblyDirectory = Path.GetDirectoryName(assembly.Location);
    if (!string.IsNullOrEmpty(assemblyDirectory))
    {
        candidates.Add(Path.Combine(assemblyDirectory, assemblyName + ".xml"));
    }

    candidates.Add(Path.Combine(projectRoot, assemblyName, "bin", "Release", "net8.0", assemblyName + ".xml"));
    candidates.Add(Path.Combine(projectRoot, assemblyName, "bin", "Debug", "net8.0", assemblyName + ".xml"));

    foreach (var candidate in candidates)
    {
        if (File.Exists(candidate))
        {
            return candidate;
        }
    }

    throw new FileNotFoundException($"XML documentation file for {assemblyName} was not found. Build the solution first.");
}

static IReadOnlyDictionary<string, DocComment> LoadDocs(string path)
{
    var result = new Dictionary<string, DocComment>(StringComparer.Ordinal);
    var document = XDocument.Load(path);
    foreach (var member in document.Descendants("member"))
    {
        var name = (string?)member.Attribute("name");
        if (string.IsNullOrWhiteSpace(name))
        {
            continue;
        }

        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var param in member.Elements("param"))
        {
            var paramName = (string?)param.Attribute("name");
            if (!string.IsNullOrWhiteSpace(paramName))
            {
                parameters[paramName] = RenderElement(param);
            }
        }

        var typeParameters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var typeParam in member.Elements("typeparam"))
        {
            var typeParamName = (string?)typeParam.Attribute("name");
            if (!string.IsNullOrWhiteSpace(typeParamName))
            {
                typeParameters[typeParamName] = RenderElement(typeParam);
            }
        }

        var exceptions = new List<DocException>();
        foreach (var exception in member.Elements("exception"))
        {
            var cref = (string?)exception.Attribute("cref");
            exceptions.Add(new DocException(
                string.IsNullOrWhiteSpace(cref) ? "Exception" : FormatCref(cref),
                RenderElement(exception)));
        }

        result[name] = new DocComment(
            RenderElement(member.Element("summary")),
            RenderElement(member.Element("remarks")),
            RenderElement(member.Element("returns")),
            member.Element("inheritdoc") is not null,
            parameters,
            typeParameters,
            exceptions);
    }

    return result;
}

static string RenderElement(XElement? element)
{
    if (element is null)
    {
        return string.Empty;
    }

    var builder = new StringBuilder();
    AppendNodes(builder, element.Nodes());
    return NormalizeSpace(builder.ToString());
}

static void AppendNodes(StringBuilder builder, IEnumerable<XNode> nodes)
{
    foreach (var node in nodes)
    {
        AppendNode(builder, node);
    }
}

static void AppendNode(StringBuilder builder, XNode node)
{
    switch (node)
    {
        case XText text:
            builder.Append(text.Value);
            break;
        case XElement element:
            switch (element.Name.LocalName)
            {
                case "c":
                    builder.Append('`').Append(NormalizeSpace(element.Value)).Append('`');
                    break;
                case "code":
                    builder.Append(" `").Append(NormalizeSpace(element.Value)).Append("` ");
                    break;
                case "see":
                    var cref = (string?)element.Attribute("cref");
                    var langword = (string?)element.Attribute("langword");
                    var href = (string?)element.Attribute("href");
                    if (!string.IsNullOrWhiteSpace(cref))
                    {
                        builder.Append('`').Append(FormatCref(cref)).Append('`');
                    }
                    else if (!string.IsNullOrWhiteSpace(langword))
                    {
                        builder.Append('`').Append(langword).Append('`');
                    }
                    else if (!string.IsNullOrWhiteSpace(href))
                    {
                        builder.Append('`').Append(href).Append('`');
                    }
                    else
                    {
                        AppendNodes(builder, element.Nodes());
                    }

                    break;
                case "paramref":
                case "typeparamref":
                    var refName = (string?)element.Attribute("name");
                    if (!string.IsNullOrWhiteSpace(refName))
                    {
                        builder.Append('`').Append(refName).Append('`');
                    }

                    break;
                case "para":
                    builder.Append(' ');
                    AppendNodes(builder, element.Nodes());
                    builder.Append(' ');
                    break;
                case "br":
                    builder.Append(' ');
                    break;
                default:
                    AppendNodes(builder, element.Nodes());
                    break;
            }

            break;
    }
}

static string FormatCref(string cref)
{
    var text = cref;
    if (text.Length > 2 && text[1] == ':')
    {
        text = text[2..];
    }

    var paren = text.IndexOf('(', StringComparison.Ordinal);
    if (paren >= 0)
    {
        text = text[..paren];
    }

    var dot = text.LastIndexOf('.');
    if (dot >= 0)
    {
        text = text[(dot + 1)..];
    }

    text = Regex.Replace(text, @"`\d+", string.Empty);
    return text == "#ctor" ? "constructor" : text;
}

static string NormalizeSpace(string value)
    => Regex.Replace(value, @"\s+", " ").Trim();

static string NormalizeNewLines(string value)
    => value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

static string GenerateIndexPage(IReadOnlyList<(string Namespace, string FileName, int TypeCount)> namespaces)
{
    var builder = new StringBuilder();
    builder.Append("# Engine API Reference\n\n");
    builder.Append("Generated C# API reference for the 3DRPG engine libraries, built from XML documentation comments on the public API surface of `Engine.Core`, `Engine.Protocol`, and `Engine.Server` (including the public hosting/extensibility surface).\n\n");
    builder.Append("> **Generated file - do not edit by hand.** Regenerate with `pwsh ./scripts/generate-api-reference.ps1` after changing public APIs or XML documentation comments. CI runs `pwsh ./scripts/generate-api-reference.ps1 -Check`.\n\n");
    builder.Append("## Packages and Compatibility\n\n");
    builder.Append("- Published NuGet packages are `ThreeDRPG.Engine.Core` and `ThreeDRPG.Engine.Protocol` (strong-named, with XML documentation and symbols).\n");
    builder.Append("- The libraries are pre-release (`0.1.x`). Pre-release API compatibility is **not guaranteed**; breaking changes may occur between releases until 1.0.\n");
    builder.Append("- `Engine.Server` is documented here for its public hosting/extensibility surface; it is shipped as an application, not a NuGet package.\n\n");
    builder.Append("## Scope\n\n");
    builder.Append("- This reference covers the C# API only. Wire messages and framing remain owned by the [Client/Server Protocol Guide](../protocol-guide.md).\n");
    builder.Append("- Content-pack and JSON authoring remain owned by the [Modding & Content Authoring Guide](../modding-guide.md).\n");
    builder.Append("- Architecture decision records remain in the [ADR index](../adr/README.md), and shared domain terms are in [GLOSSARY.md](../../GLOSSARY.md).\n\n");
    builder.Append("## Namespaces\n\n");
    foreach (var (ns, fileName, typeCount) in namespaces.OrderBy(n => n.Namespace, StringComparer.Ordinal))
    {
        var typeWord = typeCount == 1 ? "type" : "types";
        builder.Append("- [`").Append(ns).Append("`](").Append(fileName).Append(") - ").Append(typeCount.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(typeWord).Append('\n');
    }

    builder.Append('\n');
    builder.Append("## Regenerating\n\n");
    builder.Append("```powershell\n");
    builder.Append("pwsh ./scripts/generate-api-reference.ps1\n");
    builder.Append("pwsh ./scripts/generate-api-reference.ps1 -Check\n");
    builder.Append("```\n");
    builder.Append("\nThe generator reads the XML documentation files emitted by the Release build (`GenerateDocumentationFile` is enabled for all projects, and missing public API XML comments are build errors through `CS1591` + `TreatWarningsAsErrors`).\n");
    return builder.ToString();
}

static string GenerateNamespacePage(string ns, List<TypeEntry> entries)
{
    entries.Sort((left, right) => string.CompareOrdinal(GetTypeDocName(left.Type), GetTypeDocName(right.Type)));

    var slugTracker = new SlugTracker();
    slugTracker.Add("Types");

    var sections = new StringBuilder();
    var typeAnchors = new List<(string DisplayName, string Anchor, string Kind)>();
    foreach (var entry in entries)
    {
        var displayName = GetTypeDisplayName(entry.Type);
        var headingText = "`" + displayName + "`";
        var anchor = slugTracker.Add(headingText);
        typeAnchors.Add((displayName, anchor, GetTypeKind(entry.Type)));
        AppendTypeSection(sections, entry, slugTracker);
    }

    var builder = new StringBuilder();
    builder.Append("# ").Append(ns).Append(" API\n\n");
    builder.Append("[Back to Engine API Reference](README.md)\n\n");
    builder.Append("Generated from XML documentation in `").Append(entries.FirstOrDefault()?.AssemblyName ?? "Engine").Append(".xml`. Do not edit by hand.\n\n");
    builder.Append("## Types\n\n");
    foreach (var (displayName, anchor, kind) in typeAnchors)
    {
        builder.Append("- [`").Append(displayName).Append("`](#").Append(anchor).Append(") - ").Append(kind).Append('\n');
    }

    builder.Append('\n');
    builder.Append(sections);
    return builder.ToString();
}

static void AppendTypeSection(StringBuilder builder, TypeEntry entry, SlugTracker slugTracker)
{
    var type = entry.Type;
    var docs = entry.Docs;
    var typeKey = "T:" + GetTypeDocName(type);
    docs.TryGetValue(typeKey, out var typeDoc);

    var displayName = GetTypeDisplayName(type);
    builder.Append("## `").Append(displayName).Append("`\n\n");

    builder.Append("- **Assembly:** `").Append(entry.AssemblyName).Append("`\n");
    builder.Append("- **Kind:** `").Append(GetTypeKind(type)).Append("`\n");
    if (type.BaseType is not null && ShouldShowBaseType(type.BaseType))
    {
        builder.Append("- **Base type:** `").Append(FormatCSharpType(type.BaseType, null)).Append("`\n");
    }

    var interfaces = type.GetInterfaces()
        .Where(i => !i.IsGenericParameter)
        .OrderBy(i => i.FullName, StringComparer.Ordinal)
        .Select(i => "`" + FormatCSharpType(i, null) + "`")
        .ToArray();
    if (interfaces.Length > 0)
    {
        builder.Append("- **Implements:** ").Append(string.Join(", ", interfaces)).Append('\n');
    }

    builder.Append('\n');
    if (!string.IsNullOrWhiteSpace(typeDoc?.Summary))
    {
        builder.Append(typeDoc.Summary).Append("\n\n");
    }
    else if (typeDoc?.HasInheritDoc == true)
    {
        builder.Append("_Documentation inherited from a base type or interface._\n\n");
    }

    if (type.IsEnum)
    {
        AppendEnumValues(builder, type, docs, slugTracker);
        return;
    }

    if (typeof(Delegate).IsAssignableFrom(type))
    {
        var invoke = type.GetMethod("Invoke");
        if (invoke is not null)
        {
            var signature = FormatMethodSignature(invoke, new NullabilityInfoContext());
            var key = BuildMemberKey(type, "M", invoke);
            docs.TryGetValue(key, out var invokeDoc);
            AppendMember(builder, slugTracker, signature, invokeDoc, invoke.GetParameters(), Array.Empty<DocException>());
        }

        return;
    }

    var nullability = new NullabilityInfoContext();
    var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(c => !c.IsDefined(typeof(CompilerGeneratedAttribute), false) || type.IsValueType)
        .OrderBy(c => FormatConstructorSignature(c, type, nullability), StringComparer.Ordinal)
        .ToArray();
    if (constructors.Length > 0)
    {
        builder.Append("### Constructors\n\n");
        foreach (var constructor in constructors)
        {
            var key = BuildMemberKey(type, "M", constructor);
            docs.TryGetValue(key, out var memberDoc);
            AppendMember(
                builder,
                slugTracker,
                FormatConstructorSignature(constructor, type, nullability),
                memberDoc,
                constructor.GetParameters(),
                memberDoc?.Exceptions ?? Array.Empty<DocException>());
        }
    }

    var ctorParamDocs = BuildConstructorParamDocs(type, docs);
    var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
        .Where(p => !p.IsSpecialName && !p.IsDefined(typeof(CompilerGeneratedAttribute), false))
        .Where(p => p.GetMethod?.IsPublic == true || p.SetMethod?.IsPublic == true)
        .OrderBy(p => p.Name, StringComparer.Ordinal)
        .ThenBy(p => FormatPropertySignature(p, nullability), StringComparer.Ordinal)
        .ToArray();
    if (properties.Length > 0)
    {
        builder.Append("### Properties\n\n");
        foreach (var property in properties)
        {
            var key = BuildMemberKey(type, "P", property);
            docs.TryGetValue(key, out var memberDoc);
            var summary = memberDoc?.Summary;
            if (string.IsNullOrWhiteSpace(summary) && ctorParamDocs.TryGetValue(property.Name, out var paramSummary))
            {
                summary = paramSummary;
            }

            AppendMember(
                builder,
                slugTracker,
                FormatPropertySignature(property, nullability),
                memberDoc,
                Array.Empty<ParameterInfo>(),
                Array.Empty<DocException>(),
                summaryOverride: summary);
        }
    }

    var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
        .Where(m => !m.IsSpecialName && !m.IsDefined(typeof(CompilerGeneratedAttribute), false))
        .Select(m => (Method: m, Key: BuildMemberKey(type, "M", m)))
        .Where(item => docs.ContainsKey(item.Key))
        .OrderBy(item => item.Method.Name, StringComparer.Ordinal)
        .ThenBy(item => FormatMethodSignature(item.Method, nullability), StringComparer.Ordinal)
        .ToArray();
    if (methods.Length > 0)
    {
        builder.Append("### Methods\n\n");
        foreach (var (method, key) in methods)
        {
            docs.TryGetValue(key, out var memberDoc);
            AppendMember(
                builder,
                slugTracker,
                FormatMethodSignature(method, nullability),
                memberDoc,
                method.GetParameters(),
                memberDoc?.Exceptions ?? Array.Empty<DocException>());
        }
    }

    var fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
        .Where(f => !f.IsSpecialName && !f.IsDefined(typeof(CompilerGeneratedAttribute), false))
        .OrderBy(f => f.Name, StringComparer.Ordinal)
        .ToArray();
    if (fields.Length > 0)
    {
        builder.Append("### Fields\n\n");
        foreach (var field in fields)
        {
            var key = BuildMemberKey(type, "F", field);
            docs.TryGetValue(key, out var memberDoc);
            AppendMember(
                builder,
                slugTracker,
                FormatFieldSignature(field, nullability),
                memberDoc,
                Array.Empty<ParameterInfo>(),
                Array.Empty<DocException>());
        }
    }

    var events = type.GetEvents(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
        .Where(e => !e.IsSpecialName)
        .OrderBy(e => e.Name, StringComparer.Ordinal)
        .ToArray();
    if (events.Length > 0)
    {
        builder.Append("### Events\n\n");
        foreach (var @event in events)
        {
            var key = BuildMemberKey(type, "E", @event);
            docs.TryGetValue(key, out var memberDoc);
            var eventType = @event.EventHandlerType is null ? "object" : FormatCSharpType(@event.EventHandlerType, null);
            AppendMember(
                builder,
                slugTracker,
                $"public event {eventType} {@event.Name}",
                memberDoc,
                Array.Empty<ParameterInfo>(),
                Array.Empty<DocException>());
        }
    }
}

static void AppendEnumValues(StringBuilder builder, Type type, IReadOnlyDictionary<string, DocComment> docs, SlugTracker slugTracker)
{
    builder.Append("### Values\n\n");
    var values = Enum.GetNames(type)
        .Select(name => (Name: name, Value: Convert.ToInt64(Enum.Parse(type, name, ignoreCase: false), CultureInfo.InvariantCulture)))
        .OrderBy(item => item.Value)
        .ThenBy(item => item.Name, StringComparer.Ordinal)
        .ToArray();
    foreach (var (name, value) in values)
    {
        var key = "F:" + GetTypeDocName(type) + "." + name;
        docs.TryGetValue(key, out var memberDoc);
        var heading = "`" + name + " = " + value.ToString(CultureInfo.InvariantCulture) + "`";
        builder.Append("#### ").Append(heading).Append("\n\n");
        slugTracker.Add(heading);
        if (!string.IsNullOrWhiteSpace(memberDoc?.Summary))
        {
            builder.Append(memberDoc.Summary).Append("\n\n");
        }
    }
}

static void AppendMember(
    StringBuilder builder,
    SlugTracker slugTracker,
    string signature,
    DocComment? doc,
    IReadOnlyList<ParameterInfo> parameters,
    IReadOnlyList<DocException> exceptions,
    string? summaryOverride = null)
{
    var summary = summaryOverride ?? doc?.Summary ?? string.Empty;
    builder.Append("#### `").Append(signature).Append("`\n\n");
    slugTracker.Add("`" + signature + "`");
    if (!string.IsNullOrWhiteSpace(summary))
    {
        builder.Append(summary).Append("\n\n");
    }
    else if (doc?.HasInheritDoc == true)
    {
        builder.Append("_Documentation inherited from a base type or interface._\n\n");
    }

    var paramNullability = new NullabilityInfoContext();
    var paramDocs = parameters
        .Select(parameter =>
        {
            string? description = null;
            if (doc?.Parameters is not null && parameter.Name is not null)
            {
                doc.Parameters.TryGetValue(parameter.Name, out description);
            }

            var parameterType = parameter.ParameterType;
            var effectiveType = parameterType.IsByRef ? parameterType.GetElementType()! : parameterType;
            var nullabilityInfo = parameterType.IsByRef ? null : paramNullability.Create(parameter);
            return (parameter.Name ?? "arg", FormatCSharpType(effectiveType, nullabilityInfo), description ?? string.Empty);
        })
        .Where(item => !string.IsNullOrWhiteSpace(item.Item3))
        .ToArray();
    if (paramDocs.Length > 0)
    {
        builder.Append("**Parameters:**\n\n");
        foreach (var (name, paramType, description) in paramDocs)
        {
            builder.Append("- `").Append(name).Append("` (`").Append(paramType).Append("`): ").Append(description).Append('\n');
        }

        builder.Append('\n');
    }

    if (!string.IsNullOrWhiteSpace(doc?.Returns))
    {
        builder.Append("**Returns:** ").Append(doc.Returns).Append("\n\n");
    }

    if (exceptions.Count > 0)
    {
        builder.Append("**Exceptions:**\n\n");
        foreach (var exception in exceptions)
        {
            builder.Append("- `").Append(exception.Type).Append('`');
            if (!string.IsNullOrWhiteSpace(exception.Description))
            {
                builder.Append(": ").Append(exception.Description);
            }

            builder.Append('\n');
        }

        builder.Append('\n');
    }

    if (!string.IsNullOrWhiteSpace(doc?.Remarks))
    {
        builder.Append("**Remarks:** ").Append(doc.Remarks).Append("\n\n");
    }
}

static Dictionary<string, string> BuildConstructorParamDocs(Type type, IReadOnlyDictionary<string, DocComment> docs)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var constructor in type.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
    {
        var key = BuildMemberKey(type, "M", constructor);
        if (!docs.TryGetValue(key, out var doc) || doc.Parameters is null)
        {
            continue;
        }

        foreach (var (name, description) in doc.Parameters)
        {
            if (!string.IsNullOrWhiteSpace(description))
            {
                result.TryAdd(name, description);
            }
        }
    }

    return result;
}

static bool ShouldShowBaseType(Type baseType)
{
    if (baseType == typeof(object) || baseType == typeof(ValueType) || baseType == typeof(Enum) || baseType == typeof(MulticastDelegate))
    {
        return false;
    }

    return true;
}

static string GetTypeKind(Type type)
{
    if (type.IsEnum)
    {
        return "enum";
    }

    if (type.IsInterface)
    {
        return "interface";
    }

    if (typeof(Delegate).IsAssignableFrom(type))
    {
        return "delegate";
    }

    var isRecord = type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) is not null;
    var parts = new List<string> { "public" };
    if (type.IsAbstract && type.IsSealed)
    {
        parts.Add("static");
    }
    else if (type.IsAbstract && !type.IsInterface)
    {
        parts.Add("abstract");
    }
    else if (type.IsSealed && !type.IsValueType)
    {
        parts.Add("sealed");
    }

    if (isRecord)
    {
        parts.Add(type.IsValueType ? "record struct" : "record");
    }
    else
    {
        parts.Add(type.IsValueType ? "struct" : "class");
    }

    return string.Join(" ", parts);
}

static string GetTypeDisplayName(Type type)
{
    if (type.IsNested && type.DeclaringType is not null)
    {
        return GetTypeDisplayName(type.DeclaringType) + "." + GetSimpleTypeName(type);
    }

    return GetSimpleTypeName(type);
}

static string GetSimpleTypeName(Type type)
{
    var name = type.Name;
    var tick = name.IndexOf('`', StringComparison.Ordinal);
    if (tick < 0)
    {
        return name;
    }

    name = name[..tick];
    if (!type.IsGenericTypeDefinition)
    {
        return name;
    }

    var arguments = type.GetGenericArguments();
    return name + "<" + string.Join(", ", arguments.Select(argument => argument.Name)) + ">";
}

static string GetTypeDocName(Type type)
    => (type.FullName ?? type.Name).Replace('+', '.');

static string BuildMemberKey(Type type, string prefix, MemberInfo member)
{
    var typeName = GetTypeDocName(type);
    return member switch
    {
        ConstructorInfo constructor => "M:" + typeName + ".#ctor(" + FormatParameterDocIds(constructor.GetParameters()) + ")",
        MethodInfo method => "M:" + typeName + "." + method.Name + (method.IsGenericMethod ? "``" + method.GetGenericArguments().Length.ToString(CultureInfo.InvariantCulture) : string.Empty) + "(" + FormatParameterDocIds(method.GetParameters()) + ")",
        PropertyInfo property => "P:" + typeName + "." + property.Name + (property.GetIndexParameters().Length > 0 ? "(" + FormatParameterDocIds(property.GetIndexParameters()) + ")" : string.Empty),
        FieldInfo field => "F:" + typeName + "." + field.Name,
        EventInfo @event => "E:" + typeName + "." + @event.Name,
        _ => prefix + typeName + "." + member.Name,
    };
}

static string FormatParameterDocIds(IReadOnlyList<ParameterInfo> parameters)
    => string.Join(",", parameters.Select(parameter => FormatTypeDocName(parameter.ParameterType)));

static string FormatTypeDocName(Type type)
{
    if (type.IsByRef)
    {
        return FormatTypeDocName(type.GetElementType()!) + "@";
    }

    if (type.IsPointer)
    {
        return FormatTypeDocName(type.GetElementType()!) + "*";
    }

    if (type.IsArray)
    {
        var rank = type.GetArrayRank();
        var suffix = rank == 1 ? "[]" : "[" + new string(',', rank - 1) + "]";
        return FormatTypeDocName(type.GetElementType()!) + suffix;
    }

    if (type.IsGenericParameter)
    {
        var prefix = type.DeclaringMethod is not null ? "``" : "`";
        return prefix + type.GenericParameterPosition.ToString(CultureInfo.InvariantCulture);
    }

    if (type.IsGenericType)
    {
        var definition = type.GetGenericTypeDefinition();
        var name = (definition.FullName ?? definition.Name).Replace('+', '.');
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        if (tick >= 0)
        {
            name = name[..tick];
        }

        var arguments = type.GetGenericArguments();
        return name + "{" + string.Join(",", arguments.Select(FormatTypeDocName)) + "}";
    }

    return (type.FullName ?? type.Name).Replace('+', '.');
}

static string FormatConstructorSignature(ConstructorInfo constructor, Type type, NullabilityInfoContext nullability)
{
    var parameters = constructor.GetParameters().Select(p => FormatParameter(p, nullability));
    return "public " + GetTypeDisplayName(type) + "(" + string.Join(", ", parameters) + ")";
}

static string FormatMethodSignature(MethodInfo method, NullabilityInfoContext nullability)
{
    var modifiers = new List<string> { "public" };
    if (method.IsStatic)
    {
        modifiers.Add("static");
    }

    if (method.IsAbstract)
    {
        modifiers.Add("abstract");
    }
    else if (method.IsVirtual && !method.IsFinal)
    {
        modifiers.Add("virtual");
    }

    var returnType = FormatCSharpType(method.ReturnType, nullability.Create(method.ReturnParameter));
    var genericSuffix = method.IsGenericMethodDefinition
        ? "<" + string.Join(", ", method.GetGenericArguments().Select(argument => argument.Name)) + ">"
        : string.Empty;
    var parameters = method.GetParameters().Select(parameter => FormatParameter(parameter, nullability));
    return string.Join(" ", modifiers) + " " + returnType + " " + method.Name + genericSuffix + "(" + string.Join(", ", parameters) + ")";
}

static string FormatPropertySignature(PropertyInfo property, NullabilityInfoContext nullability)
{
    var modifiers = new List<string> { "public" };
    if (property.GetMethod?.IsStatic == true || property.SetMethod?.IsStatic == true)
    {
        modifiers.Add("static");
    }

    if (property.GetMethod?.IsAbstract == true || property.SetMethod?.IsAbstract == true)
    {
        modifiers.Add("abstract");
    }

    var type = FormatCSharpType(property.PropertyType, nullability.Create(property));
    var name = property.Name;
    var indexParameters = property.GetIndexParameters();
    if (indexParameters.Length > 0)
    {
        name = "this[" + string.Join(", ", indexParameters.Select(p => FormatParameter(p, nullability))) + "]";
    }

    var getter = property.GetMethod?.IsPublic == true ? "get; " : string.Empty;
    var setter = property.SetMethod?.IsPublic == true
        ? (IsInitOnly(property.SetMethod) ? "init; " : "set; ")
        : string.Empty;
    return string.Join(" ", modifiers) + " " + type + " " + name + " { " + getter + setter + "}";
}

static bool IsInitOnly(MethodInfo setter)
    => setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(System.Runtime.CompilerServices.IsExternalInit));

static string FormatFieldSignature(FieldInfo field, NullabilityInfoContext nullability)
{
    var modifiers = new List<string> { "public" };
    if (field.IsLiteral)
    {
        modifiers.Add("const");
    }
    else
    {
        if (field.IsStatic)
        {
            modifiers.Add("static");
        }

        if (field.IsInitOnly)
        {
            modifiers.Add("readonly");
        }
    }

    var type = FormatCSharpType(field.FieldType, nullability.Create(field));
    var value = field.IsLiteral ? " = " + FormatConstant(field.GetRawConstantValue()) : string.Empty;
    return string.Join(" ", modifiers) + " " + type + " " + field.Name + value;
}

static string FormatConstant(object? value)
    => value switch
    {
        null => "null",
        string text => "\"" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"",
        bool flag => flag ? "true" : "false",
        char character => "'" + character + "'",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "null",
    };

static string FormatParameter(ParameterInfo parameter, NullabilityInfoContext nullability)
{
    var parameterType = parameter.ParameterType;
    var wasByRef = parameterType.IsByRef;
    var prefix = string.Empty;
    if (wasByRef)
    {
        parameterType = parameterType.GetElementType()!;
        prefix = parameter.IsOut ? "out " : parameter.IsIn ? "in " : "ref ";
    }

    if (parameter.IsDefined(typeof(ParamArrayAttribute), false))
    {
        prefix = "params ";
    }

    var nullabilityInfo = wasByRef ? null : nullability.Create(parameter);
    return prefix + FormatCSharpType(parameterType, nullabilityInfo) + " " + parameter.Name;
}

static string FormatCSharpType(Type type, NullabilityInfo? nullability)
{
    var underlying = Nullable.GetUnderlyingType(type);
    if (underlying is not null)
    {
        var innerInfo = nullability is not null && nullability.GenericTypeArguments.Length > 0
            ? nullability.GenericTypeArguments[0]
            : null;
        return FormatCSharpType(underlying, innerInfo) + "?";
    }

    if (type.IsArray)
    {
        var rank = type.GetArrayRank();
        var suffix = rank == 1 ? "[]" : "[" + new string(',', rank - 1) + "]";
        var element = type.GetElementType()!;
        var elementText = FormatCSharpType(element, nullability?.ElementType);
        return elementText + suffix + NullableSuffix(type, nullability);
    }

    if (type.IsGenericParameter)
    {
        return type.Name;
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

    return FormatSimpleType(type) + NullableSuffix(type, nullability);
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

static string FormatSimpleType(Type type)
{
    if (type == typeof(void))
    {
        return "void";
    }

    if (type == typeof(bool))
    {
        return "bool";
    }

    if (type == typeof(byte))
    {
        return "byte";
    }

    if (type == typeof(sbyte))
    {
        return "sbyte";
    }

    if (type == typeof(short))
    {
        return "short";
    }

    if (type == typeof(ushort))
    {
        return "ushort";
    }

    if (type == typeof(int))
    {
        return "int";
    }

    if (type == typeof(uint))
    {
        return "uint";
    }

    if (type == typeof(long))
    {
        return "long";
    }

    if (type == typeof(ulong))
    {
        return "ulong";
    }

    if (type == typeof(float))
    {
        return "float";
    }

    if (type == typeof(double))
    {
        return "double";
    }

    if (type == typeof(decimal))
    {
        return "decimal";
    }

    if (type == typeof(char))
    {
        return "char";
    }

    if (type == typeof(string))
    {
        return "string";
    }

    if (type == typeof(object))
    {
        return "object";
    }

    return type.Name;
}

internal sealed record TypeEntry(string AssemblyName, Type Type, IReadOnlyDictionary<string, DocComment> Docs);

internal sealed record DocComment(
    string Summary,
    string Remarks,
    string Returns,
    bool HasInheritDoc,
    IReadOnlyDictionary<string, string> Parameters,
    IReadOnlyDictionary<string, string> TypeParameters,
    IReadOnlyList<DocException> Exceptions);

internal sealed record DocException(string Type, string Description);

internal sealed class SlugTracker
{
    private readonly Dictionary<string, int> counts = new(StringComparer.Ordinal);

    public string Add(string headingText)
    {
        var text = WebUtility.HtmlDecode(headingText.Trim()).ToLowerInvariant();
        text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]+\)", "$1");
        text = Regex.Replace(text, @"[^\w\s-]", string.Empty);
        text = Regex.Replace(text, @"\s", "-");
        if (!this.counts.TryGetValue(text, out var count))
        {
            count = 0;
        }

        this.counts[text] = count + 1;
        return count == 0 ? text : text + "-" + count.ToString(CultureInfo.InvariantCulture);
    }
}
