using System.Reflection;
using System.Text.Json;
using Comfort.Common;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using ObjectsPreview;
using ObjectsPreview.Integrations;
using ObjectsPreview.UI;
using SPTushonka.Common.Http;
using UnityEngine;
using Scene = UnityEngine.Object;
using Areas = ObjectsPreview.Integrations.AreaGeometryProvider;
using Metadata = ObjectsPreview.Integrations.ServerMetadataProvider;

int passed = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    passed++;
}

void Tick(float time, bool inRaid = true)
{
    Time.unscaledTime = time;
    DynamicMapsBridge.IsInRaid = inRaid;
    Areas.Tick(inRaid, time);
}

int Drain(float time)
{
    int frames = 0;
    do
    {
        Tick(time);
        if (++frames > 1000) throw new Exception("Unbounded area work");
    } while (Areas.HasWork);
    return frames;
}

void Flush()
{
    var timer = System.Diagnostics.Stopwatch.StartNew();
    while (RuntimeTaskPump.Count != 0)
    {
        if (timer.ElapsedMilliseconds > 5000) throw new Exception("Cache writer timed out");
        RuntimeTaskPump.Tick();
        Thread.Sleep(1);
    }
}

var directory = Directory.CreateTempSubdirectory("QuestPreviewRaid-");
BepInEx.Paths.ConfigPath = directory.FullName;
string file = Path.Combine(directory.FullName, "ObjectsPreview", "area_geometry.learned.json");
try
{
    var poll = typeof(Metadata).GetField("_nextAttemptUtc", BindingFlags.NonPublic | BindingFlags.Static);
    Metadata.BeginLoad();
    poll.SetValue(null, DateTime.MinValue);
    Metadata.Tick(true);
    Flush();
    Check(RequestHandler.Calls == 1, "First metadata load still allowed in raid");
    poll.SetValue(null, DateTime.MinValue);
    for (int i = 0; i < 120; i++) Metadata.Tick(true);
    Check(RequestHandler.Calls == 1, "No recurring sync in raid");
    Metadata.Tick(false);
    Flush();
    Check(RequestHandler.Calls == 2, "Overdue metadata sync resumes in menus");
    Check(Metadata.ApplyJson("""{"schemaVersion":1,"revision":2,"full":true,"locationZoneIds":["one","two"],"zones":[{"id":"server","map":"Woods","position":{"x":1,"y":2,"z":3},"scale":{"x":1,"y":1,"z":1}}]}"""), "metadata with server geometry");

    Singleton<GameWorld>.Instance = new();
    var shared = new BoxCollider();
    Scene.Scene.Add(new("one", shared, new BoxCollider()));
    Scene.Scene.Add(new("one", shared));
    Scene.Scene.Add(new("two", new Collider()));
    Scene.Scene.Add(new("later", new BoxCollider()));
    for (int i = 0; i < 300; i++) Scene.Scene.Add(new("unrelated" + i, new BoxCollider()));
    Settings.Learning = AreaLearningMode.OnDemand;
    Tick(0);
    Areas.RegisterZones(["one", "two", "server"]);
    Areas.TryResolveAll(["one"], ["Woods"], out _);
    Areas.RequestPreview(["one"], ["Interchange"]);
    Areas.RequestPreview(["server"], ["Woods"]);
    for (int i = 1; i <= 120; i++) Tick(i);
    Check(Scene.Searches == 0 && !File.Exists(file), "No scans on first raid, classification, wrong map or server hit");
    Areas.RequestPreview(["one", "ONE", "missing"], ["Woods"]);
    Check(Scene.Searches == 0, "Never search inside the pointer event");
    int frames = Drain(121);
    Flush();
    Check(frames > 12 && Scene.Searches == 1 && TriggerWithId.Visits == 2, "Budgeted lookup and only requested colliders");
    Check(Areas.TryResolveAll(["one"], ["Woods"], out var first) && first.Count == 1 &&
        first[0].Shapes.Count == 2 && first[0].Shapes[0].Points.Count == 4, "Duplicate colliders count once");
    Check(File.Exists(file) && ObjectsPreviewPlugin.Logs.Any(line => line.Contains("searchMs=")) &&
        ObjectsPreviewPlugin.Logs.Any(line => line.Contains("worker=true")), "Perf and cache completion logs");
    for (int i = 0; i < 200; i++) Areas.RequestPreview(["one", "missing"], ["Woods"]);
    Drain(122);
    Check(Scene.Searches == 1 && TriggerWithId.Visits == 2, "Negative and positive hits memoized");
    Areas.RequestPreview(["two"], ["any"]);
    Drain(123);
    Flush();
    Check(Scene.Searches == 1 && TriggerWithId.Visits == 3, "Additional IDs reuse the raid index");
    string saved = File.ReadAllText(file);
    Check(JsonDocument.Parse(saved).RootElement.GetProperty("areas").GetArrayLength() == 2,
        "Cache contains only requested local geometry");
    Tick(124, false);
    Areas.Shutdown();
    Singleton<GameWorld>.Instance = new();
    Tick(125);
    Areas.RequestPreview(["one", "two"], ["Woods"]);
    Drain(140);
    Check(Scene.Searches == 1, "Persisted warm-cache hit avoids scene access");
    Settings.Learning = AreaLearningMode.Off;
    Tick(141);
    Areas.RequestPreview(["later"], ["Woods"]);
    Drain(160);
    Check(Scene.Searches == 1 && Areas.TryResolveAll(["one"], ["Woods"], out _), "Off preserves cached positions");
    Settings.Learning = AreaLearningMode.Automatic;
    Areas.RegisterZones(["one", "two"]);
    Tick(161);
    Tick(168.9f);
    Check(Scene.Searches == 1, "Automatic respects the original warm-up delay");
    int automaticFrames = Drain(169);
    Flush();
    Check(Scene.Searches == 2 && saved == File.ReadAllText(file), "Unchanged automatic snapshot leaves file intact");
    Areas.RegisterZones(["later"]);
    Drain(171);
    Flush();
    Check(Scene.Searches == 2 && Areas.TryResolveAll(["later"], ["Woods"], out _), "Late ID without global rescan");

    var before = File.ReadAllText(file);
    Singleton<GameWorld>.Instance = new() { MainPlayer = new() { Location = "factory4_day" } };
    Tick(172);
    Tick(181);
    Tick(181.1f);
    Check(Areas.HasWork, "Scene scan spans frames");
    Tick(182, false);
    Check(!Areas.HasWork && before == File.ReadAllText(file), "Leaving discards partial work");
    Singleton<GameWorld>.Instance = new() { MainPlayer = new() { Location = "factory4_night" } };
    Tick(183);
    Tick(192);
    DynamicMapsBridge.IsAvailable = false;
    Tick(193);
    Check(!Areas.HasWork && before == File.ReadAllText(file), "Disabling maps cancels pending slices");
    DynamicMapsBridge.IsAvailable = true;
    Settings.Learning = AreaLearningMode.OnDemand;
    Tick(194);
    Areas.RequestPreview(["one"], ["factory4_day"]);
    Drain(205);
    Check(!Areas.TryResolveAll(["one"], ["factory4_night"], out _), "Day and night objectives stay separate");
    Areas.RequestPreview(["one"], ["factory4_night"]);
    Drain(206);
    Flush();
    Check(Areas.TryResolveAll(["one"], ["factory4_night"], out _) &&
        !Areas.TryResolveAll(["one"], ["factory4_day"], out _), "New world uses its own index");
    Check(!Directory.EnumerateFiles(Path.GetDirectoryName(file), "*.tmp").Any(), "Atomic writer cleans temp files");

    int indexedSearches = Scene.Searches;
    int visits = TriggerWithId.Visits;
    TriggerWithId.FailuresRemaining = 1;
    Areas.RequestPreview(["two"], ["factory4_night"]);
    Drain(207);
    Drain(211.9f);
    Check(TriggerWithId.Visits == visits + 1 && !Areas.TryResolveAll(["two"], ["factory4_night"], out _),
        "Failed batch waits before retrying and publishes no partial result");
    Drain(212);
    Flush();
    Check(TriggerWithId.Visits == visits + 2 && Scene.Searches == indexedSearches &&
        Areas.TryResolveAll(["two"], ["factory4_night"], out _), "Transient failures reuse the index after the delay");
    TriggerWithId.FailuresRemaining = 2;
    Areas.RequestPreview(["later"], ["factory4_night"]);
    Drain(213);
    Drain(218);
    for (int i = 219; i <= 260; i++) Drain(i);
    Check(TriggerWithId.Visits == visits + 4 && !Areas.TryResolveAll(["later"], ["factory4_night"], out _),
        "Repeated failure stops after one retry without a new request");
    Areas.RequestPreview(["later"], ["factory4_night"]);
    Drain(261);
    Flush();
    Check(TriggerWithId.Visits == visits + 5 && Scene.Searches == indexedSearches &&
        Areas.TryResolveAll(["later"], ["factory4_night"], out _), "Fresh preview can recover after a failed retry");

    var owner = new InventoryController();
    int a = 0, b = 0;
    void InvalidateA() => a++;
    void InvalidateB() => b++;
    var firstIndex = InventoryIndex.Attach(owner, InvalidateA);
    var second = InventoryIndex.Attach(owner, InvalidateB);
    InventoryIndex.Items(owner, "item");
    InventoryIndex.Items(owner, "item");
    Check(firstIndex == second && InventoryIndex.Count == 1 && owner.Reads == 1, "One active owner and shared inventory snapshot");
    firstIndex.Detach(InvalidateA);
    owner.Change();
    InventoryIndex.Items(owner, "item");
    Check(a == 0 && b == 3 && owner.Reads == 2, "Detached rows stop observing inventory changes");
    second.Detach(InvalidateB);
    owner.Change();
    Check(b == 3 && InventoryIndex.Count == 0, "Last listener releases the owner");
    InventoryIndex.Attach(owner, InvalidateA);
    InventoryIndex.Shutdown();
    owner.Change();
    Check(a == 0 && InventoryIndex.Count == 0, "Shutdown removes residual subscriptions");
    Check(RuntimePerformance.Percentile95([0, 18, 1, 1], 20) == 2, "95th percentile");
    Check(RuntimePerformance.Begin(false) == 0 && RuntimePerformance.StartPart() == 0, "Timing disabled");
    long ticks = System.Diagnostics.Stopwatch.Frequency;
    RuntimePerformance.Begin(true);
    RuntimePerformance.SetRaid(false, 0);
    RuntimePerformance.End(ticks, ticks + 3, 0);
    RuntimePerformance.SetRaid(true, 50);
    for (int i = 0; i <= 100; i++)
    {
        long start = (60 * ticks) + i * ticks / 10;
        RuntimePerformance.SetRaid(true, 50 + i / 10f);
        RuntimePerformance.End(start, start + ticks / 1000, 50 + i / 10f);
    }
    string summary = ObjectsPreviewPlugin.Logs.Last();
    Check(summary.Contains("raid=True raidNo=1") && summary.Contains("intervalP95Ms=100 ") &&
        summary.Contains("intervalMaxMs=100") && summary.Contains("priorUpdateMs=1"),
        "Menu-to-raid pause excluded; prior update aligned with worst interval");
    RuntimePerformance.SetRaid(false, 62);
    RuntimePerformance.End(80 * ticks, 80 * ticks + 1, 62);
    RuntimePerformance.SetRaid(true, 66);
    Check(ObjectsPreviewPlugin.Logs.Last().Contains("raidNo=2"), "Next raid gets a new window and number");
    RuntimePerformance.Begin(false);
    Check(!RuntimePerformance.Enabled, "Timing can be switched back off");
    Console.WriteLine($"PASS: {passed} raid assertions, simulated {Scene.Scene.Count} triggers, on-demand {frames} slices, automatic {automaticFrames} slices. No Unity timing claims.");
}
finally
{
    Flush();
    if (File.Exists(file)) File.Delete(file);
    string folder = Path.GetDirectoryName(file);
    if (Directory.Exists(folder)) Directory.Delete(folder);
    directory.Delete();
}
