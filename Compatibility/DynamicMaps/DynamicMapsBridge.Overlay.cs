using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
#if IL2CPP
using Il2CppSystem.Threading.Tasks;
using QuestListItem = EFT.UI.QuestListItemView;
#else
using System.Threading.Tasks;
#endif
using BepInEx.Bootstrap;
using Comfort.Common;
using EFT;
using EFT.Quests;
using EFT.Trading;
using EFT.UI;
using EFT.UI.Screens;
using ObjectsPreview.Conditions;
using ObjectsPreview.UI;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static partial class DynamicMapsBridge
    {
        private static void TryAddTemporaryMarker(
            object mapView,
            string questName,
            string description,
            Vector3 mapPosition)
        {
            try
            {
                object markerDef = DynamicMapsApi.CreateMarker(mapPosition, questName, description);
                if (markerDef == null)
                {
                    DynamicMapsApi.ReportMissing("marker factory");
                    return;
                }

                MethodInfo addMarker = DynamicMapsApi.Method(
                    mapView.GetType(),
                    "AddMapMarker",
                    new[] { markerDef.GetType() });
                if (addMarker == null)
                {
                    DynamicMapsApi.ReportMissing("add marker");
                    return;
                }

                _temporaryMarker = addMarker.Invoke(mapView, new[] { markerDef });
                _temporaryMarkerMapView = mapView;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.WarnOnce("Dynamic Maps marker", ex);
            }
        }

        private static void TryRemoveTemporaryMarker()
        {
            StopFocusGlow();
            if (_temporaryMarker == null || _temporaryMarkerMapView == null)
            {
                _temporaryMarker = null;
                _temporaryMarkerMapView = null;
                return;
            }

            try
            {
                MethodInfo removeMarker = DynamicMapsApi.Method(
                    _temporaryMarkerMapView.GetType(),
                    "RemoveMapMarker",
                    new[] { _temporaryMarker.GetType() });
                removeMarker?.Invoke(_temporaryMarkerMapView, new[] { _temporaryMarker });
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to remove previous Dynamic Maps marker: " + ex.Message);
            }
            finally
            {
                _temporaryMarker = null;
                _temporaryMarkerMapView = null;
            }
        }

        private static void TryAddTemporaryAreaOverlay(
            object mapView,
            ObjectiveAreaPreview area,
            IList<ObjectiveAreaPreview> areas)
        {
            TryRemoveTemporaryAreaOverlay();
            if (mapView == null || area == null || area.Shapes.Count == 0 ||
                ObjectsPreviewPlugin.Instance == null)
            {
                return;
            }

            var sessionObject = RuntimeApi.Create("ObjectsPreview.AreaBoundarySession");
            sessionObject.transform.SetParent(ObjectsPreviewPlugin.Instance.transform, false);
            _temporaryAreaOverlaySession = sessionObject;
            _activeAreaOverlaySession =
                sessionObject.AddComponent<DynamicMapAreaOverlaySession>();
            _activeAreaOverlaySession.Configure(
                mapView,
                area,
                areas);
            EnsureAreaCycleButton();
        }

        private static void RenderTemporaryAreaOverlay(
            object mapView,
            ObjectiveAreaPreview area)
        {
            if (mapView == null || area == null || area.Shapes.Count == 0)
            {
                return;
            }

            GameObject root = null;
            try
            {
                var markerContainer = DynamicMapsApi.Read(mapView, "MapMarkerContainer") as GameObject;
                if (markerContainer == null)
                {
                    DynamicMapsApi.ReportMissing("area container");
                    return;
                }

                root = RuntimeApi.Create("ObjectsPreview.AreaBoundary", typeof(RectTransform));
                root.layer = markerContainer.layer;
                root.transform.SetParent(markerContainer.transform, false);
                RectTransform rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = new Vector2(0.5f, 0.5f);
                rootRect.anchorMax = new Vector2(0.5f, 0.5f);
                rootRect.pivot = new Vector2(0.5f, 0.5f);
                rootRect.sizeDelta = Vector2.zero;
                rootRect.anchoredPosition = Vector2.zero;

                bool artillery = area.Kind == ObjectiveAreaKind.Artillery;
                Color fill = artillery
                    ? new Color(1f, 0.28f, 0.025f, 0.28f)
                    : area.IsExact
                        ? new Color(0.98f, 0.06f, 0.025f, 0.30f)
                        : new Color(1f, 0.52f, 0.04f, 0.24f);
                Color stroke = artillery
                    ? new Color(1f, 0.60f, 0.08f, 0.98f)
                    : area.IsExact
                        ? new Color(1f, 0.13f, 0.055f, 0.98f)
                        : new Color(1f, 0.66f, 0.10f, 0.96f);

                float zoom = Mathf.Abs(markerContainer.transform.lossyScale.x);
                float strokeWidth = Mathf.Clamp(2.5f / Mathf.Max(zoom, 0.1f), 0.2f, 8f);
                for (int i = 0; i < area.Shapes.Count; i++)
                {
                    ObjectiveAreaShape shape = area.Shapes[i];
                    if (shape == null || shape.Points.Count < 3)
                    {
                        continue;
                    }

                    var shapeObject = RuntimeApi.Create(
                        "Zone" + i,
                        typeof(RectTransform),
                        typeof(CanvasRenderer),
                        typeof(UnityEngine.UI.Image),
                        typeof(ObjectsPreview.UI.AreaPolygonGraphic));
                    shapeObject.layer = markerContainer.layer;
                    shapeObject.transform.SetParent(root.transform, false);
                    RectTransform shapeRect = shapeObject.GetComponent<RectTransform>();
                    shapeRect.anchorMin = new Vector2(0.5f, 0.5f);
                    shapeRect.anchorMax = new Vector2(0.5f, 0.5f);
                    shapeRect.pivot = new Vector2(0.5f, 0.5f);
                    shapeRect.sizeDelta = new Vector2(10000f, 10000f);
                    shapeRect.anchoredPosition = Vector2.zero;
                    shapeObject.GetComponent<ObjectsPreview.UI.AreaPolygonGraphic>().Set(
                        shape.Points,
                        fill,
                        stroke,
                        strokeWidth);
                }

                root.transform.SetAsFirstSibling();
                int selectedLevel = ReadIntProperty(mapView, "SelectedLevel");
                root.AddComponent<DynamicMapAreaOverlayLifetime>().Configure(mapView, selectedLevel);
                _temporaryAreaOverlay = root;
            }
            catch (Exception ex)
            {
                if (root != null) UnityEngine.Object.Destroy(root);
                ObjectsPreviewPlugin.WarnOnce("Dynamic Maps area boundary", ex);
            }
        }

        private static void TryRemoveTemporaryAreaOverlay()
        {
            RemoveTemporaryAreaOverlayRoot();
            RemoveAreaCycleButton();
            _activeAreaOverlaySession = null;
            if (_temporaryAreaOverlaySession != null)
            {
                GameObject session = _temporaryAreaOverlaySession;
                _temporaryAreaOverlaySession = null;
                session.SetActive(false);
                UnityEngine.Object.Destroy(session);
            }
        }

        private static void RemoveTemporaryAreaOverlayRoot()
        {
            StopFocusGlow();
            if (_temporaryAreaOverlay != null)
            {
                UnityEngine.Object.Destroy(_temporaryAreaOverlay);
            }
            _temporaryAreaOverlay = null;
        }

        private static void SetCycleLabel(DefaultUIButton button)
        {
            if (button == null) return;
            button.SetRawText(_activeAreaOverlaySession.IsArtillery ? UiText.NextShelling : UiText.NextArea,
                MapButtonLayout.FontSize);
            button.SetTooltips(UiText.CycleHint, string.Empty);
        }

        private static void EnsureAreaCycleButton()
        {
            if (_activeAreaOverlaySession == null ||
                !_activeAreaOverlaySession.HasMultipleAreas ||
                _areaCycleButtonObject != null)
            {
                return;
            }

            InventoryScreen screen = FindActiveInventoryScreen();
            // Never clone an injected lifetime component with its managed state.
            DefaultUIButton source = screen != null ? screen._backButton : null;
            if (source == null || source.transform.parent == null)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "Unable to create the artillery map cycle button: source button was not found.");
                return;
            }

            GameObject clone = null;
            try
            {
                clone = UnityEngine.Object.Instantiate(
                    source.gameObject,
                    screen.transform,
                    false);
                clone.name = "ObjectsPreview.NextArtilleryMap";
                DefaultUIButton button = clone.GetComponent<DefaultUIButton>();
                if (button == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    return;
                }

                button.OnClick.RemoveAllListeners();
                SetCycleLabel(button);
                button.OnClick.AddListener(CycleAreaMap);

                var layout = new MapButtonLayout(source, clone, true);
                clone.AddComponent<AreaCycleButtonLifetime>().Configure(layout);
                clone.SetActive(true);
                _areaCycleButtonObject = clone;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "Unable to create the artillery map cycle button: " + ex);
            }
        }

        private static void CycleAreaMap()
        {
            if (_activeAreaOverlaySession == null ||
                !_activeAreaOverlaySession.TryCycleArea())
            {
                ObjectsPreviewPlugin.LogDebug(
                    "The artillery map cycle request had no available next map.");
            }
        }

        private static void RemoveAreaCycleButton()
        {
            if (_areaCycleButtonObject == null)
            {
                return;
            }
            GameObject oldButton = _areaCycleButtonObject;
            _areaCycleButtonObject = null;
            UnityEngine.Object.Destroy(oldButton);
        }

        private sealed class AreaCycleButtonLifetime : MonoBehaviour, IRuntimeComponentTick
        {
            private MapButtonLayout _layout;
            internal void Configure(MapButtonLayout layout) => _layout = layout;
#if IL2CPP
            public AreaCycleButtonLifetime(System.IntPtr pointer) : base(pointer) { }
#endif
            private void OnEnable() => RuntimeComponentScheduler.Register(this);

            private void OnDisable() => RuntimeComponentScheduler.Unregister(this);

            public void TickRuntimeComponent()
            {
                if (!ReferenceEquals(_areaCycleButtonObject, gameObject) ||
                    _activeAreaOverlaySession == null)
                {
                    UnityEngine.Object.Destroy(gameObject);
                    return;
                }
                _layout?.Refresh();
            }

            private void OnDestroy()
            {
                if (ReferenceEquals(_areaCycleButtonObject, gameObject))
                {
                    _areaCycleButtonObject = null;
                }
            }
        }

        private sealed class DynamicMapAreaOverlaySession : MonoBehaviour, IRuntimeComponentTick
        {
#if IL2CPP
            public DynamicMapAreaOverlaySession(System.IntPtr pointer) : base(pointer) { }
#endif
            private object _mapView;
            private ObjectiveAreaPreview _initialArea;
            private readonly List<ObjectiveAreaPreview> _areas =
                new List<ObjectiveAreaPreview>();
            private object _lastMapDefinition;
            private GameObject _lastMarkerContainer;
            private ObjectiveAreaPreview _lastArea;
            private bool _firstRefresh = true;
            private bool _renderFailed;
            internal int? _pollFloor;

            internal bool HasMultipleAreas => _areas.Count > 1;
            internal bool IsArtillery => _initialArea != null && _initialArea.Kind == ObjectiveAreaKind.Artillery;

            internal void Configure(
                object mapView,
                ObjectiveAreaPreview initialArea,
                IList<ObjectiveAreaPreview> areas)
            {
                _mapView = mapView;
                _initialArea = initialArea;
                if (areas != null)
                {
                    for (int i = 0; i < areas.Count; i++)
                    {
                        if (areas[i] != null)
                        {
                            _areas.Add(areas[i]);
                        }
                    }
                }
                if (_areas.Count == 0 && initialArea != null)
                {
                    _areas.Add(initialArea);
                }
                RefreshOverlay();
            }

            internal bool TryCycleArea()
            {
                if (_mapView == null || _areas.Count < 2)
                {
                    return false;
                }

                object mapScreen = GetMapScreen();
                object currentMap = DynamicMapsApi.Property(_mapView.GetType(), "CurrentMapDef")
                    ?.GetValue(_mapView, null);
                int currentIndex = -1;
                for (int i = 0; i < _areas.Count; i++)
                {
                    ObjectiveAreaPreview candidate = _areas[i];
                    if (candidate != null && MapMatches(
                        currentMap,
                        new List<string> { candidate.MapInternalName }))
                    {
                        currentIndex = i;
                        break;
                    }
                }

                int nextIndex = (currentIndex + 1) % _areas.Count;
                ObjectiveAreaPreview nextArea = _areas[nextIndex];
                if (mapScreen == null || nextArea == null || !TrySelectMap(
                    mapScreen,
                    _mapView,
                    new List<string> { nextArea.MapInternalName }))
                {
                    return false;
                }

                // ChangeMap rebuilds the marker container. Invalidate the cheap
                // reference cache so the next frame redraws and centers the new area.
                _lastMapDefinition = null;
                _lastMarkerContainer = null;
                _lastArea = null;
                return true;
            }

            private void OnEnable() => RuntimeComponentScheduler.Register(this);

            private void OnDisable() => RuntimeComponentScheduler.Unregister(this);

            public void TickRuntimeComponent()
            {
                if (_activeAreaOverlaySession != this) return;
                object mapScreen = GetMapScreen();
                if (_mapView == null || (_mapView is UnityEngine.Object obj && obj == null) ||
                    mapScreen == null || !IsMapScreenShowing(mapScreen))
                {
                    TryRemoveTemporaryAreaOverlay();
                    return;
                }
                try
                {
                    RefreshOverlay();
                    if (_pollFloor.HasValue && _temporaryAreaOverlay != null)
                    {
                        bool visible = ReadIntProperty(_mapView, "SelectedLevel") == _pollFloor.Value;
                        if (_temporaryAreaOverlay.activeSelf != visible) _temporaryAreaOverlay.SetActive(visible);
                    }
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.WarnOnce("Dynamic Maps overlay update", ex);
                    TryRemoveTemporaryAreaOverlay();
                }
            }

            private void RefreshOverlay()
            {
                if (_mapView == null)
                {
                    return;
                }
                object currentMap = DynamicMapsApi.Read(_mapView, "CurrentMapDef");
                var markerContainer = DynamicMapsApi.Read(_mapView, "MapMarkerContainer") as GameObject;
                bool cachedRootValid = _lastArea == null
                    ? _temporaryAreaOverlay == null
                    : _temporaryAreaOverlay != null;
                if (!_firstRefresh && (cachedRootValid || _renderFailed || markerContainer == null) &&
                    ReferenceEquals(currentMap, _lastMapDefinition) &&
                    markerContainer == _lastMarkerContainer)
                {
                    return;
                }

                bool initial = _firstRefresh;
                bool shouldCenter = initial ||
                    !ReferenceEquals(currentMap, _lastMapDefinition);

                ObjectiveAreaPreview area = FindArea(currentMap);
                if (_firstRefresh && area == null)
                {
                    area = _initialArea;
                }

                _firstRefresh = false;
                _lastMapDefinition = currentMap;
                _lastMarkerContainer = markerContainer;
                _lastArea = area;
                RemoveTemporaryAreaOverlayRoot();
                if (area == null || markerContainer == null)
                {
                    return;
                }

                try
                {
                    DynamicMapsApi.Method(_mapView.GetType(), "SelectLevelByCoords", new[] { typeof(Vector3) })?.Invoke(
                        _mapView,
                        new object[] { area.MapCenter });
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug(
                        "Unable to select the artillery overlay floor: " + ex.Message);
                }
                _pollFloor = null;
                RenderTemporaryAreaOverlay(_mapView, area);
                _renderFailed = _temporaryAreaOverlay == null;
                if (shouldCenter)
                {
                    CenterArea(area);
                    if (!initial) StartFocusGlow(_mapView, area.MapCenter, area);
                }
                ObjectsPreviewPlugin.LogDebug(
                    "Refreshed area overlay for map " + area.MapInternalName + ".");
            }

            private void CenterArea(ObjectiveAreaPreview area)
            {
                try
                {
                    DynamicMapsApi.Center(GetMapScreen(), _mapView, area.MapCenter, FocusZoomNormalized);
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug(
                        "Unable to center the selected artillery map: " + ex.Message);
                }
            }

            private ObjectiveAreaPreview FindArea(object currentMap)
            {
                if (currentMap == null)
                {
                    return null;
                }
                for (int i = 0; i < _areas.Count; i++)
                {
                    ObjectiveAreaPreview candidate = _areas[i];
                    if (candidate != null && MapMatches(
                        currentMap,
                        new List<string> { candidate.MapInternalName }))
                    {
                        return candidate;
                    }
                }
                return null;
            }
        }

        private sealed class DynamicMapAreaOverlayLifetime : MonoBehaviour
        {
#if IL2CPP
            public DynamicMapAreaOverlayLifetime(System.IntPtr pointer) : base(pointer) { }
#endif
            private object _mapView;
            private EventInfo _levelSelectedEvent;
            private Action<int> _levelSelectedHandler;
            private int _targetLevel;

            internal void Configure(object mapView, int targetLevel)
            {
                _mapView = mapView;
                _targetLevel = targetLevel;
                _levelSelectedEvent = mapView == null ? null : DynamicMapsApi.Event(mapView.GetType(), "OnLevelSelected");
                if (_levelSelectedEvent?.EventHandlerType == typeof(Action<int>))
                {
                    try
                    {
                        _levelSelectedHandler = HandleLevelSelected;
                        _levelSelectedEvent.AddEventHandler(_mapView, _levelSelectedHandler);
                    }
                    catch (Exception ex)
                    {
                        _levelSelectedHandler = null;
                        ObjectsPreviewPlugin.WarnOnce("Dynamic Maps floor listener", ex);
                    }
                }
                // A map patch may replace the event. The active session can still read SelectedLevel.
                if (_levelSelectedHandler == null && _activeAreaOverlaySession != null)
                    _activeAreaOverlaySession._pollFloor = targetLevel;
                HandleLevelSelected(targetLevel);
            }

            private void HandleLevelSelected(int level)
            {
                if (gameObject != null)
                {
                    gameObject.SetActive(level == _targetLevel);
                }
            }

            private void OnDestroy()
            {
                if (_levelSelectedEvent != null && _mapView != null && _levelSelectedHandler != null)
                {
                    try
                    {
                        _levelSelectedEvent.RemoveEventHandler(_mapView, _levelSelectedHandler);
                    }
                    catch
                    {
                        // The Dynamic Maps view may already have been destroyed.
                    }
                }
                _mapView = null;
                _levelSelectedEvent = null;
                _levelSelectedHandler = null;
            }
        }
    }
}
