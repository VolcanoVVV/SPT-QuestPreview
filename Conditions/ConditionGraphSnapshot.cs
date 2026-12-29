using System;
using System.Collections.Generic;
using EFT.Quests;
using ObjectsPreview.Integrations;

namespace ObjectsPreview.Conditions
{
    // A condition tree is immutable for the lifetime of a quest row. Build its
    // reachable nodes once, then let the independent preview builders query the
    // same graph without allocating a new visited set for every pass.
    internal sealed class ConditionGraphSnapshot
    {
        internal readonly List<Condition> Nodes = new List<Condition>();
        private readonly HashSet<Condition> _seen = new HashSet<Condition>();

        private ConditionGraphSnapshot(Condition root)
        {
            Visit(root);
        }

        internal static ConditionGraphSnapshot Build(Condition root)
        {
            return new ConditionGraphSnapshot(root);
        }

        internal T First<T>() where T : Condition
        {
            for (int i = 0; i < Nodes.Count; i++)
            {
                T match = Nodes[i] as T;
                if (match != null)
                    return match;
            }
            return null;
        }

        internal bool Contains<T>() where T : Condition
        {
            return First<T>() != null;
        }

        internal bool ContainsMapCondition()
        {
            for (int i = 0; i < Nodes.Count; i++)
            {
                Condition condition = Nodes[i];
                string name = condition.GetType().Name;
                if (name == "ConditionVisitPlace" ||
                    name == "ConditionLocationTrigger" ||
                    name == "ConditionSearchAndDestroy" ||
                    name == "ConditionLocation" ||
                    name == "ConditionInZone" ||
                    name == "ConditionTransitionLocation" ||
                    name == "ConditionExitName" ||
                    name == "ConditionLaunchFlare" ||
                    condition is ConditionZone)
                    return true;
            }
            return false;
        }

        internal void AddMapInternalNames(List<string> destination, bool preserveVariants = false)
        {
            if (destination == null)
                return;
            for (int i = 0; i < Nodes.Count; i++)
            {
                ConditionLocation location = Nodes[i] as ConditionLocation;
                var targets = location?.target;
#if IL2CPP
                if (Nodes[i] is ConditionTransitionLocation transit) targets = transit.MapNames;
#endif
                if (targets == null)
                    continue;
                for (int targetIndex = 0; targetIndex < targets.Length; targetIndex++)
                    AddUnique(preserveVariants ? targets[targetIndex] : MapNameCatalog.Canonicalize(targets[targetIndex]), destination);
            }
        }

        private void Visit(Condition condition)
        {
            if (condition == null || !_seen.Add(condition))
                return;
            Nodes.Add(condition);
            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator == null || creator.Conditions == null)
                return;
            foreach (Condition child in creator.Conditions)
                Visit(child);
        }

        private static void AddUnique(string value, List<string> values)
        {
            if (string.IsNullOrEmpty(value) ||
                string.Equals(value, "any", StringComparison.OrdinalIgnoreCase))
                return;
            for (int i = 0; i < values.Count; i++)
            {
                if (string.Equals(values[i], value, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            values.Add(value);
        }
    }
}
