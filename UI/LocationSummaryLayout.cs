#if IL2CPP
using System;
using EFT.UI;
using UnityEngine;

namespace ObjectsPreview.UI
{
    // Keep the shortcut anchored to the location, without changing EFT's layout or hit area.
    internal sealed class LocationSummaryLayout : MonoBehaviour, IRuntimeComponentTick
    {
        public LocationSummaryLayout(IntPtr pointer) : base(pointer) { }

        private LocationButton _button;
        private RectTransform _root;
        private RectTransform _shortcut;

        internal void Bind(LocationButton button)
        {
            _button = button;
            _root = button.GetComponent<RectTransform>();
            _shortcut = GetComponent<RectTransform>();
            Align();
            Schedule();
        }

        private void OnEnable() => Schedule();

        private void OnDisable() => RuntimeComponentScheduler.Unregister(this);

        private void OnRectTransformDimensionsChange() => Schedule();

        private void Schedule()
        {
            if (_button != null && isActiveAndEnabled) RuntimeComponentScheduler.Register(this);
        }

        // A single deferred pass sees the final native text and highlight dimensions.
        public void TickRuntimeComponent()
        {
            RuntimeComponentScheduler.Unregister(this);
            if (_button != null && _root != null && _shortcut != null) Align();
        }

        private void Align()
        {
            float left = 0;
            try
            {
                Include(_button._iconImage?.rectTransform, ref left);
                var toggle = _button._spawnableToggle;
                if (toggle != null)
                {
                    Include(toggle._iconSprite?.rectTransform, ref left);
                    Include(toggle.HoverImage?.GetComponent<RectTransform>(), ref left);
                    Include(toggle.Toggle?.targetGraphic?.rectTransform, ref left);
                }
            }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("location button bounds", ex); }
            float x = ObjectiveButtonLayout.LocationRightEdge(left);
            if (Math.Abs(_shortcut.anchoredPosition.x - x) > .01f)
                _shortcut.anchoredPosition = new Vector2(x, 0);
        }

        private void Include(RectTransform part, ref float left)
        {
            if (part == null || part == _root || !part.IsChildOf(_root)) return;
            var rect = part.rect;
            if (rect.width <= 0 || rect.height <= 0) return;
            var edge = new Vector3(rect.xMin, rect.center.y, 0);
            float local = _root.InverseTransformPoint(part.TransformPoint(edge)).x - _root.rect.xMin;
            if (float.IsFinite(local)) left = Math.Min(left, local);
        }
    }
}
#endif
