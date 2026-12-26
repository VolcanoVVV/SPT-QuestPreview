#if DEBUG
using System;
using System.Reflection;
using EFT.Quests;
using ObjectsPreview.Conditions;
using ObjectsPreview.Models;
using ObjectsPreview.Integrations;
using ObjectsPreview.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ObjectsPreview
{
    // Explicit opt-in. Exercise native wrappers without opening a profile or editing quests.
    internal static partial class NativeSmoke
    {
        internal static void Run()
        {
            GameObject host = null;
            try
            {
                host = RuntimeApi.Create("ObjectsPreview.Test", typeof(RectTransform), typeof(Image));
                var input = host.AddComponent<ObjectiveCellInput>();
                Check(host.transform is RectTransform, "RectTransform");
                Check(input == host.GetComponent<ObjectiveCellInput>(), "component identity");
                Check(ExecuteEvents.CanHandleEvent<IPointerClickHandler>(host), "click handler");
                Check(ExecuteEvents.CanHandleEvent<IPointerEnterHandler>(host), "enter handler");
                Check(ExecuteEvents.CanHandleEvent<IPointerExitHandler>(host), "exit handler");

                const string itemId = "68dbc04cd700686fbf0d77bd";
                var item = new ConditionCompletableItem { target = itemId };
                var held = new ConditionHasItem { target = new[] { itemId } };
                var trigger = new ConditionLocationTrigger { target = "location_trigger" };
                var destroy = new ConditionSearchAndDestroy { target = new[] { "a", "b" } };
                var beacon = new ConditionPlaceBeacon { zoneIds = new[] { "x", "y" } };
                var root = new ConditionCounterCreator
                {
                    VisibilityConditions = new Condition[] { item, held, trigger, destroy, beacon }
                };
                var children = root.VisibilityConditions;
                Check(children[0] is ConditionCompletableItem, "polymorphic condition");
                for (int index = 0; index < 2; ++index)
                {
                    var model = ObjectiveClassifier.Classify(null, children[index]);
                    Check(model.Kind == ObjectivePreviewKind.Item && model.ItemTemplateIds.Contains(itemId),
                        children[index].GetType().Name);
                }
                Check(SpatialObjectiveResolver.GetZoneIds(children[2]).Contains("location_trigger"), "trigger");
                Check(SpatialObjectiveResolver.GetZoneIds(children[3]).Count == 2, "multiple targets");
                Check(SpatialObjectiveResolver.GetZoneIds(children[4]).Count == 2, "multiple beacon zones");
                Check(CombatPortraitProvider.TryGetPortrait(
                    new CombatObjectivePreview { Target = "AnyPmc" }, "smoke", out var portrait, out _) &&
                    portrait != null, "portrait texture");
                Check(CombatPortraitProvider.GetDisplayName("AnyPmc") == "PMC", "portrait manifest");
                Check(StaticObjectiveLocationProvider.TryGetLocationsByZoneIds(
                    new[] { "E9_sniper" }, out var points) && points.Count > 0, "offline coordinates");
                var row = RuntimeApi.Create("TestRow", typeof(RectTransform));
                row.transform.SetParent(host.transform, false);
                row.SetActive(false);
                var view = row.AddComponent<EFT.UI.QuestObjectiveView>();
                var icon = RuntimeApi.Create("Icon", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(row.transform, false);
                view._icon = icon.GetComponent<Image>();
                ObjectivePreviewController.AttachOrRefresh(view, null, trigger, null, null);
                var slot = row.transform.Find("ObjectsPreview.PreviewHost");
                Check(slot != null && slot.gameObject.activeSelf, "preview visible");
                ObjectivePreviewController.AttachOrRefresh(view, null, destroy, null, null);
                Check(row.transform.Find("ObjectsPreview.PreviewHost") == slot, "host reuse");
                ObjectivePreviewController.Release(view);
                Check(!slot.gameObject.activeSelf, "release");
                ObjectivePreviewController.RefreshAll();
                Check(!slot.gameObject.activeSelf, "closed row stays released after refresh");
                ObjectivePreviewController.AttachOrRefresh(view, null, trigger, null, null);
                Check(slot.gameObject.activeSelf, "reopen pooled row");
                ObjectivePreviewController.Release(view);
                CheckTooltipFrame(host);
                CheckMapController();
                ObjectsPreviewPlugin.LogInfo("Native smoke PASS");
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogError("Native smoke failed: " + ex);
            }
            finally
            {
                if (host != null) UnityEngine.Object.Destroy(host);
            }
        }

        private static void CheckTooltipFrame(GameObject host)
        {
            var canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var frame = TooltipFrame.Create("Test.Frame", canvas);
            var panel = (RectTransform)frame.transform;
            TooltipFrame.Size(panel, canvas, 530f, 300f);
            var content = (RectTransform)RuntimeApi.Create("Test.Content", typeof(RectTransform)).transform;
            TooltipFrame.Clip(panel, content, 700f, 200f, 20f, 50f, 10f);
            var viewport = (RectTransform)content.parent;
            Check(viewport.GetComponent<RectMask2D>() != null &&
                Mathf.Abs(viewport.rect.width - 310f) < 0.01f &&
                Mathf.Abs(viewport.rect.height - 240f) < 0.01f, "clipped body");
            Check(!frame.GetComponent<CanvasGroup>().blocksRaycasts, "tooltip input passthrough");
            Check(ExecuteEvents.CanHandleEvent<IScrollHandler>(frame), "tooltip wheel event");
            var tile = RuntimeApi.Create("Test.Tile", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            tile.transform.SetParent(panel, false);
            TooltipItemLink.Bind(tile.GetComponent<Image>(), "68dbc04cd700686fbf0d77bd");
            Check(ExecuteEvents.CanHandleEvent<IPointerClickHandler>(tile), "preview item click event");
            Check(ExecuteEvents.CanHandleEvent<IPointerEnterHandler>(tile) &&
                ExecuteEvents.CanHandleEvent<IPointerExitHandler>(tile), "preview item hover events");
            GameObject empty = TooltipFrame.Create("Test.PooledTooltip", canvas);
            TooltipFrame.Release(empty);
            GameObject reused = TooltipFrame.Create("Test.PooledTooltip", canvas);
            Check(reused == empty, "tooltip root pool reuses empty frame");
            TooltipFrame.Release(reused);
            // Exercise actual TMP measurement, vector strokes, clipping and reuse in a debug client.
            for (int i = 0; i < 2; i++)
            {
                GameObject preview = TooltipFrame.Create("Test.Body", canvas);
                var rect = preview.GetComponent<RectTransform>();
                TooltipFrame.Size(rect, canvas, 500, 320);
                var doc = new TooltipContent("Test");
                foreach (var glyph in Enum.GetValues<TooltipGlyph>())
                    doc.Add(10, glyph, "100 m", true);
                var body = TooltipBody.Create(rect, doc, null, 470);
                body.Mount(rect, 15, 15, 40, 12);
                Check(body.Height > 268 && preview.GetComponentsInChildren<TMPro.TMP_Text>().Length == doc.Parts.Count,
                    "vector cells measured and mounted");
                TooltipFrame.Release(preview);
            }
        }

        private static void Check(bool success, string name)
        {
            if (!success) throw new InvalidOperationException(name);
        }
    }
}
#endif
