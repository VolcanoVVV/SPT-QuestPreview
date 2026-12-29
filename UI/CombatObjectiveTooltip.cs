using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.HandBook;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using EFT.UI.DragAndDrop;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal static class CombatObjectiveTooltip
    {
        private static GameObject _current;

        internal static void Show(
            ObjectivePreviewModel model,
            TMP_Text styleSource,
            RectTransform anchor,
            Inventory inventory,
            Sprite conditionIcon, Func<int> revision, Func<double?> progress)
        {
            Hide();
            UnifiedObjectiveTooltip.Hide();
            if (model == null || model.Combat == null || anchor == null)
            {
                return;
            }

            Canvas canvas = anchor.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            _current = TooltipFrame.Create("ObjectsPreview.CombatTooltip", canvas);
            CombatTooltipView view = _current.GetComponent<CombatTooltipView>() ??
                _current.AddComponent<CombatTooltipView>();
            view.Initialize(
                model,
                styleSource,
                anchor,
                canvas,
                inventory,
                conditionIcon, revision, progress);
        }

        internal static void Hide()
        {
            if (_current != null)
            {
                GameObject old = _current;
                _current = null;
                old.SetActive(false);
                TooltipFrame.Release(old);
            }
        }

        internal static void Shutdown()
        {
            Hide();
            CombatPortraitProvider.Shutdown();
        }

        internal static bool CanAdvanceWeaponPage(
            bool pageReady,
            float now,
            float nextRotation,
            float loadDeadline)
        {
            return pageReady ? now >= nextRotation : now >= loadDeadline;
        }

        private sealed class CombatTooltipView : MonoBehaviour, ITooltipPooledView, ITooltipRuntimeTick
        {
#if IL2CPP
            public CombatTooltipView(System.IntPtr pointer) : base(pointer) { }
#endif
            private const float VisualWidth = 225f;
            private int WeaponSlotCount;
            private const float WeaponCellSize = 84f;
            private const float WeaponCellSpacing = 90f;
            private const float RequirementRowHeight = 118f;
            private readonly TooltipPageLoadState _weaponLoad = new TooltipPageLoadState();
            private readonly TooltipPageLoadState _weaponModLoad = new TooltipPageLoadState();
            private readonly TooltipPageLoadState _equipmentLoad = new TooltipPageLoadState();
            private int _version;
            private readonly ItemIconCache.Batch _weaponIconsBatch = new();
            private int _weaponRenderVersion;
            private readonly ItemIconCache.Batch _equipmentIconsBatch = new();
            private int _equipmentRenderVersion;
            private TMP_FontAsset _font;
            private ObjectivePreviewModel _model;
            private Inventory _inventory;
            private Image _portraitImage;
            private TMP_Text _portraitFallback;
            private bool _rotateAnyPortrait;
            private bool _rotatePortraits;
            private readonly List<string> _portraitLabels = new();
            private TMP_Text _portraitCaption;
            private readonly List<Sprite> _portraitCarousel = new List<Sprite>();
            private int _portraitIndex;
            private float _nextPortraitRotation;
            private GameObject _primaryVisual;
            private ObjectiveAreaPreview _areaPreview;
            private readonly List<GameObject> _visualPages = new List<GameObject>();
            private int _visualPage;
            private float _nextVisualRotation;
            private readonly List<Image> _weaponCells = new List<Image>();
            private readonly List<Image> _weaponIcons = new List<Image>();
            private readonly List<TMP_Text> _weaponFallbacks = new List<TMP_Text>();
            private TMP_Text _weaponPageText;
            private int _weaponPage;
            private readonly List<WeaponModPage> _weaponModPages = new List<WeaponModPage>();
            private readonly List<Image> _weaponModCells = new List<Image>();
            private readonly List<Image> _weaponModIcons = new List<Image>();
            private readonly List<TMP_Text> _weaponModFallbacks = new List<TMP_Text>();
            private readonly List<TMP_Text> _weaponModBanMarks = new List<TMP_Text>();
            private readonly List<Outline> _weaponModBorders = new List<Outline>();
            private TMP_Text _weaponModLabel;
            private TMP_Text _weaponModPageText;
            private int _weaponModPage;
            private readonly ItemIconCache.Batch _weaponModIconsBatch = new();
            private int _weaponModRenderVersion;
            private readonly List<EquipmentPage> _equipmentPages = new List<EquipmentPage>();
            private readonly List<Image> _equipmentCells = new List<Image>();
            private readonly List<Image> _equipmentIcons = new List<Image>();
            private readonly List<TMP_Text> _equipmentFallbacks = new List<TMP_Text>();
            private readonly List<TMP_Text> _equipmentBanMarks = new List<TMP_Text>();
            private readonly List<Outline> _equipmentBorders = new List<Outline>();
            private TMP_Text _equipmentLabel;
            private TMP_Text _equipmentPageText;
            private int _equipmentPage;

            public void ResetForReuse()
            {
                _version++;
                _weaponLoad.Reset();
                _weaponModLoad.Reset();
                _equipmentLoad.Reset();
                _model = null;
                _inventory = null;
                _font = null;
                _portraitImage = null;
                _portraitFallback = null;
                _primaryVisual = null;
                _areaPreview = null;
                _visualPages.Clear();
                _weaponCells.Clear();
                _weaponIcons.Clear();
                _weaponFallbacks.Clear();
                _weaponModPages.Clear();
                _weaponModCells.Clear();
                _weaponModIcons.Clear();
                _weaponModFallbacks.Clear();
                _weaponModBanMarks.Clear();
                _weaponModBorders.Clear();
                _equipmentPages.Clear();
                _equipmentCells.Clear();
                _equipmentIcons.Clear();
                _equipmentFallbacks.Clear();
                _equipmentBanMarks.Clear();
                _equipmentBorders.Clear();
                _weaponPage = 0;
                _weaponModPage = 0;
                _equipmentPage = 0;
                _weaponIconsBatch.Cancel();
                _weaponRenderVersion = 0;
                _equipmentIconsBatch.Cancel();
                _equipmentRenderVersion = 0;
                _weaponModIconsBatch.Cancel();
                _weaponModRenderVersion = 0;
                _rotateAnyPortrait = false;
                _rotatePortraits = false;
                _portraitCarousel.Clear();
                _portraitLabels.Clear();
                _portraitCaption = null;
                _portraitIndex = 0;
                _nextPortraitRotation = 0f;
                _visualPage = 0;
                _nextVisualRotation = 0f;
            }

            private void OnEnable() => TooltipRuntimeScheduler.Register(this);

            private void OnDisable()
            {
                _weaponIconsBatch.Cancel();
                _weaponModIconsBatch.Cancel();
                _equipmentIconsBatch.Cancel();
                TooltipRuntimeScheduler.Unregister(this);
            }

            private sealed class EquipmentPage
            {
                internal string Label;
                internal bool ConditionSatisfied;
                internal bool StatusAvailable;
                internal bool IsExclusive;
                internal RequirementVisualKind VisualKind;
                internal readonly List<string> TemplateIds = new List<string>();
            }

            private sealed class WeaponModPage
            {
                internal string Label;
                internal bool IsExclusive;
                internal RequirementVisualKind VisualKind;
                internal readonly List<string> TemplateIds = new List<string>();
            }

            private enum RequirementVisualKind
            {
                Supported,
                Disabled,
                Special
            }

            internal void Initialize(
                ObjectivePreviewModel model,
                TMP_Text styleSource,
                RectTransform anchor,
                Canvas canvas,
                Inventory inventory,
                Sprite conditionIcon, Func<int> revision, Func<double?> progress)
            {
                _version++;
                _model = model;
                _inventory = inventory;
                _font = styleSource != null ? styleSource.font : null;

                Vector2 available = TooltipFrame.Available(canvas);
                float width = TooltipLayout.Width(available.x, 560f);
                float bodyWidth = width - VisualWidth - 42f;
                WeaponSlotCount = Math.Clamp((int)((bodyWidth + 6f) / WeaponCellSpacing), 2, 4);
                BuildEquipmentPages();
                BuildWeaponModPages();
                RectTransform panel = GetComponent<RectTransform>();
                RectTransform detailsRoot = CreateRect("Details", panel);
                var strips = new TooltipStrips();
                strips.Register(model.Combat.WeaponTemplateIds.Count > 0, RequirementRowHeight,
                    bottom => CreateWeaponRow(model, detailsRoot, bottom));
                strips.Register(_weaponModPages.Count > 0, RequirementRowHeight,
                    bottom => CreateWeaponModRow(detailsRoot, bottom));
                strips.Register(_equipmentPages.Count > 0, RequirementRowHeight,
                    bottom => CreateEquipmentRow(detailsRoot, bottom));

                float panelHeight = TooltipLayout.Height(340f + strips.Height, available.y, 194f + strips.Height);
                TooltipFrame.Size(panel, canvas, width, panelHeight);

                bool isShot = model.Kind == ObjectivePreviewKind.Shot;
                RectTransform visualRoot = CreateRect("Visual", panel);
                visualRoot.anchorMin = new Vector2(0f, 0f);
                visualRoot.anchorMax = new Vector2(0f, 1f);
                visualRoot.pivot = new Vector2(0f, 0.5f);
                visualRoot.anchoredPosition = new Vector2(12f, 0f);
                visualRoot.sizeDelta = new Vector2(VisualWidth, -24f);

                RectTransform primaryVisual = CreateRect("PrimaryVisual", visualRoot);
                Stretch(primaryVisual, 0f);
                _primaryVisual = primaryVisual.gameObject;
                _visualPages.Add(_primaryVisual);

                string portraitName = string.Empty;
                if (isShot)
                {
                    BodyPartDiagramFactory.Build(
                        primaryVisual,
                        model.Combat.BodyParts,
                        VisualWidth,
                        panelHeight - 38f);
                }
                else
                {
                    _portraitImage = CreateImage("Portrait", primaryVisual);
                    Stretch(_portraitImage.rectTransform, 0f);
                    _portraitImage.color = Color.white;
                    _portraitImage.preserveAspect = true;
                    _portraitImage.enabled = false;

                    _portraitFallback = CreateText(
                        "PortraitFallback",
                        primaryVisual,
                        TextAlignmentOptions.Center,
                        34f,
                        new Color(0.78f, 0.78f, 0.72f));
                    Stretch(_portraitFallback.rectTransform, 0f);
                    _portraitFallback.text = UiText.Kill;

                    _rotateAnyPortrait = IsAnyTarget(model.Combat);
                    if (_rotateAnyPortrait)
                    {
                        portraitName = UiText.Any;
                        RotatePortrait();
                        _nextPortraitRotation = Time.unscaledTime + Settings.ItemRotationInterval;
                    }
                    else
                    {
                        string seed = model.ConditionId + "|" +
                            string.Join(",", model.Combat.WeaponTemplateIds.ToArray());
                        if (CombatPortraitProvider.TryGetPortraits(
                            model.Combat,
                            seed,
                            out List<Sprite> portraits,
                            out portraitName, _portraitLabels))
                        {
                            _portraitCarousel.AddRange(portraits);
                            _rotatePortraits = _portraitCarousel.Count > 1;
                            if (model.Combat.SavageRoles.Count > 1)
                            {
                                _portraitImage.rectTransform.offsetMin = new Vector2(0, 28);
                                _portraitCaption = CreateText("Role", primaryVisual, TextAlignmentOptions.Center,
                                    16, new Color(.86f,.82f,.67f));
                                var caption = _portraitCaption.rectTransform;
                                caption.anchorMin = Vector2.zero;
                                caption.anchorMax = new Vector2(1,0);
                                caption.pivot = new Vector2(.5f,0);
                                caption.anchoredPosition = Vector2.zero;
                                caption.sizeDelta = new Vector2(0,28);
                                _portraitCaption.enableAutoSizing = true;
                                _portraitCaption.fontSizeMin = 11;
                                _portraitCaption.fontSizeMax = 16;
                                _portraitCaption.enableWordWrapping = false;
                                _portraitCaption.overflowMode = TextOverflowModes.Ellipsis;
                            }
                            ApplyPortrait(_portraitCarousel[0]);
                            _nextPortraitRotation = Time.unscaledTime + Settings.ItemRotationInterval;
                        }
                    }
                }

                if (BodyPartDiagramFactory.HasKillBodyPartRequirement(model))
                {
                    RectTransform hitLocationVisual = CreateRect("HitLocationVisual", visualRoot);
                    Stretch(hitLocationVisual, 0f);
                    GameObject diagram = BodyPartDiagramFactory.Build(
                        hitLocationVisual,
                        model.Combat.BodyParts,
                        VisualWidth - 20f,
                        panelHeight - 86f);
                    if (diagram != null)
                    {
                        TMP_Text caption = CreateText(
                            "HitLocationCaption",
                            hitLocationVisual,
                            TextAlignmentOptions.Bottom,
                            15f,
                            new Color(0.96f, 0.42f, 0.30f));
                        caption.rectTransform.anchorMin = new Vector2(0f, 0f);
                        caption.rectTransform.anchorMax = new Vector2(1f, 0f);
                        caption.rectTransform.pivot = new Vector2(0.5f, 0f);
                        caption.rectTransform.anchoredPosition = new Vector2(0f, 4f);
                        caption.rectTransform.sizeDelta = new Vector2(0f, 22f);
                        caption.text = UiText.RequiredHitZones;
                        hitLocationVisual.gameObject.SetActive(false);
                        _visualPages.Add(hitLocationVisual.gameObject);
                    }
                    else
                    {
                        UnityEngine.Object.Destroy(hitLocationVisual.gameObject);
                    }
                }

                if (model.Status != null &&
                    HealthEffectIconResolver.TryGetPrimaryStatusSprite(
                        model.Status,
                        conditionIcon,
                        out Sprite nativeStatusSprite))
                {
                    RectTransform statusIconVisual = CreateRect("StatusIconVisual", visualRoot);
                    Stretch(statusIconVisual, 0f);

                    Image statusIcon = CreateImage("NativeStatusIcon", statusIconVisual);
                    statusIcon.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                    statusIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    statusIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    statusIcon.rectTransform.anchoredPosition = new Vector2(0f, 12f);
                    statusIcon.rectTransform.sizeDelta = GetCrispNativeIconSize(nativeStatusSprite);
                    statusIcon.sprite = nativeStatusSprite;
                    statusIcon.color = Color.white;
                    statusIcon.preserveAspect = true;

                    TMP_Text caption = CreateText(
                        "StatusIconCaption",
                        statusIconVisual,
                        TextAlignmentOptions.Bottom,
                        16f,
                        new Color(0.88f, 0.66f, 0.35f));
                    caption.rectTransform.anchorMin = new Vector2(0f, 0f);
                    caption.rectTransform.anchorMax = new Vector2(1f, 0f);
                    caption.rectTransform.pivot = new Vector2(0.5f, 0f);
                    caption.rectTransform.anchoredPosition = new Vector2(0f, 18f);
                    caption.rectTransform.sizeDelta = new Vector2(0f, 26f);
                    caption.text = GetPrimaryStatusLabel(model.Status);

                    statusIconVisual.gameObject.SetActive(false);
                    _visualPages.Add(statusIconVisual.gameObject);
                }

                if (model.Combat.HasArea && DynamicMapsBridge.IsAvailable &&
                    AreaGeometryProvider.TryResolveCombat(
                        model.Combat,
                        model.MapInternalNames,
                        out List<ObjectiveAreaPreview> areas))
                {
                    _areaPreview = areas[0];
                    foreach (ObjectiveAreaPreview area in areas)
                    {
                        GameObject visual = AreaMapPreviewFactory.Build(visualRoot, area, _font);
                        if (visual != null)
                        {
                            visual.SetActive(false);
                            _visualPages.Add(visual);
                        }
                    }
                }
                if (_visualPages.Count > 1)
                {
                    _visualPage = 0;
                    _nextVisualRotation = Time.unscaledTime + Settings.ItemRotationInterval;
                }

                detailsRoot.SetAsLastSibling();
                detailsRoot.anchorMin = new Vector2(0f, 0f);
                detailsRoot.anchorMax = new Vector2(1f, 1f);
                detailsRoot.offsetMin = new Vector2(VisualWidth + 28f, 12f);
                detailsRoot.offsetMax = new Vector2(-14f, -12f);

                RectTransform titleViewport = CreateRect("TitleViewport", detailsRoot);
                titleViewport.gameObject.AddComponent<RectMask2D>();
                titleViewport.anchorMin = new Vector2(0f, 1f);
                titleViewport.anchorMax = new Vector2(1f, 1f);
                titleViewport.pivot = new Vector2(0.5f, 1f);
                titleViewport.sizeDelta = new Vector2(0f, 38f);
                titleViewport.anchoredPosition = Vector2.zero;

                TMP_Text title = CreateText(
                    "Title",
                    titleViewport,
                    TextAlignmentOptions.MidlineLeft,
                    24f,
                    new Color(0.86f, 0.82f, 0.67f));
                title.rectTransform.anchorMin = new Vector2(0f, 0f);
                title.rectTransform.anchorMax = new Vector2(0f, 1f);
                title.rectTransform.pivot = new Vector2(0f, 0.5f);
                title.rectTransform.sizeDelta = new Vector2(0f, 0f);
                title.enableWordWrapping = false;
                title.overflowMode = TextOverflowModes.Overflow;
                if (!isShot && model.Combat.SavageRoles.Count == 1)
                    portraitName = CombatPortraitProvider.GetDisplayName(model.Combat.SavageRoles[0]);
                title.text = BuildTitle(model, portraitName);
                ScrollingTitle.Attach(title, titleViewport);
                var doc = BuildDetails(model, title.text, revision, progress);
                var body = TooltipBody.Create(panel, doc, _font, bodyWidth, conditionIcon);
                body.Mount(detailsRoot, 0f, 0f, 46f, 8f + strips.Height);
                strips.Mount();
            }

            private static Vector2 GetCrispNativeIconSize(Sprite sprite)
            {
                if (sprite == null)
                {
                    return new Vector2(32f, 32f);
                }

                // HUD status sprites are intentionally small. Showing them at
                // their source-pixel size avoids the heavy bilinear blur caused
                // by the former fixed 88 px preview.
                float width = Mathf.Max(1f, sprite.rect.width);
                float height = Mathf.Max(1f, sprite.rect.height);
                float shrink = Mathf.Min(1f, 56f / Mathf.Max(width, height));
                return new Vector2(
                    Mathf.Round(width * shrink),
                    Mathf.Round(height * shrink));
            }

            private void CreateWeaponRow(
                ObjectivePreviewModel model,
                RectTransform parent,
                float bottomOffset)
            {
                if (model.Combat.WeaponTemplateIds.Count == 0)
                {
                    return;
                }

                TMP_Text label = CreateText(
                    "WeaponLabel",
                    parent,
                    TextAlignmentOptions.BottomLeft,
                    15f,
                    model.Combat.WeaponTemplateIds.Count == 1
                        ? RequirementColor(RequirementVisualKind.Supported)
                        : RequirementColor(RequirementVisualKind.Special));
                label.rectTransform.anchorMin = new Vector2(0f, 0f);
                label.rectTransform.anchorMax = new Vector2(1f, 0f);
                label.rectTransform.pivot = new Vector2(0f, 0f);
                label.rectTransform.anchoredPosition = new Vector2(0f, bottomOffset + 92f);
                label.rectTransform.sizeDelta = new Vector2(0f, 22f);
                label.text = model.Combat.WeaponTemplateIds.Count == 1 ? UiText.RequiredWeapon : UiText.ChooseWeapon;

                int count = Math.Min(WeaponSlotCount, model.Combat.WeaponTemplateIds.Count);
                for (int i = 0; i < count; i++)
                {
                    Image cell = CreateImage("Weapon" + i, parent);
                    RectTransform rect = cell.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.zero;
                    rect.pivot = Vector2.zero;
                    rect.sizeDelta = new Vector2(WeaponCellSize, WeaponCellSize);
                    rect.anchoredPosition = new Vector2(i * WeaponCellSpacing, bottomOffset + 2f);
                    cell.color = new Color(0.14f, 0.14f, 0.13f, 0.96f);
                    var border = cell.gameObject.AddComponent<Outline>();
                    border.effectColor = model.Combat.WeaponTemplateIds.Count == 1
                        ? RequirementColor(RequirementVisualKind.Supported)
                        : RequirementColor(RequirementVisualKind.Special);
                    border.effectDistance = new Vector2(1f, -1f);

                    Image icon = CreateImage("Icon", rect);
                    Stretch(icon.rectTransform, 4f);
                    icon.enabled = false;

                    TMP_Text fallback = CreateText(
                        "Fallback",
                        rect,
                        TextAlignmentOptions.Center,
                        12f,
                        new Color(0.78f, 0.76f, 0.67f));
                    Stretch(fallback.rectTransform, 5f);
                    fallback.text = UiText.Loading;
                    _weaponCells.Add(cell);
                    _weaponIcons.Add(icon);
                    _weaponFallbacks.Add(fallback);
                }

                if (model.Combat.WeaponTemplateIds.Count > WeaponSlotCount)
                {
                    _weaponPageText = CreateText(
                        "WeaponPage",
                        parent,
                        TextAlignmentOptions.BottomRight,
                        14f,
                        new Color(0.72f, 0.72f, 0.68f));
                    _weaponPageText.rectTransform.anchorMin = new Vector2(0f, 0f);
                    _weaponPageText.rectTransform.anchorMax = new Vector2(1f, 0f);
                    _weaponPageText.rectTransform.pivot = new Vector2(1f, 0f);
                    _weaponPageText.rectTransform.anchoredPosition = new Vector2(0f, bottomOffset + 92f);
                    _weaponPageText.rectTransform.sizeDelta = new Vector2(0f, 22f);
                }

                _weaponPage = 0;
                ShowWeaponPage();
            }

            private void ShowWeaponPage()
            {
                if (_model == null || _model.Combat == null || _weaponIcons.Count == 0)
                {
                    return;
                }

                IList<string> templateIds = _model.Combat.WeaponTemplateIds;
                int start = _weaponPage * WeaponSlotCount;
                _weaponIconsBatch.Cancel();
                _weaponRenderVersion++;
                _weaponLoad.Begin(Math.Min(WeaponSlotCount, templateIds.Count - start),
                    Time.unscaledTime, Settings.ItemRotationInterval);
                for (int slot = 0; slot < _weaponIcons.Count; slot++)
                {
                    int itemIndex = start + slot;
                    bool visible = itemIndex < templateIds.Count;
                    _weaponCells[slot].gameObject.SetActive(visible);
                    Image icon = _weaponIcons[slot];
                    TMP_Text fallback = _weaponFallbacks[slot];
                    icon.sprite = null;
                    icon.enabled = false;
                    fallback.gameObject.SetActive(visible);
                    if (visible)
                    {
                        string templateId = templateIds[itemIndex];
                        TooltipItemLink.Bind(_weaponCells[slot], templateId);
                        fallback.text = SafeEquipmentName(templateId);
                        if (ItemIconCache.TryGet(templateId, out Sprite cached))
                        {
                            ApplyEquipmentIcon(icon, fallback, cached);
                            _weaponLoad.Complete(_weaponRenderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                        }
                        else
                        {
                            RequestWeaponIcon(
                                templateId,
                                icon,
                                fallback,
                                _version,
                                _weaponRenderVersion);
                        }
                    }
                }


                if (_weaponPageText != null)
                {
                    int end = Math.Min(start + WeaponSlotCount, templateIds.Count);
                    _weaponPageText.text = string.Format("{0}–{1}/{2}", start + 1, end, templateIds.Count);
                }

                PrefetchNextWeaponPage(templateIds);
            }

            private void RequestWeaponIcon(
                string templateId,
                Image target,
                TMP_Text fallback,
                int version,
                int renderVersion)
            {
                _weaponIconsBatch.Request(templateId, sprite =>
                {
                    if (this == null || version != _version)
                    {
                        return;
                    }

                    if (renderVersion != _weaponRenderVersion || target == null || fallback == null)
                    {
                        return;
                    }

                    if (sprite != null)
                    {
                        ApplyEquipmentIcon(target, fallback, sprite);
                    }
                    _weaponLoad.Complete(renderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                }, true);
            }

            private void PrefetchNextWeaponPage(IList<string> templateIds)
            {
                if (templateIds == null || templateIds.Count <= WeaponSlotCount)
                {
                    return;
                }

                int pageCount = (templateIds.Count + WeaponSlotCount - 1) / WeaponSlotCount;
                int nextPage = (_weaponPage + 1) % pageCount;
                int start = nextPage * WeaponSlotCount;
                int end = Math.Min(start + WeaponSlotCount, templateIds.Count);
                for (int index = start; index < end; index++)
                {
                    if (!ItemIconCache.TryGet(templateIds[index], out Sprite ignored))
                    {
                        ItemIconCache.Request(templateIds[index], null, false);
                    }
                }
            }

            private static void PrefetchTemplates(IList<string> templateIds)
            {
                for (int i = 0; i < templateIds.Count; i++)
                    ItemIconCache.Request(templateIds[i], null, false);
            }

            private void BuildEquipmentPages()
            {
                _equipmentPages.Clear();
                if (_model == null || _model.Combat == null)
                {
                    return;
                }

                IList<ConditionEquipment> conditions = _model.Combat.PlayerEquipmentConditions;
                for (int conditionIndex = 0; conditionIndex < conditions.Count; conditionIndex++)
                {
                    ConditionEquipment condition = conditions[conditionIndex];
                    if (condition == null)
                    {
                        continue;
                    }

                    bool statusAvailable = TryEquipmentSatisfied(condition, out bool satisfied);
                    AddEquipmentPages(
                        RuntimeApi.Groups(condition.equipmentInclusive),
                        UiText.Required,
                        false,
                        conditionIndex,
                        conditions.Count,
                        statusAvailable,
                        satisfied);
                    AddEquipmentPages(
                        RuntimeApi.Groups(condition.equipmentExclusive),
                        UiText.Forbidden,
                        true,
                        conditionIndex,
                        conditions.Count,
                        statusAvailable,
                        satisfied);
                }
            }

            private void BuildWeaponModPages()
            {
                _weaponModPages.Clear();
                if (_model == null || _model.Combat == null)
                {
                    return;
                }
                AddWeaponModPages(_model.Combat.WeaponModsInclusive, false);
                AddWeaponModPages(_model.Combat.WeaponModsExclusive, true);
            }

            private void AddWeaponModPages(
                IList<List<string>> groups,
                bool isExclusive)
            {
                if (groups == null || groups.Count == 0)
                {
                    return;
                }

                bool singletonAlternatives = groups.All(group =>
                    group == null || group.Count <= 1);
                if (singletonAlternatives)
                {
                    List<string> ids = groups
                        .Where(group => group != null && group.Count == 1)
                        .Select(group => group[0])
                        .ToList();
                    AddChunkedWeaponModPages(
                        ids,
                        isExclusive
                            ? UiText.BannedMods
                            : ids.Count == 1
                                ? UiText.RequiredMods
                                : UiText.ChooseMod,
                        isExclusive,
                        isExclusive
                            ? RequirementVisualKind.Disabled
                            : ids.Count == 1
                                ? RequirementVisualKind.Supported
                                : RequirementVisualKind.Special);
                    return;
                }

                for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
                {
                    List<string> group = groups[groupIndex];
                    if (group == null || group.Count == 0)
                    {
                        continue;
                    }
                    AddChunkedWeaponModPages(
                        group,
                        string.Format(
                            UiText.ModSet,
                            isExclusive ? UiText.Forbidden : UiText.Required,
                            groupIndex + 1,
                            groups.Count),
                        isExclusive,
                        isExclusive
                            ? RequirementVisualKind.Disabled
                            : RequirementVisualKind.Special);
                }
            }

            private void AddChunkedWeaponModPages(
                IList<string> ids,
                string label,
                bool isExclusive,
                RequirementVisualKind visualKind)
            {
                for (int start = 0; start < ids.Count; start += WeaponSlotCount)
                {
                    var page = new WeaponModPage
                    {
                        Label = label,
                        IsExclusive = isExclusive,
                        VisualKind = visualKind
                    };
                    int end = Math.Min(start + WeaponSlotCount, ids.Count);
                    for (int i = start; i < end; i++)
                    {
                        page.TemplateIds.Add(ids[i]);
                    }
                    _weaponModPages.Add(page);
                }
            }

            private void CreateWeaponModRow(RectTransform parent, float bottomOffset)
            {
                if (_weaponModPages.Count == 0)
                {
                    return;
                }

                _weaponModLabel = CreateText(
                    "WeaponModLabel",
                    parent,
                    TextAlignmentOptions.BottomLeft,
                    15f,
                    new Color(0.72f, 0.72f, 0.68f));
                _weaponModLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
                _weaponModLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
                _weaponModLabel.rectTransform.pivot = new Vector2(0f, 0f);
                _weaponModLabel.rectTransform.anchoredPosition =
                    new Vector2(0f, bottomOffset + 92f);
                _weaponModLabel.rectTransform.sizeDelta = new Vector2(-56f, 22f);
                _weaponModLabel.enableAutoSizing = true;
                _weaponModLabel.fontSizeMin = 11;
                _weaponModLabel.fontSizeMax = 15;
                _weaponModLabel.enableWordWrapping = false;

                for (int i = 0; i < WeaponSlotCount; i++)
                {
                    Image cell = CreateImage("WeaponMod" + i, parent);
                    RectTransform rect = cell.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.zero;
                    rect.pivot = Vector2.zero;
                    rect.sizeDelta = new Vector2(WeaponCellSize, WeaponCellSize);
                    rect.anchoredPosition = new Vector2(
                        i * WeaponCellSpacing,
                        bottomOffset + 2f);
                    cell.color = new Color(0.14f, 0.14f, 0.13f, 0.96f);
                    Outline border = cell.gameObject.AddComponent<Outline>();
                    border.effectDistance = new Vector2(1f, -1f);

                    Image icon = CreateImage("Icon", rect);
                    Stretch(icon.rectTransform, 4f);
                    icon.enabled = false;

                    TMP_Text fallback = CreateText(
                        "Fallback",
                        rect,
                        TextAlignmentOptions.Center,
                        13f,
                        new Color(0.78f, 0.76f, 0.67f));
                    Stretch(fallback.rectTransform, 4f);
                    fallback.text = UiText.Mod;

                    TMP_Text banMark = CreateText(
                        "BanMark",
                        rect,
                        TextAlignmentOptions.TopRight,
                        23f,
                        new Color(0.96f, 0.22f, 0.16f, 1f));
                    RectTransform banRect = banMark.rectTransform;
                    banRect.anchorMin = new Vector2(0.56f, 0.56f);
                    banRect.anchorMax = Vector2.one;
                    banRect.offsetMin = Vector2.zero;
                    banRect.offsetMax = new Vector2(-3f, -1f);
                    banMark.text = "×";
                    banMark.fontStyle = FontStyles.Bold;
                    banMark.outlineWidth = 0.18f;
                    banMark.outlineColor = new Color32(20, 20, 20, 235);
                    banMark.gameObject.SetActive(false);

                    _weaponModCells.Add(cell);
                    _weaponModIcons.Add(icon);
                    _weaponModFallbacks.Add(fallback);
                    _weaponModBanMarks.Add(banMark);
                    _weaponModBorders.Add(border);
                }

                _weaponModPageText = CreateText(
                    "WeaponModPage",
                    parent,
                    TextAlignmentOptions.BottomRight,
                    14f,
                    new Color(0.72f, 0.72f, 0.68f));
                _weaponModPageText.rectTransform.anchorMin = new Vector2(0f, 0f);
                _weaponModPageText.rectTransform.anchorMax = new Vector2(1f, 0f);
                _weaponModPageText.rectTransform.pivot = new Vector2(1f, 0f);
                _weaponModPageText.rectTransform.anchoredPosition =
                    new Vector2(0f, bottomOffset + 92f);
                _weaponModPageText.rectTransform.sizeDelta = new Vector2(0f, 22f);

                _weaponModPage = 0;
                ShowWeaponModPage();
            }

            private void ShowWeaponModPage()
            {
                if (_weaponModPages.Count == 0 || _weaponModIcons.Count == 0)
                {
                    return;
                }

                WeaponModPage page = _weaponModPages[_weaponModPage];
                Color ruleColor = RequirementColor(page.VisualKind);
                _weaponModLabel.text = page.Label;
                _weaponModLabel.color = ruleColor;
                _weaponModIconsBatch.Cancel();
                _weaponModRenderVersion++;
                _weaponModLoad.Begin(page.TemplateIds.Count, Time.unscaledTime, Settings.ItemRotationInterval);

                for (int slot = 0; slot < _weaponModIcons.Count; slot++)
                {
                    bool visible = slot < page.TemplateIds.Count;
                    _weaponModCells[slot].gameObject.SetActive(visible);
                    _weaponModBorders[slot].effectColor = ruleColor;
                    Image icon = _weaponModIcons[slot];
                    TMP_Text fallback = _weaponModFallbacks[slot];
                    TMP_Text banMark = _weaponModBanMarks[slot];
                    icon.sprite = null;
                    icon.enabled = false;
                    fallback.gameObject.SetActive(visible);
                    banMark.gameObject.SetActive(visible && page.IsExclusive);
                    if (!visible)
                    {
                        continue;
                    }

                    string templateId = page.TemplateIds[slot];
                    TooltipItemLink.Bind(_weaponModCells[slot], templateId, !page.IsExclusive);
                    fallback.text = SafeEquipmentName(templateId);
                    if (ItemIconCache.TryGet(templateId, out Sprite cached))
                    {
                        ApplyEquipmentIcon(icon, fallback, cached);
                        _weaponModLoad.Complete(_weaponModRenderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                    }
                    else
                    {
                        RequestWeaponModIcon(
                            templateId,
                            icon,
                            fallback,
                            _version,
                            _weaponModRenderVersion);
                    }
                }

                _weaponModPageText.text = _weaponModPages.Count > 1
                    ? string.Format("{0}/{1}", _weaponModPage + 1, _weaponModPages.Count)
                    : string.Empty;
                if (_weaponModPages.Count > 1)
                    PrefetchTemplates(_weaponModPages[(_weaponModPage + 1) % _weaponModPages.Count].TemplateIds);
            }

            private void RequestWeaponModIcon(
                string templateId,
                Image icon,
                TMP_Text fallback,
                int version,
                int renderVersion)
            {
                _weaponModIconsBatch.Request(templateId, sprite =>
                {
                    if (this == null || version != _version ||
                        renderVersion != _weaponModRenderVersion ||
                        icon == null || fallback == null)
                    {
                        return;
                    }
                    ApplyEquipmentIcon(icon, fallback, sprite);
                    _weaponModLoad.Complete(renderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                }, true);
            }

            private void AddEquipmentPages(
                string[][] groups,
                string ruleKind,
                bool isExclusive,
                int conditionIndex,
                int conditionCount,
                bool statusAvailable,
                bool satisfied)
            {
                if (groups == null || groups.Length == 0)
                {
                    return;
                }

                string conditionSuffix = conditionCount > 1
                    ? string.Format(" {0}/{1}", conditionIndex + 1, conditionCount)
                    : string.Empty;
                bool alternatives = true;
                for (int i = 0; i < groups.Length; i++)
                {
                    if (groups[i] != null && groups[i].Length > 1)
                    {
                        alternatives = false;
                        break;
                    }
                }

                if (alternatives)
                {
                    var ids = new List<string>();
                    for (int i = 0; i < groups.Length; i++)
                    {
                        if (groups[i] != null && groups[i].Length == 1 &&
                            !string.IsNullOrEmpty(groups[i][0]))
                        {
                            ids.Add(groups[i][0]);
                        }
                    }
                    AddChunkedEquipmentPages(
                        ids,
                        UiText.GearPrefix + (!isExclusive
                            ? ids.Count == 1
                                ? UiText.Required
                                : UiText.AnyOne
                            : UiText.Forbidden) + conditionSuffix,
                        statusAvailable,
                        satisfied,
                        isExclusive,
                        isExclusive
                            ? RequirementVisualKind.Disabled
                            : ids.Count == 1
                                ? RequirementVisualKind.Supported
                                : RequirementVisualKind.Special);
                    return;
                }

                for (int groupIndex = 0; groupIndex < groups.Length; groupIndex++)
                {
                    string[] group = groups[groupIndex];
                    if (group == null || group.Length == 0)
                    {
                        continue;
                    }
                    var ids = new List<string>();
                    for (int i = 0; i < group.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(group[i]))
                        {
                            ids.Add(group[i]);
                        }
                    }
                    AddChunkedEquipmentPages(
                        ids,
                        string.Format(
                            UiText.GearSet,
                            ruleKind,
                            groupIndex + 1,
                            groups.Length,
                            conditionSuffix),
                        statusAvailable,
                        satisfied,
                        isExclusive,
                        isExclusive
                            ? RequirementVisualKind.Disabled
                            : RequirementVisualKind.Special);
                }
            }

            private void AddChunkedEquipmentPages(
                IList<string> ids,
                string label,
                bool statusAvailable,
                bool satisfied,
                bool isExclusive,
                RequirementVisualKind visualKind)
            {
                for (int start = 0; start < ids.Count; start += WeaponSlotCount)
                {
                    var page = new EquipmentPage
                    {
                        Label = label,
                        StatusAvailable = statusAvailable,
                        ConditionSatisfied = satisfied,
                        IsExclusive = isExclusive,
                        VisualKind = visualKind
                    };
                    int end = Math.Min(start + WeaponSlotCount, ids.Count);
                    for (int i = start; i < end; i++)
                    {
                        page.TemplateIds.Add(ids[i]);
                    }
                    _equipmentPages.Add(page);
                }
            }

            private bool TryEquipmentSatisfied(ConditionEquipment condition, out bool satisfied)
            {
                satisfied = false;
                if (_inventory == null || condition == null)
                {
                    return false;
                }
                try
                {
                    satisfied = new ConditionEquipmentProgressChecker(condition).Test(_inventory);
                    return true;
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Unable to evaluate player equipment rule: " + ex.Message);
                    return false;
                }
            }

            private string BuildEquipmentProblemDetails(IList<ConditionEquipment> conditions)
            {
                var messages = new List<string>();
                for (int conditionIndex = 0; conditionIndex < conditions.Count; conditionIndex++)
                {
                    ConditionEquipment condition = conditions[conditionIndex];
                    if (condition == null ||
                        !TryEquipmentSatisfied(condition, out bool conditionSatisfied) ||
                        conditionSatisfied ||
                        !TryGetPlayerEquipment(condition, out List<string> equipped))
                    {
                        continue;
                    }

                    string[][] exclusive = RuntimeApi.Groups(condition.equipmentExclusive);
                    if (exclusive != null)
                    {
                        var conflicts = new List<string>();
                        for (int groupIndex = 0; groupIndex < exclusive.Length; groupIndex++)
                        {
                            string[] group = exclusive[groupIndex];
                            if (group != null && group.Length > 0 &&
                                group.All(templateId => equipped.Contains(templateId)))
                            {
                                conflicts.AddRange(group);
                            }
                        }
                        if (conflicts.Count > 0)
                        {
                            messages.Add(UiText.GearConflict +
                                FormatEquipmentNamesLines(conflicts));
                        }
                    }

                    string[][] inclusive = RuntimeApi.Groups(condition.equipmentInclusive);
                    if (inclusive == null || inclusive.Length == 0)
                    {
                        continue;
                    }

                    var missingByGroup = new List<List<string>>();
                    bool oneGroupSatisfied = false;
                    for (int groupIndex = 0; groupIndex < inclusive.Length; groupIndex++)
                    {
                        string[] group = inclusive[groupIndex];
                        if (group == null || group.Length == 0)
                        {
                            continue;
                        }
                        List<string> missing = group
                            .Where(templateId => !IsRequiredEquipmentPresent(
                                templateId,
                                equipped,
                                condition.TargetIsCategory))
                            .ToList();
                        if (missing.Count == 0)
                        {
                            oneGroupSatisfied = true;
                            break;
                        }
                        missingByGroup.Add(missing);
                    }
                    if (oneGroupSatisfied || missingByGroup.Count == 0)
                    {
                        continue;
                    }

                    bool singletonAlternatives = inclusive.All(group =>
                        group == null || group.Length <= 1);
                    if (singletonAlternatives)
                    {
                        IEnumerable<string> alternatives = inclusive
                            .Where(group => group != null && group.Length == 1)
                            .Select(group => group[0]);
                        messages.Add(UiText.OneOf + FormatEquipmentNames(alternatives));
                    }
                    else
                    {
                        List<string> closestMissing = missingByGroup
                            .OrderBy(group => group.Count)
                            .First();
                        messages.Add(UiText.StillMissing +
                            FormatEquipmentNames(closestMissing));
                    }
                }
                return string.Join("\n", messages.ToArray());
            }

            private bool TryGetPlayerEquipment(
                ConditionEquipment condition,
                out List<string> equipped)
            {
                equipped = null;
                if (_inventory == null || condition == null)
                {
                    return false;
                }
                try
                {
                    equipped = condition.IncludeNotEquippedItems
                        ? _inventory.GetPlayerItems(EPlayerItems.Equipment)
                            .Select(item => item.StringTemplateId)
                            .ToList()
                        : new List<string>(_inventory.EquippedInSlotsTemplateIds);
                    return true;
                }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.LogDebug("Unable to enumerate player equipment: " + ex.Message);
                    return false;
                }
            }

            private static bool IsRequiredEquipmentPresent(
                string templateId,
                IList<string> equipped,
                bool targetIsCategory)
            {
                if (equipped.Contains(templateId))
                {
                    return true;
                }
                if (!targetIsCategory)
                {
                    return false;
                }
                try
                {
                    IBaseHandbook handbook = Singleton<IBaseHandbook>.Instance;
                    return handbook != null && equipped.Any(value =>
                        handbook.IsChildOf(value, templateId));
                }
                catch
                {
                    return false;
                }
            }

            private static string FormatEquipmentNames(IEnumerable<string> templateIds)
            {
                const int maximumNames = 4;
                List<string> ids = templateIds
                    .Where(value => !string.IsNullOrEmpty(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var names = new List<string>();
                int shown = Math.Min(maximumNames, ids.Count);
                for (int i = 0; i < shown; i++)
                {
                    names.Add(SafeEquipmentDisplayName(ids[i]));
                }
                string result = string.Join(" / ", names.ToArray());
                if (ids.Count > shown)
                {
                    result += string.Format(UiText.Total, ids.Count);
                }
                return result;
            }

            private static string FormatEquipmentNamesLines(IEnumerable<string> templateIds)
            {
                List<string> names = templateIds
                    .Where(value => !string.IsNullOrEmpty(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(value => "  • " + SafeEquipmentDisplayName(value))
                    .ToList();
                return string.Join("\n", names.ToArray());
            }

            private static string BuildWeaponModDetails(CombatObjectivePreview combat)
            {
                var lines = new List<string>();
                AddWeaponModDetailLine(lines, combat.WeaponModsInclusive, false);
                AddWeaponModDetailLine(lines, combat.WeaponModsExclusive, true);
                return string.Join("\n", lines.ToArray());
            }

            private static void AddWeaponModDetailLine(
                List<string> lines,
                IList<List<string>> groups,
                bool isExclusive)
            {
                if (groups == null || groups.Count == 0)
                {
                    return;
                }

                bool singletonAlternatives = groups.All(group =>
                    group == null || group.Count <= 1);
                if (singletonAlternatives)
                {
                    IEnumerable<string> ids = groups
                        .Where(group => group != null && group.Count == 1)
                        .Select(group => group[0]);
                    lines.Add((isExclusive
                        ? UiText.DoNotInstall
                        : UiText.InstallOne) + FormatEquipmentNames(ids));
                    return;
                }

                List<string> firstGroup = groups.FirstOrDefault(group =>
                    group != null && group.Count > 0);
                if (firstGroup == null)
                {
                    return;
                }
                string suffix = groups.Count > 1
                    ? string.Format(UiText.MoreSets, groups.Count - 1)
                    : string.Empty;
                lines.Add((isExclusive
                    ? UiText.ForbiddenTogether
                    : UiText.RequiredTogether) +
                    FormatEquipmentNames(firstGroup) + suffix);
            }

            private static string SafeEquipmentDisplayName(string templateId)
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

            private static Color RequirementColor(RequirementVisualKind kind)
            {
                switch (kind)
                {
                    case RequirementVisualKind.Disabled:
                        return new Color(0.86f, 0.25f, 0.18f, 0.96f);
                    case RequirementVisualKind.Supported:
                        return new Color(0.39f, 0.78f, 0.24f, 0.96f);
                    default:
                        return new Color(0.90f, 0.72f, 0.24f, 0.96f);
                }
            }

            private static string Colorize(string text, Color color)
            {
                return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" +
                    text + "</color>";
            }

            private void CreateEquipmentRow(RectTransform parent, float bottomOffset)
            {
                if (_equipmentPages.Count == 0)
                {
                    return;
                }

                _equipmentLabel = CreateText(
                    "EquipmentLabel",
                    parent,
                    TextAlignmentOptions.BottomLeft,
                    15f,
                    new Color(0.72f, 0.72f, 0.68f));
                _equipmentLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
                _equipmentLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
                _equipmentLabel.rectTransform.pivot = new Vector2(0f, 0f);
                _equipmentLabel.rectTransform.anchoredPosition = new Vector2(0f, bottomOffset + 92f);
                _equipmentLabel.rectTransform.sizeDelta = new Vector2(0f, 22f);

                for (int i = 0; i < WeaponSlotCount; i++)
                {
                    Image cell = CreateImage("Equipment" + i, parent);
                    RectTransform rect = cell.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.zero;
                    rect.pivot = Vector2.zero;
                    rect.sizeDelta = new Vector2(WeaponCellSize, WeaponCellSize);
                    rect.anchoredPosition = new Vector2(i * WeaponCellSpacing, bottomOffset + 2f);
                    cell.color = new Color(0.14f, 0.14f, 0.13f, 0.96f);
                    Outline border = cell.gameObject.AddComponent<Outline>();
                    border.effectDistance = new Vector2(1f, -1f);

                    Image icon = CreateImage("Icon", rect);
                    Stretch(icon.rectTransform, 4f);
                    icon.enabled = false;

                    TMP_Text fallback = CreateText(
                        "Fallback",
                        rect,
                        TextAlignmentOptions.Center,
                        13f,
                        new Color(0.78f, 0.76f, 0.67f));
                    Stretch(fallback.rectTransform, 4f);
                    fallback.text = UiText.Gear;

                    TMP_Text banMark = CreateText(
                        "BanMark",
                        rect,
                        TextAlignmentOptions.TopRight,
                        23f,
                        new Color(0.96f, 0.22f, 0.16f, 1f));
                    RectTransform banRect = banMark.rectTransform;
                    banRect.anchorMin = new Vector2(0.56f, 0.56f);
                    banRect.anchorMax = Vector2.one;
                    banRect.offsetMin = Vector2.zero;
                    banRect.offsetMax = new Vector2(-3f, -1f);
                    banMark.text = "×";
                    banMark.fontStyle = FontStyles.Bold;
                    banMark.outlineWidth = 0.18f;
                    banMark.outlineColor = new Color32(20, 20, 20, 235);
                    banMark.gameObject.SetActive(false);

                    _equipmentCells.Add(cell);
                    _equipmentIcons.Add(icon);
                    _equipmentFallbacks.Add(fallback);
                    _equipmentBanMarks.Add(banMark);
                    _equipmentBorders.Add(border);
                }

                _equipmentPageText = CreateText(
                    "EquipmentPage",
                    parent,
                    TextAlignmentOptions.BottomRight,
                    14f,
                    new Color(0.72f, 0.72f, 0.68f));
                _equipmentPageText.rectTransform.anchorMin = new Vector2(0f, 0f);
                _equipmentPageText.rectTransform.anchorMax = new Vector2(1f, 0f);
                _equipmentPageText.rectTransform.pivot = new Vector2(1f, 0f);
                _equipmentPageText.rectTransform.anchoredPosition = new Vector2(0f, bottomOffset + 92f);
                _equipmentPageText.rectTransform.sizeDelta = new Vector2(0f, 22f);

                _equipmentPage = 0;
                ShowEquipmentPage();
            }

            private void ShowEquipmentPage()
            {
                if (_equipmentPages.Count == 0 || _equipmentIcons.Count == 0)
                {
                    return;
                }

                EquipmentPage page = _equipmentPages[_equipmentPage];
                UpdateEquipmentLabel(page);
                Color ruleColor = RequirementColor(page.VisualKind);

                _equipmentIconsBatch.Cancel();
                _equipmentRenderVersion++;
                _equipmentLoad.Begin(page.TemplateIds.Count, Time.unscaledTime, Settings.ItemRotationInterval);
                for (int slot = 0; slot < _equipmentIcons.Count; slot++)
                {
                    bool visible = slot < page.TemplateIds.Count;
                    _equipmentCells[slot].gameObject.SetActive(visible);
                    _equipmentBorders[slot].effectColor = ruleColor;
                    Image icon = _equipmentIcons[slot];
                    TMP_Text fallback = _equipmentFallbacks[slot];
                    TMP_Text banMark = _equipmentBanMarks[slot];
                    icon.sprite = null;
                    icon.enabled = false;
                    fallback.gameObject.SetActive(visible);
                    banMark.gameObject.SetActive(visible && page.IsExclusive);
                    if (!visible)
                    {
                        continue;
                    }

                    string templateId = page.TemplateIds[slot];
                    TooltipItemLink.Bind(_equipmentCells[slot], templateId, !page.IsExclusive);
                    fallback.text = SafeEquipmentName(templateId);
                    if (ItemIconCache.TryGet(templateId, out Sprite cached))
                    {
                        ApplyEquipmentIcon(icon, fallback, cached);
                        _equipmentLoad.Complete(_equipmentRenderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                    }
                    else
                    {
                        RequestEquipmentIcon(
                            templateId,
                            icon,
                            fallback,
                            _version,
                            _equipmentRenderVersion);
                    }
                }

                _equipmentPageText.text = _equipmentPages.Count > 1
                    ? string.Format("{0}/{1}", _equipmentPage + 1, _equipmentPages.Count)
                    : string.Empty;
                if (_equipmentPages.Count > 1)
                    PrefetchTemplates(_equipmentPages[(_equipmentPage + 1) % _equipmentPages.Count].TemplateIds);
            }

            private void RequestEquipmentIcon(
                string templateId,
                Image icon,
                TMP_Text fallback,
                int version,
                int renderVersion)
            {
                _equipmentIconsBatch.Request(templateId, sprite =>
                {
                    if (this == null || version != _version ||
                        renderVersion != _equipmentRenderVersion || icon == null || fallback == null)
                    {
                        return;
                    }
                    ApplyEquipmentIcon(icon, fallback, sprite);
                    _equipmentLoad.Complete(renderVersion, Time.unscaledTime, Settings.ItemRotationInterval);
                }, true);
            }

            private static void ApplyEquipmentIcon(Image icon, TMP_Text fallback, Sprite sprite)
            {
                if (sprite == null)
                {
                    return;
                }
                icon.sprite = sprite;
                icon.color = Color.white;
                icon.preserveAspect = true;
                icon.enabled = true;
                fallback.gameObject.SetActive(false);
            }

            private static string SafeEquipmentName(string templateId)
            {
                try
                {
                    string shortName = (templateId + " ShortName").Localized(null);
                    if (!string.IsNullOrEmpty(shortName) && shortName != templateId + " ShortName")
                        return shortName;
                    string name = (templateId + " Name").Localized(null);
                    if (!string.IsNullOrEmpty(name) && name != templateId + " Name")
                    {
                        return name.Length > 18 ? name.Substring(0, 17) + "…" : name;
                    }
                }
                catch
                {
                    // Category identifiers do not always have a loaded item template.
                }
                return UiText.GearCategory;
            }

            public void TickRuntime()
            {
                float now = Time.unscaledTime;
                int step = ObjectiveCellInput.PageStep;
                if (!ObjectiveCellInput.AutoRotate && step == 0) return;
                if (_visualPages.Count > 1 && (step != 0 || now >= _nextVisualRotation))
                {
                    _visualPages[_visualPage].SetActive(false);
                    _visualPage = HoverState.NextPage(_visualPage, _visualPages.Count, step);
                    _visualPages[_visualPage].SetActive(true);
                    _nextVisualRotation = now + Settings.ItemRotationInterval;
                }

                if (_visualPage == 0 && (_rotateAnyPortrait || _rotatePortraits) && (step != 0 || now >= _nextPortraitRotation))
                {
                    RotatePortrait();
                    _nextPortraitRotation = now + Settings.ItemRotationInterval;
                }

                if (_equipmentPages.Count > 1 && (step != 0 || _equipmentLoad.CanAdvance(now)))
                {
                    _equipmentPage = HoverState.NextPage(_equipmentPage, _equipmentPages.Count, step);
                    ShowEquipmentPage();
                }

                if (_weaponModPages.Count > 1 && (step != 0 || _weaponModLoad.CanAdvance(now)))
                {
                    _weaponModPage = HoverState.NextPage(_weaponModPage, _weaponModPages.Count, step);
                    ShowWeaponModPage();
                }

                if (_model == null || _model.Combat == null ||
                    _model.Combat.WeaponTemplateIds.Count <= WeaponSlotCount ||
                    (step == 0 && !_weaponLoad.CanAdvance(now)))
                {
                    return;
                }

                int pageCount = (_model.Combat.WeaponTemplateIds.Count + WeaponSlotCount - 1) / WeaponSlotCount;
                _weaponPage = HoverState.NextPage(_weaponPage, pageCount, step);
                ShowWeaponPage();
            }

            private void RotatePortrait()
            {
                if (_rotatePortraits)
                {
                    _portraitIndex = HoverState.NextPage(_portraitIndex, _portraitCarousel.Count, ObjectiveCellInput.PageStep);
                    ApplyPortrait(_portraitCarousel[_portraitIndex]);
                    return;
                }

                Sprite previous = _portraitImage != null ? _portraitImage.sprite : null;
                if (CombatPortraitProvider.TryGetRandomPortrait(previous, out Sprite portrait, out string ignoredName))
                {
                    ApplyPortrait(portrait);
                }
            }

            private void ApplyPortrait(Sprite portrait)
            {
                if (_portraitImage == null || portrait == null)
                {
                    return;
                }

                if (_portraitCaption != null && _portraitIndex < _portraitLabels.Count)
                    _portraitCaption.text = _portraitLabels[_portraitIndex] +
                        (_portraitCarousel.Count > 1 ? $"  {_portraitIndex+1}/{_portraitCarousel.Count}" : "");
                _portraitImage.sprite = portrait;
                _portraitImage.enabled = true;
                if (_portraitFallback != null)
                {
                    _portraitFallback.gameObject.SetActive(false);
                }
            }

            private static bool IsAnyTarget(CombatObjectivePreview combat)
            {
                return combat != null && combat.SavageRoles.Count == 0 &&
                    string.Equals(combat.Target, "Any", StringComparison.OrdinalIgnoreCase);
            }

            private string BuildTitle(ObjectivePreviewModel model, string portraitName)
            {
                if (model.Kind == ObjectivePreviewKind.Shot)
                {
                    return UiText.HitParts;
                }

                if (model.Combat.SavageRoles.Count > 1)
                    return string.Format(UiText.KillTypes, model.Combat.SavageRoles.Count);
                return string.IsNullOrEmpty(portraitName) ? UiText.KillTarget : UiText.KillPrefix + portraitName;
            }

            private void UpdateEquipmentLabel(EquipmentPage page)
            {
                string state = !page.StatusAvailable
                    ? UiText.Checking
                    : page.ConditionSatisfied ? UiText.Met : UiText.Unmet;
                Color statusColor = !page.StatusAvailable
                    ? new Color(0.55f, 0.55f, 0.52f, 0.9f)
                    : page.ConditionSatisfied
                        ? new Color(0.40f, 0.78f, 0.25f, 0.95f)
                        : new Color(0.82f, 0.34f, 0.24f, 0.95f);
                _equipmentLabel.text = page.Label + " · " +
                    Colorize(state, statusColor);
                Color ruleColor = RequirementColor(page.VisualKind);
                _equipmentLabel.color = ruleColor;
                _equipmentLabel.rectTransform.sizeDelta = new Vector2(-50, 22);
                _equipmentLabel.enableAutoSizing = true;
                _equipmentLabel.fontSizeMin = 11;
                _equipmentLabel.fontSizeMax = 15;
                _equipmentLabel.enableWordWrapping = false;
            }

            private TooltipContent BuildDetails(ObjectivePreviewModel model, string title,
                Func<int> revision, Func<double?> progress)
            {
                CombatObjectivePreview combat = model.Combat;
                var doc = new TooltipContent(title);
                doc.Bind(10, TooltipGlyph.Progress, () =>
                {
                    double? current = progress();
                    string verb = model.Kind == ObjectivePreviewKind.Shot ? UiText.Hit : UiText.Kill;
                    int total = Math.Max(1, model.RequiredCount);
                    return current.HasValue ? $"{verb}  {Math.Floor(current.Value)} / {total}" : $"{verb} × {total}";
                }, compact: true);
                if (combat.DaytimeFrom != 0 || combat.DaytimeTo != 0)
                    doc.Add(11, TooltipGlyph.Clock, $"{combat.DaytimeFrom:00}:00–{combat.DaytimeTo:00}:00", true);

                var roles = new List<string>();
                foreach (string role in combat.SavageRoles)
                    AddUniqueDisplayName(roles, CombatPortraitProvider.GetDisplayName(role));
                if (roles.Count == 0 && !string.IsNullOrEmpty(combat.Target))
                    AddUniqueDisplayName(roles, CombatPortraitProvider.GetDisplayName(combat.Target));
                bool detailed = ObjectiveCellInput.Expanded;
                if (roles.Count > 0 && (roles.Count <= 3 || detailed) &&
                    !(roles.Count == 1 && title.EndsWith(" · " + roles[0], StringComparison.Ordinal)))
                    doc.Add(15, TooltipGlyph.Target, string.Join(" / ", roles));
                else if (roles.Count > 3 && _portraitCaption == null)
                    doc.Add(15, TooltipGlyph.Target, string.Join(" / ", roles.GetRange(0, 2)) + string.Format(UiText.RoleCount, roles.Count));
                if (combat.ZoneIds.Count > 0)
                    doc.Add(22, TooltipGlyph.Map, string.Format(UiText.ZoneCount, combat.ZoneIds.Count) +
                        (_areaPreview == null ? "" : " · " + _areaPreview.DisplaySource));
                if (_weaponModPages.Count == 0 && combat.InclusiveWeaponModGroups + combat.ExclusiveWeaponModGroups > 0)
                    doc.Add(45, TooltipGlyph.Tool, string.Format(UiText.ModCounts, combat.InclusiveWeaponModGroups, combat.ExclusiveWeaponModGroups) +
                        BuildWeaponModDetails(combat));
                else if (combat.ExclusiveWeaponModGroups > 0)
                    doc.Add(7, TooltipGlyph.Warning, string.Format(UiText.ForbiddenModCount, combat.ExclusiveWeaponModGroups), true);
                if (combat.PlayerEquipmentConditions.Count > 0)
                {
                    if (_equipmentPages.Exists(p => p.IsExclusive))
                        doc.Add(7, TooltipGlyph.Warning, UiText.BannedGear, true);
                    bool initial = true;
                    doc.Bind(46, TooltipGlyph.Armor, () =>
                    {
                        if (!initial)
                        {
                            BuildEquipmentPages();
                            if (_equipmentLabel != null && _equipmentPage < _equipmentPages.Count)
                                UpdateEquipmentLabel(_equipmentPages[_equipmentPage]);
                        }
                        initial = false;
                        bool known = _equipmentPages.Count > 0 && _equipmentPages.TrueForAll(p => p.StatusAvailable);
                        bool satisfied = known && _equipmentPages.TrueForAll(p => p.ConditionSatisfied);
                        string state = !known ? UiText.Unverified : satisfied ?
                            UiText.MetGreen : UiText.UnmetRed;
                        string problem = known && !satisfied ? BuildEquipmentProblemDetails(combat.PlayerEquipmentConditions) : "";
                        return string.Format(UiText.GearState, state) + (string.IsNullOrEmpty(problem) ? "" : "\n" + problem);
                    }, revision);
                }
                return ObjectiveModules.Compose(model, doc);
            }

            private static string GetPrimaryStatusLabel(StatusObjectivePreview status)
            {
                if (status == null)
                {
                    return UiText.StatusCondition;
                }

                for (int requirementIndex = 0;
                    requirementIndex < status.Effects.Count;
                    requirementIndex++)
                {
                    StatusEffectRequirement requirement = status.Effects[requirementIndex];
                    if (requirement != null && requirement.Effects.Count > 0)
                    {
                        return StatusObjectiveFormatter.LocalizeEffect(requirement.Effects[0]);
                    }
                }

                if (status.BuffIds.Count > 0)
                {
                    return StatusObjectiveFormatter.LocalizeBuff(status.BuffIds[0]);
                }
                if (status.Times.Count > 0)
                {
                    return UiText.DurationCondition;
                }
                return UiText.StatusCondition;
            }

            private static void AddUniqueDisplayName(List<string> values, string value)
            {
                if (string.IsNullOrEmpty(value))
                {
                    return;
                }

                for (int i = 0; i < values.Count; i++)
                {
                    if (string.Equals(values[i], value, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                }
                values.Add(value);
            }

            private TMP_Text CreateText(
                string name,
                Transform parent,
                TextAlignmentOptions alignment,
                float size,
                Color color)
            {
                var gameObject = RuntimeApi.Create(name, typeof(RectTransform), typeof(TextMeshProUGUI));
                gameObject.transform.SetParent(parent, false);
                TMP_Text text = gameObject.GetComponent<TMP_Text>();
                if (_font != null)
                {
                    text.font = _font;
                }
                text.fontSize = size;
                text.alignment = alignment;
                text.color = color;
                text.raycastTarget = false;
                return text;
            }

            private static Image CreateImage(string name, Transform parent)
            {
                var gameObject = RuntimeApi.Create(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                gameObject.transform.SetParent(parent, false);
                Image image = gameObject.GetComponent<Image>();
                image.raycastTarget = false;
                return image;
            }

            private static RectTransform CreateRect(string name, Transform parent)
            {
                var gameObject = RuntimeApi.Create(name, typeof(RectTransform));
                gameObject.transform.SetParent(parent, false);
                return gameObject.GetComponent<RectTransform>();
            }

            private static void Stretch(RectTransform rect, float inset)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(inset, inset);
                rect.offsetMax = new Vector2(-inset, -inset);
            }

            private void OnDestroy()
            {
                _version++;
            }
        }
    }

    internal static class BodyDiagramLayout
    {
        // All seven sprites share one transform, including their offsets.
        internal static (float Width, float Height) Fit(float width, float height, float aspect)
        {
            float fittedHeight = Math.Min(height, width / aspect);
            return (fittedHeight * aspect, fittedHeight);
        }

        internal static void Apply(RectTransform root, float aspect)
        {
            var size = Fit(root.sizeDelta.x, root.sizeDelta.y, aspect);
            root.sizeDelta = new Vector2(size.Width, size.Height);
        }
    }

    internal static class BodyPartDiagramFactory
    {
        private static readonly Color HealthyColor = new Color(0.42f, 0.90f, 0.28f, 0.96f);
        private static readonly Color TargetColor = new Color(0.96f, 0.18f, 0.12f, 1f);
        private static NativeDiagramSnapshot _nativeSnapshot;
        private static float _nextPanelSearch;
        private static bool _reportedMissingBattleHud;

        internal static bool HasKillBodyPartRequirement(ObjectivePreviewModel model)
        {
            return model != null &&
                model.Kind == ObjectivePreviewKind.Kill &&
                model.Combat != null &&
                model.Combat.BodyParts.Count > 0;
        }

        internal static GameObject Build(
            RectTransform parent,
            IList<string> targetParts,
            float width,
            float height)
        {
            Transform existing = parent.Find("ObjectsPreview.BodyDiagram");
            if (existing != null)
            {
                UnityEngine.Object.Destroy(existing.gameObject);
            }

            var rootObject = RuntimeApi.Create("ObjectsPreview.BodyDiagram", typeof(RectTransform));
            rootObject.transform.SetParent(parent, false);
            RectTransform root = rootObject.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(width, height);
            root.anchoredPosition = Vector2.zero;

            var targets = new HashSet<string>(targetParts ?? new string[0], StringComparer.OrdinalIgnoreCase);
            if (targets.Contains("Common"))
            {
                targets.UnionWith(new[]
                {
                    "Head", "Chest", "Stomach", "LeftArm", "RightArm", "LeftLeg", "RightLeg"
                });
            }
            if (!TryBuildFromNativeHealthPanel(root, targets))
            {
                if (!_reportedMissingBattleHud)
                {
                    _reportedMissingBattleHud = true;
                    ObjectsPreviewPlugin.LogWarning(
                        "Battle HUD CharacterHealthPanel sprites are not loaded yet; using the built-in seven-part fallback diagram.");
                }
                // The fallback head occupies 22% of width and 14% of height.
                BodyDiagramLayout.Apply(root, 14f / 22f);
                BuildFallbackDiagram(root, targets);
            }
            return rootObject;
        }

        internal static IList<FallbackPartDefinition> GetFallbackParts()
        {
            return new[]
            {
                new FallbackPartDefinition("Head",     0.50f, 0.89f, 0.22f, 0.14f,   0f),
                new FallbackPartDefinition("Chest",    0.50f, 0.69f, 0.38f, 0.22f,   0f),
                new FallbackPartDefinition("Stomach",  0.50f, 0.51f, 0.29f, 0.13f,   0f),
                new FallbackPartDefinition("LeftArm",  0.25f, 0.64f, 0.12f, 0.34f, -10f),
                new FallbackPartDefinition("RightArm", 0.75f, 0.64f, 0.12f, 0.34f,  10f),
                new FallbackPartDefinition("LeftLeg",  0.39f, 0.25f, 0.14f, 0.39f,  -4f),
                new FallbackPartDefinition("RightLeg", 0.61f, 0.25f, 0.14f, 0.39f,   4f)
            };
        }

        private static void BuildFallbackDiagram(RectTransform targetRoot, HashSet<string> targets)
        {
            IList<FallbackPartDefinition> parts = GetFallbackParts();
            for (int i = 0; i < parts.Count; i++)
            {
                FallbackPartDefinition part = parts[i];
                var gameObject = RuntimeApi.Create(
                    "Fallback." + part.Name,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(Outline));
                gameObject.transform.SetParent(targetRoot, false);

                RectTransform rect = gameObject.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(part.CenterX, part.CenterY);
                rect.anchorMax = rect.anchorMin;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(
                    part.Width * targetRoot.rect.width,
                    part.Height * targetRoot.rect.height);
                rect.localRotation = Quaternion.Euler(0f, 0f, part.Rotation);

                Image image = gameObject.GetComponent<Image>();
                image.color = targets.Contains(part.Name) ? TargetColor : HealthyColor;
                image.raycastTarget = false;

                Outline outline = gameObject.GetComponent<Outline>();
                outline.effectColor = new Color(0.05f, 0.06f, 0.06f, 0.90f);
                outline.effectDistance = new Vector2(1f, -1f);
                outline.useGraphicAlpha = true;
            }
        }

        internal static string LocalizedName(string bodyPart)
        {
            switch (bodyPart)
            {
                case "Head": return UiText.Head;
                case "Chest": return UiText.Chest;
                case "Stomach": return UiText.Stomach;
                case "LeftArm": return UiText.LeftArm;
                case "RightArm": return UiText.RightArm;
                case "LeftLeg": return UiText.LeftLeg;
                case "RightLeg": return UiText.RightLeg;
                default: return bodyPart ?? string.Empty;
            }
        }

        private static bool TryBuildFromNativeHealthPanel(RectTransform targetRoot, HashSet<string> targets)
        {
            if (_nativeSnapshot != null && _nativeSnapshot.IsValid)
            {
                BuildNativeSnapshot(targetRoot, targets, _nativeSnapshot);
                return true;
            }

            float now = Time.unscaledTime;
            if (now < _nextPanelSearch) return false;
            _nextPanelSearch = now + .5f;
            var panels = Resources.FindObjectsOfTypeAll<CharacterHealthPanel>();
            int count = panels.Length;
            for (int i = 0; i < count; i++)
            {
                CharacterHealthPanel panel = panels[i];
                RectTransform sourceRoot = panel != null ? panel.GetComponent<RectTransform>() : null;
                if (sourceRoot == null)
                {
                    continue;
                }

                var parts = new Dictionary<string, BodyPartImage>
                {
                    { "Head", panel._headImage },
                    { "Chest", panel._chestImage },
                    { "Stomach", panel._stomachImage },
                    { "LeftArm", panel._leftHandImage },
                    { "RightArm", panel._rightHandImage },
                    { "LeftLeg", panel._leftLegImage },
                    { "RightLeg", panel._rightLegImage }
                };

                var snapshot = new NativeDiagramSnapshot();
                float minX = float.MaxValue;
                float minY = float.MaxValue;
                float maxX = float.MinValue;
                float maxY = float.MinValue;
                foreach (KeyValuePair<string, BodyPartImage> pair in parts)
                {
                    Image sourceImage = pair.Value != null ? pair.Value._bodyPartImage : null;
                    if (sourceImage == null || sourceImage.sprite == null)
                    {
                        continue;
                    }

                    RectTransform sourceRect = sourceImage.rectTransform;
                    Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(sourceRoot, sourceRect);
                    Vector3 center = bounds.center;
                    float partWidth = Mathf.Abs(bounds.size.x);
                    float partHeight = Mathf.Abs(bounds.size.y);
                    if (partWidth <= 0.01f || partHeight <= 0.01f)
                    {
                        center = sourceRoot.InverseTransformPoint(sourceRect.position);
                        partWidth = Mathf.Abs(sourceRect.sizeDelta.x);
                        partHeight = Mathf.Abs(sourceRect.sizeDelta.y);
                    }
                    var part = new NativePartSnapshot
                    {
                        Name = pair.Key,
                        Sprite = sourceImage.sprite,
                        ImageType = sourceImage.type,
                        PreserveAspect = sourceImage.preserveAspect,
                        NormalizedPosition = new Vector2(center.x, center.y),
                        NormalizedSize = new Vector2(partWidth, partHeight),
                        Rotation = sourceRect.localRotation
                    };
                    snapshot.Parts.Add(part);
                    minX = Mathf.Min(minX, center.x - partWidth * 0.5f);
                    maxX = Mathf.Max(maxX, center.x + partWidth * 0.5f);
                    minY = Mathf.Min(minY, center.y - partHeight * 0.5f);
                    maxY = Mathf.Max(maxY, center.y + partHeight * 0.5f);
                }

                float bodyWidth = maxX - minX;
                float bodyHeight = maxY - minY;
                if (snapshot.Parts.Count > 0 && bodyWidth > 0.01f && bodyHeight > 0.01f)
                {
                    snapshot.Aspect = bodyWidth / bodyHeight;
                    for (int partIndex = 0; partIndex < snapshot.Parts.Count; partIndex++)
                    {
                        NativePartSnapshot part = snapshot.Parts[partIndex];
                        Vector2 rawCenter = part.NormalizedPosition;
                        Vector2 rawSize = part.NormalizedSize;
                        part.NormalizedPosition = new Vector2(
                            (rawCenter.x - minX) / bodyWidth,
                            (rawCenter.y - minY) / bodyHeight);
                        part.NormalizedSize = new Vector2(
                            rawSize.x / bodyWidth,
                            rawSize.y / bodyHeight);
                    }
                }

                if (snapshot.IsValid)
                {
                    _nativeSnapshot = snapshot;
                    ObjectsPreviewPlugin.LogDebug(string.Format(
                        "Captured native battle HUD body-part sprites; first={0}, bodyParts={1}",
                        snapshot.Parts[0].Sprite.name,
                        snapshot.Parts.Count));
                    BuildNativeSnapshot(targetRoot, targets, snapshot);
                    return true;
                }
            }

            return false;
        }

        private static void BuildNativeSnapshot(
            RectTransform targetRoot,
            HashSet<string> targets,
            NativeDiagramSnapshot snapshot)
        {
            BodyDiagramLayout.Apply(targetRoot, snapshot.Aspect);
            for (int i = 0; i < snapshot.Parts.Count; i++)
            {
                NativePartSnapshot part = snapshot.Parts[i];
                CopyNativePart(targetRoot, part, targets.Contains(part.Name));
            }
        }

        private static void CopyNativePart(
            RectTransform targetRoot,
            NativePartSnapshot part,
            bool isTarget)
        {
            var gameObject = RuntimeApi.Create(part.Name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(targetRoot, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = part.NormalizedPosition;
            rect.anchorMax = rect.anchorMin;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(
                part.NormalizedSize.x * targetRoot.rect.width,
                part.NormalizedSize.y * targetRoot.rect.height);
            rect.localRotation = part.Rotation;

            Image image = gameObject.GetComponent<Image>();
            image.sprite = part.Sprite;
            image.type = part.ImageType;
            image.preserveAspect = part.PreserveAspect;
            image.color = isTarget ? TargetColor : HealthyColor;
            image.raycastTarget = false;
        }

        private sealed class NativeDiagramSnapshot
        {
            internal readonly List<NativePartSnapshot> Parts = new List<NativePartSnapshot>();
            internal float Aspect;
            internal bool IsValid => Parts.Count == 7 && Aspect > 0 && !float.IsInfinity(Aspect);
        }

        internal sealed class FallbackPartDefinition
        {
            internal FallbackPartDefinition(
                string name,
                float centerX,
                float centerY,
                float width,
                float height,
                float rotation)
            {
                Name = name;
                CenterX = centerX;
                CenterY = centerY;
                Width = width;
                Height = height;
                Rotation = rotation;
            }

            internal string Name { get; }
            internal float CenterX { get; }
            internal float CenterY { get; }
            internal float Width { get; }
            internal float Height { get; }
            internal float Rotation { get; }
        }

        private sealed class NativePartSnapshot
        {
            internal string Name;
            internal Sprite Sprite;
            internal Image.Type ImageType;
            internal bool PreserveAspect;
            internal Vector2 NormalizedPosition;
            internal Vector2 NormalizedSize;
            internal Quaternion Rotation;
        }

    }
}
