#if IL2CPP
using System;
using System.Reflection;
using EFT.Quests;
using EFT.UI.Quests;
using HarmonyLib;
using ObjectsPreview.UI;
using SPTushonka.Reflection.Patching;

namespace ObjectsPreview.Patches
{
    internal sealed class StoryObjectivePatch : ModulePatch
    {
        internal StoryObjectivePatch() : base(ObjectsPreviewPlugin.PluginGuid + ".story.show") { }
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(MainQuestTaskView), nameof(MainQuestTaskView.Show),
                new[] { typeof(MainQuest), typeof(Condition), typeof(IChaptersViewController) });

        [PatchPostfix]
        private static void Postfix(MainQuestTaskView __instance, MainQuest __0, Condition __1, IChaptersViewController __2)
        {
            try { StoryObjectiveBinding.Attach(__instance, __0, __1, __2); }
            catch (Exception ex) { ObjectsPreviewPlugin.LogDebug("Story row unavailable: " + ex.Message); }
        }
    }

    internal sealed class StoryVisibilityPatch : ModulePatch
    {
        internal StoryVisibilityPatch() : base(ObjectsPreviewPlugin.PluginGuid + ".story.visibility") { }
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(MainQuestTaskView), nameof(MainQuestTaskView.UpdateVisibility), Type.EmptyTypes);

        [PatchPostfix]
        private static void Postfix(MainQuestTaskView __instance)
        {
            try { __instance.GetComponent<StoryObjectiveBinding>()?.Schedule(); }
            catch (Exception ex) { ObjectsPreviewPlugin.LogDebug("Story visibility unavailable: " + ex.Message); }
        }
    }
}
#endif
