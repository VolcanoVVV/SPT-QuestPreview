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
                "在任务目标旁显示预览图标、悬停提示和快捷入口。关闭后停用本插件的预览与交互，保留各项设置。",
                "Show preview icons, tooltips and shortcuts beside quest objectives. Turn off to disable these features while keeping your settings.");
            ShowHiddenObjectives = ConfigMenu.Add(config, general, "显示隐藏目标详情", "Show hidden objective details", false,
                "提前查看游戏暂时隐藏的后续目标，可能泄露剧情。默认关闭。此选项只影响显示，不会解锁目标或推进任务。",
                "Reveal details of objectives that the game hides until later. Off by default to avoid spoilers. This does not unlock objectives or advance quests.");
            InspectUnexamined = ConfigMenu.Add(config, general, "允许直接查看未检视的物品", "Preview unexamined items", false,
                "允许双击任务预览中的未检视物品查看详情。默认关闭，开启后也不会记录检视状态或发放经验。",
                "Allow a double-click on an unexamined quest item to show its details. Off by default. Previewing an item does not mark it as examined or grant XP.");
            EnableDynamicMaps = ConfigMenu.Add(config, maps, "启用动态地图联动", "Enable Dynamic Maps", true,
                "需要安装 Dynamic Maps。点击有坐标的目标可打开地图、定位并选择楼层。关闭后仍可查看物品和任务要求。",
                "Requires Dynamic Maps. Click a mapped objective to open the map, center the target and select its floor. Item previews and quest requirements remain available when disabled.");
            EnableFocusGlow = ConfigMenu.Add(config, maps, "定位黄光", "Highlight destination", true,
                "通过动态地图跳转后，用持续呼吸的黄色光圈标出目标、撤离点或区域。关闭光圈仍可定位和查看区域边界。",
                "After a map jump, a pulsing yellow ring marks the selected objective, extract or area. Turn it off to keep navigation and area outlines without the glow.");
            GroundFloorOpacity = ConfigMenu.Add(config, maps, "缩略图一楼底图不透明度", "Ground floor opacity", 50,
                "调整楼层缩略图中一楼参照底图的不透明度（0–100%，默认 50%）。地下一层使用一半的设定值。设为 0 可隐藏底图。",
                "Set the ground floor opacity behind other floors in thumbnails (0–100%, default 50%). The first basement uses half this value. Set to 0 to hide the reference layer.",
                new AcceptableValueRange<int>(0, 100));
            MapZoom = ConfigMenu.Add(config, maps, "点位缩略图缩放", "Location thumbnail zoom", 100,
                "调整提示框内点位近景的放大比例（60–200%，默认 100%）。调高可看清细节，调低可看清周边。不会改变动态地图本身的缩放。",
                "Adjust the close-up in location tooltips (60–200%, default 100%). Increase for detail or decrease for more context. The full map zoom is unchanged.",
                new AcceptableValueRange<int>(60, 200));
            IncludeOverview = ConfigMenu.Add(config, maps, "展开显示区域总览", "Show area overview", true,
                "在展开的地图提示框中同时显示区域总览和近景，便于对照周边地标。需要足够的可用宽度，关闭后只显示近景。",
                "Show an area overview beside the close-up in expanded map tooltips when space allows. Turn off to show only the close-up.");
            ItemCellSize = ConfigMenu.Add(config, ui, "物品格大小", "Trader quest item size", 46f,
                "设置普通商人任务中物品格的边长（32–72，默认 46）。调大可看清缩略图。剧情页的物品格单独设置。",
                "Set the item slot size for trader objectives (32–72, default 46). Increase for larger thumbnails. Story objectives have a separate size setting.",
                new AcceptableValueRange<float>(32f, 72f), "商人任务物品格大小");
            StoryItemCellSize = ConfigMenu.Add(config, ui, "剧情任务物品格大小", "Story quest item size", 46f,
                "设置剧情任务目标文字后方的物品格边长（32–72，默认 46）。行高随尺寸调整，不挤占标题宽度，也不影响商人任务。",
                "Set the slot size after each story objective (32–72, default 46). Rows grow vertically to preserve title width. Trader quests are unaffected.",
                new AcceptableValueRange<float>(32f, 72f));
            ItemImageScale = ConfigMenu.Add(config, ui, "格内物品缩放", "Item icon scale", 0.86f,
                "仅缩放物品格内的图像（0.4–1.25，默认 0.86）。1 表示填满物品格，超过 1 可能超出边框。格子大小不变。",
                "Scale the image inside each slot (0.4–1.25, default 0.86). At 1 the image fills the slot. Larger values may extend past the border without resizing the slot.",
                new AcceptableValueRange<float>(0.4f, 1.25f));
            ProgressPreviewSize = ConfigMenu.Add(config, ui, "进度头像与图标大小", "Progress icon size", 46f,
                "设置商人头像、技能和藏身处设施等进度图标的边长（30–72，默认 46）。物品格大小由单独的选项控制。",
                "Size trader portraits, skill icons and hideout station previews (30–72, default 46). Item slots use their own size settings.",
                new AcceptableValueRange<float>(30f, 72f));
            ItemRotationSeconds = ConfigMenu.Add(config, ui, "缩略图轮换间隔", "Thumbnail interval", 1.5f,
                "设置多物品、角色和武器缩略图的轮换间隔（0.75–10 秒，默认 1.5 秒）。数值越大，每张图停留越久。悬停物品格可暂停轮换。",
                "Set the time between item, character and weapon thumbnails (0.75–10 seconds, default 1.5). Higher values keep each image visible longer. Hover over an item slot to pause.",
                new AcceptableValueRange<float>(0.75f, 10f));
            DoubleClickSeconds = ConfigMenu.Add(config, ui, "双击间隔", "Double-click interval", 0.35f,
                "设置两次左键点击算作双击的最长间隔（0.15–0.75 秒，默认 0.35 秒）。双击不易触发时可调高，容易误触时可调低。",
                "Set the maximum time between two left clicks (0.15–0.75 seconds, default 0.35). Increase if double-clicks are missed or decrease to avoid accidental activation.",
                new AcceptableValueRange<float>(0.15f, 0.75f));
            CompactDistance = ConfigMenu.Add(config, ui, "提示框 精简距离", "Compact distances", false,
                "仅改变命中和击杀距离的显示方式。默认显示“25 米内”或“25 米外”，开启后显示“≤25m”或“≥25m”。任务判定不变。",
                "Use symbols such as ≤25m and ≥25m for hit and kill distances. The default uses words such as 25 m or less. Quest checks are unchanged.");
            ShowDescription = ConfigMenu.Add(config, ui, "提示框 显示任务原文", "Show objective text", false,
                "在提示框中附加游戏的目标原文，便于核对要求。默认隐藏重复文字。自定义攻略仍会显示，设置为替换原文的攻略优先。",
                "Include the game's objective text in tooltips to cross-check requirements. Hidden by default. Custom guides remain visible and can replace the original text.");
            ShowTooltipCombination = ConfigMenu.Add(config, ui, "提示框 显示组合方式", "Show condition summary", false,
                "额外列出击杀、地图和装备等条件的组合摘要。关闭后仍会显示具体要求和装备组合规则，展开时也可查看摘要。",
                "Add a summary of how combat, map and gear conditions combine. Individual requirements and gear rules stay visible when off. Expand the tooltip to see the summary.");
            ShowTooltipDependencies = ConfigMenu.Add(config, ui, "提示框 显示解锁条件", "Show prerequisites", false,
                "显示目标所需的前置条件摘要，帮助判断下一步要完成什么。关闭只隐藏提示，不改变隐藏目标的可见性或解锁规则。",
                "Show a summary of prerequisites so you can see what to complete first. Hiding this summary does not reveal hidden objectives or change unlock rules.");
            ShowExtensions = ConfigMenu.Add(config, ui, "扩展条件详情", "Extra condition details", true,
                "展开提示框时补充额外条件的游戏原文，便于核对特殊要求和第三方任务。关闭后仍显示已识别的基础要求。",
                "Include in-game text for extra conditions in expanded tooltips. Useful for special requirements and modded quests. Recognized core requirements stay visible when off.");
            AnalyzeBuilds = ConfigMenu.Add(config, ui, "枪匠方案分析", "Gunsmith build analysis", true,
                "在详细提示中比较仓库候选武器和预览配装，列出未达标要求及缺少的配件。仅供参考，能否提交由游戏判定。",
                "Compare stash candidates and preview builds in detailed Gunsmith tooltips. See missing parts and unmet requirements. The game still decides whether a weapon can be handed over.");
            DebugLogging = ConfigMenu.Add(config, debug, "详细日志", "Verbose logging", false,
                "将条件分类、界面挂载和地图定位细节写入 BepInEx 日志。排查异常时开启，复现后建议关闭以减少日志量。",
                "Write condition classification, UI binding and map navigation details to the BepInEx log. Enable to reproduce a problem, then turn it off to reduce log volume.");
            HoverDelay = ConfigMenu.Add(config, hover, "悬停延迟", "Hover delay", 0.2f,
                "鼠标进入目标后，等待多久才显示提示框（0–1.5 秒，默认 0.2 秒）。设为 0 立即显示，调高可减少划过列表时的弹窗。",
                "Wait before showing a tooltip (0–1.5 seconds, default 0.2). Set to 0 for immediate display or increase to avoid popups while moving through the list.",
                new AcceptableValueRange<float>(0f, 1.5f));
            ExpandOnHover = ConfigMenu.Add(config, hover, "停留后展开", "Expand on hover", true,
                "持续悬停后自动展开详细条件和可用的地图总览。按住 Shift 可立即展开。关闭后不再自动展开，仍可使用 Shift。",
                "Automatically expand requirements and available map overviews after hovering. Hold Shift to expand immediately, even when automatic expansion is off.");
            ExpandDelay = ConfigMenu.Add(config, hover, "展开延迟", "Expansion delay", 1f,
                "开启“停留后展开”时，从鼠标进入目标起计时（0.3–5 秒，默认 1 秒）。与悬停延迟同时计时，达到两者中较长的时间后展开。",
                "Time from entering an objective until automatic expansion (0.3–5 seconds, default 1). With Expand on hover enabled, the longer of this and Hover delay applies.",
                new AcceptableValueRange<float>(0.3f, 5f));
            EnablePin = ConfigMenu.Add(config, hover, "中键固定提示框", "Pin with middle click", true,
                "中键固定并展开提示框，再按中键或 Esc 关闭。固定后可移动鼠标，滚动正文、翻阅图片或双击物品查看详情。",
                "Middle-click to pin and expand a tooltip. Middle-click again or press Esc to close. Move into the panel to scroll text, page through images or double-click an item for details.");
            AutoPlay = ConfigMenu.Add(config, hover, "提示框自动轮播", "Cycle tooltip pages", true,
                "自动切换提示框中的多页图片和物品。固定提示框或鼠标移入面板时暂停。关闭后仍可用左右方向键手动翻页。",
                "Cycle through tooltip images and item pages automatically. Pinning or hovering over the panel pauses playback. Use the left and right arrows to page manually.");
            PanelScale = ConfigMenu.Add(config, hover, "提示框缩放", "Tooltip scale", 1f,
                "调整提示框整体大小（0.75–1.5 倍，默认 1 倍）。调高便于阅读，空间不足时自动缩小以适应屏幕。任务行图标大小不变。",
                "Scale the tooltip panel (0.75–1.5×, default 1×). Increase for readability. Panels shrink to fit the screen when needed. Quest row icons keep their size.",
                new AcceptableValueRange<float>(0.75f, 1.5f));
            BackdropOpacity = ConfigMenu.Add(config, hover, "提示框背景不透明度", "Tooltip background opacity", 98,
                "设置提示框背景的不透明度（50–100%，默认 98%）。调高可遮挡后方画面、提高文字对比度，调低可透视背景。",
                "Set tooltip background opacity (50–100%, default 98%). Increase for better text contrast or decrease to see more of the game behind the panel.",
                new AcceptableValueRange<int>(50, 100));
            IconBudget = ConfigMenu.Add(config, performance, "物品图标缓存上限", "Item icon cache limit", 256,
                "限制缓存的已加载物品图标数量（64–1024，默认 256）。调高可减少重复加载，调低可节省内存。此项不限制任务可显示的物品数量。",
                "Limit cached item icons (64–1024, default 256). Increase to reduce reloading or decrease to save memory. This does not limit the number of items shown in a quest.",
                new AcceptableValueRange<int>(64, 1024));
        }

        private static void MigrateConfig(ConfigFile config)
        {
            // The IL2CPP loader constructs the config before Load, without creating the file.
            string path = config.ConfigFilePath;
            if (File.Exists(path)) return;
            string directory = Path.GetDirectoryName(path);
            string previous = Path.Combine(directory, "com.volcano.objectpreview.cfg");
            if (!File.Exists(previous))
                previous = Path.Combine(directory, "com.volcano.objects-preview.cfg");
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
