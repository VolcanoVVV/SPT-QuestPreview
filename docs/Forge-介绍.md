**Volcano-QuestPreview 1.2.0** · SPT 5.0.x · EFT 48982

**Which items count? Where do I go? What gear do I need?**

Hover over the icons beside a quest objective to see what to bring, where to look and which conditions you need to meet.

---

**哪些物品能交？目标在哪儿？装备有什么限制？**

把鼠标移到任务目标旁的图标上，出发前就能看清要带什么、去哪儿找、怎样才算完成。

## QuestPreview {.tabset}

### Features · 功能

**Map selection** — Hover over the icon beside a location to see unfinished objectives for your selected role. Factory's day and night objectives are listed separately. Only locations with matching objectives show an icon by default.

**Items** — Check thumbnails, quantities and Found in Raid requirements. Double-click to inspect an item. Outside raids, expand the preview to manage your wishlist or open the item's menu.

**Combat** — Check your target, gear restrictions and firing distance. The body diagram highlights the required hit zones. For example, a Fence task can ask you to **play as a Scav** and **kill PMCs**. The preview shows your role and your target separately.

**Gunsmith** — Compare a weapon in your stash with a suggested build. Expand the preview to see which parts are missing and which stats fall short. The game makes the final handover check.

**Story** — Double-click a recognized trader's portrait to open their screen. Completed item objectives keep their checkmark after handover.

**Locations** — Check known pickup spots, planting zones and extracts. The preview filters extracts by your required role and keeps co-op exits visible.

---

**选图页任务汇总**　悬停地图旁的图标，查看当前出战身份的未完成目标。工厂会区分白天和夜间。默认仅在地图有匹配目标时显示图标。

**物品收集**　查看物品缩略图、所需数量和「战局中发现」要求。双击物品可查看详情，局外展开预览后还能管理愿望单或打开物品菜单。

**战斗条件**　查看击杀对象、装备限制和射击距离，人体图会高亮要求命中的部位。比如黑商要求你**扮演 Scav** 去**击杀 PMC** 时，提示框会分开显示出战身份和击杀对象。

**枪匠配装**　对照仓库里的武器和推荐配装，展开预览就能看到还缺哪些配件、哪些参数没达标。最终能否上交由游戏判定。

**剧情目标**　双击识别出的商人头像即可打开商人界面。物品上交后，已完成目标的缩略图仍会显示勾选标记。

**任务地点**　查看已收录的拾取点、安放区域和撤离点。预览会按任务要求的出战身份筛选撤离点，并保留合作撤离点。

### Controls · 操作

| Input | Action |
| --- | --- |
| Hover over an icon | Show a summary, then expand it |
| Hold Shift | Show details immediately |
| Middle-click | Pin or unpin the tooltip |
| ← / → | Switch preview pages |
| Double-click an item | Inspect it |
| Click an item's star | Add it to or remove it from your wishlist in an expanded preview outside raids |
| Right-click an item | Open the game menu in an expanded preview outside raids |
| Click a green pin | Jump to the objective on the map (requires a compatible version of Dynamic Maps) |
| PgUp / PgDn | Switch floors in a pinned map preview |
| Esc | Close the pinned tooltip |

**Tip** — Pin a long tooltip, then move the cursor inside it to scroll. Open **F12 → Volcano-QuestPreview** to adjust the hover delay, thumbnail size and automatic cycling.

---

| 操作 | 效果 |
| --- | --- |
| 鼠标悬停在图标上 | 先显示摘要，稍后展开详情 |
| 按住 Shift | 立即展开详情 |
| 点击鼠标中键 | 固定或取消固定提示框 |
| ← / → | 切换预览页 |
| 双击物品 | 打开物品检视 |
| 点击物品右上角的星标 | 局外展开预览后，加入或移出愿望单 |
| 右键物品 | 局外展开预览后，打开原生物品菜单 |
| 点击绿色地图钉 | 在地图上定位任务目标（需安装兼容版本的动态地图） |
| PgUp / PgDn | 固定地图预览后切换楼层 |
| Esc | 关闭已固定的提示框 |

**小技巧**　提示太长时，按中键固定，再把鼠标移入提示框滚动阅读。打开 **F12 → 火山家的任务目标预览**，可调整悬停延迟、缩略图大小和自动轮播范围。

### Install · 安装

**[Download 1.2.0](https://github.com/VolcanoVVV/SPT-QuestPreview/releases/tag/1.2.0)**

Use **Full** for both new installs and upgrades. **When upgrading, skip the blank `data/objective_guides.jsonc` template to keep your custom guides.**

1. Close the game and server. Back up your custom guides and language packs.
2. If upgrading from `Volcano-ObjectsPreview`, rename both old mod folders to `Volcano-QuestPreview` and move the old DLLs out of the game directory. If both names already exist, merge your guides and language packs into the new folders first, then move the old folders out.
3. Extract the ZIP and merge `BepInEx` and `SPT_Runtime` into your SPT root. Check that each DLL appears only once at the paths below.
4. Start the server, then launch the game.

```text
BepInEx/plugins/Volcano-QuestPreview/Volcano-QuestPreview.dll
SPT_Runtime/user/mods/Volcano-QuestPreview/Volcano-QuestPreview.Server.dll
```

---

**[下载 1.2.0](https://github.com/VolcanoVVV/SPT-QuestPreview/releases/tag/1.2.0)**

首次安装和升级均使用 **Full 完整包**。**升级时请跳过已有的 `data/objective_guides.jsonc`，避免被空白模板覆盖。**

1. 关闭游戏和服务端，备份自定义攻略和语言包。
2. 从 `Volcano-ObjectsPreview` 升级时，将两端旧模组目录分别改名为 `Volcano-QuestPreview`，把旧版 DLL 移出游戏目录。若新旧目录同时存在，先把攻略和语言包合并到新目录，再将旧目录移出游戏。
3. 解压后，将 `BepInEx` 和 `SPT_Runtime` 合并到游戏根目录。核对下方路径，确保两端的 DLL 各只有一份。
4. 先启动服务端，再进入游戏。

```text
BepInEx/plugins/Volcano-QuestPreview/Volcano-QuestPreview.dll
SPT_Runtime/user/mods/Volcano-QuestPreview/Volcano-QuestPreview.Server.dll
```

### Compatibility & Recommendations · 兼容性 / 推荐

**For map previews and navigation**

[**Dynamic Maps**](https://forge.sp-tarkov.com/mod/1431/dynamic-maps) adds map previews, floor switching and navigation to known objectives. Choose a release that matches your SPT build. Item, combat and Gunsmith previews work without it.

**For custom quest packs**

Install these frameworks only if your quest pack requires them. Packs that use the game's standard quest rows and conditions generally work out of the box.

- [**VisitAPI Framework**](https://forge.sp-tarkov.com/mod/2788/visitapi-framework) — QuestPreview can match supported objectives to zones and quest items. A dialogue gets a pin only when the server can identify a single in-raid location.
- [**WTT – CommonLib**](https://forge.sp-tarkov.com/mod/2310/wtt-commonlib) — QuestPreview can read custom quest zones shared by the framework. Coverage depends on the data supplied by each pack.

**Task list mods** — Optional adapters handle right-clicks with Quest Tracker and sorting with Task List Fixes. See [compatibility checks and addon support](https://github.com/VolcanoVVV/SPT-QuestPreview/blob/1.2.0/docs/ADDONS.md) for tested versions and limits.

**Game versions** — Use **1.2.0** for SPT 5.0.x or [**1.0.0**](https://github.com/VolcanoVVV/SPT-QuestPreview/releases/tag/1.0.0) for SPT 4.1. Fika compatibility is unverified.

---

**想在地图上查看任务目标？**

推荐安装[**动态地图**](https://forge.sp-tarkov.com/mod/1431/dynamic-maps)，可预览地图、切换楼层并跳转到已知目标。请选用与当前游戏服务端版本匹配的模组版本。只看物品、战斗条件和枪匠配装时，无需安装。

**使用自定义任务包？**

沿用游戏原生任务界面和判定条件的任务通常可以直接预览。以下框架按任务包要求安装即可。

- [**VisitAPI 框架**](https://forge.sp-tarkov.com/mod/2788/visitapi-framework)　可识别部分任务区域和任务物品。对话目标只有在服务端能确认唯一的战局内地点时，才会显示地图钉。
- [**WTT 公共库**](https://forge.sp-tarkov.com/mod/2310/wtt-commonlib)　可读取框架提供的自定义任务区域，具体能显示哪些地点取决于任务包提供的数据。

**任务列表模组**　为 Quest Tracker 的右键追踪和 Task List Fixes 的任务排序提供可选适配。版本和验证范围见[兼容说明与扩展接口](https://github.com/VolcanoVVV/SPT-QuestPreview/blob/1.2.0/docs/ADDONS.md)。

**版本兼容**　SPT 5.0.x 请使用 **1.2.0**，SPT 4.1 请使用 [**1.0.0**](https://github.com/VolcanoVVV/SPT-QuestPreview/releases/tag/1.0.0)。尚未验证 Fika 联机兼容性。

### FAQ · 常见问题

**Why do some objectives have no pin?**

Some objectives have no fixed location. If the quest data points to several possible places and the correct one is unclear, QuestPreview skips the pin to avoid sending you to the wrong spot.

**Is the item guaranteed to spawn there?**

A pickup marker shows a possible spawn. Extract availability also varies by raid. Check your in-raid extract list before heading out.

**Does this change quest progress?**

QuestPreview reads quest and inventory data to show hints. It never completes objectives, hands in items or changes rewards.

[Custom guides](https://github.com/VolcanoVVV/SPT-QuestPreview/blob/1.2.0/Data/CUSTOM_CONTENT_GUIDE.md) · [Language packs](https://github.com/VolcanoVVV/SPT-QuestPreview/blob/1.2.0/docs/LANGUAGES.md) · [Report an issue](https://github.com/VolcanoVVV/SPT-QuestPreview/issues)

---

**为什么有些目标没有地图钉？**

有些任务没有固定地点。如果任务数据指向多个位置，又无法判断哪个才是目标，预览会省略地图钉，以免指错路。

**到了标记位置，就一定能找到物品吗？**

拾取标记表示可能的刷新位置，物品不一定每局都出现。撤离点是否开放也要看当局的撤离列表。

**会修改任务进度吗？**

模组读取任务和库存信息来显示提示，不会自动完成目标、上交物品或修改奖励。

[自定义攻略](https://github.com/VolcanoVVV/SPT-QuestPreview/blob/1.2.0/Data/CUSTOM_CONTENT_GUIDE.md) · [语言包](https://github.com/VolcanoVVV/SPT-QuestPreview/blob/1.2.0/docs/LANGUAGES.md) · [反馈问题](https://github.com/VolcanoVVV/SPT-QuestPreview/issues)

{.endtabset}
