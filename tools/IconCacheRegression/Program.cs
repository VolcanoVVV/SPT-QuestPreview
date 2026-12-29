using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using ObjectsPreview.UI;
using UnityEngine;

// Exercise the actual queue source with a controllable renderer and a single
// thread context, without starting Unity or loading game assets.
namespace UnityEngine
{
    public class Sprite { }
    public static class Time
    {
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        public static float unscaledTime => (float)Clock.Elapsed.TotalSeconds;
    }
}
namespace Comfort.Common { public static class Singleton<T> where T : new() { public static T Instance = new T(); } }
namespace EFT.InventoryLogic { public class Item { public string TemplateId; } }
namespace EFT { public class ItemFactory { public Item GetPresetItem(string id) => new Item { TemplateId = id }; } }
namespace ObjectsPreview { public static class ObjectsPreviewPlugin { public static void LogDebug(string message) { } } }
namespace EFT.UI.DragAndDrop
{
    public static class ItemViewFactory
    {
        public static readonly Queue<Item> Started = new Queue<Item>();
        public static TaskCompletionSource<Sprite> Pending;
        public static int Active;
        public static int MaxActive;
        public static async Task<Sprite> GetItemSpriteAsync(Item item, int scale)
        {
            Started.Enqueue(item);
            Active++;
            MaxActive = Math.Max(MaxActive, Active);
            Pending = new TaskCompletionSource<Sprite>();
            try { return await Pending.Task; }
            finally { Active--; }
        }
    }
}

internal sealed class PumpContext : SynchronizationContext
{
    private readonly ConcurrentQueue<Action> _work = new ConcurrentQueue<Action>();
    public override void Post(SendOrPostCallback callback, object state) => _work.Enqueue(() => callback(state));
    public void Until(Func<bool> done)
    {
        var timer = Stopwatch.StartNew();
        while (!done())
        {
            if (timer.Elapsed.TotalSeconds > 5) throw new Exception("Queue test timed out");
            if (_work.TryDequeue(out Action work))
                work();
            else
                Thread.Sleep(1);
            ItemIconCache.Tick();
        }
    }
}

internal static class Program
{
    private static int _passed;
    private static readonly PumpContext Context = new PumpContext();
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        _passed++;
    }
    private static Item Next()
    {
        Context.Until(() => ItemViewFactory.Started.Count > 0);
        return ItemViewFactory.Started.Dequeue();
    }
    private static void Finish(Sprite sprite) => ItemViewFactory.Pending.SetResult(sprite);

    public static void Main()
    {
        SynchronizationContext.SetSynchronizationContext(Context);
        int visibleCallbacks = 0;
        ItemIconCache.Request("background", null, false);
        ItemIconCache.Request("visible", sprite => visibleCallbacks++, true);
        ItemIconCache.Request("visible", sprite => visibleCallbacks++, true);
        Check(Next().TemplateId == "visible", "visible batch must precede prefetch");
        var cached = new Sprite();
        Finish(cached);
        Context.Until(() => visibleCallbacks == 2);
        Check(ItemIconCache.TryGet("visible", out Sprite result) && result == cached, "render result shared by template");
        Check(Next().TemplateId == "background", "duplicate request renders only once");
        Finish(new Sprite());
        bool completed = false;
        ItemIconCache.Request("visible", sprite => completed = sprite == cached);
        Check(completed, "cached callback completes synchronously");
        ItemIconCache.Request("visible", sprite => throw new Exception("bad subscriber"));
        Check(true, "cached subscriber exceptions are isolated");

        var custom = new Item { TemplateId = "visible" };
        Sprite customSprite = null;
        ItemIconCache.RequestInstance(custom, sprite => customSprite = sprite);
        Check(ReferenceEquals(Next(), custom), "custom build retains its instance");
        Finish(new Sprite());
        Context.Until(() => customSprite != null);
        Check(ItemIconCache.TryGet("visible", out result) && result == cached && result != customSprite,
            "custom builds never overwrite template sprites");

        int failureCallbacks = 0;
        ItemIconCache.Request("broken", sprite => { Check(sprite == null, "failed icon returns null"); failureCallbacks++; });
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Check(Next().TemplateId == "broken", "failed icon retry stays in queue");
            Finish(null);
        }
        Context.Until(() => failureCallbacks == 1);
        ItemIconCache.Request("broken", sprite => failureCallbacks++);
        Check(failureCallbacks == 2, "failure cooldown prevents repeated renders on every page turn");
        var failed = (Dictionary<string, DateTime>)typeof(ItemIconCache)
            .GetField("FailedUntil", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        failed["broken"] = DateTime.UtcNow.AddSeconds(-1);
        ItemIconCache.Request("broken", sprite => failureCallbacks++);
        Check(Next().TemplateId == "broken", "failed template can recover after cooldown");
        Finish(new Sprite());
        Context.Until(() => failureCallbacks == 3);

        bool oldCallback = false;
        ItemIconCache.Request("old", sprite => oldCallback = true);
        Check(Next().TemplateId == "old", "shutdown fixture starts rendering");
        ItemIconCache.ShutdownCache();
        bool newCallback = false;
        ItemIconCache.Request("new", sprite => newCallback = true, true);
        Finish(new Sprite());
        Check(Next().TemplateId == "new", "new generation resumes after old render releases camera");
        Check(!oldCallback && !ItemIconCache.TryGet("old", out result), "shutdown drops stale callback and cache entry");
        Finish(new Sprite());
        Context.Until(() => newCallback);
        Check(ItemViewFactory.MaxActive == 1, "all template and instance rendering remains serial");
        bool emptyCompleted = false;
        ItemIconCache.Request(null, sprite => emptyCompleted = sprite == null);
        Check(emptyCompleted, "invalid template releases waiting page slot");
        var batch = new ItemIconCache.Batch();
        int stale = 0, shared = 0, foreground = 0;
        batch.Request("stale", _ => stale++);
        batch.Request("shared", _ => stale++);
        ItemIconCache.Request("shared", _ => shared++, true);
        ItemIconCache.RequestInstance(new Item { TemplateId = "cancelled-build" }, _ => stale++).Cancel();
        batch.Cancel();
        batch.Request("expanded", _ => foreground++);
        Check(Next().TemplateId == "expanded", "current tooltip wins over row and cancelled requests");
        Finish(new Sprite());
        Check(Next().TemplateId == "shared", "cancelling one subscriber preserves shared row");
        Finish(new Sprite());
        Context.Until(() => shared == 1);
        Check(foreground == 1 && stale == 0 && ItemIconCache.PendingCount == 0, "stale work removed");
        ItemIconCache.Request("queued-prefetch", null);
        ItemIconCache.Request("promoted", null);
        ItemIconCache.SuppressPrefetch = true;
        ItemIconCache.Request("new-prefetch", null);
        Check(ItemIconCache.PendingCount == 2, "raid suppresses new speculative work");
        ItemIconCache.Request("promoted", _ => shared++, true);
        Check(Next().TemplateId == "promoted", "already queued icon can still become visible in raid");
        Finish(new Sprite());
        Context.Until(() => shared == 2);
        Check(ItemIconCache.PendingCount == 0, "raid discards work with no listeners");
        var vanished = ItemIconCache.Request("vanished", _ => stale++, true);
        Check(Next().TemplateId == "vanished", "visible row still renders in raid");
        vanished.Cancel();
        Finish(null);
        Context.Until(() => ItemIconCache.PendingCount == 0);
        Check(!failed.ContainsKey("vanished") && stale == 0, "cancelled icon has no retry or cooldown");
        ItemIconCache.SuppressPrefetch = false;
        ItemIconCache.Request("queued-prefetch", null);
        Check(Next().TemplateId == "queued-prefetch", "leaving raid resumes prefetch");
        Finish(new Sprite());
        Context.Until(() => ItemIconCache.PendingCount == 0);
        int skipped = 0;
        foreach (string id in new[] {"639af924d0446708ee62294e", "639c3fbbd0446708ee622ee9", "5648b62b4bdc2d9d488b4585"})
        {
            ItemIconCache.Request(id, s => { if (s == null) skipped++; });
            ItemIconCache.RequestInstance(new Item { TemplateId = id }, s => { if (s == null) skipped++; });
        }
        Check(skipped == 6 && ItemIconCache.PendingCount == 0, "no standalone internal launcher prefabs");
        Check(ItemIconCache.CanRender("5e81ebcd8e146c7080625e15"), "real FN40GL is still rendered");
        for (int i = 0; i < 260; i++)
        {
            bool done = false;
            string key = "bounded-" + i;
            ItemIconCache.Request(key, sprite => done = true);
            if (Next().TemplateId != key) throw new Exception("unexpected queued item");
            Finish(new Sprite());
            Context.Until(() => done);
        }
        Check(!ItemIconCache.TryGet("bounded-3", out _) && ItemIconCache.TryGet("bounded-4", out _) &&
            ItemIconCache.TryGet("bounded-259", out _), "bounded cache retains only the latest 256 sprites");
        ItemIconCache.ShutdownCache();
        Check(!ItemIconCache.TryGet("bounded-259", out _), "shutdown clears bounded cache");
        Console.WriteLine("PASS: " + _passed + " icon queue assertions (fake renderer; native rendering requires game).");
    }
}
