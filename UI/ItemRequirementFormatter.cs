using System.Collections.Generic;
using EFT.Quests;

namespace ObjectsPreview.UI
{
    internal static class ItemRequirementFormatter
    {
        // These are descriptions only. Inventory eligibility still comes from
        // the game's GetItemsForCondition, including its armor/resource handling.
        internal static string Build(ConditionItem condition, bool hasRecodableItem)
        {
            if (condition == null) return string.Empty;
            var lines = new List<string>();
            if ((condition.minDurability > 0 || condition.maxDurability > 0) &&
                (condition.minDurability != 0 || condition.maxDurability != 100))
            {
                lines.Add(string.Format(UiText.DurabilityRange,
                    condition.minDurability, condition.maxDurability));
            }
            if (condition.dogtagLevel > 0)
                lines.Add(UiText.Dogtag + condition.dogtagLevel);
#if IL2CPP
            if (condition.IncludeEquipment) lines.Add(UiText.IncludeEquipped);
#endif
            if (hasRecodableItem || condition.isEncoded)
                lines.Add(UiText.MustBe + (condition.isEncoded ? UiText.Encoded : UiText.NotEncoded));
            return lines.Count == 0 ? string.Empty : "\n" + string.Join("\n", lines.ToArray());
        }
    }
}
