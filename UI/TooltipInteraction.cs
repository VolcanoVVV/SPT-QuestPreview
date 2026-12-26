using System;

namespace ObjectsPreview.UI
{
    // Shared by every preview tile. A new page or a different tile disarms the first click.
    internal sealed class TileClicks
    {
        private string _key;
        private float _when;
        internal void Reset() => _key = null;

        internal bool Click(string key, float now, float interval)
        {
            if (string.IsNullOrEmpty(key)) { Reset(); return false; }
            bool open = key == _key && now >= _when && now - _when <= interval;
            _key = open ? null : key;
            _when = now;
            return open;
        }
    }

    internal static class TooltipInteraction
    {
        internal static float ScrollPage(float offset, float delta, float height, float overflow)
        {
            float stride = Math.Max(1f, height - Math.Min(38f, height * .2f));
            return Math.Clamp(offset - Math.Sign(delta) * stride, 0f, Math.Max(0f, overflow));
        }

        internal static string Range(string method, int distance, bool compact)
        {
            string value = distance + UiText.Meters;
            string shortValue = distance + "m";
            return method switch
            {
                "LessOrEqual" or "<=" or "≤" => compact ? "≤" + shortValue : value + UiText.Within,
                "MoreOrEqual" or ">=" or "≥" => compact ? "≥" + shortValue : value + UiText.Beyond,
                "Less" or "<" => compact ? "<" + shortValue : UiText.LessThan + value,
                "More" or ">" => compact ? ">" + shortValue : UiText.MoreThan + value,
                "Equal" or "=" or "==" => compact ? "=" + shortValue : UiText.Exactly + value,
                "NotEqual" or "!=" or "≠" => compact ? "≠" + shortValue : UiText.NotEqual + value,
                _ => method + " " + value
            };
        }
    }
}
