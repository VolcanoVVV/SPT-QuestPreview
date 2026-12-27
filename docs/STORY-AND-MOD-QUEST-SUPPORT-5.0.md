# SPT 5.0 剧情与第三方任务适配调查

## 剧情界面

本机 5.0 的 mainQuests.json 索引有 10 章。quests.json 中 208 条模板带有 isStoryQuest 标记。完成条件含 826 个根节点、186 个计数器子节点，共 20 种条件名，均能在当前注册表中找到。这些数字包括内部进度与关联条件，不能当作可见行数或完整的界面适配率。

- 客户端 MainQuest 继承 Quest。MainQuestTaskListView.Show 接收 MainQuest 和 Condition 配对的列表。MainQuestTaskView.Show 接收 MainQuest、Condition 与 IChaptersViewController。控制器提供 QuestController、ItemController 和当前章节。
- MainQuestTaskView 包含 _conditionView，类型为 QuestObjectiveView，还包含独立的标题、说明、计数器、复选框和对话按钮。项目现有补丁挂在 QuestObjectiveView.Show 和 Close。仅凭生成的包装程序集无法断言剧情每行都会调用该方法。
- Batya 章节 68da36cf7cff54fc6109874a 直接关联 33 条不同子任务。Moreman 的手机模板 68d271fc17de6a40270d5657 出现在两个子任务的 FindItem 中，条件 ID 分别为 68dbcd695ac7893559edefe7 与 68cd72da971ca7fba504335a，后者另有父条件。缓存必须同时识别任务与条件，不能只按物品或本地化文字去重。
- 下方「相关物品」由 MainQuestLinkedItemView.Show 接收 QuestNoteLinkItemBase，另外带已读状态与悬停触发器。剧情物品链接未必代表当前需要上交的物品。不能把它们计入收集进度。

### 本轮接入

[剧情补丁](../Patches/StoryObjectivePatch.cs) 仅观察 Show 与 UpdateVisibility。[绑定组件](../UI/StoryObjectiveBinding.cs) 在下一次主线程调度时校验当前任务和条件，检查可见标题及已有预览。若内层原生任务行已经展示预览则跳过。否则在标题及同行控件右侧增加独立入口。物品格使用独立的剧情任务物品格尺寸，标题容器最小高度随格子高度增加，复选框居中。预览宿主忽略布局并保留原生文字宽度和边距。复用物品、枪匠、地图、行动、击杀和命中渲染器。行停用、复用及章节切换时释放旧绑定。打开地图后返回时尝试恢复章节。

不扫描尚未展示的章节分支。章节下方的相关物品保留原生已读及物品交互。离线检查验证了入口签名，布局、输入与返回路径见[实机验收清单](PLAYTEST-5.0.md)。使用 `pwsh -NoProfile -File tools/audit_story_preview.ps1` 重新生成只读调查结果。

### 对话和进度

- 826 个完成条件根节点中有 301 个 Quest 关联和 87 个 GlobalVariableValue。前者可能只是章节依赖，后者有 4 个明确设置了 showCounter，按原生进度显示。其余变量不直接展示内部数值。另有 4 个技能、5 个藏身处、5 个商人信誉与 1 个忠诚度根节点可使用进度预览。
- 已显示的剧情行若为上述关联或变量，标题含中、英或俄语的交谈用语，并且只匹配到一位商人，则显示该商人头像和访问提示。双击仅打开商人界面。以「和 Ragman 交谈」为例，交付现金的任务发布人及写入变量的对话均指向 Therapist，直接使用这两个字段会误导玩家。多人、未知商人和无法确定语义的内部状态留给原生界面。
- VisitAPI 的战局对话优先使用目标 ID 对应的地点。服务端同时支持原始 VisitPlace 计数器以及 DialogueFinishPatcher 在加载时替换的 GlobalVariableValue。后者必须与同包同商人的 finish 变量精确匹配，并且对话脚本要有对应任务门槛及写入动作。仅发送最终条件 ID，不把变量当作全局区域 ID。中心区「调查急促的脚步声」对应 (136.6, 24.38, −8.7)，立交桥「四处转转」对应 (491.51, 29.47, 149.18)。对话选项与隐藏分支不自动展开。

### 撤离点与角色

5.0 的 Daily_Savage 配置使用 Scav，普通黑商任务仍可能是 PMC。客户端按任务 PlayerSide 和模板 PlayerGroup 判断角色。Dynamic Maps 1.4 的静态 Extract 标记没有角色字段。[点位表](../Compatibility/DynamicMaps/ExtractionAccess.cs)按地图和世界 X/Z 匹配本机 118 个标记，容差 1 米。依据地图 base.json、场景出口与本地化名称核对。海关同名出口按位置区分，街区 E6 当前机会为零。合作点和共用点对双方保留。普通撤离轮播跳过无法识别的点，明确指定的自定义出口仍可按名称匹配。转移点另行处理。地图包或游戏版本更新后需要重新核对，预览不保证实际开放。

## 第三方任务

|接入形式|现有行为|验证边界|
|---|---|---|
|新增商人沿用原版任务行和原生 Condition|沿用当前分类、组合、库存及地图预览流程，无需按商人逐个登记|需要任务实际加载到对应界面，具体目标仍受字段与组合规则限制|
|新物品、新武器、新 Boss|读取已注册模板、预设、客户端名称和现有图片来源|缺少图标或立绘时可保留文字。分类 ID 不能当作物品实例。枪匠分析依赖原生参数及可用配件|
|新点位或区域|服务端从加载后的任务表收集目标 ID，支持公开 IZoneMetadataSource、WTT 可选服务、兼容的区域提供器和明确命名的区域文件|仅有区域 ID 不能推导位置，坐标、地图、楼层和 Dynamic Maps 图层都需可用|
|新的条件类型或自定义脚本|可识别的未知节点保留类型摘要，玩家可开启原文或添加自定义攻略|注册名称不能替代第三方的判定代码，无法保证库存、地图或进度专用预览|
|完全独立的任务 UI|能复用内容与呈现组件|需要为它的可见行、输入、对象池和关闭时机单独适配|

区域文件入口包括 quest_zones、custom_quest_zones、objects_preview_zones 的 JSON 或 JSONC。具体验证可先用 `tools/audit_condition_templates.ps1 -MergedQuestPath <合并任务文件>` 查条件，再用实际客户端验证挂接、物品和地图。当前离线检查覆盖了模拟扩展条件与外部区域提供器，未对具体第三方整包做游戏内认证。

## 本机样本 · VisitAPI / AstralDivide

只读检查 VisitAPI-Server/packs/AstralDivide 下的原始 quests 和 zones 文件。4 个任务文件合计 30 个不同任务 ID。开始、完成、失败和可见性节点中的 11 种条件名均已注册，包括 VisitPlace、PlaceBeacon、Kills、FindItem、GlobalVariableValue 等。此处统计的是原始包内容，不能推导出当前存档中已激活的任务。

- 14 条 VisitPlace 和 1 条 PlaceBeacon 中，8 条由区域 ID 直接匹配，包括 sora_customs_jammer 和 sora_shore_tower。每个区域按 locations 展开，中心区变体去重，size 用作边界尺寸，四元数转为水平角。
- 7 条共用 visitapi_new_trigger。仅当加载后的任务与触发条件、唯一战局对话区域、同包同商人的完成变量和对话写入动作都能关联时，才按目标 ID 输出点位。当前匹配中心区“调查急促的脚步声”和立交桥“四处转转”。其余 5 条保留无战局点位状态。
- [适配代码与诊断命令](../Compatibility/README.md)列出数据来源与限制。已核对本机包文件与模拟加载后的 SPT 模型序列化结果。具体存档中的任务激活、对话过程与实际导航仍需游戏内检查。

- [VisitAPI 道具适配](../Compatibility/Server/VisitApiLoot.cs)只关联同包 quests 中已加载的任务和 loot 中的根物品。AstralDivide 的干扰器获取目标 `4e121e34a7c6a853bd2ddf47` 指向海关 (565.722, 7.665, -78.815)，安装目标 `9a2455a4a514a24d68d21d95` 仍使用 `sora_customs_jammer` 区域。

## 剧情触发区

[服务端内嵌坐标](../ServerMod/ObjectsPreview.Server/StoryTriggers.json)来自本机 5.0 场景。按 quests.json 中 isStoryQuest 的完成条件匹配场景触发器标识，合成父级变换后记录盒中心、尺寸与水平角。只保留可核实的水平矩形，以本机海关实测边界对照坐标换算。版本更新后应重新校验。共 76 个标识、87 组地图和标识、125 个盒子。服务端只发布当前任务表中引用的剧情区域，显式区域提供器优先。局外预览和跳转按独立房间处理，各自保留楼层。未收录的区域继续使用已学习的数据和局内解析。

|目标|依据|地图|世界坐标 X, Y, Z|
|---|---|---|---|
|了解 TerraGroup 活动的更多消息|CompletableItem 689b50ec127673bbd40706d1|实验室|−158.096, 0.858, −376.678|
|进入 Skier 犯罪同伙的公寓|Witness_3_visit|塔科夫街区|100.677, 0.909, 132.464|
|找到与“世界之眼”有关的地方|taah_1_visit|灯塔|−301.909, 1.490, −317.958|

## 任务物品定位

[候选点索引](../ServerMod/ObjectsPreview.Server/QuestItemLocations.cs)读取本机 5.0 数据库各地图 looseLoot.json 前部的 spawnpointsForced。按文件大小和修改时间缓存，单地图读取上限 4 MiB。不加载普通随机物资表。若其他模组仅在运行时修改刷新点，局外数据可能有偏差。

储备站「多鱼之漏」的任务 ID 为 `60896b7bfa70fc097863b8f5`。三条 FindItem 各自与对应 HandoverItem 使用相同的物品模板。三个模板均带 QuestItem 标记。locations/rezervbase/looseLoot.json 的 spawnpointsForced 中各有一条概率为 1、无分组的记录。下表使用游戏世界坐标，Y 为高度。

|文件|模板 ID|X|Y|Z|
|---|---|---:|---:|---:|
|第一份|60915994c49cf53e4772cc38|-114.365|-13.708|27.359|
|第二份|60a3b6359c427533db36cf84|-114.181|-13.689|39.788|
|第三份|60a3b65c27adf161da7b6e14|-121.867|-14.314|38.656|

海岸线的机械硬盘 `66760b3deb51b08bd40c2b08` 是分组样本。13 条记录各含 13 个 GroupPositions，按三维坐标去重后共 13 个候选点。不能把重复条目数量当作刷新概率。

1. 服务端按最终任务模板中 FindItem、HasItem、HandoverItem 和 CompletableItem 的目标 ID 关联任务物品。除 QuestItem 外，剧情资料和剧情道具也可匹配。仅使用根物品，保留不同高度，过滤停用点。不会把安装动作、可见性条件或泛用物资当作拾取目标。
2. 客户端优先调用 Dynamic Maps 的 GetPositionsForCondition，并为道具目标尝试可选的 GetPositionsForQuestItems。没有局内结果时明确标注拾取候选点。点击地图入口可在候选点间切换。
3. 复用现有元数据的 zones 和 groups，类型为 quest-item，合成 ID 使用 @pickup/ 前缀，仅按目标 ID 索引。locationZoneIds 不包含这些合成 ID。
