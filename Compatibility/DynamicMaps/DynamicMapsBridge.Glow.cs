using System;
using System.Collections.Generic;
using ObjectsPreview.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.Integrations
{
    internal static partial class DynamicMapsBridge
    {
        private static FocusGlow _glow;
        private static Texture2D _glowTexture;

        private static void StopFocusGlow()
        {
            var old = _glow;
            _glow = null;
            if (old == null) return;
            old.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(old.gameObject);
        }

        private static void StartFocusGlow(object view, Vector3 position, ObjectiveAreaPreview area)
        {
            if (!Settings.FocusGlowEnabled) return;
            StopFocusGlow();
            GameObject root = null;
            try
            {
                var container = DynamicMapsApi.Read(view, "MapMarkerContainer") as GameObject;
                if (container == null) return;
                if (_glowTexture == null)
                {
                    const int size = 128;
                    var pixels = new Color[size * size];
                    for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (2f * x + 1f) / size - 1f, dy = (2f * y + 1f) / size - 1f;
                        pixels[y * size + x] = new Color(1f, 0.82f, 0.12f, GlowProfile(Mathf.Sqrt(dx * dx + dy * dy)));
                    }
                    var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                    try
                    {
                        texture.wrapMode = TextureWrapMode.Clamp;
                        texture.filterMode = FilterMode.Bilinear;
                        texture.SetPixels(pixels);
                        texture.Apply(false, true);
                        _glowTexture = texture;
                    }
                    catch
                    {
                        UnityEngine.Object.Destroy(texture);
                        throw;
                    }
                }

                root = RuntimeApi.Create("ObjectsPreview.FocusGlow", typeof(RectTransform), typeof(CanvasGroup));
                root.layer = container.layer;
                root.transform.SetParent(container.transform, false);
                root.transform.SetAsFirstSibling();
                var rect = root.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = rect.anchoredPosition = Vector2.zero;
                var group = root.GetComponent<CanvasGroup>();
                group.blocksRaycasts = group.interactable = false;

                // Use the same XY space as the existing polygons. Z is the selected floor height.
                var spots = new List<GlowSpot>();
                if (area != null)
                {
                    foreach (var shape in area.Shapes)
                    {
                        if (shape == null || shape.Points.Count < 3) continue;
                        Vector2 min = shape.Points[0], max = min;
                        foreach (Vector2 point in shape.Points)
                        {
                            min = Vector2.Min(min, point);
                            max = Vector2.Max(max, point);
                        }
                        Vector2 center = (min + max) * 0.5f;
                        Vector2 radii = (max - min) * 0.5f;
                        // Expand the ellipse just enough to include the farthest vertex,
                        // even for a rectangle, a thin strip or an off-center polygon.
                        float expansion = 1f;
                        foreach (Vector2 point in shape.Points)
                        {
                            Vector2 delta = point - center;
                            expansion = Math.Max(expansion, EllipseFactor(delta.x, delta.y, radii.x, radii.y));
                        }
                        spots.Add(AddGlowSpot(rect, center, radii * expansion));
                    }
                }
                if (spots.Count == 0) spots.Add(AddGlowSpot(rect, new Vector2(position.x, position.y), Vector2.zero));
                _glow = root.AddComponent<FocusGlow>();
                _glow.Configure(view, group, spots);
            }
            catch (Exception ex)
            {
                if (root != null) UnityEngine.Object.Destroy(root);
                _glow = null;
                ObjectsPreviewPlugin.LogDebug("Focus glow unavailable: " + ex.Message);
            }
        }

        private const float RingRadius = 0.68f;

        private readonly struct GlowSpot
        {
            internal readonly RectTransform Rect;
            internal readonly Vector2 Radii;
            internal GlowSpot(RectTransform rect, Vector2 radii) { Rect = rect; Radii = radii; }
        }

        private static GlowSpot AddGlowSpot(RectTransform parent, Vector2 center, Vector2 radii)
        {
            var spot = RuntimeApi.Create("Glow", typeof(RectTransform), typeof(RawImage));
            spot.layer = parent.gameObject.layer;
            var image = spot.GetComponent<RawImage>();
            image.texture = _glowTexture;
            image.raycastTarget = false;
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = center;
            return new GlowSpot(image.rectTransform, radii);
        }

        internal static float EllipseFactor(float dx, float dy, float rx, float ry)
        {
            float x = rx > 0 ? dx / rx : 0f, y = ry > 0 ? dy / ry : 0f;
            return (float)Math.Sqrt(x * x + y * y);
        }

        // A point keeps an 80 px ring diameter. Area coordinates scale with the map,
        // while padding stays constant on screen.
        internal static float GlowSize(float radius, float zoom) =>
            2f * Math.Max(40f / zoom, radius + 8f / zoom) / RingRadius;

        internal static float GlowProfile(float radius)
        {
            float d = radius - RingRadius;
            return (float)(0.68 * Math.Exp(-d * d / (2 * 0.061 * 0.061)) +
                           0.27 * Math.Exp(-d * d / (2 * 0.118 * 0.118)));
        }

        internal static float GlowAlpha(float elapsed) =>
            0.65f + 0.30f * (float)Math.Cos(elapsed * Math.PI * 2d / 2.4d);

        private sealed class FocusGlow : MonoBehaviour, IRuntimeComponentTick
        {
#if IL2CPP
            public FocusGlow(IntPtr pointer) : base(pointer) { }
#endif
            private object _view;
            private int _level;
            private object _map;
            private CanvasGroup _group;
            private float _start;
            private float _zoom;
            private List<GlowSpot> _spots;
            internal void Configure(object view, CanvasGroup group, List<GlowSpot> spots)
            {
                _spots = spots;
                _view = view;
                _level = ReadIntProperty(view, "SelectedLevel");
                _map = DynamicMapsApi.Read(view, "CurrentMapDef");
                _group = group;
                _start = Time.unscaledTime;
                TickRuntimeComponent();
            }

            private void OnEnable() => RuntimeComponentScheduler.Register(this);
            private void OnDisable()
            {
                RuntimeComponentScheduler.Unregister(this);
                if (_glow != this) return;
                _glow = null;
                UnityEngine.Object.Destroy(gameObject);
            }

            public void TickRuntimeComponent()
            {
                if (_glow != this) return;
                try
                {
                    float elapsed = Time.unscaledTime - _start;
                    if (!Settings.FocusGlowEnabled || !IsAvailable || !IsMapScreenShowing(GetMapScreen()) ||
                        !ReferenceEquals(_map, DynamicMapsApi.Read(_view, "CurrentMapDef")))
                    {
                        StopFocusGlow();
                        return;
                    }
                    if (_level != ReadIntProperty(_view, "SelectedLevel"))
                    {
                        _group.alpha = 0f;
                        return;
                    }
                    _group.alpha = GlowAlpha(elapsed);
                    float zoom = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.x));
                    if (Mathf.Approximately(zoom, _zoom)) return;
                    _zoom = zoom;
                    foreach (var spot in _spots)
                        spot.Rect.sizeDelta = new Vector2(GlowSize(spot.Radii.x, zoom), GlowSize(spot.Radii.y, zoom));
                }
                catch { StopFocusGlow(); }
            }
        }
    }
}
