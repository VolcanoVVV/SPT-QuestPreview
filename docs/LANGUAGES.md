# Volcano-QuestPreview · 语言包 / Language packs

自 1.1.0 提供 JSON 语言包接口。无需修改 DLL，游戏文化代码决定加载文件。中文、英文内置。

1. 打开游戏根目录下的 `BepInEx/plugins/Volcano-QuestPreview/languages/`。复制 `en.template.json`，重命名为游戏实际使用的语言代码，例如 `fr.json`。可直接复制 `fr.example.json` 体验局部翻译。
2. 使用 UTF-8 编辑扁平 JSON。保留左侧键名，只翻译右侧内容。允许删除暂未翻译的键。示例和模板自身不会自动启用，更新时会被替换。
3. 切换到另一种游戏语言再切回，或重启客户端。游戏代码会转成小写，底线转为短横线。以 `fr_CA` 为例，先读 `fr.json` 再读 `fr-ca.json`。中文代码 ch、zh、chinese 使用中文内置文案，其他代码默认英文。语言包不会给游戏本身新增语言。
4. 模板共 483 个键，包括 390 条游戏内文案和 93 条 F12 文案。F12.Title 是插件分组标题，F12.Group.1 到 6 为类别，F12.ModEnabled.Name 与 F12.ModEnabled.Description 分别为选项名称和说明。F12.Choice 下的 16 个值用于五组下拉菜单。选图页任务汇总使用 `F12.Choice.RaidIconMode.*`，操作提示使用 `MapListControls` 和 `MapListControlsWithoutPin`。升级旧语言包时请同步更新 `F12.RaidObjectives.Description` 中的中键操作。翻译不会更改配置键、插件标识、物品本地化或玩家攻略。
5. 保留 {0}、{1}、{0:0.#} 等参数的数量和格式，可调换顺序。保留富文本标签及顺序、换行和连接词周围的空格。地图按钮请用短词。每个文件最多 512 KiB，每个值最多 2048 字符。空白或非字符串项跳过。参数或标签不匹配会回退至内置文案。文件损坏时跳过该文件，检查 BepInEx 日志。

## English

Copy `en.template.json` in `BepInEx/plugins/Volcano-QuestPreview/languages/` to a lowercase EFT locale filename. For a small example, copy `fr.example.json` to `fr.json`. Edit values only. Delete untranslated entries. Change the game language away and back, or restart. This interface follows existing game locales. It does not add a language to EFT.

The loader reads the base language then the regional override. For example, fr_CA uses fr.json followed by fr-ca.json. Chinese codes ch, chinese and zh use built-in Chinese. All others default to English. Each file is a flat UTF-8 JSON object up to 512 KiB. Non-string, blank and overlong values above 2048 characters are ignored.

Keep the number and exact formatting of placeholders such as {0:0.#}, even when reordering them. Preserve rich text tags in order, spaces and newlines. Invalid formats fall back to built-in text. Keep map labels short and use glyphs available in the game font. The template includes 390 UI keys, F12.Title, six groups, names and descriptions for 35 settings and 16 dropdown labels under F12.Choice. When updating a pack, translate `F12.Choice.RaidIconMode.*`, `MapListControls` and `MapListControlsWithoutPin`. Update `F12.RaidObjectives.Description` to mention middle-click pinning. Translation does not change config keys or translate custom guides.

```json
{
  "F12.Group.1": "1. Général",
  "F12.Choice.DisplayMode.Manual": "Manuel",
  "F12.ModEnabled.Name": "Activer le mod",
  "CycleTargets": "Voir les {0} lieux",
  "BackToQuest": "Retour"
}
```
