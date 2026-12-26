using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using EFT.UI.DragAndDrop;
using ObjectsPreview.Conditions;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed partial class ObjectivePreviewController
    {
        private sealed class LocationRenderer : Renderer
        {
            private readonly List<ObjectiveTooltipVisualPage> _mapPreviewPages = new List<ObjectiveTooltipVisualPage>();
            private int _mapCandidateIndex;

            internal LocationRenderer(ObjectivePreviewController row) : base(row) { }

            internal override void Render(ObjectivePreviewKind kind)
            {
                if (kind == ObjectivePreviewKind.Map) BindMapPreview();
                else BindActionPreview();
            }

            internal override void Reset()
            {
                _mapPreviewPages.Clear();
                _mapCandidateIndex = 0;
            }

            internal void PrepareMapPin(bool forceAvailable = false)
            {
                if (!forceAvailable && !DynamicMapsBridge.CanOfferLocations(Row._condition))
                {
                    Row.SetChildActive(MapPinName, false);
                    Row._mapPin = null;
                    Row._mapPinInput = null;
                    return;
                }

                GameObject pinObject = Row.EnsureAuxiliaryButton(MapPinName);

                // Independent sibling hit areas avoid nested item/map pointer events.
                float cellSize = Row._hostIcon.rectTransform.sizeDelta.x;
                if (cellSize <= 0f)
                {
                    cellSize = Row.ItemSlotSize;
                }

                float pinSize = ObjectiveButtonLayout.ButtonSize(cellSize);

                Row._mapPin = pinObject.GetComponent<Image>();
                Row._mapPin.sprite = null;
                Row._mapPin.color = new Color(0.16f, 0.22f, 0.19f, 0.95f);
                Row._mapPin.type = Image.Type.Simple;
                Row._mapPin.preserveAspect = false;
                Row._mapPin.raycastTarget = true;
                Row._mapPin.enabled = true;

                Transform existingText = pinObject.transform.Find(MapPinTextName);
                GameObject textObject = existingText != null
                    ? existingText.gameObject
                    : RuntimeApi.Create(MapPinTextName, typeof(RectTransform), typeof(TextMeshProUGUI));
                textObject.transform.SetParent(pinObject.transform, false);
                textObject.SetActive(true);
                RectTransform textRect = (RectTransform)textObject.transform;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = Vector2.zero;
                textRect.offsetMax = Vector2.zero;

                var pinText = textObject.GetComponent<TMP_Text>();
                if (Row._description != null)
                {
                    pinText.font = Row._description.font;
                }

                pinText.text = "◎";
                pinText.fontSize = pinSize * 0.62f;
                pinText.alignment = TextAlignmentOptions.Center;
                pinText.color = new Color(0.78f, 0.95f, 0.82f, 0.95f);
                pinText.raycastTarget = false;

                Row._mapPinInput = pinObject.GetComponent<ObjectiveCellInput>();
                if (Row._mapPinInput == null)
                {
                    Row._mapPinInput = pinObject.AddComponent<ObjectiveCellInput>();
                }

                Row._mapPinInput.Configure(FocusMap, FocusMap,
                    () => Row.BuildComposedTooltip(BuildLocationPreviewTooltip()),
                    OnMapPinEnter, OnMapPinExit, () => _mapPreviewPages);

                pinObject.SetActive(true);
                Row.ReflowAuxiliaryButtons();
            }

            internal bool ShouldForceMapPinForAction()
            {
                return DynamicMapsBridge.IsAvailable &&
                    Row._model != null &&
                    Row._model.Action != null &&
                    Row._model.Action.ZoneIds.Count > 0 &&
                    Row._model.MapInternalNames.Count > 0;
            }

            private void OnMapPinEnter()
            {
                if (Row._active is ItemRenderer items) items.PauseRotation(true);
                if (Row._mapPinInput != null)
                {
                    Row._mapPinInput.ShowTooltip();
                }
            }

            private void OnMapPinExit()
            {
                if (Row._active is ItemRenderer items) items.PauseRotation(false);
            }

            private void BindMapPreview()
            {
                if (!DynamicMapsBridge.IsAvailable)
                {
                    BindActionPreview();
                    return;
                }

                Row.PrepareTypeButton(GetActionSymbol(true), GetActionBackground(true));
                ApplyNativeActionIcon();
                Row._input.Configure(FocusMap, FocusMap,
                    () => Row.BuildComposedTooltip(BuildLocationPreviewTooltip()),
                    tooltipVisualPages: () => _mapPreviewPages);
            }

            private void BindActionPreview()
            {
                Row.PrepareTypeButton(GetActionSymbol(false), GetActionBackground(false));
                ApplyNativeActionIcon();
                Row._input.Configure(Row.ShowCurrentTooltip, null,
                    () => Row.BuildComposedTooltip(
                        IsTravelPreview ? BuildTravelTooltip() : BuildActionTooltip()),
                    tooltipVisualPages: () => _mapPreviewPages);
            }

            private bool IsTravelPreview => Row._model != null && Row._model.Action != null &&
                Row._model.Action.Kind == ObjectiveActionKind.Extraction;

            private bool TryStoryAreas(out List<ObjectiveAreaPreview> areas)
            {
                areas = null;
                if (DynamicMapsBridge.IsInRaid || Row._model?.Kind != ObjectivePreviewKind.Map ||
                    !StaticObjectiveLocationProvider.TryGetLocations(Row._condition, out var locations) ||
                    locations.Exists(location => location.StoryArea == null)) return false;
                areas = locations.ConvertAll(location => location.StoryArea);
                return areas.Count > 0;
            }

            private TooltipContent BuildLocationPreviewTooltip()
            {
                if (IsTravelPreview) return BuildTravelTooltip();
                _mapPreviewPages.Clear();
                if (TryStoryAreas(out var storyAreas))
                {
                    foreach (var room in storyAreas) AddMapPreviewPage(room);
                }
                else if (Row._artilleryAreas.Count > 0)
                {
                    foreach (ObjectiveAreaPreview area in Row._artilleryAreas) AddMapPreviewPage(area);
                }
                else if (Row._model != null && Row._model.Combat != null && Row._model.Combat.HasArea &&
                    AreaGeometryProvider.TryResolveCombat(Row._model.Combat, Row._model.MapInternalNames,
                        out List<ObjectiveAreaPreview> areas))
                {
                    foreach (ObjectiveAreaPreview area in areas) AddMapPreviewPage(area);
                }
                else
                {
                    List<string> spatialZones = Conditions.SpatialObjectiveResolver.GetZoneIds(Row._condition);
                    if (spatialZones.Count > 0 &&
                        !StaticObjectiveLocationProvider.TryGetLocations(Row._condition, out _) &&
                        AreaGeometryProvider.TryResolveAll(spatialZones,
                            Row._model != null ? Row._model.MapInternalNames : null, out List<ObjectiveAreaPreview> spatialAreas))
                    {
                        foreach (ObjectiveAreaPreview area in spatialAreas) AddMapPreviewPage(area);
                        AddMapOverviewPagesIfNeeded();
                        return BuildMapTooltip();
                    }
                    foreach (ObjectiveMapPreviewPoint point in DynamicMapsBridge.GetObjectivePreviewPoints(
                        Row._quest, Row._condition, Row._model != null ? Row._model.MapInternalNames : null))
                    {
                        AddMapPreviewPage(AreaMapPreviewFactory.CreatePointMarker(point));
                    }
                }
                AddMapOverviewPagesIfNeeded();
                return BuildMapTooltip();
            }

            private void AddMapOverviewPagesIfNeeded()
            {
                if (_mapPreviewPages.Count > 0 || !DynamicMapsBridge.IsAvailable ||
                    Row._model == null || Row._model.MapInternalNames.Count == 0)
                {
                    return;
                }

                for (int i = 0; i < Row._model.MapInternalNames.Count; i++)
                {
                    AddMapPreviewPage(AreaMapPreviewFactory.CreateMapOverview(
                        Row._model.MapInternalNames[i]));
                }
            }

            private void AddMapPreviewPage(ObjectiveAreaPreview area)
            {
                if (area != null && DynamicMapsBridge.TryGetPreviewLayer(area.MapInternalName, area.MapCenter,
                    out DynamicMapPreviewLayer layer))
                {
                    _mapPreviewPages.Add(new ObjectiveTooltipVisualPage { MapArea = area, MapLayer = layer });
                }
            }

            private TooltipContent BuildTravelTooltip()
            {
                _mapPreviewPages.Clear();
                if (IsTravelPreview)
                {
                    foreach (ObjectiveMapPreviewPoint point in DynamicMapsBridge.GetTravelPreviewPoints(
                        Row._condition, Row._model.MapInternalNames))
                    {
                        AddMapPreviewPage(AreaMapPreviewFactory.CreateExtractionMarker(point));
                    }
                }
                AddMapOverviewPagesIfNeeded();
                if (_mapPreviewPages.Count == 0)
                {
                    return DynamicMapsBridge.IsAvailable ? BuildMapTooltip() : BuildActionTooltip();
                }
                bool transit = Row._model.Action.ExitStatuses.Exists(status =>
                    string.Equals(status, "Transit", StringComparison.OrdinalIgnoreCase));
                var doc = new TooltipContent(transit ? UiText.TransitLocation : UiText.ExitLocation);
                int count = _mapPreviewPages.Count;
                doc.Add(22, TooltipGlyph.Map, string.Format(UiText.PreviewCount, count), true);
                if (ObjectiveCellInput.Expanded || !Settings.ExpandEnabled)
                    doc.Add(70, TooltipGlyph.Notes, UiText.ExitHint);
                return doc;
            }

            private Color GetActionBackground(bool mapFallback)
            {
                if (Row._model != null && Row._model.Action != null &&
                    Row._model.Action.Kind == ObjectiveActionKind.Extraction)
                {
                    return new Color(0.12f, 0.29f, 0.17f, 0.96f);
                }

                return mapFallback
                    ? new Color(0.22f, 0.27f, 0.24f, 0.96f)
                    : new Color(0.24f, 0.22f, 0.18f, 0.96f);
            }

            private void ApplyNativeActionIcon()
            {
                if (Row._model == null || Row._model.Action == null ||
                    Row._model.Action.Kind != ObjectiveActionKind.Extraction ||
                    !ExitIconResolver.TryGetSprite(out Sprite sprite))
                {
                    return;
                }

                Row._actionIcon = Row.EnsureImage(ActionIconName, 4f);
                Row._actionIcon.sprite = sprite;
                Row._actionIcon.color = Color.white;
                Row._actionIcon.preserveAspect = true;
                Row._actionIcon.raycastTarget = false;
                Row._actionIcon.enabled = true;
                if (Row._typeText != null)
                {
                    Row._typeText.gameObject.SetActive(false);
                }
            }

            private string GetActionSymbol(bool mapFallback)
            {
                if (Row._model == null || Row._model.Action == null)
                {
                    return mapFallback ? "◎" : "i";
                }

                switch (Row._model.Action.Kind)
                {
                    case ObjectiveActionKind.LaunchFlare:
                        return "↑";
                    case ObjectiveActionKind.Extraction:
                        return "✓";
                    case ObjectiveActionKind.PlaceBeacon:
                        return "+";
                    case ObjectiveActionKind.LeaveItemAtLocation:
                        return "↓";
                    default:
                        return mapFallback ? "◎" : "i";
                }
            }

            private void FocusMap()
            {
                if (TryStoryAreas(out var rooms))
                {
                    if (DynamicMapsBridge.TryFocusAreas(Row._quest, Row._condition, rooms, _mapCandidateIndex,
                        out int nextRoom, out string roomMessage)) _mapCandidateIndex = nextRoom;
                    else Row.ShowMessageTooltip(roomMessage);
                    return;
                }
                if (Row._model != null && Row._model.Special != null &&
                    Row._model.Special.Kind == SpecialObjectiveKind.UnderArtilleryFire &&
                    Row._artilleryAreas.Count > 0)
                {
                    int selectedIndex = Math.Abs(_mapCandidateIndex) % Row._artilleryAreas.Count;
                    Row._areaPreview = Row._artilleryAreas[selectedIndex];
                    bool artilleryStarted = DynamicMapsBridge.TryFocusAreas(
                        Row._quest,
                        Row._condition,
                        Row._artilleryAreas,
                        selectedIndex,
                        out int nextAreaIndex,
                        out string artilleryMessage);
                    if (artilleryStarted)
                    {
                        _mapCandidateIndex = nextAreaIndex;
                    }
                    else
                    {
                        Row.ShowMessageTooltip(artilleryMessage);
                    }
                    return;
                }

                if (Row._model != null && Row._model.Combat != null && Row._model.Combat.HasArea &&
                    AreaGeometryProvider.TryResolveCombat(
                        Row._model.Combat,
                        Row._model.MapInternalNames,
                        out Row._combatAreas))
                {
                    Row._areaPreview = Row._combatAreas[0];
                }

                if (Row._combatAreas.Count > 0 && Row._model != null && Row._model.Combat != null &&
                    Row._model.Combat.HasArea)
                {
                    bool areaStarted = DynamicMapsBridge.TryFocusAreas(
                        Row._quest,
                        Row._condition,
                        Row._combatAreas,
                        _mapCandidateIndex,
                        out int nextAreaIndex,
                        out string areaMessage);
                    if (areaStarted)
                    {
                        _mapCandidateIndex = nextAreaIndex;
                    }
                    else
                    {
                        Row.ShowMessageTooltip(areaMessage);
                    }
                    return;
                }

                bool started = DynamicMapsBridge.TryFocus(
                    Row._quest,
                    Row._condition,
                    Row._model != null ? Row._model.MapInternalNames : null,
                    _mapCandidateIndex,
                    out _mapCandidateIndex,
                    out string message);
                if (!started)
                {
                    Row.ShowMessageTooltip(message);
                }
            }

            private TooltipContent BuildMapTooltip()
            {
                if (Row._model.Special?.Kind == SpecialObjectiveKind.UnderArtilleryFire && Row._artilleryAreas.Count > 0)
                {
                    var maps = new List<string>();
                    int zones = 0;
                    foreach (var area in Row._artilleryAreas)
                    {
                        maps.Add(area.MapInternalName);
                        zones += area.ZoneCount;
                    }
                    var artillery = new TooltipContent(UiText.PlannedStrikes)
                        .Add(22, TooltipGlyph.Map, DynamicMapsBridge.BuildMapDisplayNames(maps))
                        .Add(23, TooltipGlyph.Warning, string.Format(UiText.StrikeCount, zones));
                    if (ObjectiveCellInput.Expanded || !Settings.ExpandEnabled)
                        artillery.Add(80, TooltipGlyph.Action, UiText.StrikeHint);
                    return artillery;
                }
                var doc = new TooltipContent(UiText.DynamicMaps);
                if (Row._areaPreview != null)
                    doc.Add(22, TooltipGlyph.Target, Row._areaPreview.DisplaySource);
                else
                    doc.Add(22, TooltipGlyph.Target, DynamicMapsBridge.DescribeTarget(
                        Row._quest, Row._condition, Row._model.MapInternalNames));
                return doc;
            }

            private TooltipContent BuildActionTooltip() => new TooltipContent(UiText.ActionGoal);
        }
    }
}
