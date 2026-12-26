namespace ObjectsPreview
{
    // Evaluate at render time so cached condition descriptors follow the game language.
    internal static class UiText
    {
        internal static bool Chinese { get; set; } = true;

        // DynamicMapsBridge
        internal static string NoAreas => Chinese ? "没有可显示的区域数据。" : "No area data available.";
        internal static string MapsMissing => Chinese ? "未检测到 Dynamic Maps。" : "Dynamic Maps was not detected.";
        internal static string MapsNotReady => Chinese ? "Dynamic Maps 地图界面尚未初始化；请先打开一次地图。" : "Open the map once to initialize Dynamic Maps.";
        internal static string MapHostUnavailable => Chinese ? "插件协程宿主不可用，无法完成地图定位。" : "Map navigation is unavailable right now.";
        internal static string Locating => Chinese ? "正在切换到地图页并定位目标……" : "Opening the map and locating the objective…";
        internal static string OpeningMap => Chinese ? "正在打开任务所属地图；" : "Opening the objective map. ";
        internal static string MapError => Chinese ? "地图定位失败，详细原因已写入日志。" : "Could not locate the objective. See the log for details.";

        // DynamicMapsBridge.Navigation
        internal static string BackToQuest => Chinese ? "返回任务" : "Back to quest";
        internal static string ReturnHint => Chinese ? "返回刚才查看的任务" : "Return to the previous quest";

        // DynamicMapsBridge.Overlay
        internal static string NextShelling => Chinese ? "下一炮击地图" : "Next strike";
        internal static string NextArea => Chinese ? "下一区域地图" : "Next area";
        internal static string CycleHint => Chinese ? "依次查看全部目标地图与范围" : "Cycle through objective maps and areas";

        // DynamicMapsBridge.Preview
        internal static string MapsUnavailable => Chinese ? "动态地图不可用" : "Dynamic Maps unavailable";
        internal static string NoOfflinePosition => Chinese ? "已识别区域 · 暂无局外坐标" : "Area identified · No out-of-raid coordinates";
        internal static string NoPosition => Chinese ? "暂无坐标 · 请在局内查看" : "No coordinates · Check in raid";
        internal static string PickupCandidate => Chinese ? "拾取候选点" : "Possible spawn";
        internal static string LivePickup => Chinese ? "本局拾取点" : "In-raid pickup";
        internal static string CyclePickup => Chinese ? "{0} × {1} · 点击切换" : "{0} × {1} · Click to cycle";
        internal static string CycleTargets => Chinese ? "点击定位 · {0} 处" : "Click to cycle · {0} locations";
        internal static string Locate => Chinese ? "点击定位" : "Click to locate";
        internal static string PositionError => Chinese ? "目标坐标尚不可用；详细原因已写入日志" : "Coordinates unavailable. See the log for details.";
        internal static string UnknownMap => Chinese ? "未知地图" : "Unknown map";
        internal static string GroundZero => Chinese ? "中心区" : "Ground Zero";
        internal static string Day => Chinese ? "（白天）" : " (day)";
        internal static string Night => Chinese ? "（夜间）" : " (night)";

        // DynamicMapsBridge.Targets
        internal static string CheckInRaid => Chinese ? "暂无坐标收录，请在战局中查看" : "Coordinates unavailable. Check in raid.";
        internal static string ObjectivePoint => Chinese ? "任务位置" : "Objective";
        internal static string TransitPoint => Chinese ? "任务转移点" : "Quest transit";

        // ConditionTemplateRegistry
        internal static string Combined => Chinese ? "复合目标" : "Combined objective";
        internal static string Prerequisite => Chinese ? "前置目标" : "Prerequisite";
        internal static string KillIcon => Chinese ? "杀" : "K";
        internal static string Kill => Chinese ? "击杀" : "Kill";
        internal static string HitParts => Chinese ? "命中部位" : "Hit zones";
        internal static string CompleteItem => Chinese ? "完成物品目标" : "Complete item objective";
        internal static string Possess => Chinese ? "持有物品" : "Have item";
        internal static string LocationTrigger => Chinese ? "地点触发器" : "Location trigger";
        internal static string Destroy => Chinese ? "搜索并摧毁" : "Search and destroy";
        internal static string Examine => Chinese ? "检视物品" : "Examine item";
        internal static string Transition => Chinese ? "地图转移" : "Map transit";
        internal static string QuestArea => Chinese ? "任务区域" : "Quest area";
        internal static string FindItem => Chinese ? "寻找物品" : "Find item";
        internal static string Handover => Chinese ? "上交物品" : "Hand over item";
        internal static string Assembly => Chinese ? "武器组装" : "Weapon build";
        internal static string Sell => Chinese ? "向商人出售" : "Sell to trader";
        internal static string Visit => Chinese ? "到达地点" : "Visit location";
        internal static string Place => Chinese ? "放置物品" : "Place item";
        internal static string Beacon => Chinese ? "安装标记器" : "Plant marker";
        internal static string Flare => Chinese ? "发射信号弹" : "Fire flare";
        internal static string RequiredExit => Chinese ? "指定撤离点" : "Required extract";
        internal static string ExitStatus => Chinese ? "撤离结果" : "Raid outcome";
        internal static string RelatedQuest => Chinese ? "关联任务" : "Related quest";
        internal static string SkillLevel => Chinese ? "技能等级" : "Skill level";
        internal static string PlayerLevel => Chinese ? "角色等级" : "Player level";
        internal static string Prestige => Chinese ? "转生等级" : "Prestige level";
        internal static string Loyalty => Chinese ? "商人忠诚等级" : "Trader loyalty level";
        internal static string Standing => Chinese ? "商人信誉" : "Trader standing";
        internal static string Facility => Chinese ? "藏身处设施" : "Hideout station";
        internal static string SystemProgress => Chinese ? "系统进度" : "System progress";
        internal static string ArenaMode => Chinese ? "竞技场模式" : "Arena mode";
        internal static string ArenaPlace => Chinese ? "竞技场名次" : "Arena placement";
        internal static string ArenaTeamPlace => Chinese ? "竞技场队内名次" : "Arena team placement";
        internal static string Artillery => Chinese ? "炮击环境" : "Artillery fire";
        internal static string Map => Chinese ? "地图" : "Map";
        internal static string RestrictedArea => Chinese ? "限定区域" : "Required area";
        internal static string GearRestrictions => Chinese ? "装备限制" : "Gear restrictions";
        internal static string BodyStatus => Chinese ? "身体状态" : "Physical condition";
        internal static string Buff => Chinese ? "增益状态" : "Buff";
        internal static string Duration => Chinese ? "持续时间" : "Duration";
        internal static string Use => Chinese ? "使用物品" : "Use item";
        internal static string Experience => Chinese ? "经验值" : "Experience";
        internal static string ModeLevel => Chinese ? "模式等级" : "Mode level";
        internal static string QuestTime => Chinese ? "任务时间" : "Quest time";
        internal static string Statistic => Chinese ? "统计数值" : "Statistic";
        internal static string Health => Chinese ? "健康状态" : "Health";
        internal static string Achievement => Chinese ? "解锁成就" : "Unlock achievement";
        internal static string Block => Chinese ? "阻止条件" : "Blocking condition";
        internal static string League => Chinese ? "联赛排名" : "League rank";
        internal static string Modifiers => Chinese ? "选择修正项" : "Select modifiers";
        internal static string PassLevel => Chinese ? "竞技场通行证等级" : "Arena battle pass level";
        internal static string PassItems => Chinese ? "通行证解锁物品" : "Battle pass items unlocked";
        internal static string Deaths => Chinese ? "竞技场死亡次数" : "Arena deaths";
        internal static string EnemyPreset => Chinese ? "敌方预设" : "Enemy preset";
        internal static string ArenaAction => Chinese ? "竞技场操作" : "Arena action";
        internal static string PlayerPreset => Chinese ? "玩家预设" : "Player preset";
        internal static string ArenaPreset => Chinese ? "竞技场预设" : "Arena preset";
        internal static string Ranked => Chinese ? "竞技场排位模式" : "Arena ranked mode";
        internal static string Rating => Chinese ? "竞技场积分" : "Arena rating";
        internal static string Rounds => Chinese ? "竞技场回合数" : "Arena rounds";
        internal static string RoundPlace => Chinese ? "竞技场回合名次" : "Arena round placement";
        internal static string RoundResult => Chinese ? "竞技场回合结果" : "Arena round result";
        internal static string Hit => Chinese ? "命中" : "Hit";
        internal static string ItemRestrictions => Chinese ? "物品限制" : "Item restrictions";
        internal static string SingleTarget => Chinese ? "单一目标" : "Single target";
        internal static string MultipleTargets => Chinese ? "多个目标" : "Multiple targets";
        internal static string UnknownCondition => Chinese ? "未知条件" : "Unknown condition";

        // AreaGeometryProvider
        internal static string AreaCounts => Chinese ? "精确 {0} 区域 · 近似 {1} 区域" : "Exact areas: {0} · Approximate: {1}";
        internal static string MissingAreas => Chinese ? " · 另有 " : " · Unmapped: ";
        internal static string MissingAreasEnd => Chinese ? " 区域暂无位置" : "";
        internal static string StaticCenter => Chinese ? "静态中心点（进入该地图后自动学习精确边界）" : "Estimated center · Enter the map to learn its boundaries";

        // ArtilleryAreaProvider
        internal static string ActiveShelling => Chinese ? "已启用计划炮击区 · " : "Planned strikes: ";
        internal static string AreaUnit => Chinese ? " 个" : "";
        internal static string Approximate => Chinese ? " 个（近似范围）" : " (approx.)";

        // CombatPortraitProvider
        internal static string Any => Chinese ? "任意" : "Any";

        // ObjectiveGuideProvider
        internal static string Steps => Chinese ? "操作步骤：" : "Steps";

        // ObjectiveNavigationBridge
        internal static string NoTrader => Chinese ? "没有可跳转的商人信息。" : "No trader linked to this objective.";
        internal static string OpenTrader => Chinese ? "正在打开商人交易界面……" : "Opening trader…";
        internal static string NavigationUnavailable => Chinese ? "插件协程宿主不可用。" : "Navigation unavailable.";
        internal static string OpenStation => Chinese ? "正在打开藏身处设施……" : "Opening hideout station…";

        // WeaponBuildLauncher
        internal static string NoBuild => Chinese ? "该目标没有可用的推荐配装。" : "No suggested build for this objective.";
        internal static string StashNotReady => Chinese ? "当前页面尚未准备好仓库或会话数据。" : "Stash or session data is not ready.";
        internal static string Workbench => Chinese ? "需要先在藏身处建造工作台，才能打开武器构建界面。" : "Build a workbench in your hideout to open weapon presets.";
        internal static string BuildError => Chinese ? "无法创建推荐武器，详细原因已写入日志。" : "Could not create the suggested weapon. See the log for details.";
        internal static string PresetError => Chinese ? "打开武器构建界面失败，详细原因已写入日志。" : "Could not open weapon presets. See the log for details.";
        internal static string InvalidPreset => Chinese ? "枪体预设不可用于组装" : "This base preset cannot be assembled";

        // WeaponBuildRecommendationProvider
        internal static string GeneratedBuild => Chinese ? "根据任务条件生成的推荐配装" : "Build based on quest requirements";

        // WeaponBuildReport
        internal static string PreviewError => Chinese ? "推荐预览生成失败：" : "Build preview failed: ";
        internal static string DefaultPreview => Chinese ? "\n正在显示默认武器预览。" : "\nShowing the default weapon.";
        internal static string PreviewParts => Chinese ? "推荐预览配件：" : "Parts installed: ";
        internal static string Adapter => Chinese ? "\n自动补充转接件：" : "\nAdded adapter: ";
        internal static string NotInstalled => Chinese ? "\n未装入推荐预览：" : "\nParts not installed:";
        internal static string Colon => Chinese ? "：" : ": ";
        internal static string BuildNote => Chinese ? "\n以上为推荐预览的组装结果；能否提交仍以任务条件检查为准。" : "\nPreview only. Quest requirements determine whether you can hand it over.";
        internal static string PartError => Chinese ? "无法创建配件，请检查模板或配方数据" : "Could not create part. Check its template or preset.";
        internal static string Occupied => Chinese ? "兼容槽位被另一必需配件占用" : "Another required part occupies this slot";
        internal static string Rejected => Chinese ? "安装被拒绝，原有配件已保留" : "Mounting failed. Original part retained";
        internal static string NoSlot => Chinese ? "未找到兼容槽位，可能缺少前置配件或型号不兼容" : "No compatible slot. Check prerequisites and model.";

        // AreaMapPreviewFactory
        internal static string MapBounds => Chinese ? "地图范围" : "Map overview";
        internal static string FloorFormat => Chinese ? "{0} · {1}层\n{2}" : "{0} · Floor {1}\n{2}";
        internal static string AreaOverview => Chinese ? "区域总览\n" : "Area overview\n";
        internal static string ReferenceFloor => Chinese ? "参照楼层 · " : "Reference · Floor ";
        internal static string OtherFloor => Chinese ? "层\n目标位于其他楼层" : "\nTarget on another floor";
        internal static string FloorHint => Chinese ? "  ·  固定后 PgUp / PgDn 切层" : "  ·  Pin, then PgUp / PgDn";

        // AreaObjectiveTooltip
        internal static string Shelling => Chinese ? "炮击" : "Strike";
        internal static string UnderFire => Chinese ? "炮击环境条件" : "Under artillery fire";

        // ArenaObjectiveFormatter
        internal static string AnyMode => Chinese ? "任意模式" : "Any mode";
        internal static string TeamPlace => Chinese ? "队内名次" : "Team rank";
        internal static string MatchPlace => Chinese ? "对局名次" : "Match rank";
        internal static string Above => Chinese ? "高于第 " : "Above #";
        internal static string PlaceEnd => Chinese ? " 名" : "";
        internal static string Rank => Chinese ? "第 " : "#";
        internal static string OrBetter => Chinese ? " 名或更高" : " or better";
        internal static string Below => Chinese ? "低于第 " : "Below #";
        internal static string OrWorse => Chinese ? " 名或更低" : " or worse";
        internal static string NotRank => Chinese ? "不是第 " : "Not #";
        internal static string Victory => Chinese ? "第 1 名（胜利）" : "#1 (win)";
        internal static string TeamFight => Chinese ? "团队战" : "TeamFight";
        internal static string BlastGang => Chinese ? "爆破模式" : "BlastGang";
        internal static string CheckPoint => Chinese ? "据点争夺" : "CheckPoint";
        internal static string LastHero => Chinese ? "孤胆英雄" : "Last Hero";
        internal static string UnknownMode => Chinese ? "未知模式" : "Unknown mode";

        // CombatObjectiveTooltip
        internal static string RequiredHitZones => Chinese ? "要求命中部位" : "Required hit zones";
        internal static string RequiredWeapon => Chinese ? "指定武器" : "Required weapon";
        internal static string ChooseWeapon => Chinese ? "武器 · 任选" : "Weapon · Any one";
        internal static string Loading => Chinese ? "加载中" : "Loading";
        internal static string Required => Chinese ? "必须" : "Required";
        internal static string Forbidden => Chinese ? "禁止" : "Forbidden";
        internal static string BannedMods => Chinese ? "配件 · 禁止" : "Mods · Forbidden";
        internal static string RequiredMods => Chinese ? "配件 · 必须" : "Mods · Required";
        internal static string ChooseMod => Chinese ? "配件 · 任选其一" : "Mods · Any one";
        internal static string ModSet => Chinese ? "配件 · {0}组合 {1}/{2}" : "Mods · {0} set {1}/{2}";
        internal static string Mod => Chinese ? "配件" : "Mod";
        internal static string GearPrefix => Chinese ? "装备 · " : "Gear · ";
        internal static string AnyOne => Chinese ? "任选其一" : "Any one";
        internal static string GearSet => Chinese ? "装备 · {0}组合 {1}/{2}{3}" : "Gear · {0} set {1}/{2}{3}";
        internal static string GearConflict => Chinese ? "冲突禁用装备：\n" : "Forbidden gear:\n";
        internal static string OneOf => Chinese ? "需要装备其中之一：" : "Equip one of: ";
        internal static string StillMissing => Chinese ? "最接近的允许组合仍缺：" : "Closest set still needs: ";
        internal static string Total => Chinese ? " 等 {0} 项" : " ({0} total)";
        internal static string DoNotInstall => Chinese ? "禁止安装：" : "Do not install: ";
        internal static string InstallOne => Chinese ? "必须安装（任选其一）：" : "Install one of: ";
        internal static string MoreSets => Chinese ? "（另有 {0} 种可选组合）" : " ({0} more options)";
        internal static string ForbiddenTogether => Chinese ? "禁止同时安装：" : "Do not combine: ";
        internal static string RequiredTogether => Chinese ? "必须同时安装：" : "Install together: ";
        internal static string Gear => Chinese ? "装备" : "Gear";
        internal static string GearCategory => Chinese ? "装备/类别" : "Gear / category";
        internal static string KillTypes => Chinese ? "击杀 · {0} 种目标" : "Kill · {0} target types";
        internal static string KillTarget => Chinese ? "击杀目标" : "Kill target";
        internal static string KillPrefix => Chinese ? "击杀 · " : "Kill · ";
        internal static string Checking => Chinese ? "读取中" : "Checking";
        internal static string Met => Chinese ? "已符合" : "Met";
        internal static string Unmet => Chinese ? "未符合" : "Not met";
        internal static string RoleCount => Chinese ? " 等 {0} 种" : " ({0} types)";
        internal static string ZoneCount => Chinese ? "限定区域 × {0}" : "Required areas × {0}";
        internal static string ModCounts => Chinese ? "配件 · 必须 {0} 组 / 禁止 {1} 组\n" : "Mod sets · Required {0} / Forbidden {1}\n";
        internal static string ForbiddenModCount => Chinese ? "禁止配件 × {0} 组" : "Forbidden mod sets × {0}";
        internal static string BannedGear => Chinese ? "装备含禁用项" : "Forbidden gear equipped";
        internal static string Unverified => Chinese ? "待核对" : "Unverified";
        internal static string MetGreen => Chinese ? "<color=#80D85A>已符合</color>" : "<color=#80D85A>Met</color>";
        internal static string UnmetRed => Chinese ? "<color=#E06A52>未符合</color>" : "<color=#E06A52>Not met</color>";
        internal static string GearState => Chinese ? "装备 · {0}" : "Gear · {0}";
        internal static string StatusCondition => Chinese ? "状态条件" : "Status requirement";
        internal static string DurationCondition => Chinese ? "持续时间条件" : "Duration requirement";
        internal static string Head => Chinese ? "头部" : "Head";
        internal static string Chest => Chinese ? "胸部" : "Thorax";
        internal static string Stomach => Chinese ? "腹部" : "Stomach";
        internal static string LeftArm => Chinese ? "左臂" : "Left arm";
        internal static string RightArm => Chinese ? "右臂" : "Right arm";
        internal static string LeftLeg => Chinese ? "左腿" : "Left leg";
        internal static string RightLeg => Chinese ? "右腿" : "Right leg";

        // ItemRequirementFormatter
        internal static string DurabilityRange => Chinese ? "耐久 / 资源  {0}%–{1}%" : "Durability / uses  {0}%–{1}%";
        internal static string Dogtag => Chinese ? "狗牌等级：≥ " : "Dogtag level ≥ ";
        internal static string IncludeEquipped => Chinese ? "含身上装备" : "Equipped items count";
        internal static string MustBe => Chinese ? "须" : "Must be ";
        internal static string Encoded => Chinese ? "已编码" : "encoded";
        internal static string NotEncoded => Chinese ? "未编码" : "unencoded";

        // ObjectiveCompositionFormatter
        internal static string ConditionType => Chinese ? "<color=#9F9278>判定类型：</color>" : "<color=#9F9278>Condition: </color>";
        internal static string PrerequisiteCount => Chinese ? "<color=#D6B15A>前置目标 × {0}</color>" : "<color=#D6B15A>Prerequisites × {0}</color>";
        internal static string OneRaidTag => Chinese ? "<color=#E7A34A>单局完成</color>" : "<color=#E7A34A>In one raid</color>";
        internal static string ResetTag => Chinese ? "<color=#E7A34A>部分进度局后重置</color>" : "<color=#E7A34A>Some progress resets after the raid</color>";
        internal static string ExtraTag => Chinese ? "<color=#E7A34A>扩展 · </color>" : "<color=#E7A34A>Extra · </color>";
        internal static string ListSeparator => Chinese ? "、" : ", ";
        internal static string FailPrefix => Chinese ? "失败 · " : "Fail · ";
        internal static string Combination => Chinese ? "<color=#9F9278>条件组合：</color>" : "<color=#9F9278>Conditions: </color>";
        internal static string OtherFailures => Chinese ? "<color=#E06A52>其他失败判定：</color>" : "<color=#E06A52>Other failure conditions: </color>";
        internal static string CheckOriginal => Chinese ? "（请核对任务原文）" : " (check quest text)";

        // ObjectiveModules
        internal static string Fir => Chinese ? "战局中发现" : "Found in raid";
        internal static string Inferred => Chinese ? "推测 · " : "Inferred · ";
        internal static string MapOnly => Chinese ? "未指定区域 ID · 按地图判定" : "No zone ID · Map only";
        internal static string Extract => Chinese ? "撤离" : "Extract";
        internal static string ExtractPrefix => Chinese ? "撤离 · " : "Extract · ";
        internal static string ActionTime => Chinese ? "{0:0.#} 秒" : "{0:0.#} s";
        internal static string Allowed => Chinese ? "允许 · " : "Allowed · ";
        internal static string Survived => Chinese ? "幸存" : "Survived";
        internal static string Killed => Chinese ? "阵亡" : "Killed";
        internal static string Left => Chinese ? "离开" : "Left";
        internal static string RunThrough => Chinese ? "匆忙撤离" : "Run-through";
        internal static string Mia => Chinese ? "战斗中失踪" : "Missing in action";
        internal static string Transit => Chinese ? "转移" : "Transit";
        internal static string SpecifiedMods => Chinese ? "指定配件" : "Required parts";
        internal static string GearPage => Chinese ? "装备 {0}/{1}" : "Gear {0}/{1}";
        internal static string Caliber => Chinese ? "口径 · " : "Caliber · ";
        internal static string InStrikeZone => Chinese ? "炮击范围内" : "In an artillery zone";
        internal static string WeaponClass => Chinese ? "武器类别 · " : "Weapon class · ";
        internal static string EnemyGear => Chinese ? "敌方装备 · 必须 {0} 组 / 禁止 {1} 组" : "Enemy gear sets · Required {0} / Forbidden {1}";
        internal static string EnemyStatus => Chinese ? "敌方状态 × {0}" : "Enemy status × {0}";
        internal static string OneRaid => Chinese ? "单局完成" : "In one raid";
        internal static string Controls => Chinese ? "中键固定   滚轮阅读   ← → 翻页   Esc 关闭" : "MMB pin   Scroll to read   ← → pages   Esc close";

        // ObjectivePreviewController.Combat
        internal static string CombatGoal => Chinese ? "战斗目标" : "Combat objective";

        // ObjectivePreviewController.Item
        internal static string AssemblyException => Chinese ? "组装过程中发生异常，详见插件日志" : "Assembly failed. See the plugin log";
        internal static string NoRecommendation => Chinese ? "暂无推荐配装" : "No suggested build";
        internal static string Recommendation => Chinese ? "推荐配装" : "Suggested build";
        internal static string WorkbenchParts => Chinese ? "配件 × {0} · 需要工作台" : "Parts × {0} · Workbench required";
        internal static string OpenBuild => Chinese ? "单击打开配装" : "Click to open build";
        internal static string ItemError => Chinese ? "无法打开物品详情，原因已写入日志。" : "Could not inspect item. See the log for details.";
        internal static string ItemGoal => Chinese ? "物品目标" : "Item objective";
        internal static string ReadyToFinish => Chinese ? "可提交" : "Ready to complete";
        internal static string Ready => Chinese ? "可提交" : "Ready to hand over";
        internal static string OnHand => Chinese ? "备货" : "On hand";
        internal static string Stash => Chinese ? "库存" : "In stash";
        internal static string PlacementHint => Chinese ? "放置后计入进度" : "Counts after placement";
        internal static string CombineTypes => Chinese ? "{0} 种可合计" : "Combine any of {0} types";
        internal static string ViewSuggested => Chinese ? "双击查看推荐配装" : "Double-click for suggested build";
        internal static string ViewDefault => Chinese ? "双击查看默认配装" : "Double-click for default build";
        internal static string ViewItem => Chinese ? "双击查看物品" : "Double-click to inspect";
        internal static string Candidate => Chinese ? "{0} · 候选 {1} · 达标 {2}/{3}" : "{0} · Candidates: {1} · Met: {2}/{3}";
        internal static string NoCandidate => Chinese ? "暂无候选枪械 · 参数待核对" : "No matching weapon · Stats unverified";
        internal static string Passed => Chinese ? "<color=#80D85A>通过 · " : "<color=#80D85A>Pass · ";
        internal static string FromStash => Chinese ? "仓库优先" : "Stash option";
        internal static string Suggested => Chinese ? "推荐方案" : "Suggested build";
        internal static string DefaultPreset => Chinese ? "默认预设" : "Default preset";
        internal static string OwnedParts => Chinese ? "库存中有，尚未装上：" : "Owned, not installed: ";
        internal static string MissingParts => Chinese ? "库存未找到：" : "Missing from stash: ";
        internal static string BuildPassed => Chinese ? " · 通过配装检查</color>" : " · Build check passed</color>";
        internal static string BuildFailed => Chinese ? " · 未通过" : " · Not met";
        internal static string VerifyLimits => Chinese ? "（需核对游戏限制）" : " (check in-game restrictions)";
        internal static string Issues => Chinese ? " 项待核对\n" : " to check\n";
        internal static string Durability => Chinese ? "耐久" : "Durability";
        internal static string Ergonomics => Chinese ? "人机工效" : "Ergonomics";
        internal static string Accuracy => Chinese ? "精度" : "Accuracy";
        internal static string Recoil => Chinese ? "后坐力" : "Recoil";
        internal static string Velocity => Chinese ? "枪口初速" : "Muzzle velocity";
        internal static string Weight => Chinese ? "重量" : "Weight";
        internal static string Capacity => Chinese ? "弹匣容量" : "Magazine capacity";
        internal static string Range => Chinese ? "有效射程" : "Effective range";
        internal static string TacticalSlots => Chinese ? "空战术槽" : "Free tactical slots";
        internal static string Width => Chinese ? "宽度" : "Width";
        internal static string Slots => Chinese ? " 格" : " slots";
        internal static string Height => Chinese ? "高度" : "Height";
        internal static string VitalParts => Chinese ? "关键部件完整" : "All vital parts present";
        internal static string IncludesClass => Chinese ? "包含类别：" : "Required category: ";
        internal static string IncludesMod => Chinese ? "包含配件：" : "Required mod: ";
        internal static string Parameter => Chinese ? "{0}：{1}{2} {3} {4}{2}" : "{0}: {1}{2} {3} {4}{2}";

        // ObjectivePreviewController.Location
        internal static string TransitLocation => Chinese ? "转移点" : "Transit";
        internal static string ExitLocation => Chinese ? "撤离点" : "Extraction";
        internal static string PreviewCount => Chinese ? "预览 × {0}" : "Previews × {0}";
        internal static string ExitHint => Chinese ? "开放情况取决于出生点、阵营及撤离条件" : "Availability depends on spawn, faction and exit requirements";
        internal static string PlannedStrikes => Chinese ? "计划炮击区" : "Planned strike zones";
        internal static string StrikeCount => Chinese ? "{0} 处 · 实际炮击以局内为准" : "Zones: {0} · Check active strikes in raid";
        internal static string StrikeHint => Chinese ? "点击打开地图 · 下拉切换炮击区" : "Click for map · Scroll down to switch zones";
        internal static string DynamicMaps => Chinese ? "动态地图" : "Dynamic Maps";
        internal static string ActionGoal => Chinese ? "行动目标" : "Action objective";

        // ObjectivePreviewController.Progress
        internal static string Status => Chinese ? "状态" : "Status";
        internal static string SkillIcon => Chinese ? "技" : "S";
        internal static string TraderIcon => Chinese ? "商" : "T";
        internal static string LevelIcon => Chinese ? "等" : "L";
        internal static string PrestigeIcon => Chinese ? "转" : "P";
        internal static string ArenaIcon => Chinese ? "竞" : "A";
        internal static string Arena => Chinese ? "竞技场" : "Arena";
        internal static string StrikeIcon => Chinese ? "炮" : "✹";
        internal static string ProgressIcon => Chinese ? "进" : "↗";
        internal static string StrikeDisclaimer => Chinese ? "计划区域 · 实际炮击以局内为准" : "Planned area · Check active strikes in raid";
        internal static string NoStrikes => Chinese ? "暂无计划区域" : "No planned zones";
        internal static string SellIcon => Chinese ? "售" : "$";
        internal static string SellPrefix => Chinese ? "出售 · " : "Sell · ";
        internal static string AcceptedTypes => Chinese ? "接受 {0} 种" : "Accepted types: {0}";
        internal static string GoTrader => Chinese ? "双击前往商人" : "Double-click to open trader";
        internal static string NoneToSell => Chinese ? "可出售 · 暂无" : "Nothing to sell";
        internal static string SellLoading => Chinese ? "可出售 · 读取中" : "Checking items…";
        internal static string Omitted => Chinese ? "\n  ……另有 " : "\n  …and ";
        internal static string MoreTypes => Chinese ? " 种" : " more";
        internal static string Sellable => Chinese ? "可出售\n" : "Sellable\n";
        internal static string SellError => Chinese ? "可出售 · 读取失败" : "Could not check sellable items";
        internal static string StationLevel => Chinese ? "藏身处设施等级" : "Hideout station level";
        internal static string GoStation => Chinese ? "双击前往设施" : "Double-click to open station";
        internal static string Wait => Chinese ? "保持后等待 " : "Wait after meeting requirement: ";
        internal static string Seconds => Chinese ? " 秒" : " s";
        internal static string Hours => Chinese ? " 小时" : " h";
        internal static string Minutes => Chinese ? " 分钟" : " min";
        internal static string MinutesAnd => Chinese ? " 分 " : " min ";

        // ObjectivePreviewController.Text
        internal static string Hint => Chinese ? "提示" : "Tip";

        // QuestFailureFormatter
        internal static string FailTag => Chinese ? "<color=#E06A52>失败 · </color>" : "<color=#E06A52>Fail · </color>";
        internal static string MedicalFailure => Chinese ? "使用任一医疗/恢复类物品" : "Using any medical or recovery item";
        internal static string ItemFailure => Chinese ? "使用任一禁用物品" : "Using a prohibited item";
        internal static string ItemTypes => Chinese ? "（{0} 种）" : " (types: {0})";
        internal static string FailsAt => Chinese ? "，累计 {0} 次即失败" : " × {0} fails the quest";
        internal static string Fails => Chinese ? "即失败" : " fails the quest";
        internal static string SpecifiedTarget => Chinese ? "指定目标" : "required target";
        internal static string KillFailure => Chinese ? "• 击杀 {0} × {1} 即失败" : "• Fail if you kill {0} × {1}";
        internal static string ExitFailure => Chinese ? "• 以 {0} 结束战局即失败" : "• Fail on raid outcome: {0}";
        internal static string LeftRaid => Chinese ? "中途离开" : "Left raid";
        internal static string Missing => Chinese ? "行动中失踪" : "Missing in action";

        // QuestObjectiveResolver
        internal static string Unknown => Chinese ? "未知" : "Unknown";
        internal static string NotLoaded => Chinese ? "未载入" : "Not loaded";
        internal static string AnyStatus => Chinese ? "任意状态" : "Any status";
        internal static string Maintain => Chinese ? "保持要求：关联任务必须维持“进行中”；一旦完成或失败，本目标将不再符合。" : "Keep the linked quest in progress. Completing or failing it invalidates this objective.";
        internal static string Locked => Chinese ? "未解锁" : "Locked";
        internal static string Available => Chinese ? "可接取" : "Available";
        internal static string Started => Chinese ? "进行中" : "In progress";
        internal static string Completed => Chinese ? "已完成" : "Completed";
        internal static string Failed => Chinese ? "已失败" : "Failed";
        internal static string Restartable => Chinese ? "失败（可重试）" : "Failed (retry available)";
        internal static string MarkedFailed => Chinese ? "已标记失败" : "Marked as failed";
        internal static string Expired => Chinese ? "已过期" : "Expired";
        internal static string Pending => Chinese ? "等待解锁" : "Pending unlock";

        // StatusObjectiveFormatter
        internal static string Affected => Chinese ? "作用 · " : "Affected · ";
        internal static string StatusTime => Chinese ? "状态 " : "Status ";
        internal static string Hydration => Chinese ? "水分 " : "Hydration ";
        internal static string Energy => Chinese ? "能量 " : "Energy ";
        internal static string Lasting => Chinese ? "持续 " : "Duration ";
        internal static string Dehydration => Chinese ? "脱水" : "Dehydration";
        internal static string Poisoning => Chinese ? "中毒" : "Poisoning";
        internal static string Pain => Chinese ? "疼痛" : "Pain";
        internal static string Stimulant => Chinese ? "兴奋剂效果" : "Stimulant effect";
        internal static string Tremor => Chinese ? "震颤" : "Tremor";
        internal static string Effect => Chinese ? "效果" : " effect";
        internal static string Frostbite => Chinese ? "冻伤" : "Frostbite";
        internal static string Obdolbos => Chinese ? "奥博多博斯兴奋剂增益" : "Obdolbos effect";
        internal static string ObdolbosTwo => Chinese ? "Obdolbos 2 鸡尾酒兴奋剂效果" : "Obdolbos 2 effect";
        internal static string AnyPart => Chinese ? "任意部位" : "Any body part";

        // TooltipContent
        internal static string ForbiddenSuffix => Chinese ? " · 禁止" : " · Forbidden";
        internal static string RequiredSuffix => Chinese ? " · 必须" : " · Required";
        internal static string GroupCount => Chinese ? " {0} 组" : " × {0}";
        internal static string ChooseSuffix => Chinese ? " · 任选一件" : " · Any one";
        internal static string SetNumber => Chinese ? "{0}组合 {1}/{2}" : "{0} set {1}/{2}";
        internal static string Objective => Chinese ? "任务目标" : "Quest objective";

        // TooltipInteraction
        internal static string Meters => Chinese ? " 米" : " m";
        internal static string Within => Chinese ? "内" : " or less";
        internal static string Beyond => Chinese ? "外" : " or more";
        internal static string LessThan => Chinese ? "不足 " : "Under ";
        internal static string MoreThan => Chinese ? "超过 " : "Over ";
        internal static string Exactly => Chinese ? "正好 " : "Exactly ";
        internal static string NotEqual => Chinese ? "不等于 " : "Not ";

        // TooltipItemLink
        internal static string InspectHint => Chinese ? "\n<size=85%><color=#DCC583>双击查看详情</color></size>" : "\n<size=85%><color=#DCC583>Double-click to inspect</color></size>";

        // UnifiedObjectiveTooltip
        internal static string Combine => Chinese ? "任选 · 数量合计" : "Any combination";

        // ObjectivePreviewController.Progress
        internal static string StatusUnknown => Chinese ? "状态未知" : "Unknown status";
    }
}
