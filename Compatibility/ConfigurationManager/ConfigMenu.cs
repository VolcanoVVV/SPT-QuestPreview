using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;

namespace ObjectsPreview
{
    // Configuration Manager copies these public fields into each display entry.
    // The config keys, BepInEx registry and dependency metadata stay unchanged.
    internal sealed class ConfigurationManagerAttributes
    {
        public BepInPlugin PluginInfo;
        public string Category;
        public string DispName;
        public string Description;
        public int Order;
    }

    internal static class ConfigMenu
    {
        private const string ManagerGuid = "com.bepis.bepinex.configurationmanager";
        private static readonly BepInPlugin English = new BepInPlugin(ObjectsPreviewPlugin.PluginGuid,
            ObjectsPreviewPlugin.PluginName, ObjectsPreviewPlugin.PluginVersion);
        private static readonly BepInPlugin Chinese = new BepInPlugin(ObjectsPreviewPlugin.PluginGuid,
            "火山家的任务目标预览", ObjectsPreviewPlugin.PluginVersion);

        private sealed class Label
        {
            internal ConfigurationManagerAttributes Tag;
            internal (string Zh, string En) Group, Name, Help;

            internal void Set(bool zh)
            {
                Tag.PluginInfo = zh ? Chinese : English;
                Tag.Category = zh ? Group.Zh : Group.En;
                Tag.DispName = zh ? Name.Zh : Name.En;
                Tag.Description = zh ? Help.Zh : Help.En;
            }
        }

        private static readonly List<Label> Entries = new List<Label>();
        private static float _nextCheck;

        internal static void Reset()
        {
            Entries.Clear();
            UiText.Chinese = false;
            _nextCheck = 0f;
        }

        internal static ConfigEntry<T> Add<T>(ConfigFile config, (string Zh, string En) group,
            string key, string english, T value, string zhHelp, string enHelp,
            AcceptableValueBase range = null, string zhDisplayName = null)
        {
            var label = new Label
            {
                Tag = new ConfigurationManagerAttributes { Order = 100 - Entries.Count },
                Group = group,
                Name = (zhDisplayName ?? key, english),
                Help = (zhHelp, enHelp)
            };
            label.Set(UiText.Chinese);
            Entries.Add(label);
            return config.Bind(group.Zh, key, value, new ConfigDescription(zhHelp, range, label.Tag));
        }

        internal static bool ApplyCulture(string culture)
        {
            if (string.IsNullOrWhiteSpace(culture)) return false;
            string code = culture.Trim().Replace('_', '-');
            bool zh = code.Equals("ch", StringComparison.OrdinalIgnoreCase) ||
                      code.Equals("zh", StringComparison.OrdinalIgnoreCase) ||
                      code.StartsWith("zh-", StringComparison.OrdinalIgnoreCase) ||
                      code.Equals("chinese", StringComparison.OrdinalIgnoreCase);
            if (zh == UiText.Chinese) return false;
            UiText.Chinese = zh;
            foreach (var label in Entries) label.Set(zh);
            return true;
        }

#if IL2CPP
        internal static void Tick()
        {
            // EFT initializes its locale after plugins load and may replace it at the main menu.
            float now = UnityEngine.Time.unscaledTime;
            if (now < _nextCheck) return;
            _nextCheck = now + 0.5f;
            try
            {
                var manager = EFT.LocalizationManager._instance;
                if (manager == null || !ApplyCulture(manager.Culture)) return;
                // Closed windows rebuild from tags the next time F12 is pressed.
                var loader = BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance;
                if (loader == null || !loader.Plugins.TryGetValue(ManagerGuid, out PluginInfo info) ||
                    info.Instance == null) return;
                object window = info.Instance;
                var type = window.GetType();
                if (type.GetProperty("DisplayingWindow")?.GetValue(window) is true)
                    type.GetMethod("BuildSettingList", Type.EmptyTypes)?.Invoke(window, null);
            }
            catch (Exception ex)
            {
                _nextCheck = now + 5f;
                ObjectsPreviewPlugin.LogDebug("F12 locale refresh: " + ex.Message);
            }
        }
#endif
    }
}
