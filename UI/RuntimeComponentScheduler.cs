using System;
using System.Collections.Generic;

namespace ObjectsPreview.UI
{
    internal interface IRuntimeComponentTick
    {
        void TickRuntimeComponent();
    }

    internal static class RuntimeComponentScheduler
    {
        private static readonly List<IRuntimeComponentTick> Active = new List<IRuntimeComponentTick>();
        private static readonly HashSet<IRuntimeComponentTick> Registered =
            new HashSet<IRuntimeComponentTick>();

        internal static void Register(IRuntimeComponentTick component)
        {
            if (component != null && Registered.Add(component))
                Active.Add(component);
        }

        internal static void Unregister(IRuntimeComponentTick component)
        {
            if (component == null || !Registered.Remove(component))
                return;
            Active.Remove(component);
        }

        // A map transition can deactivate several objects during one callback.
        // Iterate a reusable snapshot and skip anything disabled in the meantime.
        private static readonly List<IRuntimeComponentTick> Snapshot = new List<IRuntimeComponentTick>();

        internal static int Count => Active.Count;

        internal static void Tick()
        {
            Snapshot.AddRange(Active);
            for (int i = Snapshot.Count - 1; i >= 0; i--)
            {
                IRuntimeComponentTick item = Snapshot[i];
                if (!Registered.Contains(item)) continue;
                if (item is UnityEngine.Object owner && owner == null)
                {
                    Registered.Remove(item);
                    Active.Remove(item);
                    continue;
                }
                try { item.TickRuntimeComponent(); }
                catch (System.Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("TickRuntimeComponent failed: " + ex.Message);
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
