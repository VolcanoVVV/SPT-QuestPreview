using System;
using System.Reflection;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using UnityEngine;
#if IL2CPP
using SPTushonka.Reflection.Patching;
#endif

namespace ObjectsPreview.Patches
{
#if IL2CPP
    internal sealed class HiddenObjectiveVisibilityPatch : ModulePatch
    {
        internal HiddenObjectiveVisibilityPatch() : base(ObjectsPreviewPlugin.PluginGuid + ".objective.visibility") { }
        private static readonly PropertyInfo ConditionsField =
            AccessTools.Property(typeof(ConditionalObjectivesView<QuestObjectiveView>), "_conditions");

        protected override MethodBase GetTargetMethod()
        {
            Type closure = AccessTools.Inner(typeof(QuestObjectivesView), "__c__DisplayClass12_0");
            return closure == null ? null :
                AccessTools.DeclaredMethod(closure, "_StartCreateViewListOperation_b__0", new[] { typeof(Condition) });
        }

        [PatchPostfix]
#else
    [HarmonyPatch]
    internal static class HiddenObjectiveVisibilityPatch
    {
        private static readonly FieldInfo ConditionsField =
            AccessTools.Field(typeof(ConditionalObjectivesView<QuestObjectiveView>), "_conditions");

        private static MethodBase TargetMethod()
        {
            Type closure = AccessTools.Inner(typeof(QuestObjectivesView), "CG_StartCreateViewListOperation");
            return closure != null ? AccessTools.Method(closure, "method_0") : null;
        }

#endif
        private static void Postfix(Condition __0, ref bool __result)
        {
            if (Settings.RevealHiddenObjectives && __0 != null && __0.FirstLevel)
            {
                __result = true;
            }
        }

        internal static void RefreshActiveViews()
        {
            if (ConditionsField == null)
            {
                return;
            }

            QuestObjectivesView[] views = Resources.FindObjectsOfTypeAll<QuestObjectivesView>();
            for (int i = 0; i < views.Length; i++)
            {
                QuestObjectivesView view = views[i];
                if (view == null || view.gameObject == null || !view.gameObject.activeInHierarchy)
                {
                    continue;
                }

                var conditions = ConditionsField.GetValue(view) as ConditionCollection;
                if (conditions != null)
                {
                    view.UpdateConditions(conditions);
                }
            }
        }
    }
}

