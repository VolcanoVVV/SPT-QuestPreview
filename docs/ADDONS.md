# QuestPreview addons · 扩展接口

## English

Reference `Volcano-QuestPreview.dll` in a client addon targeting SPT 5.0. Declare a BepInEx dependency on `com.volcano.questpreview`. Keep the registration handles and dispose them on unload. Register on the Unity main thread. Return null for unrelated objectives. Callbacks should read in-memory data only.

```csharp
using ObjectsPreview.Addons;

var maps = QuestPreviewApi.RegisterMapResolver((quest, objective) =>
    quest == myQuestId && objective == myObjectiveId ? new[] { "MyIsland" } : null);

var notes = QuestPreviewApi.RegisterObjectiveNote((quest, objective) =>
    quest == myQuestId && objective == myObjectiveId ? localizedHint : null);

// On unload
notes.Dispose();
maps.Dispose();
```

Use the runtime location Id or the database _Id. A native objective location takes priority over addons. Duplicate IDs and “any” are ignored. Register before the quest list is built. The map screen must use the native LocationButton. Notes are plain text up to 512 characters. They appear in expanded previews using the shared objective formatter when extra conditions are enabled. These callbacks cannot create quests, change progress or register coordinates.

Optional client adapters live in `Compatibility/Client`, map integration in `Compatibility/DynamicMaps`, settings integration in `Compatibility/ConfigurationManager`, and server adapters in `Compatibility/Server`.

---

## 中文

客户端扩展引用 `Volcano-QuestPreview.dll`，为 SPT 5.0 编译，声明对 `com.volcano.questpreview` 的 BepInEx 依赖。示例见上方。请在任务列表创建前从 Unity 主线程注册，保留返回值，卸载时调用 `Dispose()`。回调只查询内存，不要在悬停时读文件或发请求。遇到无关目标返回 null。

- `RegisterMapResolver` 接收任务和目标 ID，返回地图内部 Id 或数据库 _Id。原生目标中的地图优先。重复 ID 和 any 会忽略。自定义地图须复用原生 LocationButton。
- `RegisterObjectiveNote` 返回已本地化的纯文本，最多 512 字符。打开扩展条件详情后，使用通用目标描述的详细提示框会显示这段文字。
- 两个接口都不创建任务、不写进度、不注册地图坐标。额外的模组兼容代码统一放在 `Compatibility` 目录中。

## Verification · 验证范围

[Quest Tracker 1.8.0](https://github.com/DrakiaXYZ/SPT-QuestTracker/blob/1.8.0/Components/QuestClickComponent.cs) and [Task List Fixes 1.9.0](https://github.com/DrakiaXYZ/SPT-TaskListFixes/blob/1.9.0/TaskListFixesPlugin.cs) were checked against source. Live interaction testing is pending. 两个适配器均按对应版本源码核对，实际右键与排序交互仍需游戏内联测。

[RefExtraQuests 3.0.0 and Arena overrides](https://github.com/PraED-lab/RefExtraQuests/tree/9950953bf9b93bb94d72f3b0e8291b9d6da69e22) were checked offline. 196 条新增任务与 11 条合并后的竞技场任务共 293 个完成目标，另用 8 组模拟数据覆盖随机任务追加条件。验证包括条件注册、SPT 反序列化、服务端元数据和中英文布局。未运行第三方任务生成器或修改玩家存档。

Run against a merged quest dictionary, with the final argument set to the expected number of quests. 将合并好的任务字典交给以下命令，并按样本数量修改最后的数字。

```powershell
pwsh -NoProfile -File tools/audit_condition_templates.ps1 -MergedQuestPath $sample -StrictExtensions
pwsh -NoProfile -File tools/test_server_component.ps1 -GamePath $game -Configuration Release -AddonQuestPath $sample
dotnet run --project tools/TooltipRegression -c Release -- $sample --addon 207
```
