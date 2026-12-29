using System;
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.IO;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using ObjectsPreview.UI;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static partial class AreaGeometryProvider
    {
        // No Unity object survives a raid transition. Reuse a successful index,
        // including negative lookups, for all further requests on this map.
        private sealed class RaidCapture
        {
            internal GameWorld World;
            internal string Map;
            internal AreaLearningMode Mode;
            internal float ReadyAt;
            internal bool CatalogChanged;
            internal readonly HashSet<string> Requested = new(StringComparer.OrdinalIgnoreCase);
            internal readonly HashSet<string> Checked = new(StringComparer.OrdinalIgnoreCase);
            internal readonly Dictionary<string, List<TriggerWithId>> Index = new(StringComparer.OrdinalIgnoreCase);
            internal bool Indexed;
            internal bool Retried;
            internal List<string> Batch;
            internal IEnumerator<bool> Work;
            internal int Triggers, Colliders, Updated, Frames;
            internal long SearchTicks, TotalTicks, PeakTicks;
        }

        private static RaidCapture _raid;
        internal static bool HasWork => _raid?.Work != null;

        private static void ResetRaid()
        {
            _raid?.Work?.Dispose();
            _raid = null;
        }

        private static bool CanLearn => Settings.Learning != AreaLearningMode.Off && DynamicMapsBridge.IsAvailable;

        private static RaidCapture GetRaid(float now)
        {
            GameWorld world = Singleton<GameWorld>.Instance;
            if (world == null || world.MainPlayer == null) return null;
            string map = world.MainPlayer.Location;
            if (string.IsNullOrWhiteSpace(map)) return null;
            if (_raid == null || _raid.World != world || _raid.Mode != Settings.Learning ||
                !string.Equals(_raid.Map, map, StringComparison.OrdinalIgnoreCase))
            {
                ResetRaid();
                _raid = new RaidCapture
                {
                    World = world, Map = map, Mode = Settings.Learning, ReadyAt = now + 8f,
                    CatalogChanged = Settings.Learning == AreaLearningMode.Automatic
                };
            }
            return _raid;
        }

        // Called from the actual tooltip or navigation action only. Classifying a
        // quest (including location summaries) must never start a scene scan.
        internal static void RequestPreview(IList<string> ids, IList<string> maps)
        {
            if (ids == null || ids.Count == 0 || Settings.Learning != AreaLearningMode.OnDemand ||
                !DynamicMapsBridge.IsAvailable || !DynamicMapsBridge.IsInRaid) return;
            try
            {
                var raid = GetRaid(Time.unscaledTime);
                if (raid == null || !MapMatches(raid.Map, maps)) return;
                EnsureLoaded();
                MergeServerZoneGeometry();
                foreach (string id in ids)
                {
                    if (string.IsNullOrWhiteSpace(id) || raid.Checked.Contains(id)) continue;
                    string key = MakeKey(raid.Map, id);
                    if (!Records.ContainsKey(key) && !ServerRecords.ContainsKey(key))
                        raid.Requested.Add(id);
                }
            }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("area request", ex); }
        }

        // Idle checks run twice a second. While processing, validate the world and
        // settings before each slice, including if the player leaves during capture.
        internal static void Tick(bool inRaid, float now)
        {
            if (!inRaid || !CanLearn)
            {
                if (_raid != null) ResetRaid();
                return;
            }
            RaidCapture raid = GetRaid(now);
            if (raid == null) { ResetRaid(); return; }
            if (now < raid.ReadyAt) return;

            if (raid.Work == null)
            {
                if (raid.CatalogChanged)
                {
                    EnsureKnownZonesLoaded();
                    raid.CatalogChanged = false;
                    foreach (string id in KnownZoneIds)
                        if (!raid.Checked.Contains(id)) raid.Requested.Add(id);
                }
                if (raid.Requested.Count == 0) return;
                raid.Batch = new List<string>(raid.Requested);
                raid.Requested.Clear();
                raid.Colliders = raid.Updated = raid.Frames = 0;
                raid.SearchTicks = raid.TotalTicks = raid.PeakTicks = 0;
                raid.Work = Capture(raid, raid.Batch).GetEnumerator();
            }

            long start = Stopwatch.GetTimestamp();
            try
            {
                // The native lookup and GetComponentsInChildren calls are indivisible.
                // Yield between triggers, colliders and completed zones.
                for (int i = 0; i < 24; i++)
                {
                    if (!raid.Work.MoveNext())
                    {
                        raid.Work.Dispose();
                        raid.Work = null;
                        // Only completed searches can establish a negative result.
                        // A second hover during capture must not schedule the same work.
                        raid.Checked.UnionWith(raid.Batch);
                        raid.Requested.ExceptWith(raid.Batch);
                        raid.Batch = null;
                        raid.Retried = false;
                        break;
                    }
                    if (!raid.Work.Current || Stopwatch.GetTimestamp() - start >= Stopwatch.Frequency / 2000) break;
                }
            }
            catch (Exception ex)
            {
                raid.Work.Dispose();
                raid.Work = null;
                if (!raid.Indexed) raid.Index.Clear();
                // A scene can still be changing during the first lookup. Retry once,
                // then wait for a fresh request instead of polling a broken scene.
                if (!raid.Retried) raid.Requested.UnionWith(raid.Batch);
                else raid.Requested.ExceptWith(raid.Batch);
                raid.Retried = true;
                raid.Batch = null;
                raid.ReadyAt = now + 5f;
                ObjectsPreviewPlugin.WarnOnce("area capture", ex);
            }
            long elapsed = Stopwatch.GetTimestamp() - start;
            raid.TotalTicks += elapsed;
            raid.PeakTicks = Math.Max(raid.PeakTicks, elapsed);
            raid.Frames++;
            if (raid.Work == null && Settings.MeasurePerformance)
                ObjectsPreviewPlugin.LogInfo($"[perf] area map={raid.Map} mode={raid.Mode} triggers={raid.Triggers} " +
                    $"colliders={raid.Colliders} updated={raid.Updated} slices={raid.Frames} " +
                    $"searchMs={RuntimePerformance.Ms(raid.SearchTicks):F2} peakMs={RuntimePerformance.Ms(raid.PeakTicks):F2} " +
                    $"totalMs={RuntimePerformance.Ms(raid.TotalTicks):F2}");
        }

#if IL2CPP
        private static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<TriggerWithId> SceneTriggers()
        {
            // Include inactive scene objects, skip assets and keep the interop array
            // intact. Copying it to TriggerWithId[] creates every wrapper at once.
            try
            {
                var scene = UnityEngine.Object.FindObjectsByType<TriggerWithId>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (scene != null) return scene;
            }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("scene trigger lookup", ex); }
            return Resources.FindObjectsOfTypeAll<TriggerWithId>();
        }
#else
        private static TriggerWithId[] SceneTriggers() => Resources.FindObjectsOfTypeAll<TriggerWithId>();
#endif

        private static IEnumerable<bool> Capture(RaidCapture raid, List<string> batch)
        {
            EnsureLoaded();
            if (!raid.Indexed)
            {
                raid.Triggers = 0;
                yield return false; // separate cache load, native search and iteration
                long start = Stopwatch.GetTimestamp();
                var items = SceneTriggers();
                raid.SearchTicks = Stopwatch.GetTimestamp() - start;
                yield return false;
                int count = items.Length;
                for (int i = 0; i < count; i++)
                {
                    var trigger = items[i];
                    if (trigger != null)
                    {
                        string id = trigger.Id;
                        if (!string.IsNullOrWhiteSpace(id) && trigger.gameObject.scene.IsValid())
                        {
                            if (!raid.Index.TryGetValue(id, out var entries))
                                raid.Index[id] = entries = new List<TriggerWithId>();
                            entries.Add(trigger);
                            raid.Triggers++;
                        }
                    }
                    yield return true;
                }
                raid.Indexed = true;
            }

            var changed = new Dictionary<string, AreaRecord>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in batch)
            {
                yield return true;
                if (!raid.Index.TryGetValue(id, out var entries)) continue;
                var record = new AreaRecord
                {
                    ZoneId = id, MapInternalName = raid.Map, CapturedUtc = DateTime.UtcNow.ToString("o"), Exact = true
                };
                var seen = new HashSet<int>();
                foreach (var trigger in entries)
                {
                    if (trigger == null) continue;
                    var colliders = trigger.GetComponentsInChildren<Collider>(true);
                    yield return true;
                    int length = colliders.Length;
                    for (int j = 0; j < length; j++)
                    {
                        Collider collider = colliders[j];
                        if (collider != null && seen.Add(collider.GetInstanceID()))
                        {
                            raid.Colliders++;
                            ShapeRecord shape = BuildShape(collider, out bool exact);
                            if (shape != null && shape.Points.Count >= 3)
                            {
                                record.Shapes.Add(shape);
                                record.Exact &= exact;
                                record.CenterY += collider.bounds.center.y;
                                record.CenterSampleCount++;
                            }
                        }
                        yield return true;
                    }
                }
                if (record.Shapes.Count == 0) continue;
                record.CenterY /= record.CenterSampleCount;
                string key = MakeKey(raid.Map, id);
                if (!Records.TryGetValue(key, out AreaRecord existing) || !GeometryEquals(existing, record))
                    changed[key] = record;
            }

            // Publish complete records only. Cancelling a slice leaves the previous
            // snapshot intact and never persists a half-visited multi-trigger zone.
            if (changed.Count == 0) yield break;
            foreach (var pair in changed) Records[pair.Key] = pair.Value;
            raid.Updated = changed.Count;
            QueueSave();
        }

        private static Task _lastWrite = Task.CompletedTask;

        private static void QueueSave()
        {
            // Published DTOs are immutable. Resolve all Unity/BepInEx paths on the
            // main thread and serialize snapshots in order, even between raids.
            string path = GetCachePath();
            var cache = new AreaCacheFile { Version = 1, Areas = new List<AreaRecord>(Records.Values) };
            var write = _lastWrite.ContinueWith(_ => WriteSnapshot(path, cache),
                System.Threading.CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            _lastWrite = write;
            RuntimeTaskPump.Start(write, (result, error) =>
            {
                if (error != null) ObjectsPreviewPlugin.WarnOnce("area cache write", error);
                else if (Settings.MeasurePerformance)
                    ObjectsPreviewPlugin.LogInfo($"[perf] area writeMs={RuntimePerformance.Ms(result):F2} worker=true records={cache.Areas.Count}");
            });
        }

        private static long WriteSnapshot(string path, AreaCacheFile snapshot)
        {
            long start = Stopwatch.GetTimestamp();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, PreviewJson.Write(snapshot));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            return Stopwatch.GetTimestamp() - start;
        }
    }
}
