using System.Text;
using System.Text.Json;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace ObjectsPreview.Server;

// Offline hints only. Do not materialize hundreds of MB of lazy random-loot tables
// just to read the small forced-spawn section at the start of each 5.0 location.
internal sealed class QuestItemLocations
{
    internal readonly record struct Pickup(string Map, string Template, double X, double Y, double Z);
    private readonly Dictionary<string, (long Size, DateTime Modified, List<Pickup> Points)> _cache = new();

    internal List<ZoneSourceRecord> Resolve(TemplateTable table,
        IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>> quests, Dictionary<string, HashSet<string>> storyItems)
    {
        if (quests.Count == 0 || table.Items == null ||
            ZoneMetadataSourceDiscovery.FindModsDirectory() is not { } mods) return [];
        string root = Path.GetFullPath(Path.Combine(mods, "..", "..", "SPT_Data", "database", "locations"));
        if (!Directory.Exists(root)) return [];
        var links = Merge(quests.Values);
        var targets = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in table.Items)
        {
            var item = pair.Value;
            string id = pair.Key.ToString();
            if (!links.TryGetValue(id, out var ids)) continue;
            if (item?.Properties?.QuestItem == true)
                targets[id] = ids;
            else if (storyItems.TryGetValue(id, out var storyIds) &&
                     (item?.Name?.StartsWith("item_info_", StringComparison.Ordinal) == true ||
                      item?.Name?.StartsWith("item_quest_", StringComparison.Ordinal) == true))
                targets[id] = storyIds;
        }
        if (targets.Count == 0) return [];
        var points = new List<Pickup>();
        string[] directories;
        try { directories = Directory.GetDirectories(root); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
        foreach (string directory in directories.Order(StringComparer.Ordinal))
        {
            string map = Path.GetFileName(directory);
            if (map == "terminal") map = "Terminal";
            if (map == "icebreaker") map = "Icebreaker";
            if (map.EndsWith("_event", StringComparison.OrdinalIgnoreCase) || map == "sandbox_start") continue;
            var file = new FileInfo(Path.Combine(directory, "looseLoot.json"));
            try
            {
                if (!file.Exists) continue;
                if (!_cache.TryGetValue(directory, out var entry) ||
                    entry.Size != file.Length || entry.Modified != file.LastWriteTimeUtc)
                {
                    using var stream = file.OpenRead();
                    entry = (file.Length, file.LastWriteTimeUtc, ReadForced(stream,
                        map == "laboratory_dark" ? "laboratory" : map));
                    _cache[directory] = entry;
                }
                points.AddRange(entry.Points);
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                // An inaccessible location must not suppress the rest of the metadata.
            }
        }
        return Build(points, targets, "spt");
    }

    internal static Dictionary<string, HashSet<string>> Merge(IEnumerable<Dictionary<string, HashSet<string>>> quests)
    {
        var links = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var quest in quests)
        foreach (var pair in quest)
        {
            if (!links.TryGetValue(pair.Key, out var ids)) links[pair.Key] = ids = new(StringComparer.OrdinalIgnoreCase);
            ids.UnionWith(pair.Value);
        }
        return links;
    }

    internal static List<Pickup> ReadForced(Stream stream, string map)
    {
        byte[] buffer = new byte[256 * 1024];
        int length = 0;
        while (true)
        {
            length += stream.ReadAtLeast(buffer.AsSpan(length), buffer.Length - length, false);
            var data = buffer.AsSpan(0, length);
            var reader = new Utf8JsonReader(data.StartsWith(Encoding.UTF8.Preamble) ? data[3..] : data, false, default);
            while (reader.Read())
            {
                if (reader.CurrentDepth != 1 || reader.TokenType != JsonTokenType.PropertyName) continue;
                if (reader.ValueTextEquals("spawnpoints"u8)) return [];
                if (!reader.ValueTextEquals("spawnpointsForced"u8)) continue;
                if (!reader.Read() || !JsonDocument.TryParseValue(ref reader, out var doc)) break;
                using (doc) return Parse(map, doc.RootElement).ToList();
            }
            if (length < buffer.Length || length >= 4 * 1024 * 1024) return [];
            Array.Resize(ref buffer, length * 2);
        }
    }

    private static string Text(JsonElement obj, string key) =>
        obj.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    private static bool Enabled(JsonElement obj, string key) =>
        !obj.TryGetProperty(key, out var value) || (value.ValueKind == JsonValueKind.Number &&
            value.TryGetDouble(out double number) && double.IsFinite(number) && number > 0);

    internal static IEnumerable<Pickup> Parse(string map, JsonElement entries)
    {
        map = ObjectsPreviewMetadataService.CanonicalMap(map);
        if (map.Length == 0 || entries.ValueKind != JsonValueKind.Array) yield break;
        foreach (var spawn in entries.EnumerateArray())
        {
            if (spawn.ValueKind != JsonValueKind.Object || !Enabled(spawn, "probability") ||
                !spawn.TryGetProperty("template", out var t) || t.ValueKind != JsonValueKind.Object ||
                !t.TryGetProperty("Items", out var items) || items.ValueKind != JsonValueKind.Array) continue;
            string root = Text(t, "Root");
            if (root.Length == 0) continue;
            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || Text(item, "_id") != root) continue;
                string tpl = Text(item, "_tpl");
                if (tpl.Length == 0) break;
                if (t.TryGetProperty("IsGroupPosition", out var group) && group.ValueKind == JsonValueKind.True)
                {
                    if (t.TryGetProperty("GroupPositions", out var list) && list.ValueKind == JsonValueKind.Array)
                        foreach (var g in list.EnumerateArray())
                            if (g.ValueKind == JsonValueKind.Object && Enabled(g, "Weight") && Point(g, map, tpl) is { } p)
                                yield return p;
                }
                else if (Point(t, map, tpl) is { } single) yield return single;
                break;
            }
        }
    }

    private static Pickup? Point(JsonElement obj, string map, string tpl)
    {
        static double Axis(JsonElement p, string key) => p.TryGetProperty(key, out var v) &&
            v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double n) ? n : double.NaN;
        if (!obj.TryGetProperty("Position", out var p) || p.ValueKind != JsonValueKind.Object) return null;
        double x = Axis(p, "x"), y = Axis(p, "y"), z = Axis(p, "z");
        if (!(Math.Abs(x) < 100000 && Math.Abs(y) < 100000 && Math.Abs(z) < 100000) ||
            (x == 0 && y == 0 && z == 0)) return null;
        return new Pickup(map, tpl, x, y, z);
    }

    internal static List<ZoneSourceRecord> Build(IEnumerable<Pickup> points,
        Dictionary<string, HashSet<string>> links, string scope)
    {
        static ZoneSourceTransform Position(Pickup p) => new() { X = p.X, Y = p.Y, Z = p.Z };
        var result = new List<ZoneSourceRecord>();
        foreach (var g in points.Where(p => links.ContainsKey(p.Template)).Distinct().GroupBy(p => (p.Map, p.Template)))
        {
            result.Add(new ZoneSourceRecord
            {
                Id = $"@pickup/{scope}/{g.Key.Template}", Name = g.Key.Template, Type = "quest-item",
                Map = g.Key.Map, Position = Position(g.First()),
                Groups = g.Skip(1).Select(p => new ZoneSourceBox { Position = Position(p) }).ToList(),
                ObjectiveIds = links[g.Key.Template].Order(StringComparer.Ordinal).ToList()
            });
        }
        return result;
    }
}
