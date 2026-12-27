using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ObjectsPreview.UI
{
    // Tasks may finish on a worker thread, but their continuations must always
    // run from the Unity Update loop. This keeps UI and game-object access on
    // the main thread while avoiding async-void lifetime leaks.
    internal static class RuntimeTaskPump
    {
        private interface IPendingTask
        {
            bool IsCompleted { get; }
            void Complete();
        }

        private sealed class PendingTask<T> : IPendingTask
        {
            private readonly Task<T> _task;
            private readonly Action<T, Exception> _callback;

            internal PendingTask(Task<T> task, Action<T, Exception> callback)
            {
                _task = task;
                _callback = callback;
            }

            public bool IsCompleted => _task.IsCompleted;

            public void Complete()
            {
                T value = default;
                Exception error = null;
                try
                {
                    value = _task.GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                try
                {
                    _callback?.Invoke(value, error);
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Main-thread task callback failed: " + ex.Message);
                }
            }
        }

        private static readonly List<IPendingTask> Pending = new List<IPendingTask>();

        internal static void Start<T>(Task<T> task, Action<T, Exception> callback)
        {
            if (task == null)
            {
                callback?.Invoke(default, new ArgumentNullException(nameof(task)));
                return;
            }
            Pending.Add(new PendingTask<T>(task, callback));
        }

        internal static int Count => Pending.Count;

        internal static void Tick()
        {
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                if (!Pending[i].IsCompleted)
                    continue;

                IPendingTask task = Pending[i];
                Pending.RemoveAt(i);
                task.Complete();
            }
        }

        internal static void Shutdown() => Pending.Clear();
    }
}
