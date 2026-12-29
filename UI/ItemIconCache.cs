using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using UnityEngine;

namespace ObjectsPreview.UI
{
    internal static class ItemIconCache
    {
        private const int MaxAttempts = 3;
        private const float RetryDelaySeconds = 0.4f;
        private static readonly TimeSpan FailureCooldown = TimeSpan.FromSeconds(30);

        internal sealed class Batch
        {
            private readonly List<IconRequestHandle> _handles = new();
            internal void Request(string id, Action<Sprite> apply, bool highPriority = true)
            {
                var handle = ItemIconCache.Request(id, apply, highPriority, true);
                if (handle != null) _handles.Add(handle);
            }

            internal void Cancel()
            {
                foreach (var handle in _handles) handle.Cancel();
                _handles.Clear();
            }
        }

        internal sealed class IconRequestHandle
        {
            internal int Generation;
            internal int Priority;
            internal Action<Sprite> Callback;
            internal void Cancel() => Callback = null;
        }

        // Internal launcher settings and the legacy GP-34 cannot be rendered standalone.
        internal static bool CanRender(string id) => !string.IsNullOrEmpty(id) &&
            id != "639af924d0446708ee62294e" && id != "639c3fbbd0446708ee622ee9" &&
            id != "5648b62b4bdc2d9d488b4585";

        private sealed class RenderRequest
        {
            internal string TemplateId;
            internal int Generation;
            internal int Attempt;
            internal Item Instance;
            internal IconRequestHandle InstanceSubscription;
            internal Task<Sprite> RenderTask;
            internal float RetryAt;
        }

        private static readonly Queue<string> CachedKeys = new Queue<string>();
        private static readonly Dictionary<string, Sprite> Sprites =
            new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly Dictionary<string, DateTime> FailedUntil =
            new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private static readonly Dictionary<string, List<IconRequestHandle>> PendingByTemplate =
            new Dictionary<string, List<IconRequestHandle>>(StringComparer.Ordinal);
        private static readonly HashSet<string> InFlight = new HashSet<string>();
        private static readonly LinkedList<RenderRequest> RenderQueue =
            new LinkedList<RenderRequest>();

        private static RenderRequest _active;
        private static int _generation;
        internal static bool SuppressPrefetch { get; set; }

        internal static int CachedCount => Sprites.Count;
        internal static int PendingCount => RenderQueue.Count + (_active == null ? 0 : 1);

        internal static void ShutdownCache()
        {
            _generation++;
            SuppressPrefetch = false;
            _active = null;
            Sprites.Clear();
            CachedKeys.Clear();
            FailedUntil.Clear();
            PendingByTemplate.Clear();
            InFlight.Clear();
            RenderQueue.Clear();
        }

        internal static bool TryGet(string templateId, out Sprite sprite)
        {
            if (!string.IsNullOrEmpty(templateId) &&
                Sprites.TryGetValue(templateId, out sprite) &&
                sprite != null)
                return true;
            sprite = null;
            return false;
        }

        internal static IconRequestHandle Request(
            string templateId,
            Action<Sprite> callback,
            bool highPriority = false, bool tooltip = false)
        {
            if (!CanRender(templateId) || (callback == null && (SuppressPrefetch || RenderQueue.Count >= 12)))
            {
                InvokeCallback(callback, null);
                return null;
            }

            if (TryGet(templateId, out Sprite cached))
            {
                InvokeCallback(callback, cached);
                return null;
            }

            if (FailedUntil.TryGetValue(templateId, out DateTime retryAt))
            {
                if (DateTime.UtcNow < retryAt)
                {
                    InvokeCallback(callback, null);
                    return null;
                }
                FailedUntil.Remove(templateId);
            }

            IconRequestHandle handle = null;
            if (callback != null)
            {
                handle = new IconRequestHandle { Generation = _generation,
                    Callback = callback, Priority = tooltip ? 2 : highPriority ? 1 : 0 };
                if (!PendingByTemplate.TryGetValue(templateId, out List<IconRequestHandle> pending))
                {
                    pending = new List<IconRequestHandle>();
                    PendingByTemplate[templateId] = pending;
                }
                pending.Add(handle);
            }

            if (InFlight.Add(templateId))
            {
                RenderQueue.AddLast(new RenderRequest
                {
                    TemplateId = templateId,
                    Generation = _generation
                });
            }
            return handle;
        }

        internal static IconRequestHandle RequestInstance(Item item, Action<Sprite> callback)
        {
            if (item == null || !CanRender(item.TemplateId))
            {
                InvokeCallback(callback, null);
                return null;
            }

            var handle = new IconRequestHandle { Generation = _generation,
                Callback = callback, Priority = 1 };
            RenderQueue.AddLast(new RenderRequest
            {
                TemplateId = item.TemplateId,
                Instance = item,
                InstanceSubscription = handle,
                Generation = _generation
            });
            return handle;
        }

        // Called once by the plugin host. It never blocks on the render task.
        internal static void Tick()
        {
            if (_active != null)
            {
                if (Time.unscaledTime < _active.RetryAt)
                    return;
                if (_active.RenderTask == null)
                    StartActiveRequest(_active);
                if (_active.RenderTask == null || !_active.RenderTask.IsCompleted)
                    return;

                Sprite sprite = null;
                try
                {
                    if (!_active.RenderTask.IsFaulted && !_active.RenderTask.IsCanceled)
                        sprite = _active.RenderTask.Result;
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug(
                        "Item icon render task failed for " + _active.TemplateId + ": " + ex.Message);
                }

                RenderRequest completed = _active;
                if (sprite == null && Priority(completed) < 0)
                {
                    _active = null;
                    Forget(completed);
                    return;
                }
                if (sprite == null && completed.Attempt + 1 < MaxAttempts)
                {
                    completed.Attempt++;
                    completed.RenderTask = null;
                    completed.RetryAt = Time.unscaledTime + RetryDelaySeconds;
                    RenderQueue.AddLast(completed);
                    _active = null;
                    return;
                }

                _active = null;
                if (completed.Instance != null)
                    InvokeSubscription(completed.InstanceSubscription, sprite);
                else
                    CompleteTemplate(completed.TemplateId, sprite);
            }

            if (_active == null)
            {
                LinkedListNode<RenderRequest> next = SelectNextRequest();
                if (next == null)
                    return;
                _active = next.Value;
                RenderQueue.Remove(next);
                if (_active.Generation != _generation)
                {
                    _active = null;
                    Tick();
                }
                else
                {
                    StartActiveRequest(_active);
                }
            }
        }

        private static void StartActiveRequest(RenderRequest request)
        {
            if (request == null || request.Generation != _generation)
                return;
            try
            {
                request.RenderTask = RenderOnce(request);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to start item icon render: " + ex.Message);
                request.RenderTask = Task.FromResult<Sprite>(null);
            }
        }

        private static int Priority(RenderRequest request)
        {
            if (request.InstanceSubscription != null)
                return request.InstanceSubscription.Callback != null ? 1 : -1;
            if (!PendingByTemplate.TryGetValue(request.TemplateId, out var listeners))
                return SuppressPrefetch ? -1 : 0;
            int priority = -1;
            foreach (var listener in listeners)
                if (listener.Callback != null) priority = Math.Max(priority, listener.Priority);
            return priority;
        }

        private static void Forget(RenderRequest request)
        {
            if (request.InstanceSubscription != null) return;
            PendingByTemplate.Remove(request.TemplateId);
            InFlight.Remove(request.TemplateId);
        }

        private static LinkedListNode<RenderRequest> SelectNextRequest()
        {
            LinkedListNode<RenderRequest> best = null;
            int highest = -1;
            float now = Time.unscaledTime;
            for (var node = RenderQueue.First; node != null;)
            {
                var request = node.Value;
                var next = node.Next;
                int priority = Priority(request);
                if (priority < 0)
                {
                    RenderQueue.Remove(node);
                    Forget(request);
                }
                else if (priority > highest && now >= request.RetryAt)
                {
                    best = node;
                    highest = priority;
                    if (priority == 2) break;
                }
                node = next;
            }
            return best;
        }

        private static async Task<Sprite> RenderOnce(RenderRequest request)
        {
            try
            {
                if (request.Generation != _generation)
                    return null;
                ItemFactory factory = Singleton<ItemFactory>.Instance;
                Item item = request.Instance ??
                    (factory != null ? factory.GetPresetItem(request.TemplateId) : null);
                if (item == null)
                    return null;
                return await ItemViewFactory.GetItemSpriteAsync(item, 1);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Item icon render attempt failed for " + request.TemplateId + ": " + ex.Message);
                return null;
            }
        }

        internal static void Trim(int limit)
        {
            // EFT owns these sprites. Only evict our references.
            while (CachedKeys.Count > limit) Sprites.Remove(CachedKeys.Dequeue());
        }

        private static void CompleteTemplate(string templateId, Sprite sprite)
        {
            InFlight.Remove(templateId);
            if (sprite != null)
            {
                if (!Sprites.ContainsKey(templateId)) CachedKeys.Enqueue(templateId);
                Sprites[templateId] = sprite;
#if IL2CPP
                int limit = Settings.IconLimit;
#else
                int limit = 256;
#endif
                Trim(limit);
            }
            else
                FailedUntil[templateId] = DateTime.UtcNow + FailureCooldown;

            if (!PendingByTemplate.TryGetValue(templateId, out List<IconRequestHandle> pending))
                return;
            PendingByTemplate.Remove(templateId);
            for (int i = 0; i < pending.Count; i++)
                InvokeSubscription(pending[i], sprite);
        }

        private static void InvokeSubscription(IconRequestHandle subscription, Sprite sprite)
        {
            if (subscription == null || subscription.Callback == null ||
                subscription.Generation != _generation)
                return;
            var apply = subscription.Callback;
            subscription.Cancel();
            InvokeCallback(apply, sprite);
        }

        private static void InvokeCallback(Action<Sprite> callback, Sprite sprite)
        {
            try
            {
                if (callback != null)
                    callback(sprite);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to apply cached item icon: " + ex.Message);
            }
        }
    }
}
