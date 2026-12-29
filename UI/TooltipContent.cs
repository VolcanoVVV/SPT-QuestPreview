using System;
using System.Collections.Generic;

namespace ObjectsPreview.UI
{
    internal enum TooltipGlyph
    {
        None, Warning, Target, Map, Clock, Range, Health, Buff, Fir, Armor, Box,
        Bullet, Progress, Action, Exit, Notes, Link, Tool, Body
    }

    // Bound values belong to a single open tooltip. Optional native icons are released with the document.
    internal sealed class TooltipPart
    {
#if IL2CPP
        internal UnityEngine.Sprite NativeIcon;
#endif
        internal readonly int Order;
        internal readonly TooltipGlyph Glyph;
        internal readonly string IconId;
        internal readonly bool Compact;
        internal string Text { get; private set; }
        private readonly Func<string> _read;
        private readonly Func<int> _revision;
        private int _seen;

        internal TooltipPart(int order, TooltipGlyph glyph, string text, bool compact,
            string iconId, Func<string> read = null, Func<int> revision = null)
        {
            Order = order;
            Glyph = glyph;
            Compact = compact;
            IconId = iconId;
            _read = read;
            _revision = revision;
            _seen = revision?.Invoke() ?? 0;
            Text = text.Trim();
        }

        internal bool Refresh()
        {
            if (_read == null) return false;
            int next = _revision?.Invoke() ?? 0;
            if (_revision != null && next == _seen) return false;
            string value = (_read() ?? "").Trim();
            _seen = next;
            if (value == Text) return false;
            Text = value;
            return true;
        }
    }

    internal sealed class TooltipContent
    {
        internal readonly string Title;
        internal bool ListOnly { get; set; }
        internal HashSet<string> MissingAssemblyParts { get; set; }
        internal string SingleItemId { get; set; }
        internal readonly List<TooltipPart> Parts = new();
        internal bool FoundInRaid => Parts.Exists(p => p.Glyph == TooltipGlyph.Fir);
        internal readonly List<TooltipGroup> Groups = new();

        internal void EquipmentGroups(string label, string[][] groups, bool forbidden)
        {
            if (groups == null || groups.Length == 0) return;
            string rule = label + (forbidden ? UiText.ForbiddenSuffix : UiText.RequiredSuffix);
            if (forbidden) Add(7, TooltipGlyph.Warning, rule + string.Format(UiText.GroupCount, groups.Length), true);
            if (groups.Length > 1 && Array.TrueForAll(groups, g => g != null && g.Length == 1))
                Group(label + (forbidden ? UiText.ForbiddenSuffix : UiText.ChooseSuffix), Array.ConvertAll(groups, g => g[0]), forbidden);
            else
                for (int index = 0; index < groups.Length; index++)
                    Group(groups.Length > 1 ? string.Format(UiText.SetNumber, rule, index+1, groups.Length) : rule, groups[index], forbidden);
        }

        internal void Group(string label, IEnumerable<string> keys, bool forbidden = false)
        {
            if (keys == null) return;
            var ids = new List<string>();
            foreach (string id in keys)
                if (!string.IsNullOrWhiteSpace(id)) ids.Add(id);
            if (ids.Count != 0) Groups.Add(new TooltipGroup(label, ids, forbidden));
        }

        internal TooltipContent(string title) => Title = string.IsNullOrWhiteSpace(title) ? UiText.Objective : title.Trim();

        internal TooltipContent Add(int order, TooltipGlyph glyph, string value, bool compact = false, string iconId = null)
        {
            if (!string.IsNullOrWhiteSpace(value))
                Insert(new TooltipPart(order, glyph, value, compact, iconId));
            return this;
        }

#if IL2CPP
        internal void AddObjective(int order, string title, UnityEngine.Sprite icon)
        {
            Insert(new TooltipPart(order, TooltipGlyph.Progress, title, false, null) { NativeIcon = icon });
        }
#endif

        internal TooltipContent Bind(int order, TooltipGlyph glyph, Func<string> read,
            Func<int> revision = null, bool compact = false)
        {
            Insert(new TooltipPart(order, glyph, read() ?? "", compact, null, read, revision));
            return this;
        }

        private void Insert(TooltipPart part)
        {
            // Keep identical conditions from distinct groups and preserve source order on ties.
            int index = Parts.FindIndex(other => other.Order > part.Order);
            Parts.Insert(index < 0 ? Parts.Count : index, part);
        }
    }

    internal sealed record TooltipGroup(string Label, List<string> Ids, bool Forbidden);

    internal readonly record struct TooltipGroupPage(TooltipGroup Group, int Start, int Count)
    {
        internal static List<TooltipGroupPage> Paginate(List<TooltipGroup> groups, int columns)
        {
            if (columns < 1) throw new ArgumentOutOfRangeException(nameof(columns));
            var pages = new List<TooltipGroupPage>();
            foreach (var group in groups)
                for (int i = 0; i < group.Ids.Count; i += columns)
                    pages.Add(new TooltipGroupPage(group, i, Math.Min(columns, group.Ids.Count - i)));
            return pages;
        }
    }

    internal readonly struct TooltipSlot
    {
        internal readonly float Left, Top, Width, Height;
        internal TooltipSlot(float left, float top, float width, float height)
        {
            Left = left; Top = top; Width = width; Height = height;
        }
    }

    // Dimensions come from TMP in game, or the same interface with deterministic metrics in tests.
    internal interface ITooltipRow
    {
        bool Visible { get; }
        bool Compact { get; }
        float PreferredWidth { get; }
        float Measure(float width);
        void Place(TooltipSlot slot);
    }

    internal static class TooltipFlow
    {
        internal static float Arrange<T>(IList<T> rows, float width) where T : ITooltipRow
        {
            const float gap = 6f;
            float top = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                T first = rows[i];
                if (!first.Visible) continue;
                float half = (width - gap) * 0.5f;
                bool pair = half >= 124 && first.Compact && i + 1 < rows.Count &&
                    rows[i+1].Visible && rows[i+1].Compact &&
                    first.PreferredWidth <= half && rows[i+1].PreferredWidth <= half;
                float cell = pair ? half : width;
                float height = first.Measure(cell);
                if (pair)
                {
                    T second = rows[++i];
                    height = Math.Max(height, second.Measure(cell));
                    second.Place(new TooltipSlot(cell + gap, top, cell, height));
                }
                first.Place(new TooltipSlot(0, top, cell, height));
                top += height + gap;
            }
            return Math.Max(0, top - gap);
        }
    }

    // Media strips stay outside the scroll mask. The first registered strip is the top one.
    internal sealed class TooltipStrips
    {
        private readonly List<(float Height, Action<float> Render)> _items = new();
        internal float Height { get; private set; }
        internal void Register(bool visible, float height, Action<float> render)
        {
            if (!visible) return;
            _items.Add((height, render));
            Height += height;
        }
        internal void Mount()
        {
            float bottom = Height;
            foreach (var item in _items)
            {
                bottom -= item.Height;
                item.Render(bottom);
            }
        }
    }
}
