using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using EFT.UI.DragAndDrop;
#if IL2CPP
using EFT.UI.Quests;
#endif
using ObjectsPreview.Conditions;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed partial class ObjectivePreviewController
    {
        private sealed class ItemRenderer : Renderer
        {
            private bool _inventoryDirty;
            private int _revision;
            private int _stock;
#if IL2CPP
            private MainQuestTaskView _storyRow;
            private bool _storyCompleted;
            private float _nextStoryCheck;
#endif
            internal int Revision() => _revision;
            private InventoryIndex _index;
            private bool _resumeInventory, _resumeIcon;
            private ItemIconCache.IconRequestHandle _rowIcon;
            private Item _item;
            private readonly List<Item> _previewItems = new List<Item>();
            private int _previewItemIndex;
            private float _itemRotationElapsed;
            private bool _itemRotationPaused;
            private bool _usingRecommendedWeaponPreview;
            private WeaponBuildReport _weaponBuildReport;

            internal ItemRenderer(ObjectivePreviewController row) : base(row) { }

            internal void PauseRotation(bool paused)
            {
                _itemRotationPaused = paused;
                if (!paused) _itemRotationElapsed = 0f;
            }

            internal override void Render(ObjectivePreviewKind kind)
            {
                if (kind == ObjectivePreviewKind.WeaponAssembly) BindWeaponAssemblyPreview();
                else BindItemPreview();
            }

            internal override void Reset()
            {
#if IL2CPP
                _storyRow = null;
#endif
                UnsubscribeInventoryEvents();
                PauseRotation(false);
                _usingRecommendedWeaponPreview = false;
                _weaponBuildReport = null;
                _item = null;
                _previewItems.Clear();
                _previewItemIndex = 0;
            }

            internal override void Tick()
            {
#if IL2CPP
                // A handover may finish after the last inventory event. No stash scan needed.
                if (!_inventoryDirty && _storyRow is not null && Time.unscaledTime >= _nextStoryCheck)
                {
                    _nextStoryCheck = Time.unscaledTime + 0.2f;
                    if (_storyRow != null && _storyCompleted != IsStoryComplete(_storyRow.Status))
                        RefreshCellProgress();
                }
#endif
                // One inventory operation can raise several events for the same row.
                if (_inventoryDirty)
                {
                    _inventoryDirty = false;
                    RefreshInventoryProgress();
                    if (Row._model?.Kind == ObjectivePreviewKind.WeaponAssembly && Settings.WeaponAnalysis)
                        Row._input?.RefreshIfExpanded();
                }
                if (Row._model == null || (Row._model.Kind != ObjectivePreviewKind.Item &&
                    Row._model.Kind != ObjectivePreviewKind.WeaponAssembly) ||
                    _previewItems.Count <= 1 || _itemRotationPaused || !Settings.RotateRows)
                {
                    return;
                }

                _itemRotationElapsed += Time.unscaledDeltaTime;
                if (_itemRotationElapsed < Settings.ItemRotationInterval)
                {
                    return;
                }

                _itemRotationElapsed = 0f;
                _previewItemIndex = (_previewItemIndex + 1) % _previewItems.Count;
                ApplyCurrentPreviewItem();
            }

            private void BindItemPreview()
            {
                _usingRecommendedWeaponPreview = false;
                _previewItems.Clear();
                for (int i = 0; i < Row._model.ItemTemplateIds.Count; i++)
                {
                    if (TryCreateItem(Row._model.ItemTemplateIds[i], out Item previewItem))
                    {
                        _previewItems.Add(previewItem);
                    }
                }

                CompleteItemPreviewBinding(false);
            }

            private void CompleteItemPreviewBinding(bool renderCurrentItemInstance)
            {

                if (_previewItems.Count == 0)
                {
                    Row.BindInfoPreview();
                    return;
                }

                _previewItemIndex = 0;
                _itemRotationElapsed = 0f;
                _itemRotationPaused = false;
                _item = _previewItems[0];
                Row.PrepareRewardStyleCell();
                Row.ApplyFirIcon();
                RefreshItemRotationIndicator();

                Row._input.Configure(
                    ShowItemTooltip,
                    InspectItem,
                    () => Row.BuildComposedTooltip(BuildItemTooltip()),
                    OnItemPointerEnter,
                    OnItemPointerExit);
                Row.LocationView.PrepareMapPin(Row.LocationView.ShouldForceMapPinForAction());
#if IL2CPP
                _storyRow = Row._view as MainQuestTaskView ?? Row._view.GetComponentInParent<MainQuestTaskView>();
                _nextStoryCheck = 0f;
#endif
                SubscribeInventoryEvents();
                RefreshInventoryProgress();
                int version = Row._bindVersion;
                if (renderCurrentItemInstance)
                {
                    RequestItemInstanceIcon(_item, version);
                    return;
                }
                string currentTemplate = _item.TemplateId;
                _rowIcon = ItemIconCache.Request(currentTemplate,
                    sprite => OnItemIconLoaded(currentTemplate, sprite, version), true);
                PrefetchUpcomingItems();
            }

            private void BindWeaponAssemblyPreview()
            {
                SubscribeInventoryEvents();
                bool recommendationRendered = false;
                _usingRecommendedWeaponPreview = false;
                _previewItems.Clear();
                if (Row._model != null && Row._model.WeaponBuild != null)
                {
                    try
                    {
                        Item recommendedBuild = WeaponBuildLauncher.CreateRecommendedBuild(
                            Row._model.WeaponBuild,
                            out _weaponBuildReport, Row._itemController as InventoryController ?? Row._questController?.InventoryController);
                        if (recommendedBuild != null)
                        {
                            _previewItems.Add(recommendedBuild);
                            _usingRecommendedWeaponPreview = true;
                            recommendationRendered = true;
                            ObjectsPreviewPlugin.LogDebug(string.Format(
                                "Prepared recommended WeaponAssembly preview quest={0}: installed={1}, unresolved={2}",
                                Row._model.QuestId,
                                _weaponBuildReport.InstalledCount,
                                _weaponBuildReport.Issues.Count));
                        }
                    }
                    catch (Exception ex)
                    {
                        if (_weaponBuildReport != null)
                        {
                            _weaponBuildReport.Failure = UiText.AssemblyException;
                        }
                        ObjectsPreviewPlugin.LogWarning(
                            "Unable to create recommended WeaponAssembly preview; using the default preset: " + ex.Message);
                    }
                }

                if (recommendationRendered)
                {
                    CompleteItemPreviewBinding(true);
                }
                else
                {
                    BindItemPreview();
                }
                if (Row._model != null && Row._model.WeaponBuild != null)
                {
                    PrepareBuildButton();
                }
            }

            private void RequestItemInstanceIcon(Item item, int version)
            {
                _rowIcon = ItemIconCache.RequestInstance(item, sprite =>
                {
                    if (Row == null || version != Row._bindVersion || Row._itemImage == null || _item != item)
                        return;
                    if (sprite != null)
                    {
                        Row._itemImage.sprite = sprite;
                        Row._itemImage.color = Color.white;
                        Row._itemImage.enabled = true;
                        return;
                    }
                    _usingRecommendedWeaponPreview = false;
                    if (item != null)
                    {
                        string templateId = item.TemplateId;
                        _rowIcon = ItemIconCache.Request(templateId,
                            loaded => OnItemIconLoaded(templateId, loaded, version), true);
                    }
                });
            }

            private void PrepareBuildButton()
            {
                Row._buildButton = Row.EnsureAuxiliaryButton(BuildButtonName,
                    ObjectiveButtonIcons.Eye, ObjectiveButtonIcons.EyeTint);
                GameObject buttonObject = Row._buildButton.gameObject;

                Row._buildButtonInput = buttonObject.GetComponent<ObjectiveCellInput>();
                if (Row._buildButtonInput == null)
                {
                    Row._buildButtonInput = buttonObject.AddComponent<ObjectiveCellInput>();
                }
                Row._buildButtonInput.Configure(OpenRecommendedBuild, OpenRecommendedBuild, BuildWeaponBuildTooltip,
                    OnBuildButtonEnter, OnItemPointerExit);
                Row._buildButtonInput.SetShortcutHighlight(Row._buildButton, ObjectiveButtonIcons.EyeTint);
                buttonObject.SetActive(true);
                Row.ReflowAuxiliaryButtons();
            }

            private void OnBuildButtonEnter()
            {
                PauseRotation(true);
                if (Row._buildButtonInput != null)
                {
                    Row._buildButtonInput.ShowTooltip();
                }
            }

            private void OpenRecommendedBuild()
            {
                if (Row._model == null || Row._model.WeaponBuild == null)
                {
                    return;
                }
                if (!WeaponBuildLauncher.TryOpen(Row._model.WeaponBuild, Row._itemController, out string message))
                {
                    Row.ShowMessageTooltip(message);
                }
            }

            private TooltipContent BuildWeaponBuildTooltip()
            {
                var recommendation = Row._model?.WeaponBuild;
                if (recommendation == null) return new TooltipContent(UiText.NoRecommendation);
                // A named preset is authored text. Stock entries only supply a fallback quest name.
                string title = recommendation.Name;
                if (string.IsNullOrWhiteSpace(title))
                {
                    string key = recommendation.QuestId + " name";
                    title = SafeLocalize(key);
                    if (string.IsNullOrWhiteSpace(title) || title == key)
                        title = recommendation.QuestNameFallback;
                }
                var doc = new TooltipContent(string.IsNullOrWhiteSpace(title) ? UiText.Recommendation : title);
                int count = _weaponBuildReport?.RequiredCount ?? recommendation.RequiredParts.Count;
                doc.Add(10, TooltipGlyph.Tool, string.Format(UiText.WorkbenchParts, count))
                    .Add(30, TooltipGlyph.Box, WeaponBuildDiagnosticsSuffix());
                if (Settings.Hints) doc.Add(80, TooltipGlyph.Action, UiText.OpenBuild);
                return doc;
            }

            private string WeaponBuildDiagnosticsSuffix()
            {
                return _weaponBuildReport != null
                    ? "\n\n" + _weaponBuildReport.Format(LocalizeBuildPart)
                    : string.Empty;
            }

            private static string LocalizeBuildPart(string templateId)
            {
                try
                {
                    string key = templateId + " Name";
                    string name = key.Localized(null);
                    return string.IsNullOrEmpty(name) || name == key ? templateId : name;
                }
                catch
                {
                    return templateId;
                }
            }

            private void OnItemIconLoaded(string templateId, Sprite sprite, int version)
            {
                if (Row == null || version != Row._bindVersion || sprite == null || Row._itemImage == null)
                {
                    return;
                }

                if (_item != null && _item.TemplateId == templateId)
                {
                    Row._itemImage.sprite = sprite;
                    Row._itemImage.color = Color.white;
                    Row._itemImage.enabled = true;
                    Row.ApplyFirIcon();
                    _itemRotationElapsed = 0f;
                }
            }

            private void OnItemPointerEnter()
            {
                PauseRotation(true);
                ShowItemTooltip();
            }

            private void OnItemPointerExit()
            {
                PauseRotation(false);
            }

            private void ApplyCurrentPreviewItem()
            {
                if (_previewItemIndex < 0 || _previewItemIndex >= _previewItems.Count || Row._itemImage == null)
                {
                    return;
                }

                _item = _previewItems[_previewItemIndex];
                RefreshItemRotationIndicator();
                PrefetchUpcomingItems();
                _rowIcon?.Cancel();
                if (ItemIconCache.TryGet(_item.TemplateId, out Sprite sprite))
                {
                    Row._itemImage.sprite = sprite;
                    Row._itemImage.color = Color.white;
                    Row._itemImage.enabled = true;
                }
                else
                {
                    Row._itemImage.sprite = null;
                    Row._itemImage.enabled = false;
                    int version = Row._bindVersion;
                    string templateId = _item.TemplateId;
                    _rowIcon = ItemIconCache.Request(templateId, loaded => OnItemIconLoaded(templateId, loaded, version), true);
                }
            }

            private void PrefetchUpcomingItems()
            {
                if (_previewItems.Count <= 1 || !Settings.RotateRows) return;
                int next = (_previewItemIndex + 1) % _previewItems.Count;
                ItemIconCache.Request(_previewItems[next].TemplateId, null, false);
            }

            private void RefreshItemRotationIndicator()
            {
                if (Row._moreText == null)
                {
                    return;
                }

                Row._moreText.text = _previewItems.Count > 1
                    ? string.Format("{0}/{1}", _previewItemIndex + 1, _previewItems.Count)
                    : string.Empty;
            }

            internal void SubscribeInventoryEvents()
            {
                var owner = Row._itemController ?? Row._questController?.InventoryController;
                if (owner != null && _index == null)
                    _index = InventoryIndex.Attach(owner, MarkDirty);
            }

            internal void Suspend()
            {
                _resumeInventory |= _index != null;
                _resumeIcon |= _rowIcon?.Callback != null;
                Detach();
            }

            internal void Resume()
            {
                if (_resumeInventory)
                {
                    _resumeInventory = false;
                    SubscribeInventoryEvents();
                    MarkDirty();
                }
                if (!_resumeIcon) return;
                _resumeIcon = false;
                if (_item == null || Row._active != this) return;
                if (_usingRecommendedWeaponPreview) RequestItemInstanceIcon(_item, Row._bindVersion);
                else ApplyCurrentPreviewItem();
            }

            internal void UnsubscribeInventoryEvents()
            {
                _resumeInventory = _resumeIcon = false;
                Detach();
            }

            private void Detach()
            {
                _rowIcon?.Cancel();
                _rowIcon = null;
                _inventoryDirty = false;
                _index?.Detach(MarkDirty);
                _index = null;
            }

            private void MarkDirty()
            {
                _inventoryDirty = true;
                _revision++;
            }

            private void RefreshInventoryProgress()
            {
                if (Row._countText == null || Row._doneText == null || Row._model == null)
                {
                    return;
                }

                _stock = CountMatchingInventoryItems();
                _revision++;
                RefreshCellProgress();
            }

#if IL2CPP
            internal static bool IsStoryComplete(MainQuestTaskView.EConditionStatus status) =>
                status == MainQuestTaskView.EConditionStatus.Completed;
#endif

            private void RefreshCellProgress()
            {
                int required = Math.Max(1, Row._model.RequiredCount);
                // Having a beacon or placement item is only a readiness signal; it does
                // not mean the in-raid action itself has been completed. Keep the large
                // completion overlay exclusive to ordinary item acquisition/handover.
                bool isActionItem = Row._model.Action != null &&
                    (Row._model.Action.Kind == ObjectiveActionKind.LeaveItemAtLocation ||
                     Row._model.Action.Kind == ObjectiveActionKind.PlaceBeacon);
                bool ready = !isActionItem && Row._model.NestedItem == null &&
                    Row._condition?.GetType().Name != "ConditionExamineItem" && _stock >= required;
                bool completed = false;
#if IL2CPP
                // In story rows only the game's check mark indicates completion. The
                // tooltip still shows actual stock, even after items have been handed in.
                if (_storyRow != null)
                {
                    completed = _storyCompleted = IsStoryComplete(_storyRow.Status);
                    ready = false;
                }
#endif
                Row._countText.text = completed ? string.Empty : $"{_stock}/{required}";
                Row._doneText.gameObject.SetActive(completed || ready);
                if (Row._doneText.gameObject.activeSelf)
                {
                    Row._doneText.transform.SetAsLastSibling();
                }
            }

            private int CountMatchingInventoryItems()
            {
                ConditionItem itemCondition = (Row._model?.NestedItem ?? Row._condition) as ConditionItem;
                if (Row._questController == null)
                {
                    return 0;
                }

                try
                {
                    ConditionWeaponAssembly assemblyCondition = Row._condition as ConditionWeaponAssembly;
                    if (assemblyCondition != null)
                    {
                        return CountMatchingWeaponAssemblies(assemblyCondition);
                    }

                    if (itemCondition != null)
                    {
                        return CountItemStacks(Row._questController.GetItemsForCondition(itemCondition));
                    }

                    // LeaveItemAtLocation and PlaceBeacon contain item template targets but
                    // derive from ConditionZone rather than ConditionItem in SPT 4.1. Count
                    // their exact templates directly so the composite cell does not show 0/N.
                    if (Row._model == null || Row._model.ItemTemplateIds.Count == 0 ||
                        Row._questController.InventoryController == null ||
                        Row._questController.InventoryController.Inventory == null)
                    {
                        return 0;
                    }

                    long total = 0;
                    for (int i = 0; i < Row._model.ItemTemplateIds.Count; i++)
                    {
                        total += CountItemStacks(InventoryIndex.Items(Row._questController.InventoryController,
                            Row._model.ItemTemplateIds[i]));
                    }

                    return total > int.MaxValue ? int.MaxValue : (int)total;
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogWarning("Unable to count matching quest items: " + ex.Message);
                    return 0;
                }
            }

            private int CountMatchingWeaponAssemblies(ConditionWeaponAssembly condition)
            {
                InventoryController controller = Row._itemController as InventoryController ??
                    (Row._questController != null ? Row._questController.InventoryController : null);
                if (controller == null || controller.Inventory == null || condition == null ||
                    condition.target == null || condition.target.Length == 0 ||
                    !condition.target.Any(id => !string.IsNullOrWhiteSpace(id)))
                {
                    return 0;
                }

                int total = 0;
                foreach (Weapon weapon in AssemblyCandidates(controller, condition))
                {
                    if (!weapon.MissingVitalParts.Any() &&
                        Inventory.IsWeaponFitsCondition(weapon, condition, false))
                    {
                        total++;
                    }
                }
                return total;
            }

            private IEnumerable<Weapon> AssemblyCandidates(InventoryController controller, ConditionWeaponAssembly condition)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string target in condition.target)
                {
                    if (string.IsNullOrWhiteSpace(target) || !seen.Add(target)) continue;
                    var items = InventoryIndex.Items(controller, target);
                    if (items == null) continue;
                    foreach (Item item in items)
                    {
#if IL2CPP
                        Weapon weapon = item as Weapon ?? item?.TryCast<Weapon>();
#else
                        Weapon weapon = item as Weapon;
#endif
                        if (weapon != null) yield return weapon;
                    }
                }
            }

            private static int CountItemStacks(IEnumerable<Item> items)
            {
                if (items == null)
                {
                    return 0;
                }

                long total = 0;
                foreach (Item item in items)
                {
                    if (item != null)
                    {
                        total += Math.Max(1, item.StackObjectsCount);
                    }
                }

                return total > int.MaxValue ? int.MaxValue : (int)total;
            }

            private bool TryCreateItem(string templateId, out Item item)
            {
                try
                {
                    ItemFactory factory = Singleton<ItemFactory>.Instance;
                    item = factory.GetPresetItem(templateId);
                    if (item != null)
                    {
                        item.StackObjectsCount = Row._model.RequiredCount;
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogWarning(string.Format(
                        "Unable to create preview item template={0}: {1}",
                        templateId,
                        ex.Message));
                }

                item = null;
                return false;
            }

            private void InspectItem()
            {
                if (_item == null || ItemUiContext.Instance == null)
                {
                    Row.ShowCurrentTooltip();
                    return;
                }

                if (!TooltipItemLink.Inspect(_item))
                    Row.ShowMessageTooltip(UiText.ItemError);
            }

            private TooltipContent BuildItemTooltip()
            {
                var model = Row._model;
                if (_item == null || model == null) return new TooltipContent(UiText.ItemGoal);
                var doc = new TooltipContent(SafeItemName(_item));
                bool build = model.Kind == ObjectivePreviewKind.WeaponAssembly;
                if (!build && _previewItems.Count == 1)
                    doc.SingleItemId = _item.TemplateId;
                bool placing = model.Action?.Kind == ObjectiveActionKind.LeaveItemAtLocation ||
                    model.Action?.Kind == ObjectiveActionKind.PlaceBeacon;
                string label = build ? UiText.Ready : placing ? UiText.OnHand : UiText.Stash;
                doc.Bind(10, TooltipGlyph.Box, () => $"{label}  {_stock} / {Math.Max(1, model.RequiredCount)}", Revision, true);
                if (placing) doc.Add(15, TooltipGlyph.Warning, UiText.PlacementHint);
                if (model.ItemTemplateIds.Count > 1 && !build)
                    doc.Add(16, TooltipGlyph.Link, string.Format(UiText.CombineTypes, model.ItemTemplateIds.Count), true);
                doc.Add(30, TooltipGlyph.Box, ItemRequirementFormatter.Build((Row._model?.NestedItem ?? Row._condition) as ConditionItem,
                    _previewItems.Exists(item => item is IRecodableItem)));
                bool detail = ObjectiveCellInput.Expanded;
                if (build)
                {
                    AppendAssemblyChecks(doc, detail);
                    if (detail) doc.Add(55, TooltipGlyph.Box, WeaponBuildDiagnosticsSuffix());
                }
                if (detail && Settings.Hints) doc.Add(80, TooltipGlyph.Action, build
                    ? (_usingRecommendedWeaponPreview ? UiText.ViewSuggested : UiText.ViewDefault)
                    : UiText.ViewItem);
                return doc;
            }

            private void ShowItemTooltip()
            {
                if (Row._input == null || Row._hostIcon == null || Row._view == null ||
                    _previewItems.Count <= 1)
                {
                    Row.ShowCurrentTooltip();
                    return;
                }

                var pages = new List<ObjectiveTooltipVisualPage>();
                for (int offset = 0; offset < _previewItems.Count; offset++)
                {
                    int index = (_previewItemIndex + offset) % _previewItems.Count;
                    Item previewItem = _previewItems[index];
                    if (previewItem == null) continue;
                    ItemIconCache.TryGet(previewItem.TemplateId, out Sprite sprite);
                    pages.Add(new ObjectiveTooltipVisualPage
                    {
                        Sprite = sprite,
                        TemplateId = previewItem.TemplateId,
                        Title = SafeItemName(previewItem)
                    });
                }

                UnifiedObjectiveTooltip.Show(
                    Row.BuildComposedTooltip(BuildItemTooltip()),
                    Row._hostIcon.rectTransform,
                    Row._description,
                    pages,
                    true);
            }

            private void AppendAssemblyChecks(TooltipContent doc, bool detail)
            {
                if (Row._condition is not ConditionWeaponAssembly condition) return;
                // A single inventory scan feeds every value in this group, even on refresh.
                int seen = -1;
                List<AssemblyCheckLine> checks = null;
                string summary = "";
                string comparison = "";
                var missingIds = new List<string>();
                void Read()
                {
                    if (seen == _revision && checks != null) return;
                    var candidate = FindBestAssemblyCandidate(condition, out int count);
                    checks = CreateAssemblyChecks(condition, candidate);
                    int passed = checks.Count(check => check.Passed);
                    summary = candidate != null
                        ? string.Format(UiText.Candidate, SafeItemName(candidate), count, passed, checks.Count)
                        : UiText.NoCandidate;
                    comparison = "";
                    if (detail && Settings.WeaponAnalysis)
                    {
                        try
                        {
                            missingIds.Clear();
                            comparison = CompareAssemblyOptions(condition, candidate, missingIds);
                        }
                        catch (Exception ex) { ObjectsPreviewPlugin.LogDebug("Assembly alternatives: " + ex.Message); }
                    }
                    seen = _revision;
                }

                doc.Bind(50, TooltipGlyph.Tool, () => { Read(); return summary; }, Revision);
                if (missingIds.Count > 0)
                {
                    doc.MissingAssemblyParts = new HashSet<string>(missingIds, StringComparer.OrdinalIgnoreCase);
                    doc.Group(UiText.MissingParts.TrimEnd(' ', ':', '：'), missingIds);
                }
                for (int i = 0; i < checks.Count; i++)
                {
                    int index = i;
                    doc.Bind(51, TooltipGlyph.None, () =>
                    {
                        Read();
                        if (index >= checks.Count) return "";
                        var line = checks[index];
                        if (line.Passed) return detail ? UiText.Passed + line.Text + "</color>" : "";
                        return line.Text;
                    }, Revision, true);
                }
                if (detail && Settings.WeaponAnalysis)
                    doc.Bind(52, TooltipGlyph.Tool, () => { Read(); return comparison; }, Revision);
            }

            private string CompareAssemblyOptions(ConditionWeaponAssembly condition, Weapon candidate, List<string> missingIds)
            {
                var lines = new List<string>();
                var controller = Row._itemController as InventoryController ?? Row._questController?.InventoryController;
                if (candidate != null) lines.Add(DescribeOption(UiText.FromStash, candidate, condition));
                var simulated = _previewItems.FirstOrDefault() as Weapon;
                if (simulated != null && simulated != candidate)
                    lines.Add(DescribeOption(_usingRecommendedWeaponPreview ? UiText.Suggested : UiText.DefaultPreset, simulated, condition));
                if (condition.containsItems != null && controller?.Inventory != null)
                {
                    var owned = new List<string>();
                    var missing = new List<string>();
                    foreach (var group in condition.containsItems.Where(id => !string.IsNullOrEmpty(id))
                        .GroupBy(id => id, StringComparer.OrdinalIgnoreCase))
                    {
                        string id = group.Key;
                        int installed = candidate == null ? 0 : candidate.AllSlots.Count(slot =>
                            slot?.ContainedItem?.TemplateId == id);
                        int needed = group.Count() - installed;
                        if (needed <= 0) continue;
                        // Installed mods are also inventory items. Never count them twice.
                        int available = Math.Max(0, CountItemStacks(InventoryIndex.Items(controller, id)) - installed);
                        string name = LocalizeBuildPart(id);
                        if (available > 0) owned.Add(name + (needed > 1 ? " × " + Math.Min(available, needed) : ""));
                        if (available >= needed) continue;
                        missingIds.Add(id);
                        missing.Add(name + (needed - available > 1 ? " × " + (needed - available) : ""));
                    }
                    if (owned.Count > 0) lines.Add(UiText.OwnedParts + string.Join(" / ", owned));
                    if (missing.Count > 0) lines.Add(UiText.MissingParts + string.Join(" / ", missing));
                }
                return lines.Count > 0 ? "\n" + string.Join("\n", lines) + "\n" : "";
            }

            private static string DescribeOption(string label, Weapon weapon, ConditionWeaponAssembly condition)
            {
                bool accepts = !weapon.MissingVitalParts.Any() && Inventory.IsWeaponFitsCondition(weapon, condition, false);
                if (accepts) return "<color=#80D85A>" + label + UiText.BuildPassed;
                var issues = CreateAssemblyChecks(condition, weapon).Where(c => !c.Passed).Select(c => c.Text).ToList();
                return label + UiText.BuildFailed + (issues.Count == 0 ? UiText.VerifyLimits :
                    " " + issues.Count + UiText.Issues + string.Join("\n", issues.Take(3)));
            }

            private Weapon FindBestAssemblyCandidate(
                ConditionWeaponAssembly condition,
                out int candidateCount)
            {
                candidateCount = 0;
                InventoryController controller = Row._itemController as InventoryController ?? Row._questController?.InventoryController;
                if (controller?.Inventory == null || condition.target == null) return null;
                Weapon best = null;
                int bestScore = -1;
                try
                {
                    foreach (Weapon weapon in AssemblyCandidates(controller, condition))
                    {
                        candidateCount++;
                        bool fits = !weapon.MissingVitalParts.Any() && Inventory.IsWeaponFitsCondition(weapon, condition, false);
                        int score = fits ? int.MaxValue : CreateAssemblyChecks(condition, weapon).Count(check => check.Passed);
                        if (score <= bestScore) continue;
                        best = weapon;
                        bestScore = score;
                    }
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogWarning("Unable to evaluate WeaponAssembly inventory candidates: " + ex.Message);
                }
                return best;
            }

            private static List<AssemblyCheckLine> CreateAssemblyChecks(
                ConditionWeaponAssembly condition,
                Weapon weapon)
            {
                var checks = new List<AssemblyCheckLine>();
                AddAssemblyParameter(checks, UiText.Durability, weapon != null ? weapon.Repairable.Durability : 0f,
                    condition.durability, weapon, string.Empty);
                AddAssemblyParameter(checks, UiText.Ergonomics, weapon != null ? weapon.ErgonomicsTotal : 0f,
                    condition.ergonomics, weapon, string.Empty);
                AddAssemblyParameter(checks, UiText.Accuracy, weapon != null ? weapon.TotalAccuracy : 0f,
                    condition.baseAccuracy, weapon, string.Empty);
                AddAssemblyParameter(checks, UiText.Recoil, weapon != null ? weapon.RecoilTotal : 0f,
                    condition.recoil, weapon, string.Empty);
                AddAssemblyParameter(checks, UiText.Velocity, weapon != null ? weapon.TotalVelocity : 0f,
                    condition.muzzleVelocity, weapon, " m/s");
                AddAssemblyParameter(checks, UiText.Weight, weapon != null ? weapon.TotalWeight : 0f,
                    condition.weight, weapon, " kg");
                AddAssemblyParameter(checks, UiText.Capacity, weapon != null ? weapon.GetMaxMagazineCount() : 0f,
                    condition.magazineCapacity, weapon, string.Empty);
                AddAssemblyParameter(checks, UiText.Range, weapon != null ? weapon.GetSightingRange() : 0f,
                    condition.effectiveDistance, weapon, " m");
                AddAssemblyParameter(checks, UiText.TacticalSlots, weapon != null ? weapon.EmptyTacticalSlotCount : 0f,
                    condition.emptyTacticalSlot, weapon, string.Empty);

                IntVec2 size = weapon != null ? weapon.CalculateCellSize() : new IntVec2();
                AddAssemblyParameter(checks, UiText.Width, size.X, condition.width, weapon, UiText.Slots);
                AddAssemblyParameter(checks, UiText.Height, size.Y, condition.height, weapon, UiText.Slots);

                bool vitalParts = weapon != null && !weapon.MissingVitalParts.Any();
                checks.Add(new AssemblyCheckLine(UiText.VitalParts, vitalParts));

                if (condition.hasItemFromCategory != null)
                {
                    for (int i = 0; i < condition.hasItemFromCategory.Length; i++)
                    {
                        string categoryId = condition.hasItemFromCategory[i];
                        bool passed = weapon != null && Inventory.AllSlotsOfCategory(weapon, new[] { categoryId });
                        checks.Add(new AssemblyCheckLine(
                            UiText.IncludesClass + SafeLocalize(categoryId + " Name"), passed));
                    }
                }
                if (condition.containsItems != null)
                {
                    foreach (var group in condition.containsItems.Where(id => !string.IsNullOrEmpty(id))
                        .GroupBy(id => id, StringComparer.OrdinalIgnoreCase))
                    {
                        int needed = group.Count();
                        bool passed = weapon != null && (needed == 1
                            ? Inventory.AllSlotsContainItem(weapon, new[] { group.Key })
                            : weapon.AllSlots.Count(slot => slot?.ContainedItem?.TemplateId == group.Key) >= needed);
                        string quantity = needed > 1 ? " × " + needed : "";
                        checks.Add(new AssemblyCheckLine(
                            UiText.IncludesMod + SafeLocalize(group.Key + " Name") + quantity, passed));
                    }
                }
                return checks;
            }

            private static void AddAssemblyParameter(
                List<AssemblyCheckLine> checks,
                string label,
                float current,
                WeaponAssemblyParameter parameter,
                Weapon weapon,
                string unit)
            {
                if (!IsMeaningfulAssemblyParameter(parameter))
                {
                    return;
                }
                bool passed = weapon != null && Inventory.Test(current, parameter, weapon, label, false);
                string currentText = weapon != null ? FormatAssemblyNumber(current) : "—";
                string text = string.Format(
                    UiText.Parameter,
                    label,
                    currentText,
                    unit,
                    CompareSymbol(parameter.compareMethod),
                    FormatAssemblyNumber(parameter.value));
                checks.Add(new AssemblyCheckLine(text, passed));
            }

            private static bool IsMeaningfulAssemblyParameter(WeaponAssemblyParameter parameter)
            {
                if (parameter == null)
                {
                    return false;
                }
                if (Mathf.Abs(parameter.value) > 0.0001f)
                {
                    return true;
                }
                return parameter.compareMethod == ECompareMethod.Equal ||
                       parameter.compareMethod == ECompareMethod.NotEqual ||
                       parameter.compareMethod == ECompareMethod.Less ||
                       parameter.compareMethod == ECompareMethod.LessOrEqual;
            }

            private static string CompareSymbol(ECompareMethod method)
            {
                return StatusObjectiveFormatter.CompareSymbol(method.ToString()).TrimEnd();
            }

            private static string FormatAssemblyNumber(float value)
            {
                return Mathf.Approximately(value, Mathf.Round(value))
                    ? Mathf.RoundToInt(value).ToString()
                    : value.ToString("0.##");
            }

            private static string SafeItemName(Item item)
            {
                if (item == null)
                {
                    return string.Empty;
                }
                try
                {
                    return item.Name.Localized(null);
                }
                catch
                {
                    return item.Name;
                }
            }

            private sealed class AssemblyCheckLine
            {
                internal readonly string Text;
                internal readonly bool Passed;

                internal AssemblyCheckLine(string text, bool passed)
                {
                    Text = text;
                    Passed = passed;
                }
            }
        }
    }
}
