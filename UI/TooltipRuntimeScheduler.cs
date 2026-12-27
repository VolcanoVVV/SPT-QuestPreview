using System.Collections.Generic;

namespace ObjectsPreview.UI
{
    internal interface ITooltipRuntimeTick
    {
        void TickRuntime();
    }

    internal static class TooltipRuntimeScheduler
    {
        private static readonly List<ITooltipRuntimeTick> Active = new List<ITooltipRuntimeTick>();
        private static readonly HashSet<ITooltipRuntimeTick> Registered =
            new HashSet<ITooltipRuntimeTick>();

        internal static void Register(ITooltipRuntimeTick view)
        {
            if (view != null && Registered.Add(view))
                Active.Add(view);
        }

        internal static void Unregister(ITooltipRuntimeTick view)
        {
            if (view == null || !Registered.Remove(view))
                return;
            Active.Remove(view);
        }

        // A map transition can deactivate several objects during one callback.
        // Iterate a reusable snapshot and skip anything disabled in the meantime.
        private static readonly List<ITooltipRuntimeTick> Snapshot = new List<ITooltipRuntimeTick>();

        internal static int Count => Active.Count;

        internal static void Tick()
        {
            Snapshot.AddRange(Active);
            for (int i = Snapshot.Count - 1; i >= 0; i--)
            {
                ITooltipRuntimeTick item = Snapshot[i];
                if (!Registered.Contains(item)) continue;
                if (item is UnityEngine.Object owner && owner == null)
                {
                    Registered.Remove(item);
                    Active.Remove(item);
                    continue;
                }
                try { item.TickRuntime(); }
                catch (System.Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("TickRuntime failed: " + ex.Message);
                    Unregister(item);
                }
            }
            Snapshot.Clear();
        }

        internal static void Shutdown()
        {
            Snapshot.Clear();
            Active.Clear();
            Registered.Clear();
        }
    }
}
