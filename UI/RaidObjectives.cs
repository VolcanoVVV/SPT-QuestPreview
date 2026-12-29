#if IL2CPP
using System;
using System.Collections.Generic;
using EFT;
using EFT.Quests;
using EFT.UI;
using EFT.UI.Matchmaker;
using ObjectsPreview.Addons;
using ObjectsPreview.Conditions;
using ObjectsPreview.Integrations;
using UnityEngine;
using Location = JsonType.LocationSettings.Location;

namespace ObjectsPreview.UI
{
    // One snapshot for the entire selection screen, shared by the icons and their tooltips.
    internal sealed class RaidObjectives
    {
        private sealed record Entry(bool Scav, string Title, List<string> Maps, Sprite Icon);
        private readonly List<Entry> _entries = new();
        private QuestBook _book;
        private Il2CppSystem.Action _unsubscribe;
        private bool _dirty = true;
        private int _revision;
        private string _culture;
        private int _metadataRevision;
        private bool _revealHidden;
        private int _questCount;
        private float _retryAt;

        internal void Reset()
        {
            _entries.Clear();
            _dirty = true;
            _book = null;
            var unsubscribe = _unsubscribe;
            _unsubscribe = null;
            try { unsubscribe?.Invoke(); }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("map quest unsubscribe", ex); }
        }

        internal static bool ShowIcon(RaidIconMode mode, bool matched) =>
            mode == RaidIconMode.Always || (mode == RaidIconMode.WithObjectives && matched);

        internal static bool Matches(string key, string id, string databaseId)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Equals("any", StringComparison.OrdinalIgnoreCase))
                return false;
            return string.Equals(key, databaseId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, id, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool ShowRole(bool scav, bool selectedOnly, ESideType side) =>
            !selectedOnly || side == ESideType.Random || scav == (side == ESideType.Savage);

        internal readonly record struct Target(string Id, string DatabaseId, string Name, ESideType Side, bool SelectedOnly)
        {
            internal bool Accepts(bool scav, List<string> maps)
            {
                if (!ShowRole(scav, SelectedOnly, Side)) return false;
                foreach (string key in maps)
                    if (Matches(key, Id, DatabaseId)) return true;
                return false;
            }
        }

        internal static Target Resolve(MatchMakerSelectionLocationScreen screen, Location source)
        {
            var map = screen.GetLocationByLevel(source) ?? source;
            map = screen.GetLocationByTime(map, screen._selectedDateTime) ?? map;
            return new Target(map.Id, map._Id, map.Name, screen._chosenSideType, Settings.SelectedRoleOnly);
        }

        internal bool HasObjectives(Target target)
        {
            foreach (var entry in _entries)
                if (target.Accepts(entry.Scav, entry.Maps)) return true;
            return false;
        }

        internal TooltipContent Build(Target target)
        {
            if (!Settings.Enabled || Settings.RaidIcons == RaidIconMode.Off) return null;
            try
            {
                string key = target.DatabaseId + " Name";
                string name = target.Id == "factory4_day" ? UiText.MapDay :
                    target.Id == "factory4_night" ? UiText.MapNight :
                    ObjectivePreviewController.SafeLocalize(key);
                if (string.IsNullOrEmpty(name) || name == key) name = target.Name ?? target.Id;
                var doc = new TooltipContent(UiText.MapSummary + " · " + name) { ListOnly = true };
                if (_book == null) doc.Add(0, TooltipGlyph.Warning, UiText.MapUnavailable);
                else AddRows(doc, target);
                if (ObjectiveCellInput.Expanded && Settings.Hints)
                    doc.Add(99, TooltipGlyph.None, Settings.PinEnabled ? UiText.MapListControls : UiText.MapListControlsWithoutPin);
                return doc;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.WarnOnce("raid objective summary", ex);
                return new TooltipContent(UiText.MapSummary) { ListOnly = true }
                    .Add(0, TooltipGlyph.Warning, UiText.MapUnavailable);
            }
        }

        private void AddRows(TooltipContent doc, Target target)
        {
            int pmc = 0, scav = 0;
            foreach (var entry in _entries)
            {
                if (!target.Accepts(entry.Scav, entry.Maps)) continue;
                doc.AddObjective(entry.Scav ? 3 : 1, entry.Title, entry.Icon);
                if (entry.Scav) scav++; else pmc++;
            }
            if (pmc > 0) doc.Add(0, TooltipGlyph.Map, "PMC · " + pmc);
            if (scav > 0) doc.Add(2, TooltipGlyph.Map, "Scav · " + scav);
            if (pmc + scav == 0) doc.Add(0, TooltipGlyph.Notes, UiText.MapEmpty);
        }

        private void Invalidate() => _dirty = true;

        // Called only while the selection screen is open. The native notification
        // just marks the data dirty so a burst of updates costs one rebuild.
        internal bool Refresh(float now)
        {
            var book = ItemUiContext.Instance?.QuestController?.Quests;
            if (_book != book)
            {
                Reset();
                _book = book;
                if (book != null)
                {
                    try { _unsubscribe = book.ItemsChanged?.Subscribe((Action)Invalidate); }
                    catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("map quest subscription", ex); }
                }
            }
            // Retain a slow fallback for clients without a usable change subscription.
            if (!_dirty && (book == null || ((_unsubscribe != null || now < _retryAt) &&
                _questCount == book.Count && _revision == QuestPreviewApi.Revision &&
                _metadataRevision == ServerMetadataProvider.Revision && _culture == LanguagePack.Culture &&
                _revealHidden == Settings.RevealHiddenObjectives))) return false;
            _entries.Clear();
            if (book == null) { _dirty = false; return true; }
            _dirty = false;
            _retryAt = now + 15f;
            _questCount = book.Count;
            _revision = QuestPreviewApi.Revision;
            _metadataRevision = ServerMetadataProvider.Revision;
            _culture = LanguagePack.Culture;
            _revealHidden = Settings.RevealHiddenObjectives;
            foreach (Quest quest in book)
            {
                // A modded quest can fail while reading its native collection, before
                // we even reach the per-condition guard. Keep other quests visible.
                try
                {
                    if (quest == null || quest.QuestStatus != EQuestStatus.Started || !quest.IsVisible) continue;
                    var groups = quest.Conditions;
                    if (groups == null || !groups.TryGetValue(EQuestStatus.AvailableForFinish,
                            out ConditionCollection conditions) || conditions == null) continue;
                    foreach (Condition condition in conditions)
                    {
                        try { Append(quest, condition); }
                        catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("map objective " + quest.Id, ex); }
                    }
                }
                catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("map quest data", ex); }
            }
            return true;
        }

        private void Append(Quest quest, Condition condition)
        {
            if (condition == null || !condition.FirstLevel || quest.IsConditionDone(condition)) return;
            if (condition.VisibilityConditions?.Length > 0 && !Settings.RevealHiddenObjectives &&
                !quest.CheckVisibilityStatus(condition)) return;
            ConditionProgressChecker progress = null;
            quest.ProgressCheckers?.TryGetValue(condition, out progress);
            if (progress != null && progress.IsCompleted()) return;
            var maps = new List<string>();
            var graph = ConditionGraphSnapshot.Build(condition);
            graph.AddMapInternalNames(maps, preserveVariants: true);
            if (maps.Count == 0) QuestPreviewApi.Resolve(quest.Id, condition.id.ToString(), maps);

            // Avoid building gunsmith presets, failure trees or tooltip text for other maps.
            if (maps.Count == 0)
            {
                bool spatial = graph.ContainsMapCondition() || graph.Contains<ConditionFindItem>() ||
                    graph.Contains<ConditionHit>() || graph.Contains<ConditionExitStatus>() ||
                    graph.Contains<ConditionUnderArtilleryFire>();
                if (!spatial)
                {
                    if (condition is not ConditionGlobalVariableValue ||
                        !StaticObjectiveLocationProvider.TryGetDialogueMap(condition.id.ToString(), out var dialogueMap)) return;
                    maps.Add(dialogueMap);
                }
                else
                {
                    if (StaticObjectiveLocationProvider.TryGetLocations(condition, out var locations))
                        foreach (var point in locations)
                            if (SpatialObjectiveResolver.IsSpecificMap(point.MapInternalName) &&
                                !maps.Contains(point.MapInternalName)) maps.Add(point.MapInternalName);
                    if (maps.Count == 0 && graph.Contains<ConditionExitStatus>() &&
                        ObjectiveClassifier.TryGetTransitRouteMaps(condition.FormattedDescription, out var departure, out _))
                        maps.AddRange(departure);
                    if (maps.Count == 0)
                    {
                        string location = quest.Template?.LocationId;
                        if (SpatialObjectiveResolver.IsSpecificMap(location)) maps.Add(location);
                        else ServerMetadataProvider.AddQuestMaps(quest.Id, maps);
                    }
                    if (maps.Count == 0)
                        ObjectiveClassifier.AddMapInternalNamesFromDescription(condition.FormattedDescription, maps);
                }
            }
            if (maps.Count == 0) return;
            string label = quest.Name;
            if (string.IsNullOrWhiteSpace(label)) label = UiText.Objective;
            string description = condition.FormattedDescription;
            if (!string.IsNullOrWhiteSpace(description)) label += "\n" + description;
            if (progress != null && condition.value > 1)
                label += $"  {progress.CurrentValue:0.##}/{condition.value:0.##}";
            Sprite sprite = null;
            try { sprite = EFTHardSettings.Instance?.StaticIcons?.GetQuestIcon(condition); }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("native objective icon", ex); }
            _entries.Add(new Entry(ObjectiveClassifier.RequiresScav(quest), label, maps, sprite));
        }
    }
}
#endif
