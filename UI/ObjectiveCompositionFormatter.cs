using System;
using System.Collections.Generic;
using ObjectsPreview.Models;

namespace ObjectsPreview.UI
{
    /// <summary>
    /// Renders the condition tree as a compact, renderer-independent summary.
    /// Specialist tooltips still own their rich details; this layer guarantees
    /// that combinations, dependencies and future unknown condition types stay
    /// visible instead of being silently discarded by the primary classifier.
    /// </summary>
    internal static class ObjectiveCompositionFormatter
    {
        internal static string BuildPriorityBlock(ObjectivePreviewModel model)
        {
            if (model == null || model.Composition == null)
            {
                return string.Empty;
            }

            var lines = new List<string>();
            if (Settings.TooltipCombinationVisible || ObjectiveCellInput.Expanded)
                AddCombinationSummary(model.Composition, lines);
            AddUnhandledFailureSummary(model.Composition, lines);
            if (ObjectiveCellInput.Expanded && Settings.ExtraConditions)
            {
                AddConditionDetails(model.Composition.CompletionNodes, model.Description, lines, false);
                AddConditionDetails(model.Composition.FailureNodes, model.Description, lines, true);
            }

            if (model.Kind == ObjectivePreviewKind.Info &&
                model.Composition.Root != null &&
                model.Composition.Root.IsKnown &&
                !model.Composition.Root.IsStructural)
            {
                lines.Add(
                    UiText.ConditionType +
                    model.Composition.Root.DisplayName);
            }

            if (Settings.TooltipDependenciesVisible && model.Composition.HasVisibilityDependencies)
            {
                int dependencies = CountMeaningful(model.Composition.VisibilityNodes);
                lines.Add(string.Format(
                    UiText.PrerequisiteCount,
                    Math.Max(1, dependencies)));
            }

            if (model.Composition.Root != null &&
                model.Composition.Root.Condition != null &&
                RuntimeApi.Resets(model.Composition.Root.Condition))
            {
                lines.Add(UiText.OneRaidTag);
            }
            else if (model.Composition.CompletionNodes.Exists(node =>
                node != null && node.Condition != null && RuntimeApi.Resets(node.Condition)))
            {
                lines.Add(UiText.ResetTag);
            }

            if (model.Composition.HasUnknownConditions)
            {
                lines.Add(
                    UiText.ExtraTag + string.Join(UiText.ListSeparator, model.Composition.UnknownConditionTypes));
            }

            return string.Join("\n", lines.ToArray());
        }

        private static void AddConditionDetails(List<ObjectiveConditionNode> nodes, string original,
            List<string> lines, bool failure)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var node in nodes)
                if (node != null && !node.IsStructural)
                    counts[node.TypeName] = counts.TryGetValue(node.TypeName, out int n) ? n + 1 : 1;
            var indexes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var node in nodes)
            {
                if (node == null || node.IsStructural || node.Condition == null) continue;
                int total = counts[node.TypeName];
                if (total == 1 && node.IsKnown && (!failure || IsDetailedFailureType(node.TypeName))) continue;
                string description;
                try { description = node.Condition.FormattedDescription?.Trim(); }
                catch (Exception) { continue; }
                if (string.IsNullOrEmpty(description) || description == original || description == node.TypeName) continue;
                int index = indexes.TryGetValue(node.TypeName, out int i) ? i + 1 : 1;
                indexes[node.TypeName] = index;
                string label = (failure ? UiText.FailPrefix : "") + node.DisplayName +
                    (total > 1 ? " " + index + "/" + total : "");
                lines.Add("<color=" + (failure ? "#E06A52" : "#C9BE98") + ">" + label + "</color>  " + description);
            }
        }

        private static void AddCombinationSummary(
            ObjectiveConditionComposition composition,
            List<string> lines)
        {
            if (composition.Root == null || !composition.Root.IsStructural)
            {
                return;
            }

            var types = new List<string>();
            foreach (var node in composition.CompletionNodes)
                if (node != null && !node.IsStructural) types.Add(node.TypeName);
            if (types.Count < 2) return;
            lines.Add(UiText.Combination + DescribeTypes(types.ToArray()));
        }

        internal static string DescribeTypes(string[] types)
        {
            // Stable ordering and multiplicity are both significant. Keep unknown
            // elements in the same flow, including extra nodes from quest mods.
            var labels = new List<string>();
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string type in types)
            {
                if (string.IsNullOrWhiteSpace(type)) continue;
                string label = Conditions.ConditionTemplateRegistry.Label(type);
                if (!counts.TryGetValue(label, out int value)) labels.Add(label);
                counts[label] = value + 1;
            }
            return string.Join(" + ", labels.ConvertAll(label => counts[label] == 1 ?
                label : label + " ×" + counts[label]));
        }

        private static int CountMeaningful(List<ObjectiveConditionNode> nodes)
        {
            int count = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                ObjectiveConditionNode node = nodes[i];
                if (node != null && !node.IsStructural)
                {
                    count++;
                }
            }
            return count;
        }

        private static void AddUnhandledFailureSummary(
            ObjectiveConditionComposition composition,
            List<string> lines)
        {
            bool hasDetailedFailure = composition.FailureNodes.Exists(node =>
                node != null && IsDetailedFailureType(node.TypeName));
            var names = new List<string>();
            for (int i = 0; i < composition.FailureNodes.Count; i++)
            {
                ObjectiveConditionNode node = composition.FailureNodes[i];
                if (node == null || node.IsStructural || IsDetailedFailureType(node.TypeName))
                {
                    continue;
                }
                // Location/equipment/status nodes commonly qualify a Kills or
                // ExitStatus rule already rendered by QuestFailureFormatter.
                if (hasDetailedFailure &&
                    node.Role != ObjectiveConditionRole.Primary &&
                    node.Role != ObjectiveConditionRole.Progress &&
                    node.Role != ObjectiveConditionRole.Target &&
                    node.Role != ObjectiveConditionRole.Unknown)
                {
                    continue;
                }
                if (!names.Contains(node.DisplayName))
                {
                    names.Add(node.DisplayName);
                }
            }
            if (names.Count > 0)
            {
                lines.Add(
                    UiText.OtherFailures +
                    string.Join(" + ", names.ToArray()) +
                    UiText.CheckOriginal);
            }
        }

        private static bool IsDetailedFailureType(string typeName)
        {
            return string.Equals(typeName, "UseItem", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(typeName, "Kills", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(typeName, "ExitStatus", StringComparison.OrdinalIgnoreCase);
        }
    }
}
