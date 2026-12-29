namespace ObjectsPreview
{
    // Evaluate at render time so cached condition descriptors follow the game language.
    internal static class UiText
    {
        internal static bool Chinese { get; set; } = true;

        private static string Pick(string zh, string en,
            [System.Runtime.CompilerServices.CallerMemberName] string key = null)
        {
            string fallback = Chinese ? zh : en;
#if IL2CPP
            return LanguagePack.Text(key, fallback);
#else
            return fallback;
#endif
        }

        // DynamicMapsBridge
        internal static string NoAreas => Pick("没有可显示的区域数据。", "No area data available.");
        internal static string MapsMissing => Pick("未检测到 Dynamic Maps。", "Dynamic Maps was not detected.");
        internal static string MapsNotReady => Pick("Dynamic Maps 地图界面尚未初始化；请先打开一次地图。", "Open the map once to initialize Dynamic Maps.");
        internal static string MapHostUnavailable => Pick("插件协程宿主不可用，无法完成地图定位。", "Map navigation is unavailable right now.");
        internal static string Locating => Pick("正在切换到地图页并定位目标……", "Opening the map and locating the objective…");
        internal static string OpeningMap => Pick("正在打开任务所属地图；", "Opening the objective map. ");
        internal static string MapError => Pick("地图定位失败，详细原因已写入日志。", "Could not locate the objective. See the log for details.");

        // DynamicMapsBridge.Navigation
        internal static string BackToQuest => Pick("返回任务", "Back to quest");
        internal static string ReturnHint => Pick("返回刚才查看的任务", "Return to the previous quest");

        // DynamicMapsBridge.Overlay
        internal static string NextShelling => Pick("下一炮击地图", "Next strike");
        internal static string NextArea => Pick("下一区域地图", "Next area");
        internal static string CycleHint => Pick("依次查看全部目标地图与范围", "Cycle through objective maps and areas");

        // DynamicMapsBridge.Preview
        internal static string MapsUnavailable => Pick("动态地图不可用", "Dynamic Maps unavailable");
        internal static string NoOfflinePosition => Pick("已识别区域 · 暂无局外坐标", "Area identified · No out-of-raid coordinates");
        internal static string NoPosition => Pick("暂无坐标 · 请在局内查看", "No coordinates · Check in raid");
        internal static string PickupCandidate => Pick("拾取候选点", "Possible spawn");
        internal static string LivePickup => Pick("本局拾取点", "In-raid pickup");
        internal static string CyclePickup => Pick("{0} × {1} · 点击切换", "{0} × {1} · Click to cycle");
        internal static string CycleTargets => Pick("点击定位 · {0} 处", "Click to cycle · {0} locations");
        internal static string Locate => Pick("点击定位", "Click to locate");
        internal static string PositionError => Pick("目标坐标尚不可用；详细原因已写入日志", "Coordinates unavailable. See the log for details.");
        internal static string UnknownMap => Pick("未知地图", "Unknown map");
        internal static string GroundZero => Pick("中心区", "Ground Zero");
        internal static string Day => Pick("（白天）", " (day)");
        internal static string Night => Pick("（夜间）", " (night)");

        // DynamicMapsBridge.Targets
        internal static string CheckInRaid => Pick("暂无坐标收录，请在战局中查看", "Coordinates unavailable. Check in raid.");
        internal static string ObjectivePoint => Pick("任务位置", "Objective");
        internal static string TransitPoint => Pick("任务转移点", "Quest transit");

        // ConditionTemplateRegistry
        internal static string Combined => Pick("复合目标", "Combined objective");
        internal static string Prerequisite => Pick("前置目标", "Prerequisite");
        internal static string KillIcon => Pick("杀", "K");
        internal static string Kill => Pick("击杀", "Kill");
        internal static string HitParts => Pick("命中部位", "Hit zones");
        internal static string CompleteItem => Pick("完成物品目标", "Complete item objective");
        internal static string Possess => Pick("持有物品", "Have item");
        internal static string LocationTrigger => Pick("地点触发器", "Location trigger");
        internal static string Destroy => Pick("搜索并摧毁", "Search and destroy");
        internal static string Examine => Pick("检视物品", "Examine item");
        internal static string Transition => Pick("地图转移", "Map transit");
        internal static string QuestArea => Pick("任务区域", "Quest area");
        internal static string FindItem => Pick("寻找物品", "Find item");
        internal static string Handover => Pick("上交物品", "Hand over item");
        internal static string Assembly => Pick("武器组装", "Weapon build");
        internal static string Sell => Pick("向商人出售", "Sell to trader");
        internal static string Visit => Pick("到达地点", "Visit location");
        internal static string Place => Pick("放置物品", "Place item");
        internal static string Beacon => Pick("安装标记器", "Plant marker");
        internal static string Flare => Pick("发射信号弹", "Fire flare");
        internal static string RequiredExit => Pick("指定撤离点", "Required extract");
        internal static string ExitStatus => Pick("撤离结果", "Raid outcome");
        internal static string RelatedQuest => Pick("关联任务", "Related quest");
        internal static string SkillLevel => Pick("技能等级", "Skill level");
        internal static string PlayerLevel => Pick("角色等级", "Player level");
        internal static string Prestige => Pick("转生等级", "Prestige level");
        internal static string Loyalty => Pick("商人忠诚等级", "Trader loyalty level");
        internal static string Standing => Pick("商人信誉", "Trader standing");
        internal static string Facility => Pick("藏身处设施", "Hideout station");
        internal static string SystemProgress => Pick("系统进度", "System progress");
        internal static string PlayAsScav => Pick("出战角色：必须以 Scav 身份完成", "Required role: Play as a Scav");
        internal static string StoryConversation => Pick("进入商人界面，选择「访问」进行剧情对话。", "Open the trader and select Visit for the story dialogue.");
        internal static string RaidDialogue => Pick("在战局内到达目标区域并进行剧情对话。", "Reach the objective area in raid and complete the story dialogue.");
        internal static string ArenaMode => Pick("竞技场模式", "Arena mode");
        internal static string ArenaPlace => Pick("竞技场名次", "Arena placement");
        internal static string ArenaTeamPlace => Pick("竞技场队内名次", "Arena team placement");
        internal static string Artillery => Pick("炮击环境", "Artillery fire");
        internal static string Map => Pick("地图", "Map");
        internal static string RestrictedArea => Pick("限定区域", "Required area");
        internal static string GearRestrictions => Pick("装备限制", "Gear restrictions");
        internal static string BodyStatus => Pick("身体状态", "Physical condition");
        internal static string Buff => Pick("增益状态", "Buff");
        internal static string Duration => Pick("持续时间", "Duration");
        internal static string Use => Pick("使用物品", "Use item");
        internal static string Experience => Pick("经验值", "Experience");
        internal static string ModeLevel => Pick("模式等级", "Mode level");
        internal static string QuestTime => Pick("任务时间", "Quest time");
        internal static string Statistic => Pick("统计数值", "Statistic");
        internal static string Health => Pick("健康状态", "Health");
        internal static string Achievement => Pick("解锁成就", "Unlock achievement");
        internal static string Block => Pick("阻止条件", "Blocking condition");
        internal static string League => Pick("联赛排名", "League rank");
        internal static string Modifiers => Pick("选择修正项", "Select modifiers");
        internal static string PassLevel => Pick("竞技场通行证等级", "Arena battle pass level");
        internal static string PassItems => Pick("通行证解锁物品", "Battle pass items unlocked");
        internal static string Deaths => Pick("竞技场死亡次数", "Arena deaths");
        internal static string EnemyPreset => Pick("敌方预设", "Enemy preset");
        internal static string ArenaAction => Pick("竞技场操作", "Arena action");
        internal static string PlayerPreset => Pick("玩家预设", "Player preset");
        internal static string ArenaPreset => Pick("竞技场预设", "Arena preset");
        internal static string Ranked => Pick("竞技场排位模式", "Arena ranked mode");
        internal static string Rating => Pick("竞技场积分", "Arena rating");
        internal static string Rounds => Pick("竞技场回合数", "Arena rounds");
        internal static string RoundPlace => Pick("竞技场回合名次", "Arena round placement");
        internal static string RoundResult => Pick("竞技场回合结果", "Arena round result");
        internal static string Hit => Pick("命中", "Hit");
        internal static string ItemRestrictions => Pick("物品限制", "Item restrictions");
        internal static string SingleTarget => Pick("单一目标", "Single target");
        internal static string MultipleTargets => Pick("多个目标", "Multiple targets");
        internal static string UnknownCondition => Pick("未知条件", "Unknown condition");

        // AreaGeometryProvider
        internal static string AreaCounts => Pick("精确 {0} 区域 · 近似 {1} 区域", "Exact areas: {0} · Approximate: {1}");
        internal static string MissingAreas => Pick(" · 另有 ", " · Unmapped: ");
        internal static string MissingAreasEnd => Pick(" 区域暂无位置", "");
        internal static string StaticCenter => Pick("静态中心点（进入该地图后自动学习精确边界）", "Estimated center · Enter the map to learn its boundaries");

        // ArtilleryAreaProvider
        internal static string ActiveShelling => Pick("已启用计划炮击区 · ", "Planned strikes: ");
        internal static string AreaUnit => Pick(" 个", "");
        internal static string Approximate => Pick(" 个（近似范围）", " (approx.)");

        // CombatPortraitProvider
        internal static string Any => Pick("任意", "Any");

        // ObjectiveGuideProvider
        internal static string Steps => Pick("操作步骤：", "Steps");

        // ObjectiveNavigationBridge
        internal static string NoTrader => Pick("没有可跳转的商人信息。", "No trader linked to this objective.");
        internal static string OpenTrader => Pick("正在打开商人交易界面……", "Opening trader…");
        internal static string NavigationUnavailable => Pick("插件协程宿主不可用。", "Navigation unavailable.");
        internal static string OpenStation => Pick("正在打开藏身处设施……", "Opening hideout station…");

        // WeaponBuildLauncher
        internal static string NoBuild => Pick("该目标没有可用的推荐配装。", "No suggested build for this objective.");
        internal static string StashNotReady => Pick("当前页面尚未准备好仓库或会话数据。", "Stash or session data is not ready.");
        internal static string Workbench => Pick("需要先在藏身处建造工作台，才能打开武器构建界面。", "Build a workbench in your hideout to open weapon presets.");
        internal static string BuildError => Pick("无法创建推荐武器，详细原因已写入日志。", "Could not create the suggested weapon. See the log for details.");
        internal static string PresetError => Pick("打开武器构建界面失败，详细原因已写入日志。", "Could not open weapon presets. See the log for details.");
        internal static string InvalidPreset => Pick("枪体预设不可用于组装", "This base preset cannot be assembled");

        // WeaponBuildRecommendationProvider
        internal static string GeneratedBuild => Pick("根据任务条件生成的推荐配装", "Build based on quest requirements");

        // WeaponBuildReport
        internal static string PreviewError => Pick("推荐预览生成失败：", "Build preview failed: ");
        internal static string DefaultPreview => Pick("\n正在显示默认武器预览。", "\nShowing the default weapon.");
        internal static string PreviewParts => Pick("推荐预览配件：", "Parts installed: ");
        internal static string Adapter => Pick("\n自动补充转接件：", "\nAdded adapter: ");
        internal static string NotInstalled => Pick("\n未装入推荐预览：", "\nParts not installed:");
        internal static string Colon => Pick("：", ": ");
        internal static string BuildNote => Pick("\n以上为推荐预览的组装结果；能否提交仍以任务条件检查为准。", "\nPreview only. Quest requirements determine whether you can hand it over.");
        internal static string PartError => Pick("无法创建配件，请检查模板或配方数据", "Could not create part. Check its template or preset.");
        internal static string Occupied => Pick("兼容槽位被另一必需配件占用", "Another required part occupies this slot");
        internal static string Rejected => Pick("安装被拒绝，原有配件已保留", "Mounting failed. Original part retained");
        internal static string NoSlot => Pick("未找到兼容槽位，可能缺少前置配件或型号不兼容", "No compatible slot. Check prerequisites and model.");

        // AreaMapPreviewFactory
        internal static string MapBounds => Pick("地图范围", "Map overview");
        internal static string FloorFormat => Pick("{0} · {1}层\n{2}", "{0} · Floor {1}\n{2}");
        internal static string AreaOverview => Pick("区域总览\n", "Area overview\n");
        internal static string ReferenceFloor => Pick("参照楼层 · ", "Reference · Floor ");
        internal static string OtherFloor => Pick("层\n目标位于其他楼层", "\nTarget on another floor");
        internal static string FloorHint => Pick("  ·  固定后 PgUp / PgDn 切层", "  ·  Pin, then PgUp / PgDn");

        // AreaObjectiveTooltip
        internal static string Shelling => Pick("炮击", "Strike");
        internal static string UnderFire => Pick("炮击环境条件", "Under artillery fire");

        // ArenaObjectiveFormatter
        internal static string AnyMode => Pick("任意模式", "Any mode");
        internal static string TeamPlace => Pick("队内名次", "Team rank");
        internal static string MatchPlace => Pick("对局名次", "Match rank");
        internal static string Above => Pick("高于第 ", "Above #");
        internal static string PlaceEnd => Pick(" 名", "");
        internal static string Rank => Pick("第 ", "#");
        internal static string OrBetter => Pick(" 名或更高", " or better");
        internal static string Below => Pick("低于第 ", "Below #");
        internal static string OrWorse => Pick(" 名或更低", " or worse");
        internal static string NotRank => Pick("不是第 ", "Not #");
        internal static string Victory => Pick("第 1 名（胜利）", "#1 (win)");
        internal static string TeamFight => Pick("团队战", "TeamFight");
        internal static string BlastGang => Pick("爆破模式", "BlastGang");
        internal static string CheckPoint => Pick("据点争夺", "CheckPoint");
        internal static string LastHero => Pick("孤胆英雄", "Last Hero");
        internal static string UnknownMode => Pick("未知模式", "Unknown mode");

        // CombatObjectiveTooltip
        internal static string RequiredHitZones => Pick("要求命中部位", "Required hit zones");
        internal static string RequiredWeapon => Pick("指定武器", "Required weapon");
        internal static string ChooseWeapon => Pick("武器 · 任选", "Weapon · Any one");
        internal static string Loading => Pick("加载中", "Loading");
        internal static string Required => Pick("必须", "Required");
        internal static string Forbidden => Pick("禁止", "Forbidden");
        internal static string BannedMods => Pick("配件 · 禁止", "Mods · Forbidden");
        internal static string RequiredMods => Pick("配件 · 必须", "Mods · Required");
        internal static string ChooseMod => Pick("配件 · 任选其一", "Mods · Any one");
        internal static string ModSet => Pick("配件 · {0}组合 {1}/{2}", "Mods · {0} set {1}/{2}");
        internal static string Mod => Pick("配件", "Mod");
        internal static string GearPrefix => Pick("装备 · ", "Gear · ");
        internal static string AnyOne => Pick("任选其一", "Any one");
        internal static string GearSet => Pick("装备 · {0}组合 {1}/{2}{3}", "Gear · {0} set {1}/{2}{3}");
        internal static string GearConflict => Pick("冲突禁用装备：\n", "Forbidden gear:\n");
        internal static string OneOf => Pick("需要装备其中之一：", "Equip one of: ");
        internal static string StillMissing => Pick("最接近的允许组合仍缺：", "Closest set still needs: ");
        internal static string Total => Pick(" 等 {0} 项", " ({0} total)");
        internal static string DoNotInstall => Pick("禁止安装：", "Do not install: ");
        internal static string InstallOne => Pick("必须安装（任选其一）：", "Install one of: ");
        internal static string MoreSets => Pick("（另有 {0} 种可选组合）", " ({0} more options)");
        internal static string ForbiddenTogether => Pick("禁止同时安装：", "Do not combine: ");
        internal static string RequiredTogether => Pick("必须同时安装：", "Install together: ");
        internal static string Gear => Pick("装备", "Gear");
        internal static string GearCategory => Pick("装备/类别", "Gear / category");
        internal static string KillTypes => Pick("击杀 · {0} 种目标", "Kill · {0} target types");
        internal static string KillTarget => Pick("击杀目标", "Kill target");
        internal static string KillPrefix => Pick("击杀 · ", "Kill · ");
        internal static string Checking => Pick("读取中", "Checking");
        internal static string Met => Pick("已符合", "Met");
        internal static string Unmet => Pick("未符合", "Not met");
        internal static string RoleCount => Pick(" 等 {0} 种", " ({0} types)");
        internal static string ZoneCount => Pick("限定区域 × {0}", "Required areas × {0}");
        internal static string ModCounts => Pick("配件 · 必须 {0} 组 / 禁止 {1} 组\n", "Mod sets · Required {0} / Forbidden {1}\n");
        internal static string ForbiddenModCount => Pick("禁止配件 × {0} 组", "Forbidden mod sets × {0}");
        internal static string BannedGear => Pick("装备含禁用项", "Forbidden gear equipped");
        internal static string Unverified => Pick("待核对", "Unverified");
        internal static string MetGreen => Pick("<color=#80D85A>已符合</color>", "<color=#80D85A>Met</color>");
        internal static string UnmetRed => Pick("<color=#E06A52>未符合</color>", "<color=#E06A52>Not met</color>");
        internal static string GearState => Pick("装备 · {0}", "Gear · {0}");
        internal static string StatusCondition => Pick("状态条件", "Status requirement");
        internal static string DurationCondition => Pick("持续时间条件", "Duration requirement");
        internal static string Head => Pick("头部", "Head");
        internal static string Chest => Pick("胸部", "Thorax");
        internal static string Stomach => Pick("腹部", "Stomach");
        internal static string LeftArm => Pick("左臂", "Left arm");
        internal static string RightArm => Pick("右臂", "Right arm");
        internal static string LeftLeg => Pick("左腿", "Left leg");
        internal static string RightLeg => Pick("右腿", "Right leg");

        // ItemRequirementFormatter
        internal static string DurabilityRange => Pick("耐久 / 资源  {0}%–{1}%", "Durability / uses  {0}%–{1}%");
        internal static string Dogtag => Pick("狗牌等级：≥ ", "Dogtag level ≥ ");
        internal static string IncludeEquipped => Pick("含身上装备", "Equipped items count");
        internal static string MustBe => Pick("须", "Must be ");
        internal static string Encoded => Pick("已编码", "encoded");
        internal static string NotEncoded => Pick("未编码", "unencoded");

        // ObjectiveCompositionFormatter
        internal static string ConditionType => Pick("<color=#9F9278>判定类型：</color>", "<color=#9F9278>Condition: </color>");
        internal static string PrerequisiteCount => Pick("<color=#D6B15A>前置目标 × {0}</color>", "<color=#D6B15A>Prerequisites × {0}</color>");
        internal static string OneRaidTag => Pick("<color=#E7A34A>单局完成</color>", "<color=#E7A34A>In one raid</color>");
        internal static string ResetTag => Pick("<color=#E7A34A>部分进度局后重置</color>", "<color=#E7A34A>Some progress resets after the raid</color>");
        internal static string ExtraTag => Pick("<color=#E7A34A>扩展 · </color>", "<color=#E7A34A>Extra · </color>");
        internal static string ListSeparator => Pick("、", ", ");
        internal static string FailPrefix => Pick("失败 · ", "Fail · ");
        internal static string Combination => Pick("<color=#9F9278>条件组合：</color>", "<color=#9F9278>Conditions: </color>");
        internal static string OtherFailures => Pick("<color=#E06A52>其他失败判定：</color>", "<color=#E06A52>Other failure conditions: </color>");
        internal static string CheckOriginal => Pick("（请核对任务原文）", " (check quest text)");

        // ObjectiveModules
        internal static string Fir => Pick("战局中发现", "Found in raid");
        internal static string Inferred => Pick("推测 · ", "Inferred · ");
        internal static string MapOnly => Pick("未指定区域 ID · 按地图判定", "No zone ID · Map only");
        internal static string Extract => Pick("撤离", "Extract");
        internal static string ExtractPrefix => Pick("撤离 · ", "Extract · ");
        internal static string ActionTime => Pick("{0:0.#} 秒", "{0:0.#} s");
        internal static string Allowed => Pick("允许 · ", "Allowed · ");
        internal static string Survived => Pick("幸存", "Survived");
        internal static string Killed => Pick("阵亡", "Killed");
        internal static string Left => Pick("离开", "Left");
        internal static string RunThrough => Pick("匆忙撤离", "Run-through");
        internal static string Mia => Pick("战斗中失踪", "Missing in action");
        internal static string Transit => Pick("转移", "Transit");
        internal static string SpecifiedMods => Pick("指定配件", "Required parts");
        internal static string GearPage => Pick("装备 {0}/{1}", "Gear {0}/{1}");
        internal static string Caliber => Pick("口径 · ", "Caliber · ");
        internal static string InStrikeZone => Pick("炮击范围内", "In an artillery zone");
        internal static string WeaponClass => Pick("武器类别 · ", "Weapon class · ");
        internal static string EnemyGear => Pick("敌方装备 · 必须 {0} 组 / 禁止 {1} 组", "Enemy gear sets · Required {0} / Forbidden {1}");
        internal static string EnemyStatus => Pick("敌方状态 × {0}", "Enemy status × {0}");
        internal static string OneRaid => Pick("单局完成", "In one raid");
        internal static string Controls => Pick("中键固定   滚轮阅读   ← → 翻页   Esc 关闭", "MMB pin   Scroll to read   ← → pages   Esc close");
        internal static string ControlsWithoutPin => Pick("滚轮阅读   ← → 翻页   Esc 关闭", "Scroll to read   ← → pages   Esc close");

        // ObjectivePreviewController.Combat
        internal static string CombatGoal => Pick("战斗目标", "Combat objective");

        // ObjectivePreviewController.Item
        internal static string AssemblyException => Pick("组装过程中发生异常，详见插件日志", "Assembly failed. See the plugin log");
        internal static string NoRecommendation => Pick("暂无推荐配装", "No suggested build");
        internal static string Recommendation => Pick("推荐配装", "Suggested build");
        internal static string WorkbenchParts => Pick("配件 × {0} · 需要工作台", "Parts × {0} · Workbench required");
        internal static string OpenBuild => Pick("单击打开配装", "Click to open build");
        internal static string ItemError => Pick("无法打开物品详情，原因已写入日志。", "Could not inspect item. See the log for details.");
        internal static string ItemGoal => Pick("物品目标", "Item objective");
        internal static string ReadyToFinish => Pick("可提交", "Ready to complete");
        internal static string Ready => Pick("可提交", "Ready to hand over");
        internal static string OnHand => Pick("备货", "On hand");
        internal static string Stash => Pick("库存", "In stash");
        internal static string PlacementHint => Pick("放置后计入进度", "Counts after placement");
        internal static string CombineTypes => Pick("{0} 种可合计", "Combine any of {0} types");
        internal static string ViewSuggested => Pick("双击查看推荐配装", "Double-click for suggested build");
        internal static string ViewDefault => Pick("双击查看默认配装", "Double-click for default build");
        internal static string ViewItem => Pick("双击查看物品", "Double-click to inspect");
        internal static string Candidate => Pick("{0} · 候选 {1} · 达标 {2}/{3}", "{0} · Candidates: {1} · Met: {2}/{3}");
        internal static string NoCandidate => Pick("暂无候选枪械 · 参数待核对", "No matching weapon · Stats unverified");
        internal static string Passed => Pick("<color=#80D85A>通过 · ", "<color=#80D85A>Pass · ");
        internal static string FromStash => Pick("仓库优先", "Stash option");
        internal static string Suggested => Pick("推荐方案", "Suggested build");
        internal static string DefaultPreset => Pick("默认预设", "Default preset");
        internal static string OwnedParts => Pick("库存中有，尚未装上：", "Owned, not installed: ");
        internal static string MissingParts => Pick("库存未找到：", "Missing from stash: ");
        internal static string BuildPassed => Pick(" · 通过配装检查</color>", " · Build check passed</color>");
        internal static string BuildFailed => Pick(" · 未通过", " · Not met");
        internal static string VerifyLimits => Pick("（需核对游戏限制）", " (check in-game restrictions)");
        internal static string Issues => Pick(" 项待核对\n", " to check\n");
        internal static string Durability => Pick("耐久", "Durability");
        internal static string Ergonomics => Pick("人机工效", "Ergonomics");
        internal static string Accuracy => Pick("精度", "Accuracy");
        internal static string Recoil => Pick("后坐力", "Recoil");
        internal static string Velocity => Pick("枪口初速", "Muzzle velocity");
        internal static string Weight => Pick("重量", "Weight");
        internal static string Capacity => Pick("弹匣容量", "Magazine capacity");
        internal static string Range => Pick("有效射程", "Effective range");
        internal static string TacticalSlots => Pick("空战术槽", "Free tactical slots");
        internal static string Width => Pick("宽度", "Width");
        internal static string Slots => Pick(" 格", " slots");
        internal static string Height => Pick("高度", "Height");
        internal static string VitalParts => Pick("关键部件完整", "All vital parts present");
        internal static string IncludesClass => Pick("包含类别：", "Required category: ");
        internal static string IncludesMod => Pick("包含配件：", "Required mod: ");
        internal static string Parameter => Pick("{0}：{1}{2} {3} {4}{2}", "{0}: {1}{2} {3} {4}{2}");

        // ObjectivePreviewController.Location
        internal static string TransitLocation => Pick("转移点", "Transit");
        internal static string ExitLocation => Pick("撤离点", "Extraction");
        internal static string PreviewCount => Pick("预览 × {0}", "Previews × {0}");
        internal static string ExitHint => Pick("开放情况取决于出生点、阵营及撤离条件", "Availability depends on spawn, faction and exit requirements");
        internal static string PlannedStrikes => Pick("计划炮击区", "Planned strike zones");
        internal static string StrikeCount => Pick("{0} 处 · 实际炮击以局内为准", "Zones: {0} · Check active strikes in raid");
        internal static string StrikeHint => Pick("点击打开地图 · 下拉切换炮击区", "Click for map · Scroll down to switch zones");
        internal static string DynamicMaps => Pick("动态地图", "Dynamic Maps");
        internal static string ActionGoal => Pick("行动目标", "Action objective");

        // ObjectivePreviewController.Progress
        internal static string Status => Pick("状态", "Status");
        internal static string SkillIcon => Pick("技", "S");
        internal static string TraderIcon => Pick("商", "T");
        internal static string LevelIcon => Pick("等", "L");
        internal static string PrestigeIcon => Pick("转", "P");
        internal static string ArenaIcon => Pick("竞", "A");
        internal static string Arena => Pick("竞技场", "Arena");
        internal static string StrikeIcon => Pick("炮", "✹");
        internal static string ProgressIcon => Pick("进", "↗");
        internal static string StrikeDisclaimer => Pick("计划区域 · 实际炮击以局内为准", "Planned area · Check active strikes in raid");
        internal static string NoStrikes => Pick("暂无计划区域", "No planned zones");
        internal static string SellIcon => Pick("售", "$");
        internal static string SellPrefix => Pick("出售 · ", "Sell · ");
        internal static string AcceptedTypes => Pick("接受 {0} 种", "Accepted types: {0}");
        internal static string GoTrader => Pick("双击前往商人", "Double-click to open trader");
        internal static string NoneToSell => Pick("可出售 · 暂无", "Nothing to sell");
        internal static string SellLoading => Pick("可出售 · 读取中", "Checking items…");
        internal static string Omitted => Pick("\n  ……另有 ", "\n  …and ");
        internal static string MoreTypes => Pick(" 种", " more");
        internal static string Sellable => Pick("可出售\n", "Sellable\n");
        internal static string SellError => Pick("可出售 · 读取失败", "Could not check sellable items");
        internal static string StationLevel => Pick("藏身处设施等级", "Hideout station level");
        internal static string GoStation => Pick("双击前往设施", "Double-click to open station");
        internal static string Wait => Pick("保持后等待 ", "Wait after meeting requirement: ");
        internal static string Seconds => Pick(" 秒", " s");
        internal static string Hours => Pick(" 小时", " h");
        internal static string Minutes => Pick(" 分钟", " min");
        internal static string MinutesAnd => Pick(" 分 ", " min ");

        // ObjectivePreviewController.Text
        internal static string Hint => Pick("提示", "Tip");

        // QuestFailureFormatter
        internal static string FailTag => Pick("<color=#E06A52>失败 · </color>", "<color=#E06A52>Fail · </color>");
        internal static string MedicalFailure => Pick("使用任一医疗/恢复类物品", "Using any medical or recovery item");
        internal static string ItemFailure => Pick("使用任一禁用物品", "Using a prohibited item");
        internal static string ItemTypes => Pick("（{0} 种）", " (types: {0})");
        internal static string FailsAt => Pick("，累计 {0} 次即失败", " × {0} fails the quest");
        internal static string Fails => Pick("即失败", " fails the quest");
        internal static string SpecifiedTarget => Pick("指定目标", "required target");
        internal static string KillFailure => Pick("• 击杀 {0} × {1} 即失败", "• Fail if you kill {0} × {1}");
        internal static string ExitFailure => Pick("• 以 {0} 结束战局即失败", "• Fail on raid outcome: {0}");
        internal static string LeftRaid => Pick("中途离开", "Left raid");
        internal static string Missing => Pick("行动中失踪", "Missing in action");

        // QuestObjectiveResolver
        internal static string Unknown => Pick("未知", "Unknown");
        internal static string NotLoaded => Pick("未载入", "Not loaded");
        internal static string AnyStatus => Pick("任意状态", "Any status");
        internal static string Maintain => Pick("保持要求：关联任务必须维持“进行中”；一旦完成或失败，本目标将不再符合。", "Keep the linked quest in progress. Completing or failing it invalidates this objective.");
        internal static string Locked => Pick("未解锁", "Locked");
        internal static string Available => Pick("可接取", "Available");
        internal static string Started => Pick("进行中", "In progress");
        internal static string Completed => Pick("已完成", "Completed");
        internal static string Failed => Pick("已失败", "Failed");
        internal static string Restartable => Pick("失败（可重试）", "Failed (retry available)");
        internal static string MarkedFailed => Pick("已标记失败", "Marked as failed");
        internal static string Expired => Pick("已过期", "Expired");
        internal static string Pending => Pick("等待解锁", "Pending unlock");

        // StatusObjectiveFormatter
        internal static string Affected => Pick("作用 · ", "Affected · ");
        internal static string StatusTime => Pick("状态 ", "Status ");
        internal static string Hydration => Pick("水分 ", "Hydration ");
        internal static string Energy => Pick("能量 ", "Energy ");
        internal static string Lasting => Pick("持续 ", "Duration ");
        internal static string Dehydration => Pick("脱水", "Dehydration");
        internal static string Poisoning => Pick("中毒", "Poisoning");
        internal static string Pain => Pick("疼痛", "Pain");
        internal static string Stimulant => Pick("兴奋剂效果", "Stimulant effect");
        internal static string Tremor => Pick("震颤", "Tremor");
        internal static string Effect => Pick("效果", " effect");
        internal static string Frostbite => Pick("冻伤", "Frostbite");
        internal static string Obdolbos => Pick("奥博多博斯兴奋剂增益", "Obdolbos effect");
        internal static string ObdolbosTwo => Pick("Obdolbos 2 鸡尾酒兴奋剂效果", "Obdolbos 2 effect");
        internal static string AnyPart => Pick("任意部位", "Any body part");

        // TooltipContent
        internal static string ForbiddenSuffix => Pick(" · 禁止", " · Forbidden");
        internal static string RequiredSuffix => Pick(" · 必须", " · Required");
        internal static string GroupCount => Pick(" {0} 组", " × {0}");
        internal static string ChooseSuffix => Pick(" · 任选一件", " · Any one");
        internal static string SetNumber => Pick("{0}组合 {1}/{2}", "{0} set {1}/{2}");
        internal static string Objective => Pick("任务目标", "Quest objective");

        // TooltipInteraction
        internal static string Meters => Pick(" 米", " m");
        internal static string Within => Pick("内", " or less");
        internal static string Beyond => Pick("外", " or more");
        internal static string LessThan => Pick("不足 ", "Under ");
        internal static string MoreThan => Pick("超过 ", "Over ");
        internal static string Exactly => Pick("正好 ", "Exactly ");
        internal static string NotEqual => Pick("不等于 ", "Not ");

        // TooltipItemLink
        internal static string MapEmpty => Pick("此地点暂无匹配的未完成目标", "No unfinished objectives match this location.");
        internal static string MapDay => Pick("工厂 · 白天", "Factory · Day");
        internal static string MapNight => Pick("工厂 · 夜间", "Factory · Night");
        internal static string MenuHint => Pick("右键打开物品菜单", "Right-click for item menu");
        internal static string MapSummary => Pick("地图任务", "Map objectives");
        internal static string MapListControls => Pick("中键固定   滚轮阅读   Esc 关闭", "MMB pin   Scroll to read   Esc close");
        internal static string MapListControlsWithoutPin => Pick("滚轮阅读   Esc 关闭", "Scroll to read   Esc close");
        internal static string MapUnavailable => Pick("任务列表尚未就绪", "Quest list not ready yet.");
        internal static string AddWishlist => Pick("加入愿望单（任务）", "Add to wishlist (Quests)");
        internal static string RemoveWishlist => Pick("从愿望单移除", "Remove from wishlist");
        internal static string WishlistFailed => Pick("未能更新愿望单，请稍后重试", "Could not update wishlist. Try again later.");
        internal static string InspectHint => Pick("\n<size=85%><color=#DCC583>双击查看详情</color></size>", "\n<size=85%><color=#DCC583>Double-click to inspect</color></size>");

        // UnifiedObjectiveTooltip
        internal static string Combine => Pick("任选 · 数量合计", "Any combination");

        // ObjectivePreviewController.Progress
        internal static string StatusUnknown => Pick("状态未知", "Unknown status");
    }
}
