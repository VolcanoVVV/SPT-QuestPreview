#if IL2CPP
using System;
using EFT.Quests;
using EFT.UI.Quests;
using HarmonyLib;
using ObjectsPreview.UI;

namespace ObjectsPreview.Patches
{
    [HarmonyPatch(typeof(MainQuestTaskView), "Show")]
    internal static class StoryObjectivePatch
    {
        private static void Postfix(MainQuestTaskView __instance, MainQuest __0, Condition __1, IChaptersViewController __2)
        {
            try { StoryObjectiveBinding.Attach(__instance, __0, __1, __2); }
            catch (Exception ex) { ObjectsPreviewPlugin.LogDebug("Story row unavailable: " + ex.Message); }
        }
    }

    [HarmonyPatch(typeof(MainQuestTaskView), "UpdateVisibility")]
    internal static class StoryVisibilityPatch
    {
        private static void Postfix(MainQuestTaskView __instance)
        {
            try { __instance.GetComponent<StoryObjectiveBinding>()?.Schedule(); }
            catch (Exception ex) { ObjectsPreviewPlugin.LogDebug("Story visibility unavailable: " + ex.Message); }
        }
    }
}
#endif
