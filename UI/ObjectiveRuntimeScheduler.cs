using System;
using System.Collections.Generic;

namespace ObjectsPreview.UI
{
    // One host update drives all live objective rows. Individual rows stay passive
    // MonoBehaviours so a long quest list does not create one Unity Update callback
    // per row.
    internal static class ObjectiveRuntimeScheduler
    {
        private static readonly List<ObjectivePreviewController> Rows =
            new List<ObjectivePreviewController>();
        private static readonly HashSet<ObjectivePreviewController> Membership =
            new HashSet<ObjectivePreviewController>();
        private static bool _shutdown;

        internal static void Register(ObjectivePreviewController row)
        {
            if (row == null || _shutdown || !Membership.Add(row))
                return;
            Rows.Add(row);
        }

        internal static void Unregister(ObjectivePreviewController row)
        {
            if (ReferenceEquals(row, null) || !Membership.Remove(row))
                return;
            Rows.Remove(row);
        }

        // A map transition can deactivate several objects during one callback.
        // Iterate a reusable snapshot and skip anything disabled in the meantime.
        private static readonly List<ObjectivePreviewController> Snapshot = new List<ObjectivePreviewController>();

        internal static int Count => Rows.Count;

        internal static void Tick()
        {
            Snapshot.AddRange(Rows);
            for (int i = Snapshot.Count - 1; i >= 0; i--)
            {
                ObjectivePreviewController item = Snapshot[i];
                if (!Membership.Contains(item)) continue;
                if (item is UnityEngine.Object owner && owner == null)
                {
                    Membership.Remove(item);
                    Rows.Remove(item);
                    continue;
                }
                try { item.TickScheduled(); }
                catch (System.Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("TickScheduled failed: " + ex.Message);
                    Unregister(item);
                }
            }
            Snapshot.Clear();
        }

        internal static void Shutdown()
        {
            _shutdown = true;
            Snapshot.Clear();
            Rows.Clear();
            Membership.Clear();
            _shutdown = false;
        }
    }
}
