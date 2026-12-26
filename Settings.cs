using System;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace ObjectsPreview
{
    internal static class Settings
    {
        internal static ConfigEntry<bool> ModEnabled;
        internal static ConfigEntry<bool> ShowHiddenObjectives;
        internal static ConfigEntry<bool> EnableDynamicMaps;
        private static ConfigEntry<int> GroundFloorOpacity;
        private static ConfigEntry<bool> EnableFocusGlow;
        private static ConfigEntry<bool> InspectUnexamined;
        internal static bool AllowUnexaminedPreview => InspectUnexamined?.Value ?? false;
        internal static bool FocusGlowEnabled => EnableFocusGlow?.Value ?? true;
        private static ConfigEntry<float> HoverDelay, ExpandDelay, PanelScale;
        private static ConfigEntry<bool> EnablePin, ExpandOnHover, AutoPlay, IncludeOverview, ShowExtensions, AnalyzeBuilds;
        private static ConfigEntry<int> MapZoom, BackdropOpacity, IconBudget;
        internal static float Delay => HoverDelay?.Value ?? 0.2f;
        internal static float Hold => ExpandDelay?.Value ?? 1f;
        internal static float TooltipScale => PanelScale?.Value ?? 1f;
        internal static bool PinEnabled => EnablePin?.Value ?? true;
        internal static bool ExpandEnabled => ExpandOnHover?.Value ?? true;
        internal static bool Rotate => AutoPlay?.Value ?? true;
        internal static bool Overview => IncludeOverview?.Value ?? true;
        internal static bool ExtraConditions => ShowExtensions?.Value ?? true;
        internal static bool WeaponAnalysis => AnalyzeBuilds?.Value ?? true;
        internal static float Zoom => (MapZoom?.Value ?? 100) / 100f;
        internal static float PanelAlpha => (BackdropOpacity?.Value ?? 98) / 100f;
        internal static int IconLimit => IconBudget?.Value ?? 256;
        internal static float GroundFloorAlpha => (GroundFloorOpacity?.Value ?? 50) / 100f;
        internal static ConfigEntry<float> ItemCellSize;
        private static ConfigEntry<float> StoryItemCellSize;
        internal static ConfigEntry<float> ItemImageScale;
        internal static ConfigEntry<float> ProgressPreviewSize;
        internal static ConfigEntry<float> ItemRotationSeconds;
        internal static ConfigEntry<float> DoubleClickSeconds;
        internal static ConfigEntry<bool> DebugLogging;
        internal static ConfigEntry<bool> ShowTooltipCombination;
        internal static ConfigEntry<bool> ShowTooltipDependencies;
        private static ConfigEntry<bool> CompactDistance, ShowDescription;
        internal static bool CompactRanges => CompactDistance?.Value ?? false;
        internal static bool OriginalText => ShowDescription?.Value ?? false;

        internal static bool Enabled => ModEnabled == null || ModEnabled.Value;
        internal static bool RevealHiddenObjectives => Enabled && ShowHiddenObjectives != null && ShowHiddenObjectives.Value;
        internal static bool MapsEnabled => Enabled && (EnableDynamicMaps == null || EnableDynamicMaps.Value);
        internal static float CellSizeFor(bool story) =>
            Math.Max(32f, Math.Min(72f, (story ? StoryItemCellSize : ItemCellSize)?.Value ?? 46f));
        internal static float ImageScale => Mathf.Clamp(ItemImageScale != null ? ItemImageScale.Value : 0.86f, 0.4f, 1.25f);
        internal static float ProgressCellSize => Mathf.Clamp(
            ProgressPreviewSize != null ? ProgressPreviewSize.Value : 46f,
            30f,
            72f);
        internal static float ItemRotationInterval => Mathf.Clamp(ItemRotationSeconds != null ? ItemRotationSeconds.Value : 1.5f, 0.75f, 10f);
        internal static float DoubleClickWindow => Mathf.Clamp(DoubleClickSeconds != null ? DoubleClickSeconds.Value : 0.35f, 0.15f, 0.75f);
        internal static bool IsDebugLoggingEnabled => DebugLogging != null && DebugLogging.Value;
        internal static bool TooltipCombinationVisible => ShowTooltipCombination != null && ShowTooltipCombination.Value;
        internal static bool TooltipDependenciesVisible => ShowTooltipDependencies != null && ShowTooltipDependencies.Value;

        internal static void Bind(ConfigFile config)
        {
            MigrateConfig(config);
            ConfigMenu.Reset();
            var general = ("1. 通用", "1. General");
            var maps = ("2. 地图联动", "2. Dynamic Maps");
            var ui = ("3. 界面", "3. Interface");
            var debug = ("4. 调试", "4. Debug");
            var hover = ("5. 悬停与阅读", "5. Hover and reading");
            var performance = ("6. 性能", "6. Performance");

            ModEnabled = ConfigMenu.Add(config, general, "启用模组", "Enable mod", true,
                "启用任务目标的物品、地点与战斗条件预览。",
                "Preview items, locations and combat requirements for quest objectives.");
            ShowHiddenObjectives = ConfigMenu.Add(config, general, "显示隐藏目标详情", "Show hidden objective details", false,
                "显示受 visibilityConditions 控制的后续目标详情。默认关闭以避免任务剧透。",
                "Reveal later objectives gated by visibility conditions. Disabled by default to avoid spoilers.");
            InspectUnexamined = ConfigMenu.Add(config, general, "允许直接查看未检视的物品", "Preview unexamined items", false,
                "仅在双击任务预览时显示未检视物品的详情。不会写入检视记录或获得经验。",
                "Double-click a quest preview to inspect an unfamiliar item without recording an examination or awarding XP.");
            EnableDynamicMaps = ConfigMenu.Add(config, maps, "启用动态地图联动", "Enable Dynamic Maps", true,
                "安装 Dynamic Maps 后允许地点目标自动选择楼层并居中到精确位置。",
                "Select the floor and center the map on the objective. Requires Dynamic Maps.");
            EnableFocusGlow = ConfigMenu.Add(config, maps, "定位黄光", "Highlight destination", true,
                "跳转到任务点、撤离点或区域后，在当前地图持续显示呼吸光圈。关闭后保留定位和区域边界。",
                "Show a pulsing yellow ring at the selected objective, extract or area. Turning it off keeps map navigation and area outlines.");
            GroundFloorOpacity = ConfigMenu.Add(config, maps, "缩略图一楼底图不透明度", "Ground floor opacity", 50,
                "楼上显示一楼参照，地下一层的不透明度减半。范围 0–100%，0 关闭底图。",
                "Show the ground floor under upper floors. Basements use half this opacity. Set to 0% to hide the reference layer.",
                new AcceptableValueRange<int>(0, 100));
            MapZoom = ConfigMenu.Add(config, maps, "点位缩略图缩放", "Location thumbnail zoom", 100,
                "近景缩放百分比，不改变动态地图。",
                "Adjust the close-up preview as a percentage. This does not change the map zoom.",
                new AcceptableValueRange<int>(60, 200));
            IncludeOverview = ConfigMenu.Add(config, maps, "展开显示区域总览", "Show area overview", true,
                "宽屏下同时展示定位范围和近景。",
                "Show both the overview and close-up on wide screens when expanded.");
            ItemCellSize = ConfigMenu.Add(config, ui, "物品格大小", "Trader quest item size", 46f,
                "普通商人任务的物品格大小。剧情任务使用单独的设置。",
                "Set the item slot size for regular trader objectives. Story objectives have their own setting.",
                new AcceptableValueRange<float>(32f, 72f), "商人任务物品格大小");
            StoryItemCellSize = ConfigMenu.Add(config, ui, "剧情任务物品格大小", "Story quest item size", 46f,
                "仅调整剧情页的物品格大小。行高自动调整，保留标题宽度。",
                "Set the item slot size in the Story tab. Rows grow vertically to preserve text width.",
                new AcceptableValueRange<float>(32f, 72f));
            ItemImageScale = ConfigMenu.Add(config, ui, "格内物品缩放", "Item icon scale", 0.86f,
                "物品图标相对于物品格的缩放比例。1 为填满物品格，允许略微超出边框。",
                "Scale icons within their slots. At 1 the icon fills the slot. Higher values may extend beyond the border.",
                new AcceptableValueRange<float>(0.4f, 1.25f));
            ProgressPreviewSize = ConfigMenu.Add(config, ui, "进度头像与图标大小", "Progress icon size", 46f,
                "商人头像、技能图标和藏身处设施图标的方框大小。",
                "Set the size of trader portraits, skill icons and hideout facility icons.",
                new AcceptableValueRange<float>(30f, 72f));
            ItemRotationSeconds = ConfigMenu.Add(config, ui, "缩略图轮换间隔", "Thumbnail interval", 1.5f,
                "多物品、任意角色和任务武器缩略图的轮换秒数；物品格在鼠标悬停时会暂停。",
                "Seconds between items, characters or weapon thumbnails. Hover over the slot to pause.",
                new AcceptableValueRange<float>(0.75f, 10f));
            DoubleClickSeconds = ConfigMenu.Add(config, ui, "双击间隔", "Double-click interval", 0.35f,
                "两次左键点击被视为双击的最大间隔。",
                "Maximum delay between two left clicks, in seconds.",
                new AcceptableValueRange<float>(0.15f, 0.75f));
            CompactDistance = ConfigMenu.Add(config, ui, "提示框 精简距离", "Compact distances", false,
                "关闭时显示 25 米内、25 米外，开启时显示 ≤25m、≥25m。只影响命中或击杀距离。",
                "Use ≤25m and ≥25m for hit and kill requirements instead of words.");
            ShowDescription = ConfigMenu.Add(config, ui, "提示框 显示任务原文", "Show objective text", false,
                "在提示框中显示游戏的任务目标原文。独立编写的自定义攻略不受影响。",
                "Include the original objective in tooltips. Custom guides are unaffected.");
            ShowTooltipCombination = ConfigMenu.Add(config, ui, "提示框 显示组合方式", "Show condition summary", false,
                "显示击杀、地图、装备等条件的组合摘要。关闭后仍显示具体任务要求及装备组合规则。",
                "Summarize how combat, location and equipment conditions combine. Individual requirements and equipment rules remain visible.");
            ShowTooltipDependencies = ConfigMenu.Add(config, ui, "提示框 显示解锁条件", "Show prerequisites", false,
                "显示目标的前置解锁条件摘要。仅控制提示文字，不改变目标可见性或任务解锁判定。",
                "Show a summary of unlock requirements in tooltips. This does not affect visibility or quest progression.");
            ShowExtensions = ConfigMenu.Add(config, ui, "扩展条件详情", "Extra condition details", true,
                "展开时显示扩展条件的游戏原文。",
                "Show the original in-game text for additional conditions in expanded tooltips.");
            AnalyzeBuilds = ConfigMenu.Add(config, ui, "枪匠方案分析", "Gunsmith build analysis", true,
                "展开时比较仓库候选和预览配装。",
                "Compare matching stash weapons with the suggested build in expanded tooltips.");
            DebugLogging = ConfigMenu.Add(config, debug, "详细日志", "Verbose logging", false,
                "记录条件分类、UI 挂载和地图定位信息。",
                "Log condition classification, UI binding and map navigation.");
            HoverDelay = ConfigMenu.Add(config, hover, "悬停延迟", "Hover delay", 0.2f,
                "经过目标后等待的秒数。0 立即显示。",
                "Seconds before a tooltip appears. Set to 0 to show it immediately.",
                new AcceptableValueRange<float>(0f, 1.5f));
            ExpandOnHover = ConfigMenu.Add(config, hover, "停留后展开", "Expand on hover", true,
                "停留后显示详细条件和区域总览。按 Shift 可直接展开。",
                "Show detailed requirements and an area overview after a delay. Hold Shift to expand immediately.");
            ExpandDelay = ConfigMenu.Add(config, hover, "展开延迟", "Expansion delay", 1f,
                "从鼠标进入时起计算，单位为秒。",
                "Seconds from the start of hovering until the tooltip expands.",
                new AcceptableValueRange<float>(0.3f, 5f));
            EnablePin = ConfigMenu.Add(config, hover, "中键固定提示框", "Pin with middle click", true,
                "中键固定，再按中键或 Esc 关闭。正文滚轮阅读，图片区域滚轮翻页，双击物品格查看详情。",
                "Middle-click to pin. Middle-click again or press Esc to close. Scroll over text to read or over images to change pages. Double-click an item for details.");
            AutoPlay = ConfigMenu.Add(config, hover, "提示框自动轮播", "Cycle tooltip pages", true,
                "关闭后按左右方向键切换。固定时暂停自动轮播。",
                "Turn off to use the left and right arrow keys. Pinning pauses automatic page changes.");
            PanelScale = ConfigMenu.Add(config, hover, "提示框缩放", "Tooltip scale", 1f,
                "屏幕空间不足时自动缩小。",
                "Tooltips shrink automatically to fit the screen.",
                new AcceptableValueRange<float>(0.75f, 1.5f));
            BackdropOpacity = ConfigMenu.Add(config, hover, "提示框背景不透明度", "Tooltip background opacity", 98,
                "百分比。",
                "Set the background opacity as a percentage.",
                new AcceptableValueRange<int>(50, 100));
            IconBudget = ConfigMenu.Add(config, performance, "物品图标缓存上限", "Item icon cache limit", 256,
                "已完成图标的缓存数量上限。",
                "Maximum number of completed item icons to keep in memory.",
                new AcceptableValueRange<int>(64, 1024));
        }

        private static void MigrateConfig(ConfigFile config)
        {
            // The IL2CPP loader constructs the config before Load, without creating the file.
            string path = config.ConfigFilePath;
            if (File.Exists(path)) return;
            string previous = Path.Combine(Path.GetDirectoryName(path), "com.volcano.objects-preview.cfg");
            if (!File.Exists(previous)) return;
            try
            {
                File.Copy(previous, path, false);
                config.Reload();
                ObjectsPreviewPlugin.LogInfo("Imported settings from the previous plugin GUID.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ObjectsPreviewPlugin.LogWarning("Could not import the previous configuration: " + ex.Message);
            }
        }
    }
}
