using System;
using System.Diagnostics;
using System.Text;
using ObjectsPreview.UI;

namespace ObjectsPreview
{
    // Timings describe this plugin's Update, not total Unity CPU or GPU time.
    // Keep a fixed histogram and arrays; format only at the end of a window.
    internal static class RuntimePerformance
    {
        internal enum Part { Settings, State, Hover, Callbacks, Rows, Tooltips, Components, Icons, Metadata, Geometry, Bind, Refresh }
        private static readonly long[] Maxima = new long[(int)Part.Refresh + 1];
        private static readonly int[] Intervals = new int[501];
        private static long _start, _previous, _total, _max, _maxInterval;
        private static long _lastUpdate, _lastGeometry, _previousGeometry, _beforeMaxInterval, _geometryBeforeMaxInterval;
        private static int _raidNumber;
        private static float _raidAt;
        private static double _peakAt;
        private static AreaLearningMode _mode;
        private static int _frames, _samples;
        private static bool _raid;
        internal static bool Enabled { get; private set; }

        internal static double Ms(long ticks) => ticks * 1000d / Stopwatch.Frequency;
        internal static long Begin(bool enable)
        {
            if (!enable)
            {
                if (Enabled) Reset();
                return 0;
            }
            Enabled = true;
            return Stopwatch.GetTimestamp();
        }

        internal static void SetRaid(bool inRaid, float now)
        {
            if (inRaid && !_raid)
            {
                _raidNumber++;
                _raidAt = now;
            }
            bool transition = _raid != inRaid;
            _raid = inRaid;
            if (!Enabled || (!transition && _start != 0 && _mode == Settings.Learning)) return;
            _mode = Settings.Learning;
            _previous = _start = _lastUpdate = _lastGeometry = 0;
            ClearWindow();
            ObjectsPreviewPlugin.LogInfo($"[perf] raid={inRaid} raidNo={_raidNumber} learning={_mode}");
        }

        internal static long StartPart() => Enabled ? Stopwatch.GetTimestamp() : 0;
        internal static void Record(Part part, long start)
        {
            if (!Enabled) return;
            int i = (int)part;
            long elapsed = Stopwatch.GetTimestamp() - start;
            Maxima[i] = Math.Max(Maxima[i], elapsed);
            if (part == Part.Geometry) _lastGeometry = elapsed;
        }

        internal static void End(long start, long end, float now)
        {
            if (!Enabled) return;
            if (_start == 0) _start = start;
            if (_previous != 0)
            {
                long interval = start - _previous;
                if (interval > _maxInterval)
                {
                    _maxInterval = interval;
                    _beforeMaxInterval = _lastUpdate;
                    _geometryBeforeMaxInterval = _previousGeometry;
                    _peakAt = _raid ? now - _raidAt : 0;
                }
                Intervals[(int)Math.Min(500, Math.Ceiling(Ms(interval)))]++;
                _samples++;
            }
            _previous = start;
            _previousGeometry = _lastGeometry;
            _lastGeometry = 0;
            long elapsed = _lastUpdate = end - start;
            _total += elapsed;
            _max = Math.Max(_max, elapsed);
            _frames++;
            if (start - _start < Stopwatch.Frequency * 10) return;
            int p95 = Percentile95(Intervals, _samples);
            var line = new StringBuilder($"[perf] raid={_raid} raidNo={_raidNumber} learning={_mode} frames={_frames} " +
                $"intervalP95Ms={p95}{(p95 == 500 ? "+" : "")} intervalMaxMs={Ms(_maxInterval):F2} " +
                $"peakAtRaidSec={_peakAt:F1} priorUpdateMs={Ms(_beforeMaxInterval):F3} priorGeometryMs={Ms(_geometryBeforeMaxInterval):F3} " +
                $"updateAvgMs={Ms(_total) / _frames:F3} updateMaxMs={Ms(_max):F3} peakMs");
            for (int i = 0; i < Maxima.Length; i++)
                if (Maxima[i] != 0) line.Append($" {(Part)i}={Ms(Maxima[i]):F3}");
            line.Append($" rows={ObjectiveRuntimeScheduler.Count} inventories={InventoryIndex.Count} " +
                $"tooltips={TooltipRuntimeScheduler.Count} components={RuntimeComponentScheduler.Count} " +
                $"tasks={RuntimeTaskPump.Count} iconsPending={UI.ItemIconCache.PendingCount}");
            ObjectsPreviewPlugin.LogInfo(line.ToString());
            ClearWindow();
            _start = start;
        }

        internal static int Percentile95(int[] histogram, int samples)
        {
            int count = 0;
            for (int i = 0; i < histogram.Length; i++)
            {
                count += histogram[i];
                if (count * 100 >= samples * 95) return i;
            }
            return histogram.Length - 1;
        }

        private static void ClearWindow()
        {
            _peakAt = 0;
            _beforeMaxInterval = _geometryBeforeMaxInterval = 0;
            _total = _max = _maxInterval = 0;
            _frames = _samples = 0;
            Array.Clear(Maxima, 0, Maxima.Length);
            Array.Clear(Intervals, 0, Intervals.Length);
        }

        internal static void Reset()
        {
            ClearWindow();
            Enabled = false;
            _start = _previous = _lastUpdate = _lastGeometry = _previousGeometry = 0;
        }
    }
}
