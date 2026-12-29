using System;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace ObjectsPreview
{
    internal enum DisplayMode
    {
        [ChoiceLabel("DisplayMode.Smart", "智能展开", "Smart")] Smart,
        [ChoiceLabel("DisplayMode.Manual", "手动展开", "Manual")] Manual,
        [ChoiceLabel("DisplayMode.Detailed", "始终详细", "Always detailed")] Detailed
    }

    internal enum CycleMode
    {
        [ChoiceLabel("CycleMode.Both", "全部开启", "Both")] Both,
        [ChoiceLabel("CycleMode.Tooltips", "仅提示框", "Tooltips only")] Tooltips,
        [ChoiceLabel("CycleMode.Rows", "仅任务行", "Quest rows only")] Rows,
        [ChoiceLabel("CycleMode.Off", "全部关闭", "Off")] Off
    }

    internal enum SummaryMode
    {
        [ChoiceLabel("SummaryMode.ExpandedOnly", "仅展开时显示", "Expanded only")] ExpandedOnly,
        [ChoiceLabel("SummaryMode.Hidden", "始终隐藏", "Hidden")] Hidden,
        [ChoiceLabel("SummaryMode.Always", "始终显示", "Always")] Always
    }

    internal enum RaidIconMode
    {
        [ChoiceLabel("RaidIconMode.WithObjectives", "仅有任务时显示", "Only with objectives")] WithObjectives,
        [ChoiceLabel("RaidIconMode.Always", "始终显示", "Always")] Always,
        [ChoiceLabel("RaidIconMode.Off", "关闭", "Off")] Off
    }

    internal enum AreaLearningMode
    {
        [ChoiceLabel("AreaLearningMode.OnDemand", "按需学习", "On demand")] OnDemand,
        [ChoiceLabel("AreaLearningMode.Automatic", "自动学习", "Automatic")] Automatic,
        [ChoiceLabel("AreaLearningMode.Off", "关闭", "Off")] Off
    }

    internal static class Settings
    {
        internal static ConfigEntry<bool> ModEnabled;
        internal static ConfigEntry<bool> ShowHiddenObjectives;
        internal static ConfigEntry<bool> EnableDynamicMaps;
        private static ConfigEntry<AreaLearningMode> AreaLearning;
        private static ConfigEntry<bool> PerformanceLogging;
        internal static AreaLearningMode Learning => AreaLearning?.Value ?? AreaLearningMode.OnDemand;
        internal static bool MeasurePerformance => PerformanceLogging?.Value ?? false;
        private static ConfigEntry<int> GroundFloorOpacity;
        private static ConfigEntry<bool> EnableFocusGlow;
        private static ConfigEntry<bool> InspectUnexamined;
        internal static bool AllowUnexaminedPreview => InspectUnexamined?.Value ?? false;
        internal static bool FocusGlowEnabled => EnableFocusGlow?.Value ?? true;
        private static ConfigEntry<float> HoverDelay, ExpandDelay, PanelScale;
        private static ConfigEntry<bool> EnablePin, ShowControls, IncludeOverview, ShowExtensions, AnalyzeBuilds;
        private static ConfigEntry<int> MapZoom, BackdropOpacity, IconBudget;
        internal static float Delay => HoverDelay?.Value ?? 0.2f;
        internal static float Hold => ExpandDelay?.Value ?? 1f;
        internal static float TooltipScale => PanelScale?.Value ?? 1f;
        internal static bool PinEnabled => EnablePin?.Value ?? true;
        private static ConfigEntry<DisplayMode> ExpandOnHover;
        private static ConfigEntry<CycleMode> AutoPlay;
        internal static DisplayMode Display => ExpandOnHover?.Value ?? DisplayMode.Smart;
        private static CycleMode Cycle => AutoPlay?.Value ?? CycleMode.Both;
        internal static bool Rotate => Cycle is CycleMode.Both or CycleMode.Tooltips;
        internal static bool RotateRows => Cycle is CycleMode.Both or CycleMode.Rows;
        private static ConfigEntry<bool> ItemContextMenuEntry;
        internal static bool ItemContextMenu => ItemContextMenuEntry?.Value ?? true;
        private static ConfigEntry<RaidIconMode> RaidObjectivesEntry;
        internal static RaidIconMode RaidIcons => RaidObjectivesEntry?.Value ?? RaidIconMode.WithObjectives;
        private static ConfigEntry<bool> SelectedRoleOnlyEntry;
        internal static bool SelectedRoleOnly => SelectedRoleOnlyEntry?.Value ?? true;
        internal static bool Hints => ShowControls?.Value ?? true;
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
        internal static ConfigEntry<SummaryMode> ShowTooltipCombination;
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
        internal static bool ShowCombination(bool expanded) =>
            (ShowTooltipCombination?.Value ?? SummaryMode.ExpandedOnly) switch
            {
                SummaryMode.Always => true,
                SummaryMode.Hidden => false,
                _ => expanded
            };
        internal static bool TooltipDependenciesVisible => ShowTooltipDependencies != null && ShowTooltipDependencies.Value;

        internal static void Bind(ConfigFile config)
        {
            MigrateConfig(config);
            ConfigMenu.Reset();
            // Migrate settings in memory and save a single complete file after binding.
            bool save = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            try { BindEntries(config); }
            finally { config.SaveOnConfigSet = save; }
            if (save)
            {
                try { config.Save(); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ObjectsPreviewPlugin.LogWarning("Could not save settings: " + ex.Message);
                }
            }
        }

        private static void BindEntries(ConfigFile config)
        {
            // The F12 display groups are independent of existing on-disk sections and keys.
            var group1 = ("1. 常规设置", "1. General");
            ModEnabled = ConfigMenu.Add(config, "ModEnabled", group1, "1. 通用", "启用模组",
                "启用模组", "Enable mod", true,
                "在任务目标旁显示预览图标、悬停提示和快捷入口。关闭后停用本插件的预览与交互，保留各项设置。",
                "Show preview icons, tooltips and shortcuts beside quest objectives. Turn off to disable these features while keeping your settings.");
            ShowHiddenObjectives = ConfigMenu.Add(config, "ShowHiddenObjectives", group1, "1. 通用", "显示隐藏目标详情",
                "显示隐藏任务目标", "Show hidden objective details", false,
                "提前查看游戏暂时隐藏的后续目标，可能泄露剧情。默认关闭。此选项只影响显示，不会解锁目标或推进任务。",
                "Reveal details of objectives that the game hides until later. Off by default to avoid spoilers. This does not unlock objectives or advance quests.");
            InspectUnexamined = ConfigMenu.Add(config, "InspectUnexamined", group1, "1. 通用", "允许直接查看未检视的物品",
                "允许预览未检视物品", "Preview unexamined items", false,
                "允许双击任务预览中的未检视物品查看详情。默认关闭，开启后也不会记录检视状态或发放经验。",
                "Allow a double-click on an unexamined quest item to show its details. Off by default. Previewing an item does not mark it as examined or grant XP.");

            var group2 = ("2. 操作与交互", "2. Interaction");
            ItemContextMenuEntry = ConfigMenu.Add(config, "ItemContextMenu", group2, "5. 悬停与阅读", "物品右键菜单",
                "物品右键菜单", "Item context menu", true,
                "在局外的详细提示中右键单件物品，打开游戏提供的快捷菜单。",
                "Right-click an item in the expanded tooltip outside raids to open the game menu.");
            RaidObjectivesEntry = ConfigMenu.AddMode(config, "RaidObjectives", group2, "5. 悬停与阅读", "选图页任务汇总",
                "选图页任务汇总", "Map selection objectives", RaidIconMode.WithObjectives, RaidIconMode.Off, RaidIconMode.WithObjectives,
                "默认仅在有匹配的未完成目标时显示图标，也可始终显示或关闭。悬停查看，中键固定，再按中键或 Esc 关闭。",
                "Show icons only for locations with matching unfinished objectives, always or never. Hover to view, middle-click to pin and middle-click again or press Esc to close.");
            SelectedRoleOnlyEntry = ConfigMenu.Add(config, "SelectedRoleOnly", group2, "5. 悬停与阅读", "仅显示当前出战身份",
                "仅显示当前出战身份", "Selected raid role only", true,
                "选图时仅显示当前身份的目标。关闭后分组列出 PMC 与 Scav 任务。",
                "Show objectives for the selected role. Turn off to list PMC and Scav objectives separately.");
            HoverDelay = ConfigMenu.Add(config, "HoverDelay", group2, "5. 悬停与阅读", "悬停延迟",
                "悬停显示延迟（秒）", "Hover delay (s)", 0.2f,
                "鼠标进入目标后，等待多久才显示提示框（0–1.5 秒，默认 0.2 秒）。设为 0 立即显示，调高可减少划过列表时的弹窗。",
                "Wait before showing a tooltip (0–1.5 seconds, default 0.2). Set to 0 for immediate display or increase to avoid popups while moving through the list.",
                new AcceptableValueRange<float>(0f, 1.5f));
            ExpandOnHover = ConfigMenu.AddMode(config, "ExpandOnHover", group2, "5. 悬停与阅读", "停留后展开",
                "提示框展示模式", "Tooltip display mode", DisplayMode.Smart, DisplayMode.Manual, DisplayMode.Smart,
                "智能展开先显示简略信息，停留后展开。手动展开保持简略，按 Shift 或中键固定时展开。始终详细在悬停延迟后直接显示详情。",
                "Smart mode expands after a pause. Manual mode stays compact until Shift or pinning. Always detailed opens the full tooltip after the hover delay.");
            ExpandDelay = ConfigMenu.Add(config, "ExpandDelay", group2, "5. 悬停与阅读", "展开延迟",
                "自动展开延迟（秒）", "Auto-expand delay (s)", 1f,
                "仅用于智能展开，从鼠标进入目标开始计时（0.3–5 秒，默认 1 秒）。不会早于悬停显示延迟，按 Shift 可立即展开。",
                "Smart mode only. Count from pointer entry (0.3–5 seconds, default 1). Expansion waits for the hover delay as well. Hold Shift to expand immediately.",
                new AcceptableValueRange<float>(0.3f, 5f));
            EnablePin = ConfigMenu.Add(config, "EnablePin", group2, "5. 悬停与阅读", "中键固定提示框",
                "中键固定提示框", "Pin with middle click", true,
                "中键固定并展开提示框，再按中键或 Esc 关闭。固定后可移动鼠标，滚动正文、翻阅图片或双击物品查看详情。",
                "Middle-click to pin and expand a tooltip. Middle-click again or press Esc to close. Move into the panel to scroll text, page through images or double-click an item for details.");
            AutoPlay = ConfigMenu.AddMode(config, "AutoPlay", group2, "5. 悬停与阅读", "提示框自动轮播",
                "自动轮播范围", "Automatic cycling", CycleMode.Both, CycleMode.Rows, CycleMode.Both,
                "可选择全部开启、仅提示框、仅任务行或全部关闭。即使关闭自动轮播，也可在提示框内用左右方向键手动翻页。",
                "Cycle both areas, tooltips only, quest rows only or neither. Use the left and right arrows to browse tooltip pages even when cycling is off.");
            ItemRotationSeconds = ConfigMenu.Add(config, "ItemRotationSeconds", group2, "3. 界面", "缩略图轮换间隔",
                "缩略图轮换间隔（秒）", "Cycle interval (s)", 1.5f,
                "任务行和提示框共用的自动轮换间隔（0.75–10 秒，默认 1.5 秒）。仅影响启用轮播的区域。",
                "Time between changes in quest rows and tooltips (0.75–10 seconds, default 1.5). Applies only where automatic cycling is enabled.",
                new AcceptableValueRange<float>(0.75f, 10f), advanced: true);
            DoubleClickSeconds = ConfigMenu.Add(config, "DoubleClickSeconds", group2, "3. 界面", "双击间隔",
                "双击判定间隔（秒）", "Double-click interval (s)", 0.35f,
                "任务行和提示框内连续两次左键点击的最长间隔（0.15–0.75 秒，默认 0.35 秒）。调低可减少误触。",
                "Maximum time between left clicks on the same row or tooltip item (0.15–0.75 seconds, default 0.35). Reduce it to avoid accidental double-clicks.",
                new AcceptableValueRange<float>(0.15f, 0.75f), advanced: true);

            var group3 = ("3. 提示框内容", "3. Tooltip content");
            ShowDescription = ConfigMenu.Add(config, "ShowDescription", group3, "3. 界面", "提示框 显示任务原文",
                "显示任务原文", "Show objective text", false,
                "在提示框中附加游戏的目标原文，便于核对要求。默认隐藏重复文字。自定义攻略仍会显示，设置为替换原文的攻略优先。",
                "Include the game's objective text in tooltips to cross-check requirements. Hidden by default. Custom guides remain visible and can replace the original text.");
            ShowTooltipCombination = ConfigMenu.AddMode(config, "ShowTooltipCombination", group3, "3. 界面", "提示框 显示组合方式",
                "条件组合摘要", "Condition summary", SummaryMode.ExpandedOnly, SummaryMode.ExpandedOnly, SummaryMode.Always,
                "选择始终隐藏、仅展开时显示或始终显示。只影响多项条件的组合摘要，具体要求、装备规则和失败警告仍会显示。",
                "Hide the summary, show it only in expanded tooltips or always show it. Individual requirements, gear rules and failure warnings remain visible.");
            ShowTooltipDependencies = ConfigMenu.Add(config, "ShowTooltipDependencies", group3, "3. 界面", "提示框 显示解锁条件",
                "显示前置目标数量", "Show prerequisite count", false,
                "显示前置目标数量，不列出隐藏目标的内容。此设置不会解锁任务，也不会改变隐藏目标的可见性。",
                "Show how many prerequisite objectives are required. This does not reveal hidden objective text, unlock quests or change their visibility.");
            AnalyzeBuilds = ConfigMenu.Add(config, "AnalyzeBuilds", group3, "3. 界面", "枪匠方案分析",
                "枪匠配装分析", "Gunsmith build analysis", true,
                "在详细提示中比较仓库候选武器和预览配装，列出未达标要求及缺少的配件。仅供参考，能否提交由游戏判定。",
                "Compare stash candidates and preview builds in detailed Gunsmith tooltips. See missing parts and unmet requirements. The game still decides whether a weapon can be handed over.");
            ShowControls = ConfigMenu.Add(config, "ShowControls", group3, "3. 界面", "显示快捷操作提示",
                "显示快捷操作提示", "Show control hints", true,
                "在提示框中显示翻页、固定、检视和跳转等操作提示。关闭只隐藏提示文字，快捷操作仍可使用。",
                "Show hints for paging, pinning, inspecting items and opening destinations. Hiding the hints keeps the controls available.");
            CompactDistance = ConfigMenu.Add(config, "CompactDistance", group3, "3. 界面", "提示框 精简距离",
                "精简距离显示", "Compact distances", false,
                "仅改变命中和击杀距离的显示方式。默认显示“25 米内”或“25 米外”，开启后显示“≤25m”或“≥25m”。任务判定不变。",
                "Use symbols such as ≤25m and ≥25m for hit and kill distances. The default uses words such as 25 m or less. Quest checks are unchanged.",
                advanced: true);
            ShowExtensions = ConfigMenu.Add(config, "ShowExtensions", group3, "3. 界面", "扩展条件详情",
                "显示扩展条件详情", "Extra condition details", true,
                "展开提示框时补充额外条件的游戏原文，便于核对特殊要求和第三方任务。关闭后仍显示已识别的基础要求。",
                "Include in-game text for extra conditions in expanded tooltips. Useful for special requirements and modded quests. Recognized core requirements stay visible when off.",
                advanced: true);

            var group4 = ("4. 界面与外观", "4. Appearance");
            PanelScale = ConfigMenu.Add(config, "PanelScale", group4, "5. 悬停与阅读", "提示框缩放",
                "提示框整体缩放", "Tooltip scale", 1f,
                "调整整个提示框的大小（75–150%，默认 100%）。空间不足时会自动缩小以适应屏幕，不改变任务行图标。",
                "Scale the tooltip (75–150%, default 100%). It shrinks to fit the screen when needed. Quest row icons keep their size.",
                new AcceptableValueRange<float>(0.75f, 1.5f), percentage: true);
            ItemCellSize = ConfigMenu.Add(config, "ItemCellSize", group4, "3. 界面", "物品格大小",
                "商人任务物品格大小", "Trader quest item size", 46f,
                "设置普通商人任务中物品格的边长（32–72，默认 46）。调大可看清缩略图。剧情页的物品格单独设置。",
                "Set the item slot size for trader objectives (32–72, default 46). Increase for larger thumbnails. Story objectives have a separate size setting.",
                new AcceptableValueRange<float>(32f, 72f));
            StoryItemCellSize = ConfigMenu.Add(config, "StoryItemCellSize", group4, "3. 界面", "剧情任务物品格大小",
                "剧情任务物品格大小", "Story quest item size", 46f,
                "设置剧情任务目标文字后方的物品格边长（32–72，默认 46）。行高随尺寸调整，不挤占标题宽度，也不影响商人任务。",
                "Set the slot size after each story objective (32–72, default 46). Rows grow vertically to preserve title width. Trader quests are unaffected.",
                new AcceptableValueRange<float>(32f, 72f));
            ProgressPreviewSize = ConfigMenu.Add(config, "ProgressPreviewSize", group4, "3. 界面", "进度头像与图标大小",
                "进度图标与头像大小", "Progress icon size", 46f,
                "设置商人头像、技能和藏身处设施等进度图标的边长（30–72，默认 46）。物品格大小由单独的选项控制。",
                "Size trader portraits, skill icons and hideout station previews (30–72, default 46). Item slots use their own size settings.",
                new AcceptableValueRange<float>(30f, 72f));
            ItemImageScale = ConfigMenu.Add(config, "ItemImageScale", group4, "3. 界面", "格内物品缩放",
                "物品格内图像缩放", "Item icon scale", 0.86f,
                "只调整格内图片大小（40–125%，默认 86%）。超过 100% 可能溢出边框，物品格大小保持不变。",
                "Scale images inside item slots (40–125%, default 86%). Above 100% the image may extend beyond its border. The slot stays the same size.",
                new AcceptableValueRange<float>(0.4f, 1.25f), advanced: true, percentage: true);
            BackdropOpacity = ConfigMenu.Add(config, "BackdropOpacity", group4, "5. 悬停与阅读", "提示框背景不透明度",
                "提示框背景不透明度", "Tooltip background opacity", 98,
                "设置提示框背景的不透明度（50–100%，默认 98%）。调高可遮挡后方画面、提高文字对比度，调低可透视背景。",
                "Set tooltip background opacity (50–100%, default 98%). Increase for better text contrast or decrease to see more of the game behind the panel.",
                new AcceptableValueRange<int>(50, 100), advanced: true, percentage: true);

            var group5 = ("5. 动态地图联动", "5. Dynamic Maps");
            EnableDynamicMaps = ConfigMenu.Add(config, "EnableDynamicMaps", group5, "2. 地图联动", "启用动态地图联动",
                "启用动态地图联动", "Enable Dynamic Maps", true,
                "需要安装 Dynamic Maps。点击有坐标的目标可打开地图、定位并选择楼层。关闭后仍可查看物品和任务要求。",
                "Requires Dynamic Maps. Click a mapped objective to open the map, center the target and select its floor. Item previews and quest requirements remain available when disabled.");
            AreaLearning = ConfigMenu.Add(config, "AreaLearning", group5, "2. 地图联动", "战局区域学习",
                "战局区域学习", "Learn quest areas in raid", AreaLearningMode.OnDemand,
                "按需学习只在局内查看缺少边界的目标时采集。自动学习会在每局尝试更新所有已知区域。关闭后仍可使用已有缓存和服务端坐标。",
                "On demand learns missing boundaries when you preview an objective in raid. Automatic checks all known areas each raid. Off keeps cached and server locations available.",
                advanced: true);
            EnableFocusGlow = ConfigMenu.Add(config, "EnableFocusGlow", group5, "2. 地图联动", "定位黄光",
                "定位目标高亮", "Highlight destination", true,
                "通过动态地图跳转后，用持续呼吸的黄色光圈标出目标、撤离点或区域。关闭光圈仍可定位和查看区域边界。",
                "After a map jump, a pulsing yellow ring marks the selected objective, extract or area. Turn it off to keep navigation and area outlines without the glow.");
            IncludeOverview = ConfigMenu.Add(config, "IncludeOverview", group5, "2. 地图联动", "展开显示区域总览",
                "显示区域总览", "Show area overview", true,
                "在展开的地图提示框中同时显示区域总览和近景，便于对照周边地标。需要足够的可用宽度，关闭后只显示近景。",
                "Show an area overview beside the close-up in expanded map tooltips when space allows. Turn off to show only the close-up.");
            MapZoom = ConfigMenu.Add(config, "MapZoom", group5, "2. 地图联动", "点位缩略图缩放",
                "地图近景缩放", "Map close-up zoom", 100,
                "调整提示框内点位近景的放大比例（60–200%，默认 100%）。调高可看清细节，调低可看清周边。不会改变动态地图本身的缩放。",
                "Adjust the close-up in location tooltips (60–200%, default 100%). Increase for detail or decrease for more context. The full map zoom is unchanged.",
                new AcceptableValueRange<int>(60, 200), percentage: true);
            GroundFloorOpacity = ConfigMenu.Add(config, "GroundFloorOpacity", group5, "2. 地图联动", "缩略图一楼底图不透明度",
                "一楼参照底图不透明度", "Ground floor opacity", 50,
                "调整楼层缩略图中一楼参照底图的不透明度（0–100%，默认 50%）。地下一层使用一半的设定值。设为 0 可隐藏底图。",
                "Set the ground floor opacity behind other floors in thumbnails (0–100%, default 50%). The first basement uses half this value. Set to 0 to hide the reference layer.",
                new AcceptableValueRange<int>(0, 100), advanced: true, percentage: true);

            var group6 = ("6. 高级与诊断", "6. Advanced and diagnostics");
            IconBudget = ConfigMenu.Add(config, "IconBudget", group6, "6. 性能", "物品图标缓存上限",
                "物品图标缓存上限", "Item icon cache limit", 256,
                "限制缓存的已加载物品图标数量（64–1024，默认 256）。调高可减少重复加载，调低可节省内存。此项不限制任务可显示的物品数量。",
                "Limit cached item icons (64–1024, default 256). Increase to reduce reloading or decrease to save memory. This does not limit the number of items shown in a quest.",
                new AcceptableValueRange<int>(64, 1024), advanced: true);
            PerformanceLogging = ConfigMenu.Add(config, "PerformanceLogging", group6, "4. 调试", "性能统计",
                "性能统计", "Performance logging", false,
                "每 10 秒在 BepInEx 日志中记录本模组的更新耗时、任务行和缩略图队列，并单独记录区域学习耗时。排查卡顿后请关闭。",
                "Log update timings, active rows and the icon queue every 10 seconds, plus area learning times. Turn off after diagnosing stutters.",
                advanced: true);
            DebugLogging = ConfigMenu.Add(config, "DebugLogging", group6, "4. 调试", "详细日志",
                "启用详细日志", "Verbose logging", false,
                "将条件分类、界面挂载和地图定位细节写入 BepInEx 日志。排查异常时开启，复现后建议关闭以减少日志量。",
                "Write condition classification, UI binding and map navigation details to the BepInEx log. Enable to reproduce a problem, then turn it off to reduce log volume.",
                advanced: true);
        }

        [Flags]
        internal enum Refresh
        {
            None = 0, Tooltip = 1, Rows = 2, Visibility = 4, Maps = 8, Glow = 16, Cache = 32,
            Items = 64, Progress = 128, Gunsmith = 256,
            RowChanges = Rows | Items | Progress | Gunsmith
        }

        internal static Refresh ChangesFor(ConfigEntryBase entry)
        {
            if (entry == ModEnabled) return Refresh.Maps | Refresh.Visibility | Refresh.Rows;
            if (entry == ShowHiddenObjectives) return Refresh.Visibility | Refresh.Rows;
            if (entry == EnableDynamicMaps) return Refresh.Maps | Refresh.Rows;
            if (entry == EnableFocusGlow) return Refresh.Glow;
            if (entry == IconBudget) return Refresh.Cache;
            if (entry == ItemCellSize || entry == StoryItemCellSize || entry == ItemImageScale) return Refresh.Items;
            if (entry == ProgressPreviewSize) return Refresh.Progress;
            // The optional adapter search runs when the suggested weapon is created.
            if (entry == AnalyzeBuilds) return Refresh.Gunsmith;
            if (entry == PerformanceLogging || entry == AreaLearning ||
                entry == DebugLogging || entry == DoubleClickSeconds || entry == HoverDelay ||
                entry == ExpandDelay || entry == ItemRotationSeconds || entry == AutoPlay ||
                entry == InspectUnexamined) return Refresh.None;
            return Refresh.Tooltip;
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
