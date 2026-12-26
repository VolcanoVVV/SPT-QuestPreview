using System;
using System.Collections.Generic;
using System.Linq;
using ObjectsPreview.Models;

namespace ObjectsPreview.UI
{
    internal static class ArenaObjectiveFormatter
    {
        internal static string BuildModes(ArenaObjectivePreview preview)
        {
            if (preview == null || preview.GameModes.Count == 0)
            {
                return UiText.AnyMode;
            }

            return string.Join(
                " / ",
                preview.GameModes
                    .Select(LocalizeMode)
                    .Distinct()
                    .ToArray());
        }

        internal static IEnumerable<string> BuildPlacementLines(
            ArenaObjectivePreview preview)
        {
            if (preview == null)
            {
                yield break;
            }

            for (int i = 0; i < preview.Placements.Count; i++)
            {
                ArenaPlacementRequirement placement = preview.Placements[i];
                if (placement == null)
                {
                    continue;
                }
                string scope = placement.IsTeamPlacement ? UiText.TeamPlace : UiText.MatchPlace;
                yield return scope + UiText.Colon + DescribePlacement(placement);
            }
        }

        private static string DescribePlacement(ArenaPlacementRequirement placement)
        {
            int value = Math.Max(1, (int)Math.Round(placement.RequiredPlace));
            switch (placement.CompareMethod)
            {
                case "Less":
                    return UiText.Above + value + UiText.PlaceEnd;
                case "LessOrEqual":
                    return UiText.Rank + value + UiText.OrBetter;
                case "More":
                    return UiText.Below + value + UiText.PlaceEnd;
                case "MoreOrEqual":
                    return UiText.Rank + value + UiText.OrWorse;
                case "NotEqual":
                    return UiText.NotRank + value + UiText.PlaceEnd;
                default:
                    return value == 1 ? UiText.Victory : UiText.Rank + value + UiText.PlaceEnd;
            }
        }

        private static string LocalizeMode(string mode)
        {
            switch (mode)
            {
                case "TeamFight": return UiText.TeamFight;
                case "BlastGang": return UiText.BlastGang;
                case "CheckPoint": return UiText.CheckPoint;
                case "LastHero": return UiText.LastHero;
                default: return string.IsNullOrEmpty(mode) ? UiText.UnknownMode : mode;
            }
        }
    }
}
