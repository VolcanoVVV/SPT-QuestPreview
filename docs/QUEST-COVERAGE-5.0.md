# SPT 5.0 任务与展示覆盖基线

本轮界面修改前，在本机 5.0 的数据库、IL2CPP 元数据、插件源码和最近一次已加载的服务端快照上核查。此表区分数据库出现、代码识别和界面专用展示。游戏内最终判定仍由 EFT 执行。

## 数据边界

|来源|记录|本轮基线|
|---|---:|---|
|quests.json|866|12 个任务类别，35 种条件，28 种直接计数器组合|
|repeatableQuests.templates|4|Elimination、Completion、Exploration、Pickup，6 种条件|
|repeatableQuests.fixedPools|7|固定池样本，1 种条件。未包含运行中生成的所有日常变化|
|mainQuests、questChains|10 章、30 组|索引，不能重复计为任务|
|archivedQuests|6|含旧式 _parent / _props，9 种条件，独立统计|
|achievements|108|11 种条件。Block、LeagueRank、SelectModifiers 仅见于此旁路。未挂接成就界面|
|本机模组|未取得额外任务集|服务端最近一次返回 866 条任务，0 个框架区域。没有发现独立任务导出。动态注入与未安装的框架要另验|

原版类别为 Completion 280、PickUp 185、Elimination 124、Exploration 93、Discover 53、Skill 42、Multi 31、WeaponAssembly 27、Merchant 22、Loyalty 7、Standing 1、Experience 1。同一种任务类别可以用不同的条件节点实现。例如武器组装类任务有 27 条，实际有 31 个 WeaponAssembly 完成节点。

## 条件路径与差距

|元素|涉及条件|现有路径与检查重点|
|---|---|---|
|结构|CounterCreator、CompleteCondition|计数器及依赖。单独保留失败、可见性和完成范围。不能把多个同类节点去重成一个条件|
|物品|FindItem、HandoverItem、CompletableItem、HasItem|物品列表及轮播，HasItem 在本机继承 FindItem。检查战局中找到、狗牌等级、耐久、编码及装备计入规则|
|放置|PlaceBeacon、LeaveItemAtLocation|物品主预览和地图入口可共存，检查放置秒数、区域和携带要求|
|导航|VisitPlace、LocationTrigger、SearchAndDestroy、Location、InZone|位置、区域、楼层和跨地图候选。点、近似圈、精确边界必须区分|
|行动|ExitName、ExitStatus、LaunchFlare|撤离、结果、信号弹可组合。显示定位信息时保留条件限制|
|战斗|Kills、Shots、Equipment|人物、部位、武器、配件、装备。现有分类器取首个命中条件。原版出现两组 Equipment 同时嵌套的组合|
|状态|HealthEffect、Time、UseItem|持续时间、身体部位、失败规则。UseItem 在本批原版数据中只作失败条件|
|进度|Skill、Level、PrestigeLevel、TraderStanding、TraderLoyalty、HideoutArea、GlobalVariableValue|技能、角色、商人、设施、变量。开始条件不一定有可悬停目标行|
|关联与交易|Quest、SellItemToTrader|前置任务、状态、等待时间、指定商人及物品候选|
|竞技场|ArenaGameMode、ArenaMatchPlace、ArenaPlayerInTeamPlace|模式与排名同时出现，保留各自比较关系|
|组枪|WeaponAssembly|现有预设、指定配件、种类和 11 个属性检查。需区分仓库实体、模拟推荐、任务判定，不能把装上配件等同于通过|
|预留|HealthBuff、UnderArtilleryFire|模板已注册，活动任务集无样本。炮击几何通过离线检查，真实条件待验证|

基线有 37 个模板。客户端元数据里有 65 个非抽象 Condition 派生类，含中间类、竞技场、成就等专用类型。没有模板的 28 个类型包括 TransitionLocation、Zone、ExamineItem、Experience、QuestTime、Statistic、LevelInGameMode、Health、AchievementUnlocked、Block、LeagueRank、SelectModifiers、Hit、Item、OneTarget、MultipleTargets 和 12 个竞技场类型。只提供通用条件摘要的类型应单独标记，不能计为完整支持。

## 界面约束

完成根 2530，完成计数器子节点 1029，开始根 888，自动开始根 19，失败根 232，失败计数器子节点 69，可见性节点 525。725 个完成计数器与 41 个失败计数器共 766 个。最大组合包含四个子节点。布局按内容安排，不能从任务类别直接推断显示元素数。

- 原文、限制、进度、依赖、失败和扩展条件分离。未识别节点保留可识别类型及原文，避免泄露隐藏目标。
- 地图点、区域、多地图、物品组、装备组、人物、身体图、属性检查和只读文字均可独立出现。新媒体无法渲染时保留原文与点击入口。
- 只在展开且需要地图定位时增加总览。缩小屏幕时优先主图和任务文本。暂停自动播放与固定位置互相独立于任务进度。
- 组枪不能通过修改玩家仓库试装。框架接入必须在提供方未安装和异常时都允许基本预览工作。

在项目根目录执行 `pwsh -NoProfile -File tools/audit_condition_templates.ps1` 可刷新 [完整清单](../artifacts/condition-audit.json)，含条件字段、各作用范围、全部组合及样本任务 ID。可用 `-MergedQuestPath` 注入合并任务导出，用 `-StrictExtensions` 把第三方缺失模板升级为检查失败。文件按来源独立统计，不能将补丁记录与原版数量相加。
