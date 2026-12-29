using System;
using System.Collections.Generic;
using ObjectsPreview.Models;
using ObjectsPreview.Integrations;

namespace ObjectsPreview.UI
{
    internal static class ObjectiveModules
    {
        // All matches contribute. A new rule never needs to take ownership of a whole panel.
        private static readonly Action<ObjectivePreviewModel, TooltipContent>[] Providers =
        {
            Restrictions, Map, ActionRequirements, Status, Equipment, Combat, Source
        };

        internal static TooltipContent Compose(ObjectivePreviewModel model, TooltipContent content)
        {
            // VisibilityConditions also exist on already unlocked rows. Only the game's
            // active row can invoke this composer. Never expand dependency descriptions.
            if (model == null) return content;
            bool incomplete = model.Composition?.HasUnknownConditions == true;
            foreach (var provider in Providers)
            {
                try { provider(model, content); }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.WarnOnce("tooltip " + provider.Method.Name, ex);
                    incomplete = true;
                }
            }
            // Only the already visible objective's text is eligible, never a child
            // gated by visibility conditions or text replaced by an authored guide.
            if (incomplete && !Settings.OriginalText && !model.HiddenByVisibilityCondition &&
                !model.GuideReplacesDescription && content.Title != model.Description?.Trim())
                content.Add(90, TooltipGlyph.Notes, model.Description);
            return content;
        }

        private static void Restrictions(ObjectivePreviewModel m, TooltipContent doc)
        {
            doc.Add(0, TooltipGlyph.Warning, QuestFailureFormatter.Build(m.Failure, m.MapInternalNames));
            if (m.RequiresScav) doc.Add(1, TooltipGlyph.Warning, UiText.PlayAsScav);
            if (m.RaidDialogue) doc.Add(2, TooltipGlyph.Action, UiText.RaidDialogue);
            doc.Add(5, TooltipGlyph.Link, ObjectiveCompositionFormatter.BuildPriorityBlock(m));
            if (m.FoundInRaid) doc.Add(12, TooltipGlyph.Fir, UiText.Fir, true);
        }

        private static void Map(ObjectivePreviewModel m, TooltipContent doc)
        {
            if (m.MapInternalNames.Count == 0 || (!m.HasMapConstraint && m.Action == null &&
                m.Combat == null && m.Kind != ObjectivePreviewKind.Map && m.Kind != ObjectivePreviewKind.Special)) return;
            string maps = DynamicMapsBridge.BuildMapDisplayNames(m.MapInternalNames);
            if (!string.IsNullOrEmpty(maps))
                doc.Add(20, TooltipGlyph.Map, (m.LocationMapInferred ? UiText.Inferred : "") + maps, true);
            if (m.DescriptionMentionsUnstructuredArea)
                doc.Add(21, TooltipGlyph.Warning, UiText.MapOnly);
        }

        private static void ActionRequirements(ObjectivePreviewModel m, TooltipContent doc)
        {
            var a = m.Action;
            if (a == null) return;
            string verb = a.Kind switch
            {
                ObjectiveActionKind.PlaceBeacon => UiText.Beacon,
                ObjectiveActionKind.LeaveItemAtLocation => UiText.Place,
                ObjectiveActionKind.LaunchFlare => UiText.Flare,
                ObjectiveActionKind.Extraction => UiText.Extract,
                _ => null
            };
            if (!string.IsNullOrEmpty(a.ExitName))
                verb = UiText.ExtractPrefix + ObjectivePreviewController.SafeLocalize(a.ExitName);
            doc.Add(25, a.Kind == ObjectiveActionKind.Extraction ? TooltipGlyph.Exit : TooltipGlyph.Action, verb, true);
            if (a.DurationSeconds > 0)
                doc.Add(26, TooltipGlyph.Clock, string.Format(UiText.ActionTime, a.DurationSeconds), true);
            if (a.ExitStatuses.Count > 0)
                doc.Add(27, TooltipGlyph.Exit, UiText.Allowed + string.Join(" / ", a.ExitStatuses.ConvertAll(LocalizeExitStatus)));
        }

        private static string LocalizeExitStatus(string status)
        {
            switch (status)
            {
                case "Survived":
                    return UiText.Survived;
                case "Killed":
                    return UiText.Killed;
                case "Left":
                    return UiText.Left;
                case "Runner":
                    return UiText.RunThrough;
                case "MissingInAction":
                    return UiText.Mia;
                case "Transit":
                    return UiText.Transit;
                default:
                    return status;
            }
        }

        private static void Status(ObjectivePreviewModel m, TooltipContent doc) =>
            StatusObjectiveFormatter.Append(m.Status, doc);

        private static void Equipment(ObjectivePreviewModel m, TooltipContent doc)
        {
            if (m.AssemblyParts.Count > 0)
                doc.Group(UiText.SpecifiedMods, doc.MissingAssemblyParts == null ? m.AssemblyParts :
                    m.AssemblyParts.FindAll(id => !doc.MissingAssemblyParts.Contains(id)));
            if (m.Combat != null) return; // Combat also shows per-condition live inventory checks.
            for (int i = 0; i < m.Equipment.Count; i++)
            {
                var condition = m.Equipment[i];
                string label = m.Equipment.Count == 1 ? UiText.Gear : string.Format(UiText.GearPage, i+1, m.Equipment.Count);
                doc.EquipmentGroups(label, RuntimeApi.Groups(condition.equipmentInclusive), false);
                doc.EquipmentGroups(label, RuntimeApi.Groups(condition.equipmentExclusive), true);
            }
        }

        private static void Combat(ObjectivePreviewModel m, TooltipContent doc)
        {
            var c = m.Combat;
            if (c == null) return;
            if (c.BodyParts.Count > 0)
                doc.Add(30, TooltipGlyph.Body, string.Join(" / ", c.BodyParts.ConvertAll(BodyPartDiagramFactory.LocalizedName)), true);
            if (c.Distance > 0)
                doc.Add(31, TooltipGlyph.Range, TooltipInteraction.Range(c.DistanceCompareMethod, c.Distance, Settings.CompactRanges), true);
            if (c.WeaponCalibers.Count > 0)
                doc.Add(32, TooltipGlyph.Bullet, UiText.Caliber + string.Join(" / ", c.WeaponCalibers));
            if (c.UnderArtilleryFire) doc.Add(33, TooltipGlyph.Warning, UiText.InStrikeZone, true);
            if (c.WeaponCategoryIds.Count > 0)
                doc.Add(34, TooltipGlyph.Tool, UiText.WeaponClass + string.Join(" / ", c.WeaponCategoryIds.ConvertAll(Category)));
            if (c.InclusiveEnemyEquipmentGroups + c.ExclusiveEnemyEquipmentGroups > 0)
                doc.Add(35, TooltipGlyph.Armor, string.Format(UiText.EnemyGear, c.InclusiveEnemyEquipmentGroups, c.ExclusiveEnemyEquipmentGroups));
            if (c.EnemyHealthEffectCount > 0)
                doc.Add(36, TooltipGlyph.Health, string.Format(UiText.EnemyStatus, c.EnemyHealthEffectCount));
            if (c.ResetOnSessionEnd && m.Composition?.Root?.Condition == null)
                doc.Add(6, TooltipGlyph.Warning, UiText.OneRaid);
        }

        private static string Category(string id)
        {
            string key = id + " Name";
            string name = ObjectivePreviewController.SafeLocalize(key);
            return name == key ? id : name;
        }

        private static void Source(ObjectivePreviewModel m, TooltipContent doc)
        {
            if (Settings.OriginalText && !m.GuideReplacesDescription && doc.Title != m.Description?.Trim())
                doc.Add(90, TooltipGlyph.Notes, m.Description);
            doc.Add(91, TooltipGlyph.Notes, m.Guide);
#if IL2CPP
            if (ObjectiveCellInput.Expanded && Settings.ExtraConditions)
                foreach (string note in Addons.QuestPreviewApi.Notes(m.QuestId, m.ConditionId))
                    doc.Add(92, TooltipGlyph.Notes, note);
#endif
            if (ObjectiveCellInput.Expanded && Settings.Hints)
                doc.Add(99, TooltipGlyph.None, Settings.PinEnabled ? UiText.Controls : UiText.ControlsWithoutPin);
        }
    }
}
