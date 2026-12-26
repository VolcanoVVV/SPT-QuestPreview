using System.Text.Json;

namespace ObjectsPreview.Server;

internal static partial class ZoneMetadataSourceDiscovery
{
    internal sealed partial class VisitPackReader
    {
        private readonly Dictionary<string, HashSet<string>> _packQuests = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<QuestItemLocations.Pickup>> _loot = new(StringComparer.OrdinalIgnoreCase);

        private void ReadLootPart(string pack, string kind, JsonElement root)
        {
            if (root.ValueKind != JsonValueKind.Object) return;
            if (kind == "quests")
            {
                if (!_packQuests.TryGetValue(pack, out var ids)) _packQuests[pack] = ids = new(StringComparer.OrdinalIgnoreCase);
                foreach (var row in root.EnumerateObject())
                    if (row.Value.ValueKind == JsonValueKind.Object &&
                        string.Equals(row.Name, GetJsonString(row.Value, ["_id"]), StringComparison.OrdinalIgnoreCase))
                        ids.Add(row.Name);
                return;
            }
            if (!_loot.TryGetValue(pack, out var points)) _loot[pack] = points = [];
            foreach (var map in root.EnumerateObject())
                points.AddRange(QuestItemLocations.Parse(map.Name, map.Value));
        }

        // A pack can put an ordinary item at a specific location. Do not attach
        // that hint to another trader's unrelated quest for the same template.
        internal IEnumerable<ZoneSourceRecord> ResolveLoot(
            IReadOnlyDictionary<string, Dictionary<string, HashSet<string>>> itemLinks)
        {
            foreach (var pair in _loot.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (!_packQuests.TryGetValue(pair.Key, out var ids)) continue;
                var links = QuestItemLocations.Merge(ids.Where(itemLinks.ContainsKey).Select(id => itemLinks[id]));
                foreach (var zone in QuestItemLocations.Build(pair.Value, links, "visit/" + pair.Key))
                    yield return zone;
            }
        }
    }
}
