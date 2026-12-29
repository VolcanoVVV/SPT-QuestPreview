using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ObjectsPreview.UI;
#if !IL2CPP
using Newtonsoft.Json;
#endif
#if IL2CPP
using SPTushonka.Common.Http;
#else
using SPT.Common.Http;
#endif

namespace ObjectsPreview.Integrations
{
    internal sealed class ServerZoneMetadata
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("map")]
        public string Map { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("position")]
        public ServerTransformMetadata Position { get; set; }

        [JsonProperty("rotation")]
        public ServerTransformMetadata Rotation { get; set; }

        [JsonProperty("scale")]
        public ServerTransformMetadata Scale { get; set; }

        [JsonProperty("groups")]
        public List<ServerZoneBoxMetadata> Groups { get; set; }

        [JsonProperty("objectiveIds")]
        public List<string> ObjectiveIds { get; set; }
    }

    internal sealed class ServerZoneBoxMetadata
    {
        [JsonProperty("position")]
        public ServerTransformMetadata Position { get; set; }

        [JsonProperty("rotation")]
        public ServerTransformMetadata Rotation { get; set; }

        [JsonProperty("scale")]
        public ServerTransformMetadata Scale { get; set; }
    }

    internal sealed class ServerTransformMetadata
    {
        [JsonProperty("x")]
        public double X { get; set; }

        [JsonProperty("y")]
        public double Y { get; set; }

        [JsonProperty("z")]
        public double Z { get; set; }

        [JsonProperty("w")]
        public double W { get; set; }
    }

    internal static class ServerMetadataProvider
    {
        private const string MetadataRoute = "/objects-preview/metadata";
        private const string MetadataDeltaRoute = "/objects-preview/metadata/delta";
        private const int SupportedSchemaVersion = 1;
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(60);

        private static readonly object Gate = new object();
        private static Dictionary<string, List<string>> _mapsByQuest =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private static List<ServerZoneMetadata> _zones = new List<ServerZoneMetadata>();
        private static bool _started;
        private static bool _loading;
        private static bool _loaded;
        private static bool _refreshRequested;
        private static int _revision;
        private static int _serverRevision;
        private static string _serverEtag;
        private static int _generation;
        private static int _failedAttempts;
        private static DateTime _nextAttemptUtc;
        private static bool _deltaSupported = true;

        internal static int Revision
        {
            get
            {
                lock (Gate)
                {
                    return _revision;
                }
            }
        }

        internal static void BeginLoad()
        {
            lock (Gate)
            {
                if (_started)
                {
                    return;
                }
                _started = true;
                _loading = false;
                _loaded = false;
                _failedAttempts = 0;
                _nextAttemptUtc = DateTime.UtcNow.AddSeconds(5);
                _serverRevision = 0;
                _serverEtag = null;
                _deltaSupported = true;
            }
        }

        internal static bool ShouldPoll(bool inRaid, bool loaded) => !inRaid || !loaded;

        internal static void Tick(bool inRaid)
        {
            int generation;
            lock (Gate)
            {
                if (!_started || _loading || !ShouldPoll(inRaid, _loaded) || DateTime.UtcNow < _nextAttemptUtc) return;

                // BepInEx Awake runs before the SPT HTTP client is ready. The Host
                // compatibility field is not populated on every SPT 4.1 path, so
                // it must not be used as the readiness gate.
                if (RequestHandler.HttpClient == null)
                {
                    return;
                }

                _loading = true;
                generation = _generation;
            }

            try { LoadAsync(generation); }
            catch (Exception ex)
            {
                LogLoadFailure(generation, ex);
                ScheduleRetry(generation);
                FinishLoading(generation);
            }
        }

        internal static void Shutdown()
        {
            lock (Gate)
            {
                _generation++;
                _started = false;
                _loading = false;
                _loaded = false;
                _refreshRequested = false;
                _failedAttempts = 0;
                _nextAttemptUtc = DateTime.MinValue;
                _mapsByQuest = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                _zones = new List<ServerZoneMetadata>();
                _serverRevision = 0;
                _serverEtag = null;
                _deltaSupported = true;
                _revision++;
            }
        }

        internal static bool ConsumeRefreshRequest()
        {
            lock (Gate)
            {
                bool requested = _refreshRequested;
                _refreshRequested = false;
                return requested;
            }
        }

        internal static void AddQuestMaps(string questId, List<string> output)
        {
            if (string.IsNullOrEmpty(questId) || output == null)
            {
                return;
            }

            lock (Gate)
            {
                if (!_mapsByQuest.TryGetValue(questId, out List<string> maps))
                {
                    return;
                }
                for (int i = 0; i < maps.Count; i++)
                {
                    if (!ContainsIgnoreCase(output, maps[i]))
                    {
                        output.Add(maps[i]);
                    }
                }
            }
        }

        internal static bool TryGetZonesAfter(
            int knownRevision,
            out int revision,
            out List<ServerZoneMetadata> zones)
        {
            lock (Gate)
            {
                revision = _revision;
                if (knownRevision == _revision)
                {
                    zones = null;
                    return false;
                }

                zones = new List<ServerZoneMetadata>(_zones);
                return true;
            }
        }

        private static void LoadAsync(int generation)
        {
            int knownRevision;
            string knownEtag;
            bool useDelta;
            lock (Gate)
            {
                knownRevision = _serverRevision;
                knownEtag = _serverEtag;
                useDelta = _loaded && _deltaSupported && knownRevision > 0;
            }

            RuntimeTaskPump.Start(
                LoadJsonAsync(useDelta, knownRevision, knownEtag, generation),
                (json, error) =>
                {
                    try { CompleteLoad(generation, useDelta, json, error); }
                    catch (Exception ex)
                    {
                        LogLoadFailure(generation, ex);
                        ScheduleRetry(generation);
                        FinishLoading(generation);
                    }
                });
        }

        private static async Task<string> LoadJsonAsync(bool useDelta, int knownRevision, string knownEtag, int generation)
        {
            // SPT responses may be Zlib-compressed. GetJsonAsync applies SPT's
            // decompression and status handling before decoding UTF-8 JSON.
            if (!useDelta)
                return await RequestHandler.GetJsonAsync(MetadataRoute);

            try
            {
                return await RequestHandler.PostJsonAsync(
                    MetadataDeltaRoute,
                    PreviewJson.Write(new MetadataSyncRequest
                    {
                        KnownRevision = knownRevision,
                        Etag = knownEtag
                    }));
            }
            catch
            {
                lock (Gate)
                {
                    if (generation != _generation) return null;
                    _deltaSupported = false;
                }
                return await RequestHandler.GetJsonAsync(MetadataRoute);
            }
        }

        private static void CompleteLoad(int generation, bool usedDelta, string json, Exception error)
        {
            if (error != null)
            {
                LogLoadFailure(generation, error);
                ScheduleRetry(generation);
                FinishLoading(generation);
                return;
            }

            lock (Gate) if (generation != _generation) return;
            bool applied = ApplyJsonGeneration(json, generation);
            if (!applied && usedDelta)
            {
                // A stale delta can only be recovered by replacing the local
                // snapshot with the stable full endpoint.
                lock (Gate) _deltaSupported = false;
                RuntimeTaskPump.Start(
                    RequestHandler.GetJsonAsync(MetadataRoute),
                    (full, fullError) =>
                    {
                        try
                        {
                            if (fullError != null || !ApplyJsonGeneration(full, generation))
                            {
                                LogLoadFailure(generation, fullError ??
                                    new InvalidOperationException("Full metadata snapshot was rejected."));
                                ScheduleRetry(generation);
                            }
                        }
                        catch (Exception ex)
                        {
                            LogLoadFailure(generation, ex);
                            ScheduleRetry(generation);
                        }
                        finally { FinishLoading(generation); }
                    });
                return;
            }

            if (!applied)
                ScheduleRetry(generation);
            FinishLoading(generation);
        }

        private static void LogLoadFailure(int generation, Exception ex)
        {
            bool firstFailure;
            lock (Gate)
                firstFailure = generation == _generation && _failedAttempts == 0;
            string message = ex?.Message ?? "unknown error";
            if (firstFailure)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "ObjectsPreview.Server metadata could not be read; client fallbacks remain active: " +
                    message);
            }
            else
            {
                ObjectsPreviewPlugin.LogDebug("ObjectsPreview.Server metadata retry failed: " + message);
            }
        }

        private static void FinishLoading(int generation)
        {
            lock (Gate)
            {
                if (generation == _generation)
                    _loading = false;
            }
        }

        private static void ScheduleRetry(int generation)
        {
            lock (Gate)
            {
                if (generation != _generation || !_started)
                {
                    return;
                }

                _failedAttempts++;
                int delaySeconds = Math.Min(60, 3 * (1 << Math.Min(_failedAttempts - 1, 4)));
                _nextAttemptUtc = DateTime.UtcNow.AddSeconds(delaySeconds);
            }
        }

        internal static bool ApplyJson(string json)
        {
            return ApplyJsonGeneration(json, _generation);
        }

        private static bool ApplyJsonGeneration(string json, int generation)
        {
            ServerMetadataEnvelope envelope;
            try { envelope = PreviewJson.Read<ServerMetadataEnvelope>(json); }
            catch (Exception ex)
            {
                LogLoadFailure(generation, ex);
                return false;
            }
            if (envelope == null || envelope.SchemaVersion != SupportedSchemaVersion)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "ObjectsPreview.Server returned an unsupported metadata schema.");
                return false;
            }

            // A matching snapshot needs neither a new dictionary nor a UI rebind.
            // Revision alone is unsafe across server restarts.
            lock (Gate)
            {
                if (generation != _generation) return false;
                if (_loaded && _serverRevision > 0 && envelope.Revision == _serverRevision &&
                    !string.IsNullOrEmpty(_serverEtag) && envelope.Etag == _serverEtag &&
                    (envelope.Full || (envelope.BaseRevision == _serverRevision &&
                        !(envelope.Quests?.Count > 0 || envelope.Zones?.Count > 0 ||
                          envelope.RemovedQuestIds?.Count > 0 || envelope.RemovedZoneKeys?.Count > 0))))
                {
                    _failedAttempts = 0;
                    _nextAttemptUtc = DateTime.UtcNow.Add(RefreshInterval);
                    return true;
                }
                if (!envelope.Full && (!_loaded || envelope.Revision <= _serverRevision)) return false;
            }

            Dictionary<string, List<string>> mapsByQuest;
            List<ServerZoneMetadata> zones;
            bool changed = envelope.Full || envelope.Revision == 0;
            if (!envelope.Full)
            {
                lock (Gate)
                {
                    if (generation != _generation ||
                        (envelope.BaseRevision.HasValue && envelope.BaseRevision.Value != _serverRevision))
                    {
                        return false;
                    }
                    mapsByQuest = CloneMaps(_mapsByQuest);
                    zones = new List<ServerZoneMetadata>(_zones);
                }
            }
            else
            {
                mapsByQuest = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                if (envelope.Quests != null)
                {
                    for (int i = 0; i < envelope.Quests.Count; i++)
                    {
                        ServerQuestMetadata quest = envelope.Quests[i];
                        if (quest == null || string.IsNullOrEmpty(quest.Id) || string.IsNullOrEmpty(quest.Map))
                            continue;
                        mapsByQuest[quest.Id] = new List<string> { quest.Map };
                    }
                }
                zones = envelope.Zones == null
                    ? new List<ServerZoneMetadata>()
                    : new List<ServerZoneMetadata>(envelope.Zones);
            }

            if (!envelope.Full)
            {
                if (envelope.RemovedQuestIds != null)
                    foreach (string id in envelope.RemovedQuestIds) mapsByQuest.Remove(id);
                MergeQuestMaps(mapsByQuest, envelope.Quests);
                MergeZones(zones, envelope.Zones, envelope.RemovedZoneKeys);
            }

            int nextServerRevision;
            List<string> locationZoneIds = envelope.LocationZoneIds ?? new List<string>();
            lock (Gate)
            {
                if (generation != _generation)
                {
                    return false;
                }
                _mapsByQuest = mapsByQuest;
                _zones = zones;
                _loaded = true;
                _failedAttempts = 0;
                nextServerRevision = envelope.Revision > 0 ? envelope.Revision : _serverRevision + 1;
                changed = changed || nextServerRevision != _serverRevision;
                _serverRevision = nextServerRevision;
                _serverEtag = envelope.Etag;
                _nextAttemptUtc = DateTime.UtcNow.Add(RefreshInterval);
                if (changed) _revision++;
                _refreshRequested |= changed;
            }

            AreaGeometryProvider.RegisterZones(locationZoneIds);

            ObjectsPreviewPlugin.LogInfo(string.Format(
                "Loaded server metadata: quests={0}, zones={1}, component={2}, sources={3}",
                mapsByQuest.Count,
                zones.Count,
                envelope.ComponentVersion,
                FormatSources(envelope.Sources)));
            return true;
        }

        private static Dictionary<string, List<string>> CloneMaps(Dictionary<string, List<string>> source)
        {
            var clone = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, List<string>> pair in source)
                clone[pair.Key] = new List<string>(pair.Value);
            return clone;
        }

        private static void MergeQuestMaps(Dictionary<string, List<string>> maps, List<ServerQuestMetadata> quests)
        {
            if (quests == null) return;
            foreach (ServerQuestMetadata quest in quests)
            {
                if (quest == null || string.IsNullOrEmpty(quest.Id)) continue;
                if (string.IsNullOrWhiteSpace(quest.Map)) maps.Remove(quest.Id);
                else maps[quest.Id] = new List<string> { quest.Map };
            }
        }

        private static void MergeZones(List<ServerZoneMetadata> zones, List<ServerZoneMetadata> changed,
            List<string> removed)
        {
            if (removed != null)
                zones.RemoveAll(zone => ContainsZoneKeyIgnoreCase(removed, ZoneKey(zone)));
            if (changed == null) return;
            foreach (ServerZoneMetadata zone in changed)
            {
                if (zone == null) continue;
                string key = ZoneKey(zone);
                zones.RemoveAll(existing => string.Equals(ZoneKey(existing), key, StringComparison.OrdinalIgnoreCase));
                zones.Add(zone);
            }
        }

        private static string ZoneKey(ServerZoneMetadata zone) =>
            (zone?.Map ?? string.Empty) + "\0" + (zone?.Id ?? string.Empty);

        private static bool ContainsZoneKeyIgnoreCase(List<string> values, string candidate)
        {
            for (int i = 0; i < values.Count; i++)
                if (string.Equals(values[i], candidate, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string FormatSources(List<ServerMetadataSource> sources)
        {
            if (sources == null || sources.Count == 0)
            {
                return "none";
            }

            var values = new List<string>();
            for (int i = 0; i < sources.Count; i++)
            {
                ServerMetadataSource source = sources[i];
                if (source != null && !string.IsNullOrEmpty(source.Name))
                {
                    values.Add(source.Name + ":" + source.Count);
                }
            }
            return values.Count == 0 ? "none" : string.Join(", ", values.ToArray());
        }

        private static bool ContainsIgnoreCase(List<string> values, string candidate)
        {
            for (int i = 0; i < values.Count; i++)
            {
                if (string.Equals(values[i], candidate, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private sealed class ServerMetadataEnvelope
        {
            [JsonProperty("schemaVersion")]
            public int SchemaVersion { get; set; }

            [JsonProperty("componentVersion")]
            public string ComponentVersion { get; set; }

            [JsonProperty("revision")]
            public int Revision { get; set; }

            [JsonProperty("etag")]
            public string Etag { get; set; }

            [JsonProperty("full")]
            public bool Full { get; set; } = true;

            [JsonProperty("baseRevision")]
            public int? BaseRevision { get; set; }

            [JsonProperty("quests")]
            public List<ServerQuestMetadata> Quests { get; set; }

            [JsonProperty("locationZoneIds")]
            public List<string> LocationZoneIds { get; set; }

            [JsonProperty("zones")]
            public List<ServerZoneMetadata> Zones { get; set; }

            [JsonProperty("sources")]
            public List<ServerMetadataSource> Sources { get; set; }

            [JsonProperty("removedQuestIds")]
            public List<string> RemovedQuestIds { get; set; }

            [JsonProperty("removedZoneKeys")]
            public List<string> RemovedZoneKeys { get; set; }
        }

        private sealed class MetadataSyncRequest
        {
            [JsonProperty("knownRevision")]
            public int KnownRevision { get; set; }

            [JsonProperty("knownEtag")]
            public string Etag { get; set; }
        }

        private sealed class ServerMetadataSource
        {
            [JsonProperty("name")]
            public string Name { get; set; }

            [JsonProperty("count")]
            public int Count { get; set; }
        }

        private sealed class ServerQuestMetadata
        {
            [JsonProperty("id")]
            public string Id { get; set; }

            [JsonProperty("map")]
            public string Map { get; set; }
        }
    }
}
