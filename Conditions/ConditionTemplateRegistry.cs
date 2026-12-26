using System;
using System.Collections.Generic;
using EFT.Quests;
using ObjectsPreview.Models;

namespace ObjectsPreview.Conditions
{
    internal sealed class ConditionTemplateDescriptor
    {
        internal readonly string TypeName;
        private readonly Func<string> _displayName;
        internal string DisplayName => _displayName();
        internal readonly ObjectiveConditionRole Role;
        internal readonly int Priority;
        internal readonly bool IsStructural;

        internal ConditionTemplateDescriptor(
            string typeName,
            Func<string> displayName,
            ObjectiveConditionRole role,
            int priority,
            bool isStructural = false)
        {
            TypeName = typeName;
            _displayName = displayName;
            Role = role;
            Priority = priority;
            IsStructural = isStructural;
        }
    }

    /// <summary>
    /// Registry for every quest condition shape known to the current SPT data.
    /// A descriptor represents a reusable condition-level template rather than
    /// a whole tooltip prefab, allowing arbitrary CounterCreator combinations
    /// to share the same renderer components.
    /// </summary>
    internal static class ConditionTemplateRegistry
    {
        private static readonly Dictionary<string, ConditionTemplateDescriptor> Templates =
            new Dictionary<string, ConditionTemplateDescriptor>(StringComparer.OrdinalIgnoreCase);

        static ConditionTemplateRegistry()
        {
            Register("CounterCreator", () => UiText.Combined, ObjectiveConditionRole.Structural, 100, true);
            Register("CompleteCondition", () => UiText.Prerequisite, ObjectiveConditionRole.Dependency, 15, true);

            Register("Kills", () => UiText.Kill, ObjectiveConditionRole.Primary, 30);
            Register("Shots", () => UiText.HitParts, ObjectiveConditionRole.Primary, 30);
            Register("CompletableItem", () => UiText.CompleteItem, ObjectiveConditionRole.Primary, 30);
            Register("HasItem", () => UiText.Possess, ObjectiveConditionRole.Primary, 30);
            Register("LocationTrigger", () => UiText.LocationTrigger, ObjectiveConditionRole.Location, 51);
            Register("SearchAndDestroy", () => UiText.Destroy, ObjectiveConditionRole.Primary, 30);
            Register("ExamineItem", () => UiText.Examine, ObjectiveConditionRole.Primary, 30);
            Register("TransitionLocation", () => UiText.Transition, ObjectiveConditionRole.Location, 50);
            Register("Zone", () => UiText.QuestArea, ObjectiveConditionRole.Location, 51);
            Register("FindItem", () => UiText.FindItem, ObjectiveConditionRole.Primary, 30);
            Register("HandoverItem", () => UiText.Handover, ObjectiveConditionRole.Primary, 30);
            Register("WeaponAssembly", () => UiText.Assembly, ObjectiveConditionRole.Primary, 30);
            Register("SellItemToTrader", () => UiText.Sell, ObjectiveConditionRole.Primary, 30);
            Register("VisitPlace", () => UiText.Visit, ObjectiveConditionRole.Primary, 30);
            Register("LeaveItemAtLocation", () => UiText.Place, ObjectiveConditionRole.Primary, 30);
            Register("PlaceBeacon", () => UiText.Beacon, ObjectiveConditionRole.Primary, 30);
            Register("LaunchFlare", () => UiText.Flare, ObjectiveConditionRole.Primary, 30);
            Register("ExitName", () => UiText.RequiredExit, ObjectiveConditionRole.Primary, 32);
            Register("ExitStatus", () => UiText.ExitStatus, ObjectiveConditionRole.Primary, 32);
            Register("Quest", () => UiText.RelatedQuest, ObjectiveConditionRole.Progress, 35);
            Register("Skill", () => UiText.SkillLevel, ObjectiveConditionRole.Progress, 35);
            Register("Level", () => UiText.PlayerLevel, ObjectiveConditionRole.Progress, 35);
            Register("PrestigeLevel", () => UiText.Prestige, ObjectiveConditionRole.Progress, 35);
            Register("TraderLoyalty", () => UiText.Loyalty, ObjectiveConditionRole.Progress, 35);
            Register("TraderStanding", () => UiText.Standing, ObjectiveConditionRole.Progress, 35);
            Register("HideoutArea", () => UiText.Facility, ObjectiveConditionRole.Progress, 35);
            Register("GlobalVariableValue", () => UiText.SystemProgress, ObjectiveConditionRole.Progress, 35);
            Register("ArenaGameMode", () => UiText.ArenaMode, ObjectiveConditionRole.Primary, 35);
            Register("ArenaMatchPlace", () => UiText.ArenaPlace, ObjectiveConditionRole.Progress, 36);
            Register("ArenaPlayerInTeamPlace", () => UiText.ArenaTeamPlace, ObjectiveConditionRole.Progress, 36);
            Register("UnderArtilleryFire", () => UiText.Artillery, ObjectiveConditionRole.Status, 38);

            Register("Location", () => UiText.Map, ObjectiveConditionRole.Location, 50);
            Register("InZone", () => UiText.RestrictedArea, ObjectiveConditionRole.Location, 51);
            Register("Equipment", () => UiText.GearRestrictions, ObjectiveConditionRole.Equipment, 60);
            Register("HealthEffect", () => UiText.BodyStatus, ObjectiveConditionRole.Status, 65);
            Register("HealthBuff", () => UiText.Buff, ObjectiveConditionRole.Status, 65);
            Register("Time", () => UiText.Duration, ObjectiveConditionRole.Time, 66);
            Register("UseItem", () => UiText.Use, ObjectiveConditionRole.Target, 55);
        }

        internal static IEnumerable<ConditionTemplateDescriptor> All => Templates.Values;

        internal static string Label(string name) =>
            Templates.TryGetValue(Normalize(name), out var descriptor)
                ? descriptor.DisplayName : ExtensionName(Normalize(name));

        internal static bool TryGet(Condition condition, out ConditionTemplateDescriptor descriptor)
        {
            return Templates.TryGetValue(GetConditionTypeName(condition), out descriptor);
        }

        internal static bool IsKnownType(string typeName)
        {
            return !string.IsNullOrEmpty(typeName) && Templates.ContainsKey(Normalize(typeName));
        }

        internal static ObjectiveConditionComposition Build(Quest quest, Condition root)
        {
            var composition = new ObjectiveConditionComposition();
            var visited = new HashSet<(Condition, ObjectiveConditionScope)>();
            composition.Root = BuildNode(
                root,
                ObjectiveConditionScope.Completion,
                composition,
                visited);

            if (quest != null && quest.Template != null && quest.Template.Conditions != null &&
                quest.Template.Conditions.TryGetValue(
                    EQuestStatus.Fail,
                    out ConditionCollection failConditions) &&
                failConditions != null)
            {
                foreach (Condition condition in failConditions)
                {
                    BuildNode(
                        condition,
                        ObjectiveConditionScope.Failure,
                        composition,
                        visited);
                }
            }
            return composition;
        }

        internal static IEnumerable<Condition> DirectChildren(Condition condition)
        {
            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator == null || creator.Conditions == null)
            {
                yield break;
            }
            foreach (Condition child in creator.Conditions)
            {
                if (child != null)
                {
                    yield return child;
                }
            }
        }

        internal static string GetConditionTypeName(Condition condition)
        {
            return condition == null ? string.Empty : Normalize(condition.GetType().Name);
        }

        private static ObjectiveConditionNode BuildNode(
            Condition condition,
            ObjectiveConditionScope scope,
            ObjectiveConditionComposition composition,
            HashSet<(Condition, ObjectiveConditionScope)> visited)
        {
            if (condition == null || !visited.Add((condition, scope)))
            {
                return null;
            }

            string typeName = GetConditionTypeName(condition);
            bool known = Templates.TryGetValue(typeName, out ConditionTemplateDescriptor descriptor);
            var node = new ObjectiveConditionNode
            {
                Condition = condition,
                TypeName = typeName,
                DisplayName = known ? descriptor.DisplayName : ExtensionName(typeName),
                Role = known ? descriptor.Role : ObjectiveConditionRole.Unknown,
                Scope = scope,
                Priority = known ? descriptor.Priority : 90,
                IsKnown = known,
                IsStructural = known && descriptor.IsStructural
            };

            AddNode(composition, node);
            if (!known && scope != ObjectiveConditionScope.Visibility)
            {
                AddUnique(composition.UnknownConditionTypes, node.DisplayName);
            }

            foreach (Condition child in DirectChildren(condition))
            {
                ObjectiveConditionNode childNode = BuildNode(child, scope, composition, visited);
                if (childNode != null)
                {
                    node.Children.Add(childNode);
                }
            }

            if (scope == ObjectiveConditionScope.Completion &&
                condition.VisibilityConditions != null)
            {
                for (int i = 0; i < condition.VisibilityConditions.Length; i++)
                {
                    ObjectiveConditionNode dependency = BuildNode(
                        condition.VisibilityConditions[i],
                        ObjectiveConditionScope.Visibility,
                        composition,
                        visited);
                    if (dependency != null)
                    {
                        node.Children.Add(dependency);
                    }
                }
            }
            return node;
        }

        // Generic descriptions are deliberately distinct from specialized templates.
        internal static string ExtensionName(string name) => name switch
        {
            "TransitionLocation" => UiText.Transition, "Zone" => UiText.QuestArea, "ExamineItem" => UiText.Examine,
            "Experience" => UiText.Experience, "LevelInGameMode" => UiText.ModeLevel, "QuestTime" => UiText.QuestTime,
            "Statistic" => UiText.Statistic, "Health" => UiText.Health, "AchievementUnlocked" => UiText.Achievement,
            "Block" => UiText.Block, "LeagueRank" => UiText.League, "SelectModifiers" => UiText.Modifiers,
            "ArenaBattlePassProgressionLevel" => UiText.PassLevel, "ArenaBattlePassUnlockedItems" => UiText.PassItems,
            "ArenaDeathCount" => UiText.Deaths, "ArenaEnemyPreset" => UiText.EnemyPreset,
            "ArenaPlayerAction" => UiText.ArenaAction, "ArenaPlayerPreset" => UiText.PlayerPreset,
            "ArenaPreset" => UiText.ArenaPreset, "ArenaRankingMode" => UiText.Ranked,
            "ArenaRatingPointsCount" => UiText.Rating, "ArenaRoundCount" => UiText.Rounds,
            "ArenaRoundPlace" => UiText.RoundPlace, "ArenaRoundResult" => UiText.RoundResult,
            "Hit" => UiText.Hit, "Item" => UiText.ItemRestrictions, "OneTarget" => UiText.SingleTarget,
            "MultipleTargets" => UiText.MultipleTargets, _ => name
        };

        private static void AddNode(
            ObjectiveConditionComposition composition,
            ObjectiveConditionNode node)
        {
            switch (node.Scope)
            {
                case ObjectiveConditionScope.Visibility:
                    composition.VisibilityNodes.Add(node);
                    break;
                case ObjectiveConditionScope.Failure:
                    composition.FailureNodes.Add(node);
                    break;
                default:
                    composition.CompletionNodes.Add(node);
                    break;
            }
        }

        private static void Register(
            string typeName,
            Func<string> displayName,
            ObjectiveConditionRole role,
            int priority,
            bool structural = false)
        {
            Templates[typeName] = new ConditionTemplateDescriptor(
                typeName,
                displayName,
                role,
                priority,
                structural);
        }

        private static string Normalize(string typeName)
        {
            const string prefix = "Condition";
            return !string.IsNullOrEmpty(typeName) &&
                typeName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? typeName.Substring(prefix.Length)
                : typeName ?? string.Empty;
        }

        private static void AddUnique(List<string> values, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                value = UiText.UnknownCondition;
            }
            if (!values.Exists(existing => string.Equals(
                existing,
                value,
                StringComparison.OrdinalIgnoreCase)))
            {
                values.Add(value);
            }
        }
    }
}
