using System;
#if IL2CPP
using BepInEx.Unity.IL2CPP.Utils.Collections;
using Il2CppInterop.Runtime.Injection;
#endif
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using ObjectsPreview.Integrations;
using ObjectsPreview.Patches;
using ObjectsPreview.UI;
using PreviewItemIconCache = ObjectsPreview.UI.ItemIconCache;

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
        internal const string PluginVersion = "1.1.0";

        internal static ObjectsPreviewPlugin Instance { get; private set; }

        private Harmony _harmony;

#if IL2CPP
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

                _harmony = new Harmony(PluginGuid);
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

        private void ApplyPatchesIndividually()
        {
            Type[] patchTypes =
            {
                typeof(HiddenObjectiveVisibilityPatch),
                typeof(QuestObjectiveViewShowPatch),
#if IL2CPP
                typeof(StoryObjectivePatch),
                typeof(StoryVisibilityPatch),
#endif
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

        private void Update()
        {
            if (_pendingSettings != Settings.Refresh.None && UnityEngine.Time.unscaledTime >= _refreshAt)
                Guard("settings", ApplySettings);
#if IL2CPP
            string previousCulture = LanguagePack.Culture;
            ConfigMenu.Tick();
            if (previousCulture != LanguagePack.Culture)
            {
                // Bound rows and open tooltips hold strings from the previous locale.
                ObjectiveCellInput.CloseActive();
                Guard("map labels", DynamicMapsBridge.RefreshLanguage);
                ObjectivePreviewController.RefreshAll();
            }
#endif
            Guard("hover", ObjectiveCellInput.TickHover);
            Guard("callbacks", RuntimeTaskPump.Tick);
            Guard("rows", ObjectiveRuntimeScheduler.Tick);
            Guard("tooltips", TooltipRuntimeScheduler.Tick);
            Guard("components", RuntimeComponentScheduler.Tick);
            Guard("icons", PreviewItemIconCache.Tick);
            Guard("metadata", ServerMetadataProvider.Tick);
            Guard("geometry", AreaGeometryProvider.Tick);
            if (Settings.IsDebugLoggingEnabled && UnityEngine.Time.unscaledTime >= _nextStats)
            {
                _nextStats = UnityEngine.Time.unscaledTime + 30f;
                LogDebug($"Resources: rows={ObjectiveRuntimeScheduler.Count} tooltips={TooltipRuntimeScheduler.Count} " +
                    $"pooled={TooltipPool.Count} components={RuntimeComponentScheduler.Count} tasks={RuntimeTaskPump.Count} " +
                    $"icons={PreviewItemIconCache.CachedCount}/{Settings.IconLimit} pendingIcons={PreviewItemIconCache.PendingCount} " +
                    DynamicMapsBridge.ResourceSummary);
            }
            if (ServerMetadataProvider.ConsumeRefreshRequest())
            {
                ObjectivePreviewController.RefreshAll();
            }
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
                Guard("ObjectivePreviewController.Shutdown", ObjectivePreviewController.Shutdown);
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
                _harmony?.UnpatchSelf();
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
