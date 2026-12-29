using System;
#if IL2CPP
using BepInEx.Unity.IL2CPP.Utils.Collections;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;
#else
using HarmonyLib;
#endif
using BepInEx;
using BepInEx.Configuration;
using ObjectsPreview.Integrations;
using ObjectsPreview.Patches;
using ObjectsPreview.UI;
using PreviewItemIconCache = ObjectsPreview.UI.ItemIconCache;
using Part = ObjectsPreview.RuntimePerformance.Part;

namespace ObjectsPreview
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
#if IL2CPP
    public sealed class ObjectsPreviewPlugin : BepInEx.Unity.IL2CPP.BasePlugin
#else
    public sealed class ObjectsPreviewPlugin : BaseUnityPlugin
#endif
    {
        internal const string PluginGuid = "com.volcano.questpreview";
        internal const string PluginName = "Volcano-QuestPreview";
        internal const string PluginVersion = "1.2.0";

        internal static ObjectsPreviewPlugin Instance { get; private set; }

#if IL2CPP
        private readonly System.Collections.Generic.List<ModulePatch> _patches = new();
        private BepInEx.Logging.ManualLogSource Logger => Log;

        public override void Load()
        {
            foreach (Type type in typeof(ObjectsPreviewPlugin).Assembly.GetTypes())
            {
                if (type.IsSubclassOf(typeof(UnityEngine.MonoBehaviour)) && !type.IsAbstract &&
                    !ClassInjector.IsTypeRegisteredInIl2Cpp(type))
                    ClassInjector.RegisterTypeInIl2Cpp(type);
            }
            _driver = AddComponent<PreviewUpdate>();
            Awake();
#if DEBUG
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-objects-preview-smoke") >= 0)
                NativeSmoke.Run();
#endif
        }

        private PreviewUpdate _driver;
        internal UnityEngine.Transform transform => _driver.transform;

        internal void StartCoroutine(System.Collections.IEnumerator routine) =>
            _driver.StartCoroutine(routine.WrapToIl2Cpp());

        public override bool Unload()
        {
            UnityEngine.Object.Destroy(_driver);
            OnDestroy();
            return true;
        }

        public sealed class PreviewUpdate : UnityEngine.MonoBehaviour
        {
            public PreviewUpdate(IntPtr pointer) : base(pointer) { }
            public void Update() => Instance?.Update();
            public void OnApplicationQuit() => Instance?.OnDestroy();
        }
#else
        private Harmony _harmony;
#endif
        private void Awake()
        {
            Instance = this;
            try
            {
                Settings.Bind(Config);
                Config.SettingChanged += OnSettingChanged;
                Guard("map initialization", DynamicMapsBridge.RefreshAvailability);
                Guard("metadata initialization", ServerMetadataProvider.BeginLoad);

                ApplyPatchesIndividually();

                Logger.LogInfo(string.Format(
                    "{0} {1} loaded. Dynamic Maps: {2}; hidden objective preview default: off.",
                    PluginName,
                    PluginVersion,
                    DynamicMapsBridge.IsAvailable ? "detected" : "not detected"));
            }
            catch (Exception ex)
            {
                Logger.LogError("ObjectsPreview initialization failed: " + ex);
            }
        }

#if IL2CPP
        private void EnablePatch(Func<ModulePatch> create)
        {
            try
            {
                var patch = create();
                patch.Enable();
                _patches.Add(patch);
                LogInfo("Applied patch: " + patch.GetType().Name);
            }
            catch (Exception ex) { LogError("Failed to apply QuestPreview patch: " + ex); }
        }
#endif

        private void ApplyPatchesIndividually()
        {
#if IL2CPP
            EnablePatch(() => new LocationSummaryPatch());
            EnablePatch(() => new HiddenObjectiveVisibilityPatch());
            EnablePatch(() => new QuestObjectiveViewShowPatch());
            EnablePatch(() => new StoryObjectivePatch());
            EnablePatch(() => new StoryVisibilityPatch());
            EnablePatch(() => new QuestObjectiveViewClosePatch());
#else
            _harmony = new Harmony(PluginGuid);
            Type[] patchTypes =
            {
                typeof(HiddenObjectiveVisibilityPatch),
                typeof(QuestObjectiveViewShowPatch),
                typeof(QuestObjectiveViewClosePatch)
            };

            for (int i = 0; i < patchTypes.Length; i++)
            {
                try
                {
                    _harmony.CreateClassProcessor(patchTypes[i]).Patch();
                    LogInfo("Applied patch: " + patchTypes[i].Name);
                }
                catch (Exception ex)
                {
                    Logger.LogError("Failed to apply patch " + patchTypes[i].Name + ": " + ex);
                }
            }
#endif
        }

        private Settings.Refresh _pendingSettings;
        private float _refreshAt;

        private void OnSettingChanged(object sender, SettingChangedEventArgs args)
        {
            var change = Settings.ChangesFor(args.ChangedSetting);
            if (change == Settings.Refresh.None) return;
            _pendingSettings |= change;
            // Coalesce slider changes. Never delay disabling the mod or hiding spoilers.
            _refreshAt = (_pendingSettings & (Settings.Refresh.Maps | Settings.Refresh.Visibility)) != 0
                ? 0f : UnityEngine.Time.unscaledTime + 0.15f;
        }

        private void ApplySettings()
        {
            var changes = _pendingSettings;
            _pendingSettings = Settings.Refresh.None;
#if IL2CPP
            Guard("raid map buttons", LocationSummaryScreen.RefreshAll);
#endif
            if ((changes & Settings.Refresh.Cache) != 0) PreviewItemIconCache.Trim(Settings.IconLimit);
            if ((changes & Settings.Refresh.Maps) != 0)
                Guard("map configuration", DynamicMapsBridge.RefreshAvailability);
            else if ((changes & Settings.Refresh.Glow) != 0)
                Guard("map glow", DynamicMapsBridge.RefreshGlowSetting);
            if ((changes & (Settings.Refresh.Tooltip | Settings.Refresh.RowChanges)) != 0)
                Guard("tooltip configuration", ObjectiveCellInput.CloseActive);
            if ((changes & Settings.Refresh.Visibility) != 0)
                Guard("objective visibility", HiddenObjectiveVisibilityPatch.RefreshActiveViews);
            if ((changes & Settings.Refresh.RowChanges) != 0)
                ObjectivePreviewController.RefreshRows(changes);
        }

        private bool _adaptersReady;
        private float _nextBackgroundCheck;
        private bool _inRaid;

        private void Update()
        {
            try
            {
                long start = RuntimePerformance.Begin(Settings.MeasurePerformance);
                float now = UnityEngine.Time.unscaledTime;
                UpdatePreview(now);
                if (RuntimePerformance.Enabled)
                    RuntimePerformance.End(start, System.Diagnostics.Stopwatch.GetTimestamp(), now);
            }
            catch (Exception ex) { WarnOnce("preview update", ex); }
        }

        private void UpdatePreview(float now)
        {
            bool checkBackground = now >= _nextBackgroundCheck;
            if (checkBackground || AreaGeometryProvider.HasWork)
            {
                long state = RuntimePerformance.StartPart();
                if (checkBackground) _nextBackgroundCheck = now + .5f;
                _inRaid = DynamicMapsBridge.IsInRaid;
                PreviewItemIconCache.SuppressPrefetch = _inRaid || !Settings.Enabled;
                RuntimePerformance.SetRaid(_inRaid, now);
                RuntimePerformance.Record(Part.State, state);
            }
            else if (RuntimePerformance.Enabled) RuntimePerformance.SetRaid(_inRaid, now);
            long settings = RuntimePerformance.StartPart();
#if IL2CPP
            if (!_adaptersReady)
            {
                _adaptersReady = true;
                Guard("task integrations", () => Compatibility.TaskUiAdapters.Install(EnablePatch));
            }
#endif
            if (_pendingSettings != Settings.Refresh.None && now >= _refreshAt)
                Guard("settings", ApplySettings);
#if IL2CPP
            if (checkBackground)
            {
                string previousCulture = LanguagePack.Culture;
                ConfigMenu.Tick();
                if (previousCulture != LanguagePack.Culture)
                {
                    ObjectiveCellInput.CloseActive();
                    Guard("map labels", DynamicMapsBridge.RefreshLanguage);
                    ObjectivePreviewController.RefreshAll();
                }
            }
#endif
            RuntimePerformance.Record(Part.Settings, settings);
            if (ObjectiveCellInput.HasOwner) Run(Part.Hover, ObjectiveCellInput.TickHover);
            bool completing = RuntimeTaskPump.Count > 0;
            if (completing) Run(Part.Callbacks, RuntimeTaskPump.Tick);
            if (ObjectiveRuntimeScheduler.Count > 0) Run(Part.Rows, ObjectiveRuntimeScheduler.Tick);
            if (TooltipRuntimeScheduler.Count > 0) Run(Part.Tooltips, TooltipRuntimeScheduler.Tick);
            if (RuntimeComponentScheduler.Count > 0) Run(Part.Components, RuntimeComponentScheduler.Tick);
            if (PreviewItemIconCache.PendingCount > 0) Run(Part.Icons, PreviewItemIconCache.Tick);
            if (checkBackground && Settings.Enabled)
            {
                long poll = RuntimePerformance.StartPart();
                try { ServerMetadataProvider.Tick(_inRaid); }
                catch (Exception ex) { WarnOnce("metadata", ex); }
                finally { RuntimePerformance.Record(Part.Metadata, poll); }
            }
            if (checkBackground || AreaGeometryProvider.HasWork)
            {
                long area = RuntimePerformance.StartPart();
                try { AreaGeometryProvider.Tick(_inRaid, now); }
                catch (Exception ex) { WarnOnce("geometry", ex); }
                finally { RuntimePerformance.Record(Part.Geometry, area); }
            }
            if (Settings.IsDebugLoggingEnabled && now >= _nextStats)
            {
                _nextStats = UnityEngine.Time.unscaledTime + 30f;
                LogDebug($"Resources: rows={ObjectiveRuntimeScheduler.Count} tooltips={TooltipRuntimeScheduler.Count} " +
                    $"pooled={TooltipPool.Count} components={RuntimeComponentScheduler.Count} tasks={RuntimeTaskPump.Count} " +
                    $"icons={PreviewItemIconCache.CachedCount}/{Settings.IconLimit} pendingIcons={PreviewItemIconCache.PendingCount} " +
                    DynamicMapsBridge.ResourceSummary);
            }
            if ((completing || checkBackground) && ServerMetadataProvider.ConsumeRefreshRequest())
                Run(Part.Refresh, ObjectivePreviewController.RefreshAll);
        }

        private static void Run(Part part, Action action)
        {
            long start = RuntimePerformance.StartPart();
            try { action(); }
            catch (Exception ex) { WarnOnce(part.ToString(), ex); }
            finally { RuntimePerformance.Record(part, start); }
        }

        private float _nextStats;
        // Only fixed subsystem names are used as keys. A bad optional interface
        // must not stop the other subsystems, including during shutdown.
        private static readonly System.Collections.Generic.HashSet<string> Reported = new();

        internal static void WarnOnce(string key, Exception error)
        {
            if (Reported.Add(key)) LogWarning(key + ": " + error);
        }

        private static void Guard(string subsystem, Action action)
        {
            try { action(); }
            catch (Exception ex) { WarnOnce(subsystem, ex); }
        }

        private void OnDestroy()
        {
            if (!ReferenceEquals(Instance, this)) return;
            try
            {
                Guard("config unsubscribe", () => Config.SettingChanged -= OnSettingChanged);
                Guard("ConfigMenu.Reset", ConfigMenu.Reset);
                Guard("ObjectiveCellInput.CloseActive", ObjectiveCellInput.CloseActive);
#if IL2CPP
                for (int i = _patches.Count - 1; i >= 0; i--)
                    Guard("disable " + _patches[i].GetType().Name, _patches[i].Disable);
                _patches.Clear();
                Guard("raid map shutdown", LocationSummaryScreen.Shutdown);
                Guard("item menu shutdown", TooltipItemLink.ReleaseMenu);
                Guard("wishlist shutdown", WishlistStar.Shutdown);
                Addons.QuestPreviewApi.Shutdown();
#endif
                Guard("ObjectivePreviewController.Shutdown", ObjectivePreviewController.Shutdown);
                Guard("inventory shutdown", InventoryIndex.Shutdown);
                RuntimePerformance.Reset();
                Guard("ObjectiveRuntimeScheduler.Shutdown", ObjectiveRuntimeScheduler.Shutdown);
                Guard("CombatObjectiveTooltip.Shutdown", CombatObjectiveTooltip.Shutdown);
                Guard("AreaObjectiveTooltip.Shutdown", AreaObjectiveTooltip.Shutdown);
                Guard("UnifiedObjectiveTooltip.Shutdown", UnifiedObjectiveTooltip.Shutdown);
                Guard("TooltipFrame.ShutdownPool", TooltipFrame.ShutdownPool);
                Guard("RuntimeTaskPump.Shutdown", RuntimeTaskPump.Shutdown);
                Guard("TooltipRuntimeScheduler.Shutdown", TooltipRuntimeScheduler.Shutdown);
                Guard("RuntimeComponentScheduler.Shutdown", RuntimeComponentScheduler.Shutdown);
                Guard("FirIconResolver.Shutdown", FirIconResolver.Shutdown);
                Guard("DynamicMapsBridge.Shutdown", DynamicMapsBridge.Shutdown);
                Guard("PreviewItemIconCache.ShutdownCache", PreviewItemIconCache.ShutdownCache);
                Guard("ProgressObjectiveResolver.Shutdown", ProgressObjectiveResolver.Shutdown);
                Guard("ExitIconResolver.Reset", ExitIconResolver.Reset);
                Guard("KillIconResolver.Reset", KillIconResolver.Reset);
                Guard("ServerMetadataProvider.Shutdown", ServerMetadataProvider.Shutdown);
                Guard("AreaGeometryProvider.Shutdown", AreaGeometryProvider.Shutdown);
#if !IL2CPP
                _harmony?.UnpatchSelf();
#endif
            }
            catch (Exception ex)
            {
                Logger.LogError("ObjectsPreview shutdown failed: " + ex);
            }
            finally
            {
                Reported.Clear();
                Instance = null;
            }
        }

        internal static void LogDebug(string message)
        {
            if (Settings.IsDebugLoggingEnabled)
            {
                Instance?.Logger.LogInfo("[debug] " + message);
            }
        }

        internal static void LogWarning(string message)
        {
            Instance?.Logger.LogWarning(message);
        }

        internal static void LogInfo(string message)
        {
            Instance?.Logger.LogInfo(message);
        }

        internal static void LogError(string message)
        {
            Instance?.Logger.LogError(message);
        }
    }
}
