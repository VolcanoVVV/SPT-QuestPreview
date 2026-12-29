# 5.0 兼容代码

原生任务按游戏加载的条件处理。新增商人只要使用原生任务行和原生条件即可走同一套逻辑，无需登记商人 ID。客户端负责展示，任务判定仍由游戏执行。特殊字段、外部接口和第三方格式的转换放在本目录。保持可选依赖，缺少接口或坐标时保留原生操作。

|入口|职责|
|---|---|
|[客户端扩展](Client/QuestPreviewApi.cs)|允许其他模组补充目标地图和攻略短句，见[接口和使用示例](../docs/ADDONS.md)|
|[任务界面](Client/TaskUiAdapters.cs)|检测到 Quest Tracker 或 Task List Fixes 后，分别处理预览右键与任务列表排序|
|[Configuration Manager](ConfigurationManager/ConfigMenu.cs)|通过设置标签提供中英文标题、分组、名称和说明，保留配置键。游戏语言变更时刷新已打开的 F12 菜单|
|[DynamicMaps](DynamicMaps/)|版本接口、定位、预览图层、范围边界、持续定位光圈和返回。版本差异先查 DynamicMapsVersionAdapter 与 DynamicMapsApi|
|[ZoneMetadataSources](Server/ZoneMetadataSources.cs)|公开 IZoneMetadataSource 与 ZoneMetadataSourceRegistry，按接口、约定方法及结构化 JSON 发现区域。已有来源优先|
|[WTT](Server/Wtt.cs)|探测可选的 WTT 自定义区域服务|
|[VisitAPI](Server/VisitApi.cs)|只读 VisitAPI-Server/packs 下的 zones、finish 和 dialogue。[任务物品](Server/VisitApiLoot.cs)按同包 quests 和 loot 关联。使用加载后的任务目标筛选，跳过藏身处和不确定的事件|
|[原生条件](../Conditions/ObjectiveClassifier.cs)|分类、单一嵌套物品目标和复合条件处理。独立条件保留各自语义，避免把多条要求合成可任选物品|

普通区域可以按 [JSON 示例](../docs/PLAYTEST-5.0.md) 供给。框架也可实现 IZoneMetadataSource，启动时传给 ZoneMetadataSourceRegistry.Register。ZoneSourceRecord 的 Position 使用游戏世界坐标，Y 是高度。Rotation.Y 以度为单位。按地图与区域 ID 去重。ObjectiveIds 可在需要时显式限制条件关联，事件专用区域应使用独立 ID。未知条件显示摘要，自定义任务系统和完全独立的界面需要单独适配。

## 离线排查

在项目根目录运行，VisitAPI 校验使用本地 Release 程序集。审计只读取任务包数据，报告写入 artifacts。原始包可能与服务端加载后的任务不同。

```powershell
dotnet build ObjectsPreview.sln -c Release -p:DeployToGame=false
pwsh -NoProfile -File tools/audit_condition_templates.ps1 -StrictExtensions
pwsh -NoProfile -File Compatibility/Server/Audit-VisitApi.ps1
```

- condition-audit.json 按来源列出缺失类型、原版样本未见字段和新条件组合。未见字段只用于排查。可传 -MergedQuestPath 检查合并后的任务文件。
- visitapi-audit.json 按任务和条件列出 direct、event、noSpatialMatch。最后一类也包含非空间事件，不能单凭此项认定任务有误。
- 地图无法定位时先核对报告中的地图与目标，再核对服务端元数据的 sources、zones、objectiveIds 和客户端地图定义。不要把通用事件 ID 当作公共坐标。
