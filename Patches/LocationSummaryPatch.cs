#if IL2CPP
using System;
using System.Reflection;
using EFT.Quests;
using EFT.UI;
using EFT.UI.Matchmaker;
using HarmonyLib;
using ObjectsPreview.UI;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;
using Location = JsonType.LocationSettings.Location;

namespace ObjectsPreview.Patches
{
    // Bind to each actual button rather than a list of maps or screen coordinates.
    internal sealed class LocationSummaryPatch : ModulePatch
    {
        private const string Child = "QuestPreviewObjectives";
        internal LocationSummaryPatch() : base(ObjectsPreviewPlugin.PluginGuid + ".locations") { }

        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(LocationButton), nameof(LocationButton.Show));

        [PatchPostfix]
        private static void Postfix(LocationButton __instance, Location __0)
        {
            try
            {
                if (__0 == null) return;
                var screen = __instance.GetComponentInParent<MatchMakerSelectionLocationScreen>(true);
                if (screen == null) return;
                var parent = __instance.transform;
                var existing = parent.Find(Child);
                var go = existing != null ? existing.gameObject :
                    RuntimeApi.Create(Child, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                if (existing == null)
                {
                    // Stay hidden until the screen has finished binding the role and time.
                    go.SetActive(false);
                    go.GetComponent<LayoutElement>().ignoreLayout = true;
                    var rect = go.GetComponent<RectTransform>();
                    rect.SetParent(parent, false);
                    rect.anchorMin = rect.anchorMax = new Vector2(0f, .5f);
                    rect.pivot = new Vector2(1, .5f);
                    rect.sizeDelta = new Vector2(ObjectiveButtonLayout.IconSize, ObjectiveButtonLayout.IconSize);
                    go.AddComponent<LocationSummaryLayout>();
                    go.AddComponent<ObjectiveCellInput>();
                }
                go.GetComponent<LocationSummaryLayout>().Bind(__instance);
                var image = go.GetComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = true;
                image.color = new Color(.97f, .84f, .52f);
                image.sprite = ResolveIcon();
                var summary = screen.GetComponent<LocationSummaryScreen>() ??
                    screen.gameObject.AddComponent<LocationSummaryScreen>();
                summary.Bind(screen, __0, go.GetComponent<ObjectiveCellInput>());
            }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("location summary button", ex); }
        }

        private static Sprite ResolveIcon()
        {
            try
            {
                var sprites = EFTHardSettings.Instance?.StaticIcons?.QuestIconTypeSprites;
                if (sprites != null && sprites.TryGetValue(EQuestIconType.Elimination, out var icon) && icon != null)
                    return icon;
            }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("map button icon", ex); }
            return ObjectiveButtonIcons.Eye;
        }
    }
}
#endif
