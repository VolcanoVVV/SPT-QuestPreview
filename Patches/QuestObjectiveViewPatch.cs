using System;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using ObjectsPreview.UI;
#if IL2CPP
using System.Reflection;
using SPTushonka.Reflection.Patching;
#endif

namespace ObjectsPreview.Patches
{
#if IL2CPP
    internal sealed class QuestObjectiveViewShowPatch : ModulePatch
    {
        internal QuestObjectiveViewShowPatch() : base(ObjectsPreviewPlugin.PluginGuid + ".objective.show") { }
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(QuestObjectiveView), nameof(QuestObjectiveView.Show));

        [PatchPostfix]
#else
    [HarmonyPatch(typeof(QuestObjectiveView), "Show")]
    internal static class QuestObjectiveViewShowPatch
    {
#endif
        private static void Postfix(
            QuestObjectiveView __instance,
            Quest quest,
            Condition condition,
            QuestController questController,
            ItemController itemController)
        {
            try
            {
                ObjectivePreviewController.AttachOrRefresh(
                    __instance,
                    quest,
                    condition,
                    questController,
                    itemController);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogError("Failed to attach objective preview: " + ex);
            }
        }
    }

#if IL2CPP
    internal sealed class QuestObjectiveViewClosePatch : ModulePatch
    {
        internal QuestObjectiveViewClosePatch() : base(ObjectsPreviewPlugin.PluginGuid + ".objective.close") { }
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(QuestObjectiveView), nameof(QuestObjectiveView.Close), Type.EmptyTypes);

        [PatchPrefix]
#else
    [HarmonyPatch(typeof(QuestObjectiveView), "Close")]
    internal static class QuestObjectiveViewClosePatch
    {
#endif
        private static void Prefix(QuestObjectiveView __instance)
        {
            try
            {
                ObjectivePreviewController.Release(__instance);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogError("Failed to release objective preview: " + ex);
            }
        }
    }
}
