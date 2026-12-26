using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using ObjectsPreview.Models;

namespace ObjectsPreview.UI
{
    internal static class StatusObjectiveFormatter
    {
        private static readonly Dictionary<string, string> StimulatorBuffNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal static void Append(StatusObjectivePreview status, TooltipContent doc)
        {
            if (status == null) return;
            foreach (var r in status.Effects)
            {
                if (r == null) continue;
                foreach (var id in r.Effects)
                    if (!string.IsNullOrEmpty(id))
                        doc.Add(40, TooltipGlyph.Health, LocalizeEffect(id), true, id);
                if (r.BodyParts.Count > 0)
                    doc.Add(40, TooltipGlyph.Body, UiText.Affected + JoinLocalized(r.BodyParts, LocalizeBodyPart), true);
                if (IsMeaningful(r.TimeCompareMethod, r.TimeSeconds))
                    doc.Add(40, TooltipGlyph.Clock, UiText.StatusTime + CompareSymbol(r.TimeCompareMethod) + FormatSeconds(r.TimeSeconds), true);
                if (IsMeaningful(r.HydrationCompareMethod, r.HydrationValue))
                    doc.Add(40, TooltipGlyph.Health, UiText.Hydration + CompareSymbol(r.HydrationCompareMethod) + r.HydrationValue, true);
                if (IsMeaningful(r.EnergyCompareMethod, r.EnergyValue))
                    doc.Add(40, TooltipGlyph.Health, UiText.Energy + CompareSymbol(r.EnergyCompareMethod) + r.EnergyValue, true);
            }
            foreach (var id in status.BuffIds)
                if (!string.IsNullOrEmpty(id))
                    doc.Add(41, TooltipGlyph.Buff, LocalizeBuff(id), true, id);
            foreach (var time in status.Times)
                if (time != null)
                    doc.Add(42, TooltipGlyph.Clock, FormatTimeRequirement(time.CompareMethod, time.Seconds), true);
        }

        internal static string CompareSymbol(string method)
        {
            switch (method)
            {
                case "Less":
                case "<":
                    return "< ";
                case "LessOrEqual":
                case "<=":
                    return "≤ ";
                case "More":
                case ">":
                    return "> ";
                case "MoreOrEqual":
                case ">=":
                    return "≥ ";
                case "Equal":
                case "=":
                case "==":
                    return "= ";
                case "NotEqual":
                case "!=":
                    return "≠ ";
                default:
                    return "≥ ";
            }
        }

        private static bool IsMeaningful(string method, int value)
        {
            if (value != 0)
            {
                return true;
            }

            return method == "Less" ||
                method == "LessOrEqual" ||
                method == "<" ||
                method == "<=" ||
                method == "Equal" ||
                method == "=" ||
                method == "==";
        }

        internal static string FormatTimeRequirement(string method, double seconds)
        {
            return UiText.Lasting + CompareSymbol(method) + FormatSeconds(seconds);
        }

        private static string FormatSeconds(double seconds)
        {
            if (seconds >= 60d && Math.Abs(seconds % 60d) < 0.001d)
            {
                return (seconds / 60d).ToString("0.#") + UiText.Minutes;
            }
            return seconds.ToString("0.#") + UiText.Seconds;
        }

        private static string JoinLocalized(
            IList<string> values,
            Func<string, string> localize)
        {
            var names = new List<string>();
            for (int i = 0; i < values.Count; i++)
            {
                string name = localize(values[i]);
                if (!string.IsNullOrEmpty(name) && !names.Contains(name))
                {
                    names.Add(name);
                }
            }
            return string.Join(" / ", names.ToArray());
        }

        internal static string LocalizeEffect(string effect)
        {
            switch (effect)
            {
                case "Dehydration":
                    return UiText.Dehydration;
                case "Intoxication":
                    return UiText.Poisoning;
                case "Pain":
                    return UiText.Pain;
                case "Stimulator":
                    return UiText.Stimulant;
                case "Tremor":
                    return UiText.Tremor;
                default:
                    return effect;
            }
        }

        internal static string LocalizeBuff(string buff)
        {
            if (TryResolveStimulatorBuffName(buff, out string localizedName))
            {
                return localizedName + UiText.Effect;
            }

            switch (buff)
            {
                case "Buffs_Frostbite":
                    return UiText.Frostbite;
                case "Buffs_Obdolbos":
                    return UiText.Obdolbos;
                case "Buffs_Obdolbos2":
                    return UiText.ObdolbosTwo;
                default:
                    return buff;
            }
        }

        private static bool TryResolveStimulatorBuffName(
            string buff,
            out string localizedName)
        {
            localizedName = string.Empty;
            if (string.IsNullOrEmpty(buff))
            {
                return false;
            }
            if (StimulatorBuffNames.TryGetValue(buff, out localizedName))
            {
                return !string.IsNullOrEmpty(localizedName);
            }

            try
            {
                ItemFactory factory = Singleton<ItemFactory>.Instance;
                if (factory == null || factory.ItemTemplates == null)
                {
                    return false;
                }

                foreach (var entry in factory.ItemTemplates)
                {
                    MedsTemplate meds = entry.Value as MedsTemplate;
                    if (meds == null || string.IsNullOrEmpty(meds.StimulatorBuffs) ||
                        StimulatorBuffNames.ContainsKey(meds.StimulatorBuffs))
                    {
                        continue;
                    }

                    string name = meds.Name;
                    try
                    {
                        name = meds.Name.Localized(null);
                    }
                    catch
                    {
                    }
                    if (!string.IsNullOrEmpty(name))
                    {
                        StimulatorBuffNames[meds.StimulatorBuffs] = name;
                    }
                }
            }
            catch
            {
                return false;
            }

            return StimulatorBuffNames.TryGetValue(buff, out localizedName) &&
                !string.IsNullOrEmpty(localizedName);
        }

        internal static string LocalizeBodyPart(string bodyPart)
        {
            switch (bodyPart)
            {
                case "Head":
                    return UiText.Head;
                case "Chest":
                    return UiText.Chest;
                case "Stomach":
                    return UiText.Stomach;
                case "LeftArm":
                    return UiText.LeftArm;
                case "RightArm":
                    return UiText.RightArm;
                case "LeftLeg":
                    return UiText.LeftLeg;
                case "RightLeg":
                    return UiText.RightLeg;
                case "Common":
                    return UiText.AnyPart;
                default:
                    return bodyPart;
            }
        }
    }
}
