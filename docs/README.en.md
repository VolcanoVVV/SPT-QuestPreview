# Volcano-QuestPreview 1.2.0

For offline SPT 5.0 IL2CPP (EFT 48982). Preview items, combat rules, equipment, weapon builds, progress, story objectives and locations. See [what changed in 1.2.0](releases/1.2.0.md). Use the legacy branch for SPT 4.1.

## Install, update and roll back

1. Save and close the game and server. Use **Full** for both new installs and upgrades. **When upgrading, skip the blank `data/objective_guides.jsonc` template to keep your custom guides.** Back up both mod directories and your settings before updating. If upgrading from `Volcano-ObjectsPreview`, back up both mod folders, rename each to `Volcano-QuestPreview` and move `Volcano-ObjectsPreview.dll` and `Volcano-ObjectsPreview.Server.dll` out of the game before extracting Full. If both folder names already exist, merge your `data/objective_guides.jsonc` and custom languages into the new folder and move the old one outside the game. Keep your F12 configuration.
2. Merge BepInEx and SPT_Runtime into your SPT root. The client and server directories are `BepInEx/plugins/Volcano-QuestPreview` and `SPT_Runtime/user/mods/Volcano-QuestPreview`. Keep just one copy of each plugin DLL.
3. Start the server, then the client. Look for `Volcano-QuestPreview 1.2.0 loaded` in the BepInEx log. Open F12 for settings.
4. On first load, an absent `com.volcano.questpreview.cfg` in BepInEx/config is imported from `com.volcano.objectpreview.cfg` or the older `com.volcano.objects-preview.cfg`. Existing settings win. Back up edits to bundled data separately.
5. To uninstall, close both processes, save your guides, settings and custom language packs, then move both mod directories out of the game. To roll back, restore the matching client and server pair with your old settings. No profile edits are needed.

## Controls and compatibility

- On the location screen, hover over an icon to see unfinished objectives for that map. The list fits the title and objective text, wraps long lines and scrolls when expanded. Icons and lists update when you change your raid role or the time at Factory.
- In an expanded Gunsmith preview, missing required parts come first. A category or stat requirement does not imply a specific part.
- Quest Tracker keeps right-click tracking on quest rows. Task List Fixes controls sorting. See the [addon API and verification notes](ADDONS.md).

- Outside a raid, expand a tooltip and click an item's outlined star to add it to the Quests group in your wishlist. Click the gold star to remove it. Right-click an item to open its native menu.
- Story item thumbnails follow the game's completion checkmark. After a handover, the tooltip still shows the actual remaining stock.

- Hover over an objective, hold Shift to expand immediately or middle-click to pin. Scroll over text or images, use arrows to change pages and press Esc to close. Double-click an item to inspect it. Gunsmith previews are advisory. The game checks handover eligibility.
- Map navigation and location previews use Dynamic Maps. The raid selection summary works independently. Its 1.4.0 interfaces were checked offline. Without it, other previews remain available. Click a pin to focus. Use PgUp / PgDn in a pinned preview to change floors.
- Extraction previews filter known map pins by the required player role and keep co-op exits. Check availability in raid. Fence Scav operations show the required role separately from the kill target.
- Double-click a recognized trader portrait on a story conversation objective to open the trader screen. Story previews also support skills, trader requirements, hideout upgrades and visible progress counters. VisitAPI raid dialogue pins require a unique server-side match.
- Candidate locations do not guarantee a spawn. With Dynamic Maps enabled, preview a missing location in raid to request its boundary. Hover again after learning finishes. The earliest scan is about eight seconds after the player and map become available. Without the companion server, some story and modded objectives lose location data. Standard SPT conditions, including those used by VisitAPI quests, use the regular preview pipeline. Unknown conditions fall back to visible quest text when available.
- See [language packs](LANGUAGES.md) and [feedback](FEEDBACK.md). See the [map data](../Data/NOTICE.md) and [portrait](../Data/portraits/NOTICE.md) credits and the [code license](../LICENSE). Third-party assets have separate notices.

## F12 settings

Open F12 and expand **Volcano-QuestPreview**. The default filter shows 24 settings in five groups. Turn on **Show advanced** in Configuration Manager to see all 35 settings in six groups. Advanced settings are marked † below. The sixth group contains only advanced settings.

- **Tooltip display mode** offers Smart, Manual and Always detailed. Hold Shift to skip the wait. Middle-clicking to pin also expands the tooltip when pinning is enabled.
- **Map selection objectives** offers Only with objectives, Always and Off. Upgrading converts On to Only with objectives and preserves Off.
- **Automatic cycling** offers Both, Tooltips only, Quest rows only and Off. The arrow keys still change tooltip pages. Hiding control hints leaves the actions enabled.
- **Condition summary** offers Expanded only, Hidden and Always. The prerequisite count is independent. Neither choice changes quest checks or reveals hidden objective text.
- Existing settings keep their original file sections and keys. Upgrading converts the old expand toggle to Smart or Manual, the old tooltip cycling toggle to Both or Quest rows only, and the old condition summary toggle to Always or Expanded only. Each pair lists the old on value first. Scale values remain multipliers on disk.

| Group | Setting | Default | Description |
|---|---|---|---|
| 1. General | Enable mod | On | Show preview icons, tooltips and shortcuts beside quest objectives. Turn off to disable these features while keeping your settings. |
| 1. General | Show hidden objective details | Off | Reveal details of objectives that the game hides until later. Off by default to avoid spoilers. This does not unlock objectives or advance quests. |
| 1. General | Preview unexamined items | Off | Allow a double-click on an unexamined quest item to show its details. Off by default. Previewing an item does not mark it as examined or grant XP. |
| 2. Interaction | Item context menu | On | Right-click an item in an expanded tooltip outside raids. The game decides which actions are available. |
| 2. Interaction | Map selection objectives | Only with objectives | Show icons for matching unfinished objectives. Choose Always to include empty locations. Hover to view, middle-click to pin and middle-click again or press Esc to close. |
| 2. Interaction | Selected raid role only | On | Turn off to group PMC and Scav objectives separately. Factory follows the selected time. |
| 2. Interaction | Hover delay (s) | 0.2 | Wait before showing a tooltip (0–1.5 seconds, default 0.2). Set to 0 for immediate display or increase to avoid popups while moving through the list. |
| 2. Interaction | Tooltip display mode | Smart | Smart mode expands after a pause. Manual mode stays compact until Shift or pinning. Always detailed opens the full tooltip after the hover delay. |
| 2. Interaction | Auto-expand delay (s) | 1 | Smart mode only. Count from pointer entry (0.3–5 seconds, default 1). Expansion waits for the hover delay as well. Hold Shift to expand immediately. |
| 2. Interaction | Pin with middle click | On | Middle-click to pin and expand a tooltip. Middle-click again or press Esc to close. Move into the panel to scroll text, page through images or double-click an item for details. |
| 2. Interaction | Automatic cycling | Both | Cycle both areas, tooltips only, quest rows only or neither. Use the left and right arrows to browse tooltip pages even when cycling is off. |
| 2. Interaction | Cycle interval (s) † | 1.5 | Time between changes in quest rows and tooltips (0.75–10 seconds, default 1.5). Applies only where automatic cycling is enabled. |
| 2. Interaction | Double-click interval (s) † | 0.35 | Maximum time between left clicks on the same row or tooltip item (0.15–0.75 seconds, default 0.35). Reduce it to avoid accidental double-clicks. |
| 3. Tooltip content | Show objective text | Off | Include the game's objective text in tooltips to cross-check requirements. Hidden by default. Custom guides remain visible and can replace the original text. |
| 3. Tooltip content | Condition summary | Expanded only | Hide the summary, show it only in expanded tooltips or always show it. Individual requirements, gear rules and failure warnings remain visible. |
| 3. Tooltip content | Show prerequisite count | Off | Show how many prerequisite objectives are required. This does not reveal hidden objective text, unlock quests or change their visibility. |
| 3. Tooltip content | Gunsmith build analysis | On | Compare stash candidates and preview builds in detailed Gunsmith tooltips. See missing parts and unmet requirements. The game still decides whether a weapon can be handed over. |
| 3. Tooltip content | Show control hints | On | Show hints for paging, pinning, inspecting items and opening destinations. Hiding the hints keeps the controls available. |
| 3. Tooltip content | Compact distances † | Off | Use symbols such as ≤25m and ≥25m for hit and kill distances. The default uses words such as 25 m or less. Quest checks are unchanged. |
| 3. Tooltip content | Extra condition details † | On | Include in-game text for extra conditions in expanded tooltips. Useful for special requirements and modded quests. Recognized core requirements stay visible when off. |
| 4. Appearance | Tooltip scale | 100% | Scale the tooltip (75–150%, default 100%). It shrinks to fit the screen when needed. Quest row icons keep their size. |
| 4. Appearance | Trader quest item size | 46 | Set the item slot size for trader objectives (32–72, default 46). Increase for larger thumbnails. Story objectives have a separate size setting. |
| 4. Appearance | Story quest item size | 46 | Set the slot size after each story objective (32–72, default 46). Rows grow vertically to preserve title width. Trader quests are unaffected. |
| 4. Appearance | Progress icon size | 46 | Size trader portraits, skill icons and hideout station previews (30–72, default 46). Item slots use their own size settings. |
| 4. Appearance | Item icon scale † | 86% | Scale images inside item slots (40–125%, default 86%). Above 100% the image may extend beyond its border. The slot stays the same size. |
| 4. Appearance | Tooltip background opacity † | 98% | Set tooltip background opacity (50–100%, default 98%). Increase for better text contrast or decrease to see more of the game behind the panel. |
| 5. Dynamic Maps | Enable Dynamic Maps | On | Requires Dynamic Maps. Click a mapped objective to open the map, center the target and select its floor. Item previews and quest requirements remain available when disabled. |
| 5. Dynamic Maps | Learn quest areas in raid † | On demand | Preview an objective in raid to look up missing boundaries on the current map. Automatic checks all known IDs each raid. Off keeps previously learned and server locations. |
| 5. Dynamic Maps | Highlight destination | On | After a map jump, a pulsing yellow ring marks the selected objective, extract or area. Turn it off to keep navigation and area outlines without the glow. |
| 5. Dynamic Maps | Show area overview | On | Show an area overview beside the close-up in expanded map tooltips when space allows. Turn off to show only the close-up. |
| 5. Dynamic Maps | Map close-up zoom | 100% | Adjust the close-up in location tooltips (60–200%, default 100%). Increase for detail or decrease for more context. The full map zoom is unchanged. |
| 5. Dynamic Maps | Ground floor opacity † | 50% | Set the ground floor opacity behind other floors in thumbnails (0–100%, default 50%). The first basement uses half this value. Set to 0 to hide the reference layer. |
| 6. Advanced and diagnostics | Item icon cache limit † | 256 | Limit cached item icons (64–1024, default 256). Increase to reduce reloading or decrease to save memory. This does not limit the number of items shown in a quest. |
| 6. Advanced and diagnostics | Performance logging † | Off | Search `BepInEx/LogOutput.log` for `[perf]`. Each 10-second window reports frame intervals, plugin update times and queue counts. Area scans have separate timing entries. |
| 6. Advanced and diagnostics | Verbose logging † | Off | Write condition classification, UI binding and map navigation details to the BepInEx log. Enable to reproduce a problem, then turn it off to reduce log volume. |
