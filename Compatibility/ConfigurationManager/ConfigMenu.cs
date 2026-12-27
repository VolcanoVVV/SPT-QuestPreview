using System;
using System.IO;
using System.ComponentModel;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;

namespace ObjectsPreview
{
    // The manager reads DescriptionAttribute when building a native enum dropdown.
    internal sealed class ChoiceLabelAttribute : DescriptionAttribute
    {
        private readonly string _key, _zh, _en;
        public ChoiceLabelAttribute(string key, string zh, string en)
        {
            _key = "F12.Choice." + key;
            _zh = zh;
            _en = en;
        }

        public override string Description => LanguagePack.Text(_key, UiText.Chinese ? _zh : _en);
    }

    // Configuration Manager copies these public fields into each display entry.
    // The config keys, BepInEx registry and dependency metadata stay unchanged.
    internal sealed class ConfigurationManagerAttributes
    {
        public BepInPlugin PluginInfo;
        public string Category;
        public string DispName;
        public string Description;
        public int Order;
        public bool? IsAdvanced;
        public Action<ConfigEntryBase> CustomDrawer;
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
            internal string Id;
            internal (string Zh, string En) Group, Name, Help;

            internal void Set(bool zh)
            {
                Tag.PluginInfo = _title;
                Tag.Category = LanguagePack.Text("F12.Group." + Group.En.Split('.')[0], zh ? Group.Zh : Group.En);
                Tag.DispName = LanguagePack.Text("F12." + Id + ".Name", zh ? Name.Zh : Name.En);
                Tag.Description = LanguagePack.Text("F12." + Id + ".Description", zh ? Help.Zh : Help.En);
            }
        }

        private static readonly List<Label> Entries = new List<Label>();
        private static BepInPlugin _title = English;
        private static readonly string DirectoryPath = Path.Combine(
            Path.GetDirectoryName(typeof(ConfigMenu).Assembly.Location) ?? "", "languages");
        private static float _nextCheck;

        internal static void Reset()
        {
            Entries.Clear();
            LanguagePack.Reset();
            _title = English;
            _nextCheck = 0f;
        }

        internal static ConfigEntry<T> Add<T>(ConfigFile config, string id, (string Zh, string En) group,
            string section, string key, string name, string english, T value, string zhHelp, string enHelp,
            AcceptableValueBase range = null, bool advanced = false, bool percentage = false)
        {
            var label = new Label
            {
                Id = id,
                Tag = new ConfigurationManagerAttributes { Order = 100 - Entries.Count, IsAdvanced = advanced },
                Group = group,
                Name = (name, english),
                Help = (zhHelp, enHelp)
            };
#if IL2CPP
            if (percentage) label.Tag.CustomDrawer = DrawPercentage;
#endif
            label.Set(UiText.Chinese);
            Entries.Add(label);
            return config.Bind(section, key, value, new ConfigDescription(zhHelp, range, label.Tag));
        }

        internal static ConfigEntry<T> AddMode<T>(ConfigFile config, string id, (string Zh, string En) group,
            string section, string key, string name, string english, T initial, T whenOff, T whenOn,
            string zhHelp, string enHelp) where T : struct, Enum
        {
            // Consume the old value through BepInEx before binding its new type. This keeps
            // the same key and a real factory default for the manager's Reset button.
            var definition = new ConfigDefinition(section, key);
            if (config.TryGetEntry<T>(definition, out var existing)) return existing;
            var raw = config.Bind<string>(definition, "");
            string saved = raw.Value;
            config.Remove(definition);
            var mode = Add(config, id, group, section, key, name, english, initial, zhHelp, enHelp);
            if (bool.TryParse(saved, out bool enabled)) mode.Value = enabled ? whenOn : whenOff;
            else if (Enum.TryParse(saved, true, out T parsed) && Enum.IsDefined(typeof(T), parsed))
                mode.Value = parsed;
            return mode;
        }

#if IL2CPP
        // The manager's built-in percentage is relative to the slider range. A scale of
        // 1.0 must read 100% even on a slider that runs from 0.75 to 1.50.
        private static void DrawPercentage(ConfigEntryBase entry)
        {
            float value, min, max;
            if (entry.Description.AcceptableValues is AcceptableValueRange<float> scale)
            {
                value = (float)entry.BoxedValue * 100f;
                min = scale.MinValue * 100f;
                max = scale.MaxValue * 100f;
            }
            else
            {
                var range = (AcceptableValueRange<int>)entry.Description.AcceptableValues;
                value = (int)entry.BoxedValue;
                min = range.MinValue;
                max = range.MaxValue;
            }
            float slider = UnityEngine.GUILayout.HorizontalSlider(value, min, max, UnityEngine.GUILayout.ExpandWidth(true));
            int percent = (int)Math.Round(slider);
            UnityEngine.GUILayout.Label(percent + "%", UnityEngine.GUILayout.Width(54f));
            if (Math.Abs(slider - value) < 0.001f) return;
            if (entry is ConfigEntry<float> scaled) scaled.Value = percent / 100f;
            else ((ConfigEntry<int>)entry).Value = percent;
        }
#endif

        internal static bool ApplyCulture(string culture) => ApplyCultureFrom(culture, DirectoryPath);

        internal static bool ApplyCultureFrom(string culture, string directory)
        {
            if (!LanguagePack.Select(culture, directory)) return false;
            var builtin = UiText.Chinese ? Chinese : English;
            string title = LanguagePack.Text("F12.Title", builtin.Name);
            _title = title == builtin.Name ? builtin :
                new BepInPlugin(ObjectsPreviewPlugin.PluginGuid, title, ObjectsPreviewPlugin.PluginVersion);
            foreach (var label in Entries) label.Set(UiText.Chinese);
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
