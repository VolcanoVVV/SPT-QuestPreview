using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Json;

namespace ObjectsPreview.Server;

[Injectable(InjectionType.Singleton)]
public sealed class ObjectsPreviewMetadataService(
    TemplateTable templateTable,
    IServiceProvider serviceProvider,
    JsonUtil jsonUtil)
{
    private readonly object _snapshotGate = new();
    private readonly Dictionary<int, MetadataEnvelope> _history = new();
    private MetadataEnvelope? _snapshot;
    private string _snapshotJson = "{}";
    private string _unchangedJson = "{}";
    private string _snapshotFingerprint = string.Empty;
    private int _revision;
#if SPT_5_BE
    private static readonly ZoneSourceRecord[] StoryTriggers = LoadStoryTriggers();

    private static ZoneSourceRecord[] LoadStoryTriggers()
    {
        using var stream = typeof(ObjectsPreviewMetadataService).Assembly.GetManifestResourceStream("StoryTriggers.json");
        return stream == null ? [] : JsonSerializer.Deserialize<ZoneSourceRecord[]>(stream) ?? [];
    }
#endif
    private readonly QuestItemLocations _locations = new();

    internal string BuildJson()
    {
        lock (_snapshotGate)
        {
            EnsureSnapshotLocked();
            return _snapshotJson;
        }
    }

    internal string BuildIncrementalJson(MetadataSyncRequest? request)
    {
        lock (_snapshotGate)
        {
            EnsureSnapshotLocked();
            MetadataEnvelope current = _snapshot!;
            int knownRevision = request?.KnownRevision ?? 0;
            if (knownRevision <= 0 || !_history.TryGetValue(knownRevision, out MetadataEnvelope? previous))
            {
                return _snapshotJson;
            }

            // A server restart may reuse a revision for a different set of mods.
            if (!string.IsNullOrEmpty(request?.KnownEtag) &&
                !string.Equals(previous.Etag, request.KnownEtag, StringComparison.Ordinal))
                return _snapshotJson;

            if (knownRevision == current.Revision) return _unchangedJson;

            return Serialize(BuildDelta(previous, current));
        }
    }

    private void EnsureSnapshotLocked()
    {
        MetadataEnvelope draft = BuildEnvelope();
        string fingerprint = Fingerprint(draft);
        if (_snapshot != null && string.Equals(fingerprint, _snapshotFingerprint, StringComparison.Ordinal))
        {
            return;
        }

        int revision = ++_revision;
        string etag = "\"" + fingerprint + "\"";
        MetadataEnvelope snapshot = new()
        {
            Revision = revision,
            Etag = etag,
            Full = true,
            GeneratedUtc = DateTime.UtcNow.ToString("O"),
            Quests = draft.Quests,
            LocationZoneIds = draft.LocationZoneIds,
            Zones = draft.Zones,
            Sources = draft.Sources
        };
        // Keep unchanged replies small. The client already has this snapshot's zone catalog.
        string full = Serialize(snapshot);
        string unchanged = Serialize(new MetadataEnvelope
        {
            Revision = revision, BaseRevision = revision, Etag = etag,
            Full = false, GeneratedUtc = snapshot.GeneratedUtc
        });
        _snapshot = snapshot;
        _snapshotFingerprint = fingerprint;
        _snapshotJson = full;
        _unchangedJson = unchanged;
        _history[revision] = snapshot;
        while (_history.Count > 4)
        {
            int oldest = _history.Keys.Min();
            _history.Remove(oldest);
        }
    }

    private string Serialize(MetadataEnvelope envelope) => jsonUtil.Serialize(envelope) ?? "{}";

    private static string Fingerprint(MetadataEnvelope envelope)
    {
        string canonical = JsonSerializer.Serialize(new
        {
            envelope.Quests,
            envelope.LocationZoneIds,
            envelope.Zones,
            envelope.Sources
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static MetadataEnvelope BuildDelta(MetadataEnvelope previous, MetadataEnvelope current)
    {
        var oldQuests = previous.Quests.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        var changedQuests = current.Quests.Where(item =>
            !oldQuests.TryGetValue(item.Id, out QuestMetadata? old) ||
            !string.Equals(JsonSerializer.Serialize(old), JsonSerializer.Serialize(item), StringComparison.Ordinal))
            .ToList();
        var removedQuests = oldQuests.Keys.Except(
            current.Quests.Select(item => item.Id), StringComparer.OrdinalIgnoreCase).ToList();

        var oldZones = previous.Zones.ToDictionary(ZoneKey, StringComparer.OrdinalIgnoreCase);
        var changedZones = current.Zones.Where(item =>
            !oldZones.TryGetValue(ZoneKey(item), out ZoneMetadata? old) ||
            !string.Equals(JsonSerializer.Serialize(old), JsonSerializer.Serialize(item), StringComparison.Ordinal))
            .ToList();
        var removedZones = oldZones.Keys.Except(
            current.Zones.Select(ZoneKey), StringComparer.OrdinalIgnoreCase).ToList();

        return new MetadataEnvelope
        {
            Revision = current.Revision,
            Etag = current.Etag,
            Full = false,
            BaseRevision = previous.Revision,
            GeneratedUtc = current.GeneratedUtc,
            Quests = changedQuests,
            Zones = changedZones,
            RemovedQuestIds = removedQuests,
            RemovedZoneKeys = removedZones,
            LocationZoneIds = current.LocationZoneIds,
            Sources = current.Sources
        };
    }

    private static string ZoneKey(ZoneMetadata zone) => zone.Map + "\0" + zone.Id;

    internal MetadataEnvelope BuildEnvelope()
    {
        var envelope = new MetadataEnvelope();
        var objectiveIdsByZone = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var questLinks = new Dictionary<string, Dictionary<string, HashSet<string>>>(StringComparer.OrdinalIgnoreCase);
        var dialogueGoals = new Dictionary<string, Dictionary<string, HashSet<string>>>(StringComparer.OrdinalIgnoreCase);
        var itemLinks = new Dictionary<string, Dictionary<string, HashSet<string>>>(StringComparer.OrdinalIgnoreCase);
        var storyItems = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
#if SPT_5_BE
        var storyZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
#endif
        foreach (var pair in templateTable.Quests.OrderBy(pair => pair.Key.ToString(), StringComparer.Ordinal))
        {
            var quest = pair.Value;
            var links = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            var items = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            var finishConditions = quest.Conditions?.AvailableForFinish ?? [];
            foreach (object condition in finishConditions)
            {
                string rootObjectiveId = ReadString(condition, "Id");
                // VisitAPI replaces a dialogue counter at load time. Keep variable IDs
                // out of the public zone index and only link the final objective.
                if (ReadString(condition, "ConditionType") == "GlobalVariableValue" &&
                    !string.IsNullOrWhiteSpace(rootObjectiveId))
                {
                    string questId = pair.Key.ToString();
                    if (!dialogueGoals.TryGetValue(questId, out var goals))
                        dialogueGoals[questId] = goals = new(StringComparer.OrdinalIgnoreCase);
                    AddZoneValues(ReadMember(condition, "Target"), [rootObjectiveId], goals);
                }
                CollectZoneObjectiveLinks(
                    condition,
                    rootObjectiveId,
                    links, items,
                    new HashSet<object>(ReferenceEqualityComparer.Instance));
            }

            if (items.Count != 0)
            {
                itemLinks[pair.Key.ToString()] = items;
            }
#if SPT_5_BE
            if (quest.IsStoryQuest == true)
            {
                foreach (var item in items) AddZoneLink(item.Key, item.Value, storyItems);
                storyZones.UnionWith(links.Keys);
            }
#endif

            if (links.Count != 0)
            {
                questLinks[pair.Key.ToString()] = links;
                foreach (var link in links)
                    AddZoneLink(link.Key, link.Value, objectiveIdsByZone);
            }

            envelope.Quests.Add(new QuestMetadata
            {
                Id = pair.Key.ToString(),
                TraderId = quest.TraderId.ToString(),
                Map = CanonicalMap(quest.Location)
            });
        }

        envelope.LocationZoneIds.AddRange(objectiveIdsByZone.Keys.OrderBy(id => id, StringComparer.Ordinal));
        var seenZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var batches = ZoneMetadataSourceDiscovery.Collect(serviceProvider, questLinks, itemLinks, dialogueGoals);
#if SPT_5_BE
        // Explicit providers win over the offline snapshot. Only export active definitions.
        var story = StoryTriggers.Where(zone => storyZones.Contains(zone.Id)).ToList();
        if (story.Count != 0)
            batches.Add(new ZoneSourceBatch { Name = "SPT:story-triggers", Zones = story });
#endif
        var pickups = _locations.Resolve(templateTable, itemLinks, storyItems);
        if (pickups.Count != 0)
            batches.Add(new ZoneSourceBatch { Name = "SPT:quest-items", Zones = pickups });
        foreach (ZoneSourceBatch batch in batches)
        {
            int accepted = 0;
            foreach (ZoneSourceRecord zone in batch.Zones)
            {
                string id = zone.Id.Trim();
                string map = CanonicalMap(zone.Map);
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(map) ||
                    !seenZones.Add(map + "\0" + id))
                {
                    continue;
                }

                envelope.Zones.Add(new ZoneMetadata
                {
                    Id = id,
                    Name = zone.Name,
                    Map = map,
                    Type = zone.Type,
                    Source = batch.Name,
                    Position = ConvertTransform(zone.Position),
                    Rotation = ConvertTransform(zone.Rotation),
                    Scale = ConvertTransform(zone.Scale),
                    Groups = zone.Groups.Select(group => new ZoneBoxMetadata
                    {
                        Position = ConvertTransform(group.Position),
                        Rotation = ConvertTransform(group.Rotation),
                        Scale = ConvertTransform(group.Scale)
                    }).ToList(),
                    ObjectiveIds = (zone.ObjectiveIds.Count > 0 ? zone.ObjectiveIds.AsEnumerable() :
                        objectiveIdsByZone.TryGetValue(id, out var ids) ? ids : Enumerable.Empty<string>())
                        .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase)
                        .Order(StringComparer.Ordinal).ToList()
                });
                accepted++;
            }

            if (accepted > 0)
            {
                envelope.Sources.Add(new ZoneSourceMetadata { Name = batch.Name, Count = accepted });
            }
        }

        return envelope;
    }

    private static void CollectZoneObjectiveLinks(
        object condition,
        string rootObjectiveId,
        Dictionary<string, HashSet<string>> objectiveIdsByZone,
        Dictionary<string, HashSet<string>> itemLinks,
        HashSet<object> visited)
    {
        if (condition == null || !visited.Add(condition))
        {
            return;
        }

        string conditionId = ReadString(condition, "Id");
        var objectiveIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddNonEmpty(rootObjectiveId, objectiveIds);
        AddNonEmpty(conditionId, objectiveIds);

        AddZoneValues(ReadMember(condition, "ZoneId"), objectiveIds, objectiveIdsByZone);
        AddZoneValues(ReadMember(condition, "ZoneIds"), objectiveIds, objectiveIdsByZone);
        AddZoneValues(ReadMember(condition, "Zones"), objectiveIds, objectiveIdsByZone);

        string conditionType = ReadString(condition, "ConditionType");
        if (conditionType is "FindItem" or "HandoverItem" or "HasItem" or "CompletableItem")
            AddZoneValues(ReadMember(condition, "Target"), objectiveIds, itemLinks);

        if (string.Equals(conditionType, "VisitPlace", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(conditionType, "LocationTrigger", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(conditionType, "SearchAndDestroy", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(conditionType, "LaunchFlare", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(conditionType, "InZone", StringComparison.OrdinalIgnoreCase))
        {
            AddZoneValues(ReadMember(condition, "Target"), objectiveIds, objectiveIdsByZone);
        }

        if (ReadMember(condition, "ExtensionData") is IDictionary extensionData)
        {
            foreach (DictionaryEntry pair in extensionData)
            {
                string key = Convert.ToString(pair.Key, CultureInfo.InvariantCulture) ?? string.Empty;
                if (string.Equals(key, "zoneId", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, "zoneIds", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, "zones", StringComparison.OrdinalIgnoreCase))
                {
                    AddZoneValues(pair.Value, objectiveIds, objectiveIdsByZone);
                }
            }
        }

        object? counter = ReadMember(condition, "Counter");
        CollectConditionChildren(
            counter == null ? null : ReadMember(counter, "Conditions"),
            rootObjectiveId,
            objectiveIdsByZone, itemLinks,
            visited);
        CollectConditionChildren(
            ReadMember(condition, "Conditions"),
            rootObjectiveId,
            objectiveIdsByZone, itemLinks,
            visited);
        CollectConditionChildren(
            ReadMember(condition, "ChildConditions"),
            rootObjectiveId,
            objectiveIdsByZone, itemLinks,
            visited);
    }

    private static void CollectConditionChildren(
        object? value,
        string rootObjectiveId,
        Dictionary<string, HashSet<string>> objectiveIdsByZone,
        Dictionary<string, HashSet<string>> itemLinks,
        HashSet<object> visited)
    {
        if (value is not IEnumerable values || value is string)
        {
            return;
        }

        foreach (object child in values)
        {
            if (child != null)
            {
                CollectZoneObjectiveLinks(child, rootObjectiveId, objectiveIdsByZone, itemLinks, visited);
            }
        }
    }

    private static void AddZoneValues(
        object? value,
        HashSet<string> objectiveIds,
        Dictionary<string, HashSet<string>> objectiveIdsByZone)
    {
        if (value == null)
        {
            return;
        }

        // SPT deserializes target (string or string[]) into this non-enumerable
        // wrapper. Treat both variants like their original JSON representation.
        if (value is ListOrT<string> target)
        {
            AddZoneValues(target.Item, objectiveIds, objectiveIdsByZone);
            AddZoneValues(target.List, objectiveIds, objectiveIdsByZone);
            return;
        }

        if (value is JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.String)
            {
                AddZoneLink(element.GetString(), objectiveIds, objectiveIdsByZone);
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement child in element.EnumerateArray())
                {
                    AddZoneValues(child, objectiveIds, objectiveIdsByZone);
                }
            }
            return;
        }

        if (value is string text)
        {
            AddZoneLink(text, objectiveIds, objectiveIdsByZone);
            return;
        }

        if (value is IEnumerable values)
        {
            foreach (object child in values)
            {
                AddZoneValues(child, objectiveIds, objectiveIdsByZone);
            }
        }
    }

    private static void AddZoneLink(
        string? zoneId,
        HashSet<string> objectiveIds,
        Dictionary<string, HashSet<string>> objectiveIdsByZone)
    {
        zoneId = (zoneId ?? string.Empty).Trim();
        if (zoneId.Length == 0 || objectiveIds.Count == 0)
        {
            return;
        }

        if (!objectiveIdsByZone.TryGetValue(zoneId, out HashSet<string>? linkedObjectives))
        {
            linkedObjectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            objectiveIdsByZone[zoneId] = linkedObjectives;
        }

        linkedObjectives.UnionWith(objectiveIds);
    }

    private static void AddNonEmpty(string? value, HashSet<string> output)
    {
        value = (value ?? string.Empty).Trim();
        if (value.Length > 0)
        {
            output.Add(value);
        }
    }

    private static object? ReadMember(object instance, string name)
    {
        Type type = instance.GetType();
        PropertyInfo? property = type.GetProperty(
            name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase);
        if (property != null)
        {
            return property.GetValue(instance);
        }

        FieldInfo? field = type.GetField(
            name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase);
        return field?.GetValue(instance);
    }

    private static string ReadString(object instance, string name)
    {
        return Convert.ToString(ReadMember(instance, name), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static TransformMetadata ConvertTransform(ZoneSourceTransform transform)
    {
        return new TransformMetadata
        {
            X = transform.X,
            Y = transform.Y,
            Z = transform.Z,
            W = transform.W
        };
    }

    internal static string CanonicalMap(string? location)
    {
        return (location ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "55f2d3fd4bdc2d5f408b4567" or "factory" or "factory4_day" => "factory4_day",
            "59fc81d786f774390775787e" or "factory4_night" => "factory4_night",
            "56f40101d2720b2a4d8b45d6" or "customs" or "bigmap" => "bigmap",
            "5704e3c2d2720bac5b8b4567" or "woods" => "Woods",
            "5704e4dad2720bb55b8b4567" or "lighthouse" => "Lighthouse",
            "5704e554d2720bac5b8b456e" or "shoreline" => "Shoreline",
            "5704e5fad2720bc05b8b4567" or "reserve" or "rezervbase" => "RezervBase",
            "5714dbc024597771384a510d" or "interchange" => "Interchange",
            "5714dc692459777137212e12" or "streets" or "tarkovstreets" => "TarkovStreets",
            "5b0fc42d86f7744a585f9105" or "lab" or "laboratory" => "laboratory",
            "653e6760052c01c1c805532f" or "ground-zero" or "sandbox" or
            "sandbox_start" or "sandbox_high" or "ground zero (tarkovdev)" => "Sandbox",
            "6733700029c367a3d40b02af" or "labyrinth" => "Labyrinth",
            _ => location?.Trim() ?? string.Empty
        };
    }
}
