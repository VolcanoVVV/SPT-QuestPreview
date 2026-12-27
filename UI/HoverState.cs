using System;

namespace ObjectsPreview.UI
{
    // One timeline for the current owner. No delayed delegates retain recycled rows.
    internal sealed class HoverState
    {
        private float _entered;
        private bool _active;
        internal bool Visible { get; private set; }
        internal bool Expanded { get; private set; }
        internal bool Pinned { get; private set; }

        internal void Begin(float now)
        {
            Reset();
            _entered = now;
            _active = true;
        }

        internal void MarkVisible()
        {
            Visible = _active;
            if (_active && Settings.Display == DisplayMode.Detailed) Expanded = true;
        }

        internal bool Advance(float now, float delay, float hold, DisplayMode mode, bool shift)
        {
            if (!_active || Expanded) return false;
            float elapsed = now - _entered;
            if (shift || (mode == DisplayMode.Smart && elapsed >= Math.Max(delay, hold)) ||
                (mode == DisplayMode.Detailed && elapsed >= delay))
            {
                Visible = Expanded = true;
                return true;
            }
            if (Visible || elapsed < delay) return false;
            Visible = true;
            return true;
        }

        internal bool Pin()
        {
            if (!_active || Pinned) return false;
            bool render = !Expanded;
            Pinned = Expanded = Visible = true;
            return render;
        }

        internal void Reset() => _active = Pinned = Expanded = Visible = false;

        internal static int NextPage(int current, int count, int step) =>
            count <= 1 ? 0 : (current + (step < 0 ? count - 1 : 1)) % count;
    }
}
