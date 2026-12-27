using System.Text.Json;

namespace ObjectsPreview.Server;

internal static partial class ZoneMetadataSourceDiscovery
{
    // Never resolve visitapi_new_trigger globally. Only an individual quest can disambiguate it.
    internal sealed partial class VisitPackReader(IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>> quests)
    {
        private const string EventTarget = "visitapi_new_trigger";
        internal IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>>? DialogueGoals { get; init; }
        private readonly HashSet<string> _targets = new(quests.Values.SelectMany(q => q.Keys), StringComparer.OrdinalIgnoreCase);
        private readonly List<ZoneSourceRecord> _zones = [];
        private readonly Dictionary<(string Pack, string Trader, string Quest), string> _finish = [];
        private readonly HashSet<(string Pack, string Trader, string Quest, string Variable)> _actions = [];
        private readonly List<(string Pack, string Trader, string Quest, ZoneSourceRecord Zone)> _dialogs = [];

        internal bool TryRead(string relative, string path)
        {
            string[] parts = relative.Replace('\\', '/').Split('/');
            if (parts.Length < 5 || !parts[0].Equals("VisitAPI-Server", StringComparison.OrdinalIgnoreCase) ||
                !parts[1].Equals("packs", StringComparison.OrdinalIgnoreCase)) return false;
            string kind = parts[3].ToLowerInvariant();
            if (kind is not ("zones" or "finish" or "dialogue" or "quests" or "loot")) return false;
            if ((kind is "finish" or "dialogue") && !_targets.Contains(EventTarget) &&
                DialogueGoals is not { Count: > 0 }) return true;
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
            {
                AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip
            });
            ReadPart(parts[2], Path.GetFileNameWithoutExtension(path), kind, doc.RootElement);
            return true;
        }

        private static IEnumerable<JsonElement> Objects(JsonElement node, string key)
        {
            if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty(key, out var array) ||
                array.ValueKind != JsonValueKind.Array) yield break;
            foreach (var item in array.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object) yield return item;
        }

        internal void ReadPart(string pack, string trader, string kind, JsonElement root)
        {
            if (kind is "quests" or "loot")
            {
                ReadLootPart(pack, kind, root);
                return;
            }
            if (kind == "finish" && root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("variable", out var vars) && vars.ValueKind == JsonValueKind.Object)
            {
                foreach (var entry in vars.EnumerateObject())
                    if (entry.Value.ValueKind == JsonValueKind.String &&
                        (quests.ContainsKey(entry.Name) || DialogueGoals?.ContainsKey(entry.Name) == true))
                        _finish[(pack, trader, entry.Name)] = entry.Value.GetString()!;
            }
            if (kind == "dialogue")
            {
                foreach (var dialog in Objects(root, "elements"))
                foreach (var line in Objects(dialog, "Lines"))
                foreach (var action in Objects(line, "Actions"))
                {
                    if (GetJsonString(action, ["type"]) != "SetVariable" ||
                        GetJsonString(action, ["saveScope"]) != "Profile" ||
                        GetJsonDouble(action, "value") != 1 || !line.TryGetProperty("Trigger", out var trigger)) continue;
                    string variable = GetJsonString(action, ["variableId"]);
                    if (variable.Length == 0) continue;
                    foreach (var group in Objects(trigger, "Conditions"))
                    foreach (var condition in Objects(group, "Conditions"))
                        if (GetJsonString(condition, ["type"]) == "QuestStatus")
                            _actions.Add((pack, trader, GetJsonString(condition, ["QuestId"]), variable));
                }
            }
            if (kind != "zones" || root.ValueKind != JsonValueKind.Array) return;
            foreach (var node in root.EnumerateArray())
            {
                if (node.ValueKind != JsonValueKind.Object) continue;
                string id = GetJsonString(node, ["id"]).Trim();
                string type = GetJsonString(node, ["type"]).ToLowerInvariant();
                if (type is not ("visit" or "placeitem" or "dialog") || id.Length == 0 ||
                    id.Equals(EventTarget, StringComparison.OrdinalIgnoreCase) ||
                    (type != "dialog" && !_targets.Contains(id)) ||
                    !node.TryGetProperty("locations", out var maps) || maps.ValueKind != JsonValueKind.Array ||
                    !node.TryGetProperty("position", out var pos) || pos.ValueKind != JsonValueKind.Object ||
                    !HasJsonCoordinate(pos, "x") || !HasJsonCoordinate(pos, "y") || !HasJsonCoordinate(pos, "z")) continue;
                var position = ReadJsonTransform(pos);
                var size = ReadJsonTransformProperty(node, ["size"]);
                var rotation = ReadJsonTransformProperty(node, ["rotation"]);
                // The wire contract uses Unity yaw in degrees. VisitAPI stores a quaternion.
                if (node.TryGetProperty("rotation", out var rot) && rot.ValueKind == JsonValueKind.Object &&
                    rot.TryGetProperty("w", out _))
                {
                    var q = rotation;
                    rotation = new ZoneSourceTransform { Y = Math.Atan2(2 * (q.W * q.Y + q.X * q.Z),
                        1 - 2 * (q.X * q.X + q.Y * q.Y)) * 180 / Math.PI };
                }
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var location in maps.EnumerateArray())
                {
                    if (location.ValueKind != JsonValueKind.String) continue;
                    string map = ObjectsPreviewMetadataService.CanonicalMap(location.GetString());
                    if (map.Length == 0 || map.Equals("hideout", StringComparison.OrdinalIgnoreCase) ||
                        map.Equals("any", StringComparison.OrdinalIgnoreCase) || !seen.Add(map)) continue;
                    var zone = new ZoneSourceRecord
                    {
                        Id = id, Map = map, Type = type, Position = position, Scale = size, Rotation = rotation
                    };
                    if (type != "dialog") { _zones.Add(zone); continue; }
                    if (GetJsonString(node, ["trader"]) != trader || GetJsonString(node, ["node"]).Length == 0) continue;
                    foreach (var gate in Objects(node, "onceQuests"))
                    {
                        string quest = GetJsonString(gate, ["id"]);
                        if (gate.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.Array &&
                            status.EnumerateArray().Any(s => s.ValueKind == JsonValueKind.String && s.GetString() == "Started"))
                            _dialogs.Add((pack, trader, quest, zone));
                    }
                }
            }
        }

        internal IEnumerable<ZoneSourceRecord> Resolve()
        {
            // Conflicting packs with the same map + ID cannot be represented by the wire key.
            foreach (var group in _zones.GroupBy(z => (z.Map.ToUpperInvariant(), z.Id.ToUpperInvariant())))
                if (group.Count() == 1) yield return group.First();
            foreach (var group in _dialogs.GroupBy(d => d.Quest))
            {
                if (group.Count() != 1) continue;
                var (pack, trader, quest, zone) = group.First();
                if (!_finish.TryGetValue((pack, trader, quest), out string? variable) ||
                    !_actions.Contains((pack, trader, quest, variable))) continue;
                HashSet<string>? ids;
                if (DialogueGoals != null && DialogueGoals.TryGetValue(quest, out var goals))
                {
                    if (!goals.TryGetValue(variable, out ids) || ids.Count != 1) continue;
                }
                else if (!quests.TryGetValue(quest, out var links) ||
                    !links.TryGetValue(EventTarget, out ids) || ids.Count is 0 or > 2) continue;
                zone.ObjectiveIds.Clear();
                zone.ObjectiveIds.AddRange(ids);
                yield return zone;
            }
        }
    }
}
