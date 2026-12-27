using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace ObjectsPreview.Server;

/// <summary>
/// Optional public contract for quest frameworks that want to expose their
/// out-of-raid zone geometry without taking a dependency on a specific client.
/// </summary>
public interface IZoneMetadataSource
{
    string Name { get; }

    IEnumerable<ZoneSourceRecord> GetZones(IServiceProvider services);
}

/// <summary>
/// Runtime registry for providers that reference ObjectsPreview.Server.
/// Providers may register during their normal server startup.
/// </summary>
public static class ZoneMetadataSourceRegistry
{
    private static readonly object Gate = new();
    private static readonly List<IZoneMetadataSource> Sources = [];

    public static void Register(IZoneMetadataSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (Gate)
        {
            if (!Sources.Contains(source))
            {
                Sources.Add(source);
            }
        }
    }

    internal static IReadOnlyList<IZoneMetadataSource> Snapshot()
    {
        lock (Gate)
        {
            return Sources.ToArray();
        }
    }
}

public sealed class ZoneSourceRecord
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Map { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public ZoneSourceTransform Position { get; init; } = new();
    public ZoneSourceTransform Rotation { get; init; } = new();
    public ZoneSourceTransform Scale { get; init; } = new();
    // Explicit IDs for event-driven objectives that share a generic target.
    public List<string> ObjectiveIds { get; init; } = [];
    public List<ZoneSourceBox> Groups { get; init; } = [];
}

public sealed class ZoneSourceBox
{
    public ZoneSourceTransform Position { get; init; } = new();
    public ZoneSourceTransform Rotation { get; init; } = new();
    public ZoneSourceTransform Scale { get; init; } = new();
}

public sealed class ZoneSourceTransform
{
    public double X { get; init; }
    public double Y { get; init; }
    public double Z { get; init; }
    public double W { get; init; }
}

internal sealed class ZoneSourceBatch
{
    internal required string Name { get; init; }
    internal required List<ZoneSourceRecord> Zones { get; init; }
}

internal static partial class ZoneMetadataSourceDiscovery
{
    private const long MaximumJsonBytes = 16L * 1024L * 1024L;

    private static readonly string[] ProviderMethodNames =
    [
        "GetZones",
        "GetAllZones",
        "GetQuestZones",
        "GetZoneMetadata"
    ];

    internal static List<ZoneSourceBatch> Collect(IServiceProvider services, IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>> questLinks,
        IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>> itemLinks,
        IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>> dialogueGoals)
    {
        var batches = new List<ZoneSourceBatch>();
        CollectRegisteredSources(services, batches);
        CollectWttInternalSource(services, batches);
        CollectConventionSources(services, batches);
        CollectJsonFallback(batches, questLinks, itemLinks, dialogueGoals);
        return batches;
    }

    private static void CollectRegisteredSources(
        IServiceProvider services,
        List<ZoneSourceBatch> output)
    {
        foreach (IZoneMetadataSource source in ZoneMetadataSourceRegistry.Snapshot())
        {
            try
            {
                AddBatch(output, "registered:" + SafeSourceName(source.Name), source.GetZones(services));
            }
            catch
            {
                // A third-party provider is optional and must not break metadata for
                // every other framework.
            }
        }
    }


    private static void CollectConventionSources(
        IServiceProvider services,
        List<ZoneSourceBatch> output)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.IsDynamic || assembly == typeof(ZoneMetadataSourceDiscovery).Assembly)
            {
                continue;
            }

            string assemblyName = assembly.GetName().Name ?? string.Empty;
            if (assemblyName.StartsWith("System", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.StartsWith("SPTarkov", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (Type type in GetLoadableTypes(assembly))
            {
                foreach (MethodInfo method in type.GetMethods(
                    BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
                {
                    if (!ProviderMethodNames.Contains(method.Name, StringComparer.OrdinalIgnoreCase) ||
                        method.ContainsGenericParameters ||
                        !TryGetEnumerableElementType(method.ReturnType, out Type? elementType) ||
                        elementType == null ||
                        !LooksLikeZoneType(elementType))
                    {
                        continue;
                    }

                    try
                    {
                        object? instance = method.IsStatic ? null : services.GetService(type);
                        if (!method.IsStatic && instance == null)
                        {
                            continue;
                        }

                        ParameterInfo[] parameters = method.GetParameters();
                        var arguments = new object?[parameters.Length];
                        bool resolved = true;
                        for (int i = 0; i < parameters.Length; i++)
                        {
                            arguments[i] = services.GetService(parameters[i].ParameterType);
                            if (arguments[i] == null)
                            {
                                resolved = false;
                                break;
                            }
                        }

                        if (!resolved || method.Invoke(instance, arguments) is not IEnumerable zones)
                        {
                            continue;
                        }

                        AddObjectBatch(
                            output,
                            "provider:" + assemblyName + ":" + type.Name + "." + method.Name,
                            zones);
                    }
                    catch
                    {
                        // Only public, strongly zone-shaped accessors are invoked.
                        // Failure means this provider is skipped in isolation.
                    }
                }
            }
        }
    }

    private static void CollectJsonFallback(List<ZoneSourceBatch> output, IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>> questLinks,
        IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>> itemLinks,
        IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>> dialogueGoals)
    {
        string? modsDirectory = FindModsDirectory();
        if (modsDirectory == null)
        {
            return;
        }

        var zones = new List<ZoneSourceRecord>();
        var visit = new VisitPackReader(questLinks) { DialogueGoals = dialogueGoals };
        foreach (string file in EnumerateJsonFiles(modsDirectory).Order(StringComparer.Ordinal))
        {
            try
            {
                var info = new FileInfo(file);
                if (info.Length <= 0 || info.Length > MaximumJsonBytes)
                {
                    continue;
                }

                if (visit.TryRead(Path.GetRelativePath(modsDirectory, file), file)) continue;
                string json = File.ReadAllText(file);
                bool scoped = IsQuestZoneFile(file);
                if ((!scoped && json.IndexOf("zoneId", StringComparison.OrdinalIgnoreCase) < 0 &&
                     json.IndexOf("zoneLocation", StringComparison.OrdinalIgnoreCase) < 0) ||
                    (json.IndexOf("position", StringComparison.OrdinalIgnoreCase) < 0 &&
                     (!scoped || json.IndexOf("center", StringComparison.OrdinalIgnoreCase) < 0)))
                {
                    continue;
                }

                using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip
                });
                if (scoped) CollectFrameworkZones(document.RootElement, zones, null);
                else CollectJsonZones(document.RootElement, zones);
            }
            catch
            {
                // Invalid, protected, or unrelated files are expected in a mod folder.
            }
        }

        AddBatch(output, "provider:VisitAPI", visit.Resolve());
        AddBatch(output, "provider:VisitAPI:loot", visit.ResolveLoot(itemLinks));
        AddBatch(output, "fallback:structured-json", zones);
    }

    private static bool IsQuestZoneFile(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path).Replace("_", "").Replace("-", "");
        return name.Equals("questzones", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("customquestzones", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("objectspreviewzones", StringComparison.OrdinalIgnoreCase);
    }

    // Only explicitly named quest-zone files opt in to short aliases and inherited maps.
    // An arbitrary mod's ID + coordinates may be loot, a spawn or an unrelated marker.
    private static void CollectFrameworkZones(JsonElement node, List<ZoneSourceRecord> output, string? inheritedMap)
    {
        if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in node.EnumerateArray()) CollectFrameworkZones(item, output, inheritedMap);
            return;
        }
        if (node.ValueKind != JsonValueKind.Object) return;
        string map = GetJsonString(node, ["zoneLocation", "map", "location", "mapId"]);
        if (string.IsNullOrWhiteSpace(map)) map = inheritedMap ?? "";
        string id = GetJsonString(node, ["zoneId", "id", "triggerId"]);
        if (id.Length > 0 && map.Length > 0 &&
            TryGetJsonProperty(node, ["position", "center"], out var position) &&
            position.ValueKind == JsonValueKind.Object &&
            HasJsonCoordinate(position,"x") && HasJsonCoordinate(position,"y") && HasJsonCoordinate(position,"z"))
        {
            output.Add(new ZoneSourceRecord
            {
                Id = id.Trim(), Map = map.Trim(), Name = GetJsonString(node, ["name","zoneName"]),
                Type = GetJsonString(node, ["type","zoneType"]), Position = ReadJsonTransform(position),
                Rotation = ReadJsonTransformProperty(node, ["rotation"]),
                Scale = ReadJsonTransformProperty(node, ["scale","size"]), Groups = ReadJsonGroups(node)
            });
            return;
        }
        foreach (var property in node.EnumerateObject())
            CollectFrameworkZones(property.Value, output, map);
    }

    private static void CollectJsonZones(JsonElement element, List<ZoneSourceRecord> output)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (TryNormalizeJsonZone(element, out ZoneSourceRecord zone))
            {
                output.Add(zone);
                return;
            }

            foreach (JsonProperty property in element.EnumerateObject())
            {
                CollectJsonZones(property.Value, output);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement child in element.EnumerateArray())
            {
                CollectJsonZones(child, output);
            }
        }
    }

    private static bool TryNormalizeJsonZone(JsonElement element, out ZoneSourceRecord zone)
    {
        zone = null!;
        if (!TryGetJsonProperty(element, ["zoneId", "id"], out JsonElement idElement) ||
            !TryGetJsonProperty(element, ["zoneLocation", "location", "map"], out JsonElement mapElement) ||
            !TryGetJsonProperty(element, ["position"], out JsonElement positionElement) ||
            idElement.ValueKind != JsonValueKind.String ||
            mapElement.ValueKind != JsonValueKind.String ||
            positionElement.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        string id = idElement.GetString()?.Trim() ?? string.Empty;
        string map = mapElement.GetString()?.Trim() ?? string.Empty;
        if (id.Length == 0 || map.Length == 0 || !HasJsonCoordinate(positionElement, "x") ||
            !HasJsonCoordinate(positionElement, "y") || !HasJsonCoordinate(positionElement, "z"))
        {
            return false;
        }

        zone = new ZoneSourceRecord
        {
            Id = id,
            Name = GetJsonString(element, ["zoneName", "name"]),
            Map = map,
            Type = GetJsonString(element, ["zoneType", "type"]),
            Position = ReadJsonTransform(positionElement),
            Rotation = ReadJsonTransformProperty(element, ["rotation"]),
            Scale = ReadJsonTransformProperty(element, ["scale"]),
            Groups = ReadJsonGroups(element)
        };
        return true;
    }

    private static List<ZoneSourceBox> ReadJsonGroups(JsonElement element)
    {
        var groups = new List<ZoneSourceBox>();
        if (!TryGetJsonProperty(element, ["groupPosition", "groups"], out JsonElement groupElement) ||
            groupElement.ValueKind != JsonValueKind.Array)
        {
            return groups;
        }

        foreach (JsonElement child in groupElement.EnumerateArray())
        {
            if (child.ValueKind != JsonValueKind.Object)
            {
                continue;
            }
            groups.Add(new ZoneSourceBox
            {
                Position = ReadJsonTransformProperty(child, ["position"]),
                Rotation = ReadJsonTransformProperty(child, ["rotation"]),
                Scale = ReadJsonTransformProperty(child, ["scale"])
            });
        }
        return groups;
    }

    private static ZoneSourceTransform ReadJsonTransformProperty(
        JsonElement element,
        string[] names)
    {
        return TryGetJsonProperty(element, names, out JsonElement transform) &&
               transform.ValueKind == JsonValueKind.Object
            ? ReadJsonTransform(transform)
            : new ZoneSourceTransform();
    }

    private static ZoneSourceTransform ReadJsonTransform(JsonElement element)
    {
        return new ZoneSourceTransform
        {
            X = GetJsonDouble(element, "x"),
            Y = GetJsonDouble(element, "y"),
            Z = GetJsonDouble(element, "z"),
            W = GetJsonDouble(element, "w")
        };
    }

    private static bool HasJsonCoordinate(JsonElement element, string name)
    {
        if (!TryGetJsonProperty(element, [name], out var value)) return false;
        if (value.ValueKind == JsonValueKind.Number)
            return value.TryGetDouble(out double number) && double.IsFinite(number);
        return value.ValueKind == JsonValueKind.String &&
            double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) &&
            double.IsFinite(parsed);
    }

    private static double GetJsonDouble(JsonElement element, string name)
    {
        if (!TryGetJsonProperty(element, [name], out JsonElement value))
        {
            return 0d;
        }
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) && double.IsFinite(number))
        {
            return number;
        }
        return value.ValueKind == JsonValueKind.String && double.TryParse(
            value.GetString(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out number) && double.IsFinite(number)
            ? number
            : 0d;
    }

    private static string GetJsonString(JsonElement element, string[] names)
    {
        return TryGetJsonProperty(element, names, out JsonElement value) &&
               value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
    }

    private static bool TryGetJsonProperty(
        JsonElement element,
        string[] names,
        out JsonElement value)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (names.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static void AddObjectBatch(
        List<ZoneSourceBatch> output,
        string name,
        IEnumerable values)
    {
        var zones = new List<ZoneSourceRecord>();
        foreach (object? value in values)
        {
            if (value != null && TryNormalizeObjectZone(value, out ZoneSourceRecord zone))
            {
                zones.Add(zone);
            }
        }
        AddBatch(output, name, zones);
    }

    private static void AddBatch(
        List<ZoneSourceBatch> output,
        string name,
        IEnumerable<ZoneSourceRecord>? values)
    {
        if (values == null)
        {
            return;
        }
        List<ZoneSourceRecord> zones = values.Where(zone => zone != null).ToList();
        if (zones.Count > 0)
        {
            output.Add(new ZoneSourceBatch { Name = name, Zones = zones });
        }
    }

    private static bool TryNormalizeObjectZone(object value, out ZoneSourceRecord zone)
    {
        zone = null!;
        string id = ReadString(value, ["ZoneId", "Id"]).Trim();
        string map = ReadString(value, ["ZoneLocation", "Location", "Map"]).Trim();
        object? position = ReadMember(value, ["Position"]);
        if (id.Length == 0 || map.Length == 0 || position == null || !LooksLikeTransform(position.GetType()))
        {
            return false;
        }

        zone = new ZoneSourceRecord
        {
            Id = id,
            Name = ReadString(value, ["ZoneName", "Name"]),
            Map = map,
            Type = ReadString(value, ["ZoneType", "Type"]),
            Position = ReadObjectTransform(position),
            Rotation = ReadObjectTransform(ReadMember(value, ["Rotation"])),
            Scale = ReadObjectTransform(ReadMember(value, ["Scale"])),
            Groups = ReadObjectGroups(ReadMember(value, ["GroupPosition", "Groups"]))
        };
        return true;
    }

    private static List<ZoneSourceBox> ReadObjectGroups(object? value)
    {
        var groups = new List<ZoneSourceBox>();
        if (value is not IEnumerable values || value is string)
        {
            return groups;
        }
        foreach (object? group in values)
        {
            if (group == null)
            {
                continue;
            }
            groups.Add(new ZoneSourceBox
            {
                Position = ReadObjectTransform(ReadMember(group, ["Position"])),
                Rotation = ReadObjectTransform(ReadMember(group, ["Rotation"])),
                Scale = ReadObjectTransform(ReadMember(group, ["Scale"]))
            });
        }
        return groups;
    }

    private static ZoneSourceTransform ReadObjectTransform(object? value)
    {
        return value == null
            ? new ZoneSourceTransform()
            : new ZoneSourceTransform
            {
                X = ReadDouble(value, "X"),
                Y = ReadDouble(value, "Y"),
                Z = ReadDouble(value, "Z"),
                W = ReadDouble(value, "W")
            };
    }

    private static bool LooksLikeZoneType(Type type)
    {
        Type? positionType = FindMemberType(type, ["Position"]);
        return FindMemberType(type, ["ZoneId", "Id"]) != null &&
               FindMemberType(type, ["ZoneLocation", "Location", "Map"]) != null &&
               positionType != null && LooksLikeTransform(positionType);
    }

    private static bool LooksLikeTransform(Type type)
    {
        return FindMemberType(type, ["X"]) != null &&
               FindMemberType(type, ["Y"]) != null &&
               FindMemberType(type, ["Z"]) != null;
    }

    private static Type? FindMemberType(Type type, string[] names)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
                                   BindingFlags.NonPublic | BindingFlags.IgnoreCase;
        foreach (string name in names)
        {
            PropertyInfo? property = type.GetProperty(name, flags);
            if (property != null)
            {
                return property.PropertyType;
            }
            FieldInfo? field = type.GetField(name, flags);
            if (field != null)
            {
                return field.FieldType;
            }
        }
        return null;
    }

    private static object? ReadMember(object instance, string[] names)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
                                   BindingFlags.NonPublic | BindingFlags.IgnoreCase;
        Type type = instance.GetType();
        foreach (string name in names)
        {
            PropertyInfo? property = type.GetProperty(name, flags);
            if (property != null)
            {
                return property.GetValue(instance);
            }
            FieldInfo? field = type.GetField(name, flags);
            if (field != null)
            {
                return field.GetValue(instance);
            }
        }
        return null;
    }

    private static string ReadString(object instance, string[] names)
    {
        return Convert.ToString(ReadMember(instance, names), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static double ReadDouble(object instance, string name)
    {
        object? value = ReadMember(instance, [name]);
        return value is double number
            ? number
            : double.TryParse(
                Convert.ToString(value, CultureInfo.InvariantCulture),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsed)
                ? parsed
                : 0d;
    }

    private static bool TryGetEnumerableElementType(Type type, out Type? elementType)
    {
        if (type.IsArray)
        {
            elementType = type.GetElementType();
            return elementType != null;
        }

        Type? enumerableType = type.IsGenericType &&
                               type.GetGenericTypeDefinition() == typeof(IEnumerable<>)
            ? type
            : type.GetInterfaces().FirstOrDefault(candidate =>
                candidate.IsGenericType &&
                candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        elementType = enumerableType?.GetGenericArguments()[0];
        return elementType != null;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetExportedTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
        catch
        {
            return Array.Empty<Type>();
        }
    }

    internal static string? FindModsDirectory()
    {
        foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            DirectoryInfo? current = new(start);
            for (int depth = 0; current != null && depth < 5; depth++, current = current.Parent)
            {
                string candidate = Path.Combine(current.FullName, "user", "mods");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }
        }
        return null;
    }

    private static IEnumerable<string> EnumerateJsonFiles(string root)
    {
        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };
            return Directory.EnumerateFiles(root, "*", options)
                .Where(path => path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                               path.EndsWith(".jsonc", StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static string SafeSourceName(string? name)
    {
        return string.IsNullOrWhiteSpace(name) ? "unnamed" : name.Trim();
    }
}
