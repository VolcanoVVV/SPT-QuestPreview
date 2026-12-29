using System;
using System.Reflection;
using EFT.Quests;
using EFT.UI;
using HarmonyLib;
using ObjectsPreview.UI;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace ObjectsPreview.Compatibility
{
    internal static class TaskUiAdapters
    {
        // Called on the first game update, after BepInEx has loaded optional plugins.
        internal static void Install(Action<Func<ModulePatch>> enable)
        {
            bool haveTracker = false, haveSorting = false;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic) continue;
                try
                {
                    var tracker = assembly.GetType("DrakiaXYZ.QuestTracker.Components.QuestClickComponent");
                    if (tracker != null && !haveTracker)
                    {
                        var update = AccessTools.DeclaredMethod(tracker, "Update", Type.EmptyTypes);
                        if (update != null)
                        {
                            enable(() => new TrackerClickPatch(update));
                            haveTracker = true;
                        }
                    }
                    if (!haveSorting && assembly.GetType("DrakiaXYZ.TaskListFixes.TaskListFixesPlugin") != null)
                    {
                        enable(() => new TasksSortPatch());
                        haveSorting = true;
                    }
                    if (haveTracker && haveSorting) break;
                }
                catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("optional task UI adapter", ex); }
            }
        }

    }

    internal sealed class TrackerClickPatch : ModulePatch
    {
        private readonly MethodInfo _update;
        internal TrackerClickPatch(MethodInfo update) : base(ObjectsPreviewPlugin.PluginGuid + ".tracker") =>
            _update = update;
        protected override MethodBase GetTargetMethod() => _update;

        [PatchPrefix]
        private static bool Prefix()
        {
            // Tracker polls the right button independently of EventSystem.Use().
            // Ignore only clicks owned by the preview or its native item menu.
            try
            {
                return !Settings.Enabled || !Input.GetMouseButtonDown(1) ||
                    (!ObjectiveCellInput.PointerOverPanel && !TooltipItemLink.MenuOpen);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.WarnOnce("quest tracker click", ex);
                return true;
            }
        }
    }

    internal sealed class TasksSortPatch : ModulePatch
    {
        internal TasksSortPatch() : base(ObjectsPreviewPlugin.PluginGuid + ".task-sort") { }

        // Task List Fixes uses the comparer overload directly.
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(TasksPanel), nameof(TasksPanel.Sort), new[] {
                typeof(Il2CppSystem.Collections.Generic.IComparer<Quest>), typeof(bool) });

        [PatchPostfix]
        private static void Postfix(TasksPanel __instance)
        {
            // A delayed hover must never follow a recycled row. Pinned previews stay put.
            try { ObjectiveCellInput.CancelHoverWithin(__instance.transform); }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("task list sort", ex); }
        }
    }
}
