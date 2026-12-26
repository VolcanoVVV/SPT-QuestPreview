using System;
using System.Collections.Generic;
using ObjectsPreview.Integrations;
using TMPro;
using UnityEngine;

namespace ObjectsPreview.UI
{
    // One object per carousel page. Hidden pages do not allocate SVG meshes until first shown.
    internal sealed class MapTooltipPage : MonoBehaviour, IRuntimeComponentTick
    {
#if IL2CPP
        public MapTooltipPage(IntPtr ptr) : base(ptr) { }
#endif
        private ObjectiveTooltipVisualPage _page;
        private TMP_FontAsset _font;
        private float _width, _height;
        private bool _dual;
        private RectTransform _detail;
        private GameObject _image;
        private DynamicMapPreviewLayer _shown;
        private readonly Dictionary<int, DynamicMapPreviewLayer> _levels = new();

        internal static GameObject Create(RectTransform parent, ObjectiveTooltipVisualPage page,
            TMP_FontAsset font, MapPresentation mode, float width, float height, bool active)
        {
            var root = Pane(parent, "MapPage", 0, 1);
            root.gameObject.SetActive(false);
            var view = root.gameObject.AddComponent<MapTooltipPage>();
            view._page = page;
            view._font = font;
            view._height = height;
            view._dual = mode == MapPresentation.Overview &&
                (page.MapArea.Kind == ObjectiveAreaKind.LocationPoint ||
                 page.MapArea.Kind == ObjectiveAreaKind.ExtractionPoint);
            view._width = width;
            root.gameObject.SetActive(active);
            return root.gameObject;
        }

        private static RectTransform Pane(RectTransform parent, string name, float min, float max)
        {
            var rect = RuntimeApi.Create(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(min, 0);
            rect.anchorMax = new Vector2(max, 1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private void OnEnable()
        {
            if (_page == null) return;
            if (_detail == null)
            {
                var root = GetComponent<RectTransform>();
                if (_dual)
                {
                    var overview = Pane(root, "Overview", 0, 0.36f);
                    try
                    {
                        var baseLayer = _page.MapLayer.GroundFloor ?? _page.MapLayer;
                        _dual = AreaMapPreviewFactory.Build(overview, _page.MapArea, _font, baseLayer,
                            _width * 0.63f - 16f, _height - 76f, overview: true) != null;
                    }
                    catch (Exception ex)
                    {
                        _dual = false;
                        ObjectsPreviewPlugin.LogDebug("Overview unavailable: " + ex.Message);
                    }
                    if (!_dual) Destroy(overview.gameObject);
                }
                _detail = Pane(root, "Detail", _dual ? 0.37f : 0, 1);
            }
            if (_image == null || _shown != _page.MapLayer) Render(_page.MapLayer);
            RuntimeComponentScheduler.Register(this);
        }

        private void OnDisable() => RuntimeComponentScheduler.Unregister(this);

        public void TickRuntimeComponent()
        {
            if (!ObjectiveCellInput.Pinned || _shown == null) return;
            int step = Input.GetKeyDown(KeyCode.PageUp) ? 1 : Input.GetKeyDown(KeyCode.PageDown) ? -1 : 0;
            if (step == 0) return;
            try
            {
                var next = DynamicMapsBridge.AdjacentFloor(_page.MapLayer, _shown.Level, step, _levels);
                if (next != null) Render(next);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Floor switch unavailable: " + ex.GetBaseException().Message);
            }
        }

        private void Render(DynamicMapPreviewLayer layer)
        {
            var image = AreaMapPreviewFactory.Build(_detail, _page.MapArea, _font, layer,
                _width * (_dual ? 0.63f : 1f) - 16f, _height - 76f, otherFloor: layer != _page.MapLayer);
            if (image == null) return;
            if (_image != null)
            {
                _image.SetActive(false);
                Destroy(_image);
            }
            _image = image;
            _shown = layer;
        }
    }
}
