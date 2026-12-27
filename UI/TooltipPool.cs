using System.Collections.Generic;
using UnityEngine;

namespace ObjectsPreview.UI
{
    // Views keep their component identity while the root panel is pooled. They
    // release transient references before their child hierarchy is recycled.
    internal interface ITooltipPooledView
    {
        void ResetForReuse();
    }

    internal static class TooltipPool
    {
        private static readonly Dictionary<string, Stack<GameObject>> Pools =
            new Dictionary<string, Stack<GameObject>>();

        internal static int Count
        {
            get
            {
                int count = 0;
                foreach (var pool in Pools.Values) count += pool.Count;
                return count;
            }
        }

        internal static GameObject Rent(string name, Canvas canvas)
        {
            if (!Pools.TryGetValue(name, out Stack<GameObject> pool))
                return null;

            while (pool.Count > 0)
            {
                GameObject root = pool.Pop();
                if (root == null)
                    continue;

                // Unity destroys children at the end of the frame. If a tooltip
                // is reopened immediately, leave this root in the pool and use a
                // fresh root instead of rendering over pending children.
                if (root.transform.childCount > 0)
                {
                    pool.Push(root);
                    return null;
                }

                root.transform.SetParent(canvas.transform, false);
                root.transform.SetAsLastSibling();
                root.SetActive(true);
                return root;
            }
            return null;
        }

        internal static void Return(GameObject root)
        {
            if (root == null)
                return;

            var follower = root.GetComponent<TooltipPointerFollower>();
            if (follower != null) follower.ReleaseRows();
            foreach (MonoBehaviour component in root.GetComponents<MonoBehaviour>())
            {
                ITooltipPooledView view = component as ITooltipPooledView;
                if (view != null)
                    {
                    try { view.ResetForReuse(); }
                    catch (System.Exception ex)
                    {
                        ObjectsPreviewPlugin.WarnOnce("tooltip reset", ex);
                        Object.Destroy(root);
                        return;
                    }
                }
            }

            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.Destroy(root.transform.GetChild(i).gameObject);

            root.SetActive(false);
            string name = root.name;
            if (!Pools.TryGetValue(name, out Stack<GameObject> pool))
            {
                pool = new Stack<GameObject>();
                Pools[name] = pool;
            }
            if (pool.Contains(root)) return;
            if (pool.Count < 2) pool.Push(root);
            else Object.Destroy(root);
        }

        internal static void Shutdown()
        {
            TooltipBody.Shutdown();
            foreach (Stack<GameObject> pool in Pools.Values)
            {
                while (pool.Count > 0)
                {
                    GameObject root = pool.Pop();
                    if (root != null)
                        Object.Destroy(root);
                }
            }
            Pools.Clear();
        }
    }
}
