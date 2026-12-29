using System;
using System.Collections.Generic;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed class ObjectiveCellInput : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
#if IL2CPP
        public ObjectiveCellInput(System.IntPtr pointer) : base(pointer) { }
#endif
        private Action _singleClick;
        private Action _doubleClick;
        private Action _pointerEnter;
        private Action _pointerExit;
        private Image _shortcutBackground;
        private Color _shortcutTint;
        private Func<TooltipContent> _tooltipText;
        private Func<IList<ObjectiveTooltipVisualPage>> _tooltipVisualPages;
        private readonly TileClicks _clicks = new TileClicks();
        private static ObjectiveCellInput _tooltipOwner;
        // MonoBehaviour inherits Il2CppSystem.Object.ReferenceEquals on SPT 5.
        // A managed null pattern keeps idle frames out of native interop.
        internal static bool HasOwner => _tooltipOwner is not null;
        private static readonly HoverState Hover = new HoverState();
        private static bool _presenting;
        internal static bool Pinned => Hover.Pinned;
        internal static bool Expanded => Hover.Expanded;
        private static bool _overPanel;
        private static float _leaveAt;
        private static int _mediaStep;
        internal static bool PointerOverPanel => Expanded && _overPanel;

        internal void RefreshIfExpanded()
        {
            if (Expanded && ReferenceEquals(_tooltipOwner, this)) Present();
        }

        internal void RefreshIfVisible()
        {
            if (Hover.Visible && ReferenceEquals(_tooltipOwner, this)) Present();
        }

        internal static bool AutoRotate => Settings.Rotate && !Pinned && !_overPanel;
        internal static void QueueMediaStep(int step) => _mediaStep = step;

        internal static void PanelHover(bool inside)
        {
            if (!Hover.Visible) return;
            _overPanel = inside;
            _leaveAt = inside || Pinned ? 0 : Time.unscaledTime + .25f;
        }
        internal static int PageStep { get; private set; }

        internal static void CancelHoverWithin(Transform panel)
        {
            if (!Pinned && _tooltipOwner != null && _tooltipOwner.transform.IsChildOf(panel))
                CloseActive();
        }

        internal static void CloseActive()
        {
            ObjectiveCellInput current = _tooltipOwner;
            _tooltipOwner = null;
            bool displayed = Hover.Visible;
            Hover.Reset();
            _overPanel = false;
            _leaveAt = 0;
            _mediaStep = 0;
            PageStep = 0;
            if (!displayed) return;
            try { if (current != null) current._pointerExit?.Invoke(); }
            finally { CloseTooltips(); }
        }

        internal static void TickHover()
        {
            PageStep = _mediaStep;
            _mediaStep = 0;
            var current = _tooltipOwner;
            if (current is null) return;
            try
            {
                if (Input.GetMouseButtonDown(2)) _suppressPin = Pinned;
                if (!Pinned && _leaveAt > 0 && Time.unscaledTime >= _leaveAt)
                {
                    CloseActive();
                    return;
                }
                if (current == null || !current.isActiveAndEnabled || !Application.isFocused ||
                    Input.GetKeyDown(KeyCode.Escape) || (Pinned && Input.GetMouseButtonDown(2)))
                {
                    CloseActive();
                    return;
                }
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (Hover.Advance(Time.unscaledTime, Settings.Delay, Settings.Hold, Settings.Display, shift))
                    current.Present();
                if (!Hover.Visible) return;
                if (Input.GetKeyDown(KeyCode.LeftArrow)) PageStep = -1;
                if (Input.GetKeyDown(KeyCode.RightArrow)) PageStep = 1;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Tooltip interaction failed: " + ex.Message);
                CloseActive();
            }
        }

        private void Present()
        {
            if (_presenting) return;
            _presenting = true;
            try
            {
                if (_pointerEnter != null) _pointerEnter();
                else ShowTooltip();
            }
            finally { _presenting = false; }
        }

        internal void Configure(
            Action singleClick,
            Action doubleClick,
            Func<TooltipContent> tooltipText,
            Action pointerEnter = null,
            Action pointerExit = null,
            Func<IList<ObjectiveTooltipVisualPage>> tooltipVisualPages = null)
        {
            HideTooltip();
            _shortcutBackground = null;
            _singleClick = singleClick;
            _doubleClick = doubleClick;
            _tooltipText = tooltipText;
            _tooltipVisualPages = tooltipVisualPages;
            _pointerEnter = pointerEnter;
            _pointerExit = pointerExit;
            _clicks.Reset();
        }

        internal void SetShortcutHighlight(Image background, Color tint)
        {
            _shortcutBackground = background;
            _shortcutTint = tint;
            background.color = Color.clear;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Middle && Settings.PinEnabled)
            {
                if (_suppressPin || Pinned) return;
                ClaimTooltip();
                if (Hover.Pin()) Present();
                return;
            }
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            if (Pinned) CloseActive();
            // A click can arrive before the dwell timer. Specialist renderers may
            // open directly without calling ShowTooltip; retain ownership for exit.
            ClaimTooltip();
            Hover.MarkVisible();
            if (_doubleClick != null && _clicks.Click("row", Time.unscaledTime, Settings.DoubleClickWindow))
            {
                _doubleClick();
                return;
            }

            _singleClick?.Invoke();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            // Ignore an ancestor handler when the actual hit is a nested control.
            GameObject hit = eventData != null ? eventData.pointerCurrentRaycast.gameObject : null;
            if (hit != null && hit.GetComponentInParent<ObjectiveCellInput>() != this) return;
            // Highlight follows the pointer even while a tooltip is delayed or pinned.
            if (_shortcutBackground != null) _shortcutBackground.color = _shortcutTint;
            if (Pinned) return;
            ClaimTooltip();
            if (Hover.Advance(Time.unscaledTime, Settings.Delay, Settings.Hold, Settings.Display,
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
                Present();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_shortcutBackground != null) _shortcutBackground.color = Color.clear;
            if (Pinned || !ReferenceEquals(_tooltipOwner, this)) return;
            // Allow crossing the small gap from the objective to its expanded panel.
            if (Expanded) _leaveAt = Time.unscaledTime + .25f;
            else HideTooltip();
        }

        internal void ShowTooltip()
        {
            // A stock or map refresh can arrive during the pointer's exit delay.
            // Only real pointer activity should cancel that pending close.
            if (!ReferenceEquals(_tooltipOwner, this)) ClaimTooltip();
            Hover.MarkVisible();
            var text = _tooltipText?.Invoke();
            if (text == null)
            {
                return;
            }

            if (ItemUiContext.Instance != null && ItemUiContext.Instance.Tooltip != null)
            {
                ItemUiContext.Instance.Tooltip.Close();
            }
            QuestObjectiveView view = GetComponentInParent<QuestObjectiveView>();
            TMP_Text styleSource = view != null ? view._description : GetComponentInParent<TMP_Text>();
#if IL2CPP
            if (styleSource == null && text.ListOnly)
                styleSource = GetComponentInParent<LocationButton>()?._infoText;
#endif
            UnifiedObjectiveTooltip.Show(text, GetComponent<RectTransform>(), styleSource,
                _tooltipVisualPages != null ? _tooltipVisualPages() : null);
        }

        internal void HideTooltip()
        {
            if (ReferenceEquals(_tooltipOwner, this)) CloseActive();
        }

        private void ClaimTooltip()
        {
            _leaveAt = 0;
            if (ReferenceEquals(_tooltipOwner, this)) return;
            CloseActive();
            _tooltipOwner = this;
            Hover.Begin(Time.unscaledTime);
        }

        internal static void PinOpenPanel()
        {
            if (_suppressPin || Pinned || !Expanded || !Settings.PinEnabled) return;
            _leaveAt = 0;
            Hover.Pin();
        }

        private static bool _suppressPin;

        private static void CloseTooltips()
        {
            UnifiedObjectiveTooltip.Hide();
            AreaObjectiveTooltip.Hide();
            CombatObjectiveTooltip.Hide();
            if (ItemUiContext.Instance != null && ItemUiContext.Instance.Tooltip != null)
            {
                ItemUiContext.Instance.Tooltip.Close();
            }
        }

        private void OnDisable()
        {
            _clicks.Reset();
            if (_shortcutBackground != null) _shortcutBackground.color = Color.clear;
            HideTooltip();
        }

        private void OnDestroy() { HideTooltip(); }
    }
}
