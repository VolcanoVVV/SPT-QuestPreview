using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ObjectsPreview.UI
{
    // A mounted body owns every binding. Only detached, empty visual rows are reusable.
    internal sealed class TooltipBody
    {
        private readonly RectTransform _root;
        private readonly TooltipPointerFollower _owner;
        private readonly List<Row> _rows = new();
        private float _width;
        private float _nextRead;
        private RectTransform _viewport;
        internal float Height { get; private set; }

        private TooltipBody(RectTransform panel)
        {
            _owner = panel.GetComponent<TooltipPointerFollower>();
            _root = RuntimeApi.Create("Requirements", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(panel, false);
            _owner.Track(this);
        }

        internal static TooltipBody Create(RectTransform panel, TooltipContent doc, TMP_FontAsset font,
            float width, Sprite progressIcon = null)
        {
            var body = BindRows(panel, doc, font, progressIcon);
            body.Arrange(width);
            return body;
        }

        internal static TooltipBody CreateList(RectTransform panel, TooltipContent doc, TMP_FontAsset font,
            float available, float titleWidth, float padding, out float panelWidth)
        {
            var body = BindRows(panel, doc, font, null);
            float widest = 0;
            float widthLimit = TooltipLayout.Width(available, 0f) - padding * 2f;
            foreach (var row in body._rows)
            {
                if (Math.Max(widest, titleWidth) >= widthLimit) break;
                if (row.Visible) widest = Math.Max(widest, row.NaturalWidth());
            }
            panelWidth = TooltipLayout.ListWidth(available, titleWidth, widest, padding);
            body.Arrange(Math.Max(1f, panelWidth - padding * 2f));
            return body;
        }

        private static TooltipBody BindRows(RectTransform panel, TooltipContent doc, TMP_FontAsset font, Sprite progressIcon)
        {
            var body = new TooltipBody(panel);
            foreach (var part in doc.Parts)
            {
                var row = Row.Rent(part.Glyph);
                body._rows.Add(row);
                row.Bind(body._root, part, font, progressIcon);
            }
            return body;
        }

        private void Arrange(float width)
        {
            _width = width;
            Height = TooltipFlow.Arrange(_rows, width);
        }

        internal void Mount(RectTransform parent, float left, float right, float top, float bottom)
        {
            TooltipFrame.Clip(parent, _root, Height, left, right, top, bottom);
            _viewport = _root.parent.GetComponent<RectTransform>();
            _nextRead = Time.unscaledTime + .35f;
        }

        internal void Tick()
        {
            if (_viewport == null || Time.unscaledTime < _nextRead) return;
            _nextRead = Time.unscaledTime + .35f;
            bool changed = false;
            foreach (var row in _rows) changed |= row.Refresh();
            if (!changed) return;
            Height = TooltipFlow.Arrange(_rows, _width);
            _root.sizeDelta = new Vector2(0, Height);
            _owner.ScrollBody(_root, Mathf.Max(0, Height - _viewport.rect.height));
        }

        internal void Release(Transform canvas)
        {
            foreach (var row in _rows) row.Return(canvas);
            _rows.Clear();
        }

        internal static void Shutdown() => Row.ClearPool();

        private sealed class Row : ITooltipRow
        {
            private static readonly Dictionary<TooltipGlyph, Stack<Row>> Pool = new();
            private readonly TooltipGlyph _glyph;
            private readonly RectTransform _rect;
            private readonly TMP_Text _label;
            private readonly TMP_FontAsset _defaultFont;
            private readonly Image _native;
            private readonly GameObject _symbol;
            private TooltipPart _part;
            private bool _failed;
            private float _natural;
            private float _measuredWidth;
            private float _height;
            private float Inset => _glyph == TooltipGlyph.None ? 6f : 36f;
            public bool Visible => _part.Text.Length != 0;
            public bool Compact => _part.Compact;
            public float PreferredWidth => _natural;

            private Row(TooltipGlyph glyph)
            {
                _glyph = glyph;
                bool warning = glyph == TooltipGlyph.Warning;
                bool muted = glyph == TooltipGlyph.Notes || glyph == TooltipGlyph.None;
                var root = RuntimeApi.Create("Requirement." + glyph, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var background = root.GetComponent<Image>();
                background.raycastTarget = false;
                background.color = warning ? new Color(.62f,.26f,.13f,.18f) :
                    muted ? Color.clear : new Color(.8f,.82f,.76f,.052f);
                _rect = background.rectTransform;
                _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0,1);
                if (glyph != TooltipGlyph.None)
                {
                    var mark = RuntimeApi.Create("Mark", typeof(RectTransform)).GetComponent<RectTransform>();
                    mark.SetParent(_rect, false);
                    mark.anchorMin = mark.anchorMax = new Vector2(0,1);
                    mark.anchoredPosition = new Vector2(18,-17);
                    mark.sizeDelta = new Vector2(20,20);
                    _symbol = RuntimeApi.Create("Vector", typeof(RectTransform));
                    _symbol.transform.SetParent(mark, false);
                    var color = warning ? new Color(1,.55f,.33f) :
                        glyph == TooltipGlyph.Progress || glyph == TooltipGlyph.Fir || glyph == TooltipGlyph.Health
                            ? new Color(.52f,.82f,.70f) : new Color(.86f,.76f,.48f);
                    TooltipSymbols.Draw(_symbol.transform, glyph, color);
                    _native = TooltipSymbols.Image(mark, "Native");
                    _native.rectTransform.sizeDelta = new Vector2(22,22);
                    _native.preserveAspect = true;
                }
                var obj = RuntimeApi.Create("Value", typeof(RectTransform), typeof(TextMeshProUGUI));
                obj.transform.SetParent(_rect, false);
                _label = obj.GetComponent<TMP_Text>();
                _defaultFont = _label.font;
                _label.fontSize = muted ? 15f : 17f;
                _label.alignment = TextAlignmentOptions.MidlineLeft;
                _label.color = muted ? new Color(.70f,.70f,.64f) : new Color(.92f,.91f,.86f);
                _label.raycastTarget = false;
                _label.enableWordWrapping = true;
                _label.overflowMode = TextOverflowModes.Overflow;
                _label.rectTransform.anchorMin = Vector2.zero;
                _label.rectTransform.anchorMax = Vector2.one;
                _label.rectTransform.offsetMin = new Vector2(Inset, 2f);
                _label.rectTransform.offsetMax = new Vector2(-8f, -2f);
            }

            internal static Row Rent(TooltipGlyph glyph)
            {
                if (Pool.TryGetValue(glyph, out var stack))
                    while (stack.Count != 0)
                    {
                        var row = stack.Pop();
                        if (row._rect != null && row._label != null) return row;
                    }
                return new Row(glyph);
            }

            internal void Bind(Transform parent, TooltipPart part, TMP_FontAsset font, Sprite progressIcon)
            {
                _rect.SetParent(parent, false);
                _part = part;
                _failed = false;
                if (font != null || _defaultFont != null) _label.font = font != null ? font : _defaultFont;
                if (_native != null)
                {
                    Sprite sprite = null;
                    if (_glyph == TooltipGlyph.Progress) sprite = progressIcon;
                    else if (_glyph == TooltipGlyph.Fir) FirIconResolver.TryGetSprite(out sprite);
                    else if (_glyph == TooltipGlyph.Health && part.IconId != null)
                        HealthEffectIconResolver.TryGetSprite(part.IconId, out sprite);
                    else if (_glyph == TooltipGlyph.Buff && part.IconId != null)
                        HealthEffectIconResolver.TryGetBuffSprite(part.IconId, out sprite);
#if IL2CPP
                    if (part.NativeIcon != null) sprite = part.NativeIcon;
#endif
                    _native.sprite = sprite;
                    _native.enabled = sprite != null;
                    _symbol.SetActive(sprite == null);
                }
                UpdateValue();
            }

            private void UpdateValue()
            {
                _rect.gameObject.SetActive(Visible);
                _label.text = _part.Text;
                _natural = Compact ? NaturalWidth() : float.MaxValue;
                _measuredWidth = -1f;
            }

            internal float NaturalWidth() => _label.GetPreferredValues(_part.Text, 10000f, 10000f).x + Inset + 10f;

            internal bool Refresh()
            {
                if (_failed) return false;
                try
                {
                    if (!_part.Refresh()) return false;
                    UpdateValue();
                    return true;
                }
                catch (Exception ex)
                {
                    _failed = true;
                    ObjectsPreviewPlugin.LogWarning("Tooltip binding " + _glyph + ": " + ex.Message);
                    return false;
                }
            }

            public float Measure(float width)
            {
                if (width != _measuredWidth)
                {
                    _height = Mathf.Max(34, TooltipFrame.Measure(_label, Mathf.Max(1, width - Inset - 8)) + 6);
                    _measuredWidth = width;
                }
                return _height;
            }

            public void Place(TooltipSlot slot)
            {
                _rect.sizeDelta = new Vector2(slot.Width, slot.Height);
                _rect.anchoredPosition = new Vector2(slot.Left, -slot.Top);
            }

            internal void Return(Transform canvas)
            {
                _part = null;
                if (_rect == null) return;
                _rect.gameObject.SetActive(false);
                if (_native != null) _native.sprite = null;
                _label.text = "";
                if (!Pool.TryGetValue(_glyph, out var stack)) Pool[_glyph] = stack = new Stack<Row>();
                if (canvas == null || stack.Count >= 4)
                {
                    Object.Destroy(_rect.gameObject);
                    return;
                }
                _rect.SetParent(canvas, false);
                stack.Push(this);
            }

            internal static void ClearPool()
            {
                foreach (var stack in Pool.Values)
                    foreach (var row in stack)
                        if (row._rect != null) Object.Destroy(row._rect.gameObject);
                Pool.Clear();
            }
        }
    }
}
