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
using ObjectsPreview.Conditions;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed partial class ObjectivePreviewController : MonoBehaviour
    {
#if IL2CPP
        public ObjectivePreviewController(System.IntPtr pointer) : base(pointer) { }
#endif
        private const string PreviewHostName = "ObjectsPreview.PreviewHost";
        private const string ItemImageName = "ObjectsPreview.ItemImage";
        private const string CountTextName = "ObjectsPreview.Count";
        private const string LegacyFirTextName = "ObjectsPreview.Fir";
        private const string FirIconName = "ObjectsPreview.FirIcon";
        private const string MoreTextName = "ObjectsPreview.More";
        private const string TypeTextName = "ObjectsPreview.Type";
        private const string DoneTextName = "ObjectsPreview.Done";
        private const string BodyDiagramName = "ObjectsPreview.BodyDiagram";
        private const string KillIconName = "ObjectsPreview.KillIcon";
        private const string ActionIconName = "ObjectsPreview.ActionIcon";
        private const string ProgressIconName = "ObjectsPreview.ProgressIcon";
        private const string QuestBadgeIconName = "ObjectsPreview.QuestBadgeIcon";
        private const string SellBadgeIconName = "ObjectsPreview.SellBadgeIcon";
        private const string MapPinName = "ObjectsPreview.MapPin";
        private const string BuildButtonName = "ObjectsPreview.BuildButton";
        private const float PreviewSpacing = 8f;

        private static readonly HashSet<ObjectivePreviewController> Instances = new HashSet<ObjectivePreviewController>();

        private Component _view;
        private TMP_Text _description;
        private Image _sourceIcon;
        private Quest _quest;
        private Condition _condition;
        private QuestController _questController;
        private ItemController _itemController;
        private ObjectivePreviewModel _model;
        private ObjectiveAreaPreview _areaPreview;
        private List<ObjectiveAreaPreview> _combatAreas = new List<ObjectiveAreaPreview>();
        private readonly List<ObjectiveAreaPreview> _artilleryAreas =
            new List<ObjectiveAreaPreview>();
        private Image _hostIcon;
        private Sprite _originalSprite;
        private Color _originalColor;
        private Image.Type _originalImageType;
        private bool _originalPreserveAspect;
        private bool _originalRaycastTarget;
        private bool _originalActiveSelf;
        private Vector2 _originalSizeDelta;
        private LayoutElement _layoutElement;
        private bool _ownsLayoutElement;
        private float _originalLayoutMinWidth;
        private float _originalLayoutPreferredWidth;
        private float _originalLayoutMinHeight;
        private float _originalLayoutPreferredHeight;
        private Outline _outline;
        private bool _ownsOutline;
        private bool _originalOutlineEnabled;
        private Color _originalOutlineColor;
        private Vector2 _originalOutlineDistance;
        private Image _itemImage;
        private Image _firIcon;
        private TMP_Text _countText;
        private TMP_Text _moreText;
        private TMP_Text _typeText;
        private TMP_Text _doneText;
        private Image _killIcon;
        private Image _actionIcon;
        private ObjectiveCellInput _input;
        private Image _mapPin;
        private ObjectiveCellInput _mapPinInput;
        private Image _buildButton;
        private ObjectiveCellInput _buildButtonInput;
        private int _bindVersion;
        private Image _progressIcon;
        private Image _questBadgeIcon;
        private Image _sellBadgeIcon;

        // Only the current renderer receives frame updates. Keep renderer instances for row reuse.
        private abstract class Renderer
        {
            protected readonly ObjectivePreviewController Row;
            protected Renderer(ObjectivePreviewController row) { Row = row; }
            internal abstract void Render(ObjectivePreviewKind kind);
            internal virtual void Tick() { }
            internal abstract void Reset();
        }

        private Renderer _active;
        private ItemRenderer _itemRenderer;
        private ItemRenderer ItemView => _itemRenderer ?? (_itemRenderer = new ItemRenderer(this));
        private CombatRenderer _combatRenderer;
        private CombatRenderer CombatView => _combatRenderer ?? (_combatRenderer = new CombatRenderer(this));
        private LocationRenderer _locationRenderer;
        private LocationRenderer LocationView => _locationRenderer ?? (_locationRenderer = new LocationRenderer(this));
        private ProgressRenderer _progressRenderer;
        private ProgressRenderer ProgressView => _progressRenderer ?? (_progressRenderer = new ProgressRenderer(this));

        internal static void AttachOrRefresh(
            QuestObjectiveView view,
            Quest quest,
            Condition condition,
            QuestController questController,
            ItemController itemController)
        {
            if (view == null)
            {
                return;
            }

            ObjectivePreviewController controller = view.GetComponent<ObjectivePreviewController>();
            if (controller == null)
            {
                controller = view.gameObject.AddComponent<ObjectivePreviewController>();
            }
            controller.Bind(view, quest, condition, questController, itemController, view._description, view._icon);
        }

        internal static void Release(QuestObjectiveView view)
        {
            ObjectivePreviewController controller = view != null ? view.GetComponent<ObjectivePreviewController>() : null;
            if (controller != null)
            {
                controller.ReleaseBinding();
            }
        }

        internal static void RefreshAll() => RefreshRows(Settings.Refresh.Rows);

        internal static void RefreshRows(Settings.Refresh changes)
        {
            var snapshot = new List<ObjectivePreviewController>(Instances);
            for (int i = 0; i < snapshot.Count; i++)
            {
                ObjectivePreviewController controller = snapshot[i];
                if (controller != null && controller._view != null)
                {
                    if ((changes & Settings.Refresh.Rows) == 0 &&
                        !((changes & Settings.Refresh.Items) != 0 && controller._active is ItemRenderer) &&
                        !((changes & Settings.Refresh.Progress) != 0 && controller._active is ProgressRenderer) &&
                        !((changes & Settings.Refresh.Gunsmith) != 0 && controller._model?.Kind == ObjectivePreviewKind.WeaponAssembly))
                        continue;
                    // Native quest rows may remain pooled while their screen is hidden.
                    // A story slot, however, is itself activated by Bind.
                    if (controller._view is QuestObjectiveView && !controller.isActiveAndEnabled)
                    {
                        controller._refreshOnEnable = true;
                        continue;
                    }
                    try
                    {
                        controller.Bind(
                            controller._view,
                            controller._quest,
                            controller._condition,
                            controller._questController,
                            controller._itemController, controller._description, controller._sourceIcon);
                    }
                    catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("row refresh", ex); }
                }
            }
        }

        internal static void Shutdown()
        {
            var snapshot = new List<ObjectivePreviewController>(Instances);
            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i] != null)
                {
                    try { snapshot[i].ReleaseBinding(); }
                    catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("row release", ex); }
                }
            }
            Instances.Clear();
            ObjectiveButtonIcons.Shutdown();
        }

        internal void ReleaseBinding()
        {
            _refreshOnEnable = false;
            Instances.Remove(this);
            ObjectiveRuntimeScheduler.Unregister(this);
            ResetPresentation();
            _view = null;
            _description = null;
            _sourceIcon = null;
            _quest = null;
            _condition = null;
            _questController = null;
            _itemController = null;
        }

        private void OnDestroy()
        {
            // Unity can destroy a scene without calling QuestObjectiveView.Close.
            Instances.Remove(this);
            ObjectiveRuntimeScheduler.Unregister(this);
            _bindVersion++;
            _itemRenderer?.UnsubscribeInventoryEvents();
        }

        private bool _refreshOnEnable;

        private void OnEnable()
        {
            if (_binding) return;
            if (_refreshOnEnable && _view != null)
            {
                try { Bind(_view, _quest, _condition, _questController, _itemController, _description, _sourceIcon); }
                catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("deferred row refresh", ex); }
                return;
            }
            if (_active == null) return;
            ObjectiveRuntimeScheduler.Register(this);
            try { _itemRenderer?.Resume(); }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("resume row", ex); }
        }

        private void OnDisable()
        {
            ObjectiveRuntimeScheduler.Unregister(this);
            try { _itemRenderer?.Suspend(); }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("suspend row", ex); }
        }

        internal void TickScheduled() => _active?.Tick();

        private Renderer SelectRenderer(ObjectivePreviewKind kind)
        {
            switch (kind)
            {
                case ObjectivePreviewKind.Item:
                case ObjectivePreviewKind.WeaponAssembly:
                    return ItemView;
                case ObjectivePreviewKind.Kill:
                case ObjectivePreviewKind.Shot:
                    return CombatView;
                case ObjectivePreviewKind.Action:
                case ObjectivePreviewKind.Map:
                    return LocationView;
                default:
                    return ProgressView;
            }
        }

        internal bool HasPreview => _hostIcon != null && _hostIcon.gameObject.activeInHierarchy;

        private bool _binding;

        internal void Bind(
            Component view,
            Quest quest,
            Condition condition,
            QuestController questController,
            ItemController itemController,
            TMP_Text description, Image sourceIcon)
        {
            long start = RuntimePerformance.StartPart();
            _binding = true;
            _refreshOnEnable = false;
            ObjectiveRuntimeScheduler.Unregister(this);
            try
            {
                BindRow(view, quest, condition, questController, itemController, description, sourceIcon);
                if (_active == null) return;
                if (isActiveAndEnabled) ObjectiveRuntimeScheduler.Register(this);
                else _itemRenderer?.Suspend();
            }
            finally
            {
                _binding = false;
                RuntimePerformance.Record(RuntimePerformance.Part.Bind, start);
            }
        }

        private void BindRow(
            Component view,
            Quest quest,
            Condition condition,
            QuestController questController,
            ItemController itemController,
            TMP_Text description, Image sourceIcon)
        {
            ResetPresentation();
            _description = description;
            _sourceIcon = sourceIcon;
            Instances.Add(this);
            _view = view;
            _quest = quest;
            _condition = condition;
            _questController = questController;
            _itemController = itemController;
            if (!Settings.Enabled || _view == null || (view is QuestObjectiveView && sourceIcon == null))
            {
                return;
            }

            _model = ObjectiveClassifier.Classify(quest, condition);
#if IL2CPP
            if (_model.Kind == ObjectivePreviewKind.Quest || _model.Kind == ObjectivePreviewKind.Special)
            {
                var story = view as EFT.UI.Quests.MainQuestTaskView ??
                    view.GetComponentInParent<EFT.UI.Quests.MainQuestTaskView>();
                if (story != null && story._titleField != null && story._titleField.isActiveAndEnabled)
                    ResolveStoryDialogue(_model, story._titleField.text);
            }
#endif
            ObjectiveGuideProvider.Apply(_model);
            if (sourceIcon == null)
            {
                // Keep chapter dependencies and opaque variables under native control.
                bool visibleCounter = false;
#if IL2CPP
                visibleCounter = _model.Kind == ObjectivePreviewKind.Special &&
                    condition is ConditionGlobalVariableValue variable && variable.ShowCounter;
#endif
                if (_model.Kind != ObjectivePreviewKind.Item && _model.Kind != ObjectivePreviewKind.Map &&
                    _model.Kind != ObjectivePreviewKind.WeaponAssembly && _model.Kind != ObjectivePreviewKind.Kill &&
                    _model.Kind != ObjectivePreviewKind.Shot && _model.Kind != ObjectivePreviewKind.Action &&
                    _model.Kind != ObjectivePreviewKind.Progress && !visibleCounter) return;
                _hostIcon = GetComponent<Image>();
            }
            else _hostIcon = EnsurePreviewHost(sourceIcon);
            if (_hostIcon == null)
            {
                return;
            }

            CaptureOriginalState();

            _active = SelectRenderer(_model.Kind);
            _active.Render(_model.Kind);

            if (Settings.IsDebugLoggingEnabled) ObjectsPreviewPlugin.LogDebug(string.Format(
                "Bound preview quest={0}, condition={1}, kind={2}, targets={3}",
                _model.QuestId,
                _model.ConditionId,
                _model.Kind,
                _model.ItemTemplateIds.Count));
        }

        internal static bool IsConversation(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return false;
            return title.Contains("交谈") || title.Contains("对话") || title.Contains("交談") || title.Contains("對話") ||
                title.IndexOf("talk to ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("talk with ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("speak to ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("speak with ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("поговор", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ResolveStoryDialogue(ObjectivePreviewModel model, string title)
        {
            if (model.Special?.Kind != SpecialObjectiveKind.GlobalVariableValue &&
                model.Kind != ObjectivePreviewKind.Quest) return;
            // The quest owner and the NPC writing the variable may both differ from
            // the trader named on screen. Only use the visible objective title.
            if (!IsConversation(title) || !ProgressObjectiveResolver.TryResolveTraderFromDescription(
                title, out string id, out string name, requireUnique: true)) return;
            model.Kind = ObjectivePreviewKind.Progress;
            model.Progress = new ProgressObjectivePreview
            {
                Kind = ProgressObjectiveKind.TraderDialogue, TargetId = id, TraderName = name
            };
        }

        private void ResetPresentation()
        {
            _bindVersion++;
            _active?.Reset();
            if (_active != _itemRenderer) _itemRenderer?.UnsubscribeInventoryEvents();
            if (_locationRenderer != _active) _locationRenderer?.Reset();
            _active = null;
            if (_input != null)
            {
                _input.Configure(null, null, null);
                _input.HideTooltip();
            }

            if (_mapPinInput != null)
            {
                _mapPinInput.Configure(null, null, null);
                _mapPinInput.HideTooltip();
            }

            if (_buildButtonInput != null)
            {
                _buildButtonInput.Configure(null, null, null);
                _buildButtonInput.HideTooltip();
            }

            if (_hostIcon != null)
            {
                _hostIcon.sprite = _originalSprite;
                _hostIcon.color = _originalColor;
                _hostIcon.type = _originalImageType;
                _hostIcon.preserveAspect = _originalPreserveAspect;
                _hostIcon.raycastTarget = _originalRaycastTarget;
                _hostIcon.rectTransform.sizeDelta = _originalSizeDelta;
                _hostIcon.gameObject.SetActive(_originalActiveSelf);
            }

            if (_layoutElement != null)
            {
                if (_ownsLayoutElement)
                {
                    _layoutElement.minWidth = -1f;
                    _layoutElement.preferredWidth = -1f;
                    _layoutElement.minHeight = -1f;
                    _layoutElement.preferredHeight = -1f;
                }
                else
                {
                    _layoutElement.minWidth = _originalLayoutMinWidth;
                    _layoutElement.preferredWidth = _originalLayoutPreferredWidth;
                    _layoutElement.minHeight = _originalLayoutMinHeight;
                    _layoutElement.preferredHeight = _originalLayoutPreferredHeight;
                }
            }
            _layoutElement = null;

            if (_outline != null)
            {
                if (_ownsOutline)
                {
                    _outline.enabled = false;
                }
                else
                {
                    _outline.enabled = _originalOutlineEnabled;
                    _outline.effectColor = _originalOutlineColor;
                    _outline.effectDistance = _originalOutlineDistance;
                }
            }

            RestoreVisualChildren();
            _model = null;
            _hostIcon = null;
            _areaPreview = null;
            _artilleryAreas.Clear();
            _combatAreas.Clear();
        }
    }
}
