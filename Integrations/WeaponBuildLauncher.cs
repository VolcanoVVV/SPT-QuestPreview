using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Screens;
using HarmonyLib;
using ObjectsPreview.Models;
using ObjectsPreview.UI;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static class WeaponBuildLauncher
    {
        internal static bool TryOpen(
            WeaponBuildRecommendation recommendation,
            ItemController itemController,
            out string message)
        {
            message = string.Empty;
            InventoryController inventoryController = itemController as InventoryController;
            if (recommendation == null || string.IsNullOrEmpty(recommendation.WeaponTemplateId))
            {
                message = UiText.NoBuild;
                return false;
            }
            if (inventoryController == null || ItemUiContext.Instance == null || ItemUiContext.Instance.Session == null)
            {
                message = UiText.StashNotReady;
                return false;
            }
            if (TryGetWorkbenchUnlocked(out bool unlocked) && !unlocked)
            {
                message = UiText.Workbench;
                return false;
            }

            try
            {
                Item build = CreateRecommendedBuild(recommendation, out WeaponBuildReport report, inventoryController);
                if (build == null)
                {
                    message = UiText.BuildError;
                    return false;
                }

                Item ownedBody = FindOwnedWeaponBody(inventoryController, recommendation.WeaponTemplateId);
                var controller = new EditBuildScreen.EditBuildScreenController(
                    ownedBody,
                    inventoryController,
                    ItemUiContext.Instance.Session)
                {
                    BuildItem = build
                };
                controller.ShowScreen(EScreenState.Queued);
                if (report.Issues.Count > 0)
                {
                    ObjectsPreviewPlugin.LogDebug(string.Format(
                        "Opened partial recommendation quest={0}: installed={1}, unresolved={2}",
                        recommendation.QuestId,
                        report.InstalledCount,
                        report.Issues.Count));
                }
                return true;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogError("Unable to open recommended weapon build: " + ex);
                message = UiText.PresetError;
                return false;
            }
        }

        internal static Item CreateRecommendedBuild(
            WeaponBuildRecommendation recommendation,
            out WeaponBuildReport report, InventoryController inventory = null)
        {
            report = new WeaponBuildReport();
            if (recommendation == null)
            {
                return null;
            }
            var requiredIds = NormalizeRequiredParts(recommendation.RequiredParts);
            report.RequiredCount = requiredIds.Count;
            ItemFactory factory = Singleton<ItemFactory>.Instance;
            Item build = factory.GetPresetItem(recommendation.WeaponTemplateId);
            if (!(build is CompoundItem))
            {
                report.Failure = UiText.InvalidPreset;
                return null;
            }

            var required = new HashSet<string>(requiredIds, StringComparer.OrdinalIgnoreCase);
            var parts = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            var failures = new Dictionary<string, WeaponBuildIssueKind>(StringComparer.OrdinalIgnoreCase);
            int pass = 0;
            bool progressed;
            do
            {
                progressed = false;
                pass++;
                for (int i = 0; i < requiredIds.Count; i++)
                {
                    string templateId = requiredIds[i];
                    if (ContainsTemplate(build, templateId))
                    {
                        continue;
                    }

                    if (!parts.TryGetValue(templateId, out Item part))
                    {
                        try
                        {
                            part = factory.GetPresetItem(templateId);
                        }
                        catch (Exception ex)
                        {
                            ObjectsPreviewPlugin.LogDebug("Unable to create recommended part " + templateId + ": " + ex.Message);
                        }
                        parts[templateId] = part;
                    }
                    if (part == null)
                    {
                        failures[templateId] = WeaponBuildIssueKind.CreationFailed;
                        continue;
                    }

                    Slot slot = FindCompatibleSlot((CompoundItem)build, part, required, false) ??
                        FindCompatibleSlot((CompoundItem)build, part, required, true);
                    if (slot == null)
                    {
                        continue;
                    }

                    Item previous = slot.ContainedItem;
                    if (previous != null)
                    {
                        slot.RemoveItemWithoutRestrictions();
                    }
                    if (slot.AddWithoutRestrictions(part).Succeeded)
                    {
                        progressed = true;
                        failures.Remove(templateId);
                    }
                    else
                    {
                        failures[templateId] = WeaponBuildIssueKind.InstallationRejected;
                        // This is a virtual preset, but failed attempts must not leave
                        // its original attachments missing either.
                        if (previous != null && !slot.AddWithoutRestrictions(previous).Succeeded)
                        {
                            throw new InvalidOperationException("Unable to restore preset attachment " + previous.TemplateId);
                        }
                    }
                }
            }
            while (progressed && pass <= requiredIds.Count);

#if IL2CPP
            if (Settings.WeaponAnalysis)
            {
                // A bounded second pass uses fresh virtual items only. A live stash
                // item can affect ranking but is never attached to the preview.
                int budget = 96;
                foreach (string id in requiredIds)
                {
                    if (budget <= 0 || ContainsTemplate(build, id) || failures.ContainsKey(id) ||
                        !parts.TryGetValue(id, out Item part) || part == null) continue;
                    try
                    {
                        string adapter = TryBridgeSlot(factory, (CompoundItem)build, part, required, inventory, ref budget);
                        if (adapter != null) report.Adapters.Add(adapter);
                    }
                    catch (Exception ex)
                    {
                        ObjectsPreviewPlugin.LogDebug("Skipping optional mount search: " + ex.Message);
                    }
                }
            }
#endif
            foreach (string templateId in requiredIds)
            {
                if (ContainsTemplate(build, templateId))
                {
                    report.InstalledCount++;
                    continue;
                }
                if (!failures.TryGetValue(templateId, out WeaponBuildIssueKind kind))
                {
                    kind = WeaponBuildIssueKind.NoCompatibleSlot;
                    if (parts.TryGetValue(templateId, out Item part) && part != null)
                    {
                        foreach (Slot candidate in ((CompoundItem)build).AllSlots)
                        {
                            if (candidate != null && candidate.CheckCompatibility(part) &&
                                candidate.ContainedItem != null && SubtreeContainsRequired(candidate.ContainedItem, required))
                            {
                                kind = WeaponBuildIssueKind.RequiredPartConflict;
                                break;
                            }
                        }
                    }
                }
                report.Issues.Add(new WeaponBuildIssue { TemplateId = templateId, Kind = kind });
            }
            return build;
        }

#if IL2CPP
        private static string TryBridgeSlot(ItemFactory factory, CompoundItem root, Item part,
            HashSet<string> required, InventoryController inventory, ref int budget)
        {
            var candidates = new List<(Slot Slot, string Id, bool Owned, int Price)>();
            var templates = factory.ItemTemplates;
            if (templates == null) return null;
            foreach (Slot socket in root.AllSlots)
            {
                if (budget <= 0 || candidates.Count >= 8) break;
                if (socket == null || socket.ContainedItem != null || socket.Filters == null) continue;
                foreach (var filter in socket.Filters)
                {
                    if (budget <= 0 || candidates.Count >= 8) break;
                    if (filter?.Filter == null) continue;
                    foreach (var templateId in filter.Filter)
                    {
                        if (budget-- <= 0 || candidates.Count >= 8) break;
                        string id = templateId;
                        if (string.IsNullOrWhiteSpace(id) || required.Contains(id) ||
                            !templates.TryGetValue(templateId, out var template)) continue;
                        var mount = template?.TryCast<ModTemplate>();
                        if (mount?.Slots == null || !AcceptsPart(mount, part.StringTemplateId)) continue;
                        bool owned = InventoryIndex.Items(inventory, id)?.Any() == true;
                        candidates.Add((socket, id, owned, mount.CreditsPrice));
                    }
                }
            }
            foreach (var choice in candidates.OrderByDescending(c => c.Owned)
                .ThenBy(c => c.Price > 0 ? c.Price : int.MaxValue).ThenBy(c => c.Id, StringComparer.Ordinal))
            {
                var mount = factory.GetPresetItem(choice.Id)?.TryCast<CompoundItem>();
                if (mount == null || choice.Slot.ContainedItem != null || !choice.Slot.CheckCompatibility(mount)) continue;
                Slot target = FindCompatibleSlot(mount, part, required, false);
                if (target == null || !choice.Slot.AddWithoutRestrictions(mount).Succeeded) continue;
                bool attached = false;
                try
                {
                    attached = target.CheckCompatibility(part) && target.AddWithoutRestrictions(part).Succeeded;
                    if (attached) return choice.Id;
                }
                finally
                {
                    if (!attached) choice.Slot.RemoveItemWithoutRestrictions();
                }
            }
            return null;
        }

        private static bool AcceptsPart(ModTemplate mount, string part)
        {
            foreach (Slot slot in mount.Slots)
            {
                if (slot?.Filters == null) continue;
                foreach (var filter in slot.Filters)
                {
                    if (filter?.Filter == null) continue;
                    foreach (var id in filter.Filter)
                        if (string.Equals((string)id, part, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            return false;
        }
#endif

        private static List<string> NormalizeRequiredParts(IList<string> parts)
        {
            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            if (parts != null)
            {
                foreach (string part in parts)
                {
                    string id = part != null ? part.Trim() : string.Empty;
                    if (id.Length > 0 && unique.Add(id))
                    {
                        result.Add(id);
                    }
                }
            }
            return result;
        }

        private static Slot FindCompatibleSlot(
            CompoundItem root,
            Item part,
            HashSet<string> required,
            bool allowReplacement)
        {
            foreach (Slot slot in root.AllSlots)
            {
                if (slot == null || !slot.CheckCompatibility(part))
                {
                    continue;
                }
                if (slot.ContainedItem == null)
                {
                    return slot;
                }
                if (allowReplacement && !SubtreeContainsRequired(slot.ContainedItem, required))
                {
                    return slot;
                }
            }
            return null;
        }

        private static bool SubtreeContainsRequired(Item item, HashSet<string> required)
        {
            if (item == null)
            {
                return false;
            }
            if (required.Contains(item.TemplateId))
            {
                return true;
            }
            var compound = item as CompoundItem;
            if (compound == null)
            {
                return false;
            }
            foreach (Slot slot in compound.AllSlots)
            {
                if (slot != null && slot.ContainedItem != null && required.Contains(slot.ContainedItem.TemplateId))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ContainsTemplate(Item root, string templateId)
        {
            if (root == null)
            {
                return false;
            }
            if (string.Equals(root.TemplateId, templateId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            var compound = root as CompoundItem;
            if (compound == null)
            {
                return false;
            }
            foreach (Slot slot in compound.AllSlots)
            {
                if (slot != null && slot.ContainedItem != null &&
                    string.Equals(slot.ContainedItem.TemplateId, templateId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static Item FindOwnedWeaponBody(InventoryController controller, string templateId)
        {
            try
            {
                IEnumerable<Item> items = InventoryIndex.Items(controller, templateId);
                return items != null ? items.FirstOrDefault(item => item is Weapon) : null;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryGetWorkbenchUnlocked(out bool unlocked)
        {
            unlocked = true;
            MenuTaskBar[] taskBars = Resources.FindObjectsOfTypeAll<MenuTaskBar>();
            var field = RuntimeApi.Member(typeof(MenuTaskBar), "_isEditBuildActive");
            if (field == null)
            {
                return false;
            }
            bool found = false;
            for (int i = 0; i < taskBars.Length; i++)
            {
                if (taskBars[i] != null && taskBars[i].gameObject.activeInHierarchy)
                {
                    unlocked = (bool)field.GetValue(taskBars[i]);
                    found = true;
                    if (unlocked)
                    {
                        return true;
                    }
                }
            }
            if (found)
            {
                return true;
            }

            // UI prefabs can exist as inactive Resources objects. Only use them when
            // no live taskbar was found, and prefer any instance that reports unlocked.
            for (int i = 0; i < taskBars.Length; i++)
            {
                if (taskBars[i] == null)
                {
                    continue;
                }
                found = true;
                unlocked = (bool)field.GetValue(taskBars[i]);
                if (unlocked)
                {
                    return true;
                }
            }
            return found;
        }
    }
}
