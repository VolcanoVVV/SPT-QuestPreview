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

        internal sealed class IconRequestHandle
        {
            private readonly long _id;
            private readonly int _generation;
            private bool _cancelled;
            internal IconRequestHandle(long id, int generation) { _id = id; _generation = generation; }
            internal void Cancel()
            {
                if (_cancelled) return;
                _cancelled = true;
                CancelSubscription(_id, _generation);
            }
        }

        private sealed class Subscription
        {
            internal long Id;
            internal int Generation;
            internal Action<Sprite> Callback;
            internal bool Cancelled;
        }

        private sealed class RenderRequest
        {
            internal string TemplateId;
            internal int Generation;
            internal int Attempt;
            internal Item Instance;
            internal Subscription InstanceSubscription;
            internal Task<Sprite> RenderTask;
            internal float RetryAt;
        }

        private static readonly Queue<string> CachedKeys = new Queue<string>();
        private static readonly Dictionary<string, Sprite> Sprites =
            new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly Dictionary<string, DateTime> FailedUntil =
            new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private static readonly Dictionary<string, List<Subscription>> PendingByTemplate =
            new Dictionary<string, List<Subscription>>(StringComparer.Ordinal);
        private static readonly HashSet<string> InFlight = new HashSet<string>();
        private static readonly HashSet<string> PriorityTemplates = new HashSet<string>();
        private static readonly LinkedList<RenderRequest> RenderQueue =
            new LinkedList<RenderRequest>();

        private static RenderRequest _active;
        private static int _generation;
        private static long _nextSubscriptionId;

        internal static int CachedCount => Sprites.Count;
        internal static int PendingCount => RenderQueue.Count + (_active == null ? 0 : 1);

        internal static void ShutdownCache()
        {
            _generation++;
            _active = null;
            Sprites.Clear();
            CachedKeys.Clear();
            FailedUntil.Clear();
            PendingByTemplate.Clear();
            InFlight.Clear();
            PriorityTemplates.Clear();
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
            bool highPriority = false)
        {
            if (string.IsNullOrEmpty(templateId))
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
                Subscription subscription = new Subscription
                {
                    Id = ++_nextSubscriptionId,
                    Generation = _generation,
                    Callback = callback
                };
                handle = new IconRequestHandle(subscription.Id, subscription.Generation);
                if (!PendingByTemplate.TryGetValue(templateId, out List<Subscription> pending))
                {
                    pending = new List<Subscription>();
                    PendingByTemplate[templateId] = pending;
                }
                pending.Add(subscription);
            }

            if (highPriority)
                PriorityTemplates.Add(templateId);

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
            if (item == null)
            {
                InvokeCallback(callback, null);
                return null;
            }

            Subscription subscription = null;
            IconRequestHandle handle = null;
            if (callback != null)
            {
                subscription = new Subscription
                {
                    Id = ++_nextSubscriptionId,
                    Generation = _generation,
                    Callback = callback
                };
                handle = new IconRequestHandle(subscription.Id, subscription.Generation);
            }

            RenderQueue.AddLast(new RenderRequest
            {
                TemplateId = item.TemplateId,
                Instance = item,
                InstanceSubscription = subscription,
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
                if (sprite == null && completed.Attempt + 1 < MaxAttempts)
                {
                    completed.Attempt++;
                    completed.RenderTask = null;
                    completed.RetryAt = Time.unscaledTime + RetryDelaySeconds;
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

        private static LinkedListNode<RenderRequest> SelectNextRequest()
        {
            for (LinkedListNode<RenderRequest> node = RenderQueue.First;
                 node != null;
                 node = node.Next)
            {
                if (node.Value.Instance != null ||
                    PriorityTemplates.Contains(node.Value.TemplateId))
                    return node;
            }
            return RenderQueue.First;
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
            PriorityTemplates.Remove(templateId);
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

            if (!PendingByTemplate.TryGetValue(templateId, out List<Subscription> pending))
                return;
            PendingByTemplate.Remove(templateId);
            for (int i = 0; i < pending.Count; i++)
                InvokeSubscription(pending[i], sprite);
        }

        private static void CancelSubscription(long id, int generation)
        {
            foreach (List<Subscription> pending in PendingByTemplate.Values)
            {
                for (int i = 0; i < pending.Count; i++)
                {
                    if (pending[i].Id == id && pending[i].Generation == generation)
                    {
                        pending[i].Cancelled = true;
                        return;
                    }
                }
            }
            for (LinkedListNode<RenderRequest> node = RenderQueue.First;
                 node != null;
                 node = node.Next)
            {
                Subscription subscription = node.Value.InstanceSubscription;
                if (subscription != null && subscription.Id == id &&
                    subscription.Generation == generation)
                {
                    subscription.Cancelled = true;
                    return;
                }
            }
            if (_active != null && _active.InstanceSubscription != null &&
                _active.InstanceSubscription.Id == id)
                _active.InstanceSubscription.Cancelled = true;
        }

        private static void InvokeSubscription(Subscription subscription, Sprite sprite)
        {
            if (subscription == null || subscription.Cancelled ||
                subscription.Generation != _generation)
                return;
            InvokeCallback(subscription.Callback, sprite);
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
