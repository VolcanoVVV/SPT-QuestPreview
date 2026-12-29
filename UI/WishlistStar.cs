#if IL2CPP
using System;
using EFT;
using EFT.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    // A separate hit target keeps star clicks out of the tile's double-click handler.
    internal sealed class WishlistStar : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerClickHandler, IPointerDownHandler, ITooltipRuntimeTick
    {
        public WishlistStar(IntPtr pointer) : base(pointer) { }

        private TooltipItemLink _link;
        private Image _image;
        private MongoID _id;
        private bool _hovered;
        private bool _added;
        private bool _pressed;
        private bool _targetAdded;
        private float _pendingUntil;
        private float _pulseStart;
        private static WishlistManager _manager;
        private static readonly System.Collections.Generic.HashSet<WishlistStar> Visible = new();
        private static readonly Action<MongoID, EWishlistGroup> Changed = Signal;
        private bool _dirty;

        private static void Signal(MongoID id, EWishlistGroup group)
        {
            foreach (var star in Visible)
            {
                if (!star._id.Equals(id)) continue;
                star._dirty = true;
                TooltipRuntimeScheduler.Register(star);
            }
        }

        private void OnEnable()
        {
            try { Subscribe(); }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("wishlist subscription", ex); }
        }

        private void Subscribe()
        {
            var manager = ItemUiContext.Instance?.WishlistManager;
            if (manager == null) return;
            if (_manager != manager)
            {
                Shutdown();
                _manager = manager;
                manager.OnAddInWishlist += Changed;
                manager.OnRemoveFromWishlist += Changed;
                manager.OnChangeGroup += Changed;
            }
            Visible.Add(this);
        }

        internal static void Shutdown()
        {
            Visible.Clear();
            if (_manager == null) return;
            _manager.OnAddInWishlist -= Changed;
            _manager.OnRemoveFromWishlist -= Changed;
            _manager.OnChangeGroup -= Changed;
            _manager = null;
        }
        private const float PulseDuration = .26f;

        internal static WishlistStar Bind(WishlistStar star, TooltipItemLink link, string templateId)
        {
            if (star != null) star.gameObject.SetActive(false);
            if (!ObjectiveCellInput.Expanded || string.IsNullOrEmpty(templateId) ||
                RuntimeApi.InRaid || !MongoID.TryParse(templateId, out var id)) return star;

            var context = ItemUiContext.Instance;
            var manager = context?.WishlistManager;
            if (manager == null) return star;
            bool added = manager.IsInWishlist(id, false, out _);
            if (!added && !manager.IsAvailableForWishlist(id)) return star;

            if (star == null)
            {
                var go = RuntimeApi.Create("WishlistStar", typeof(RectTransform), typeof(Image));
                go.SetActive(false);
                var rect = go.GetComponent<RectTransform>();
                rect.SetParent(link.transform, false);
                rect.anchorMin = rect.anchorMax = Vector2.one;
                rect.sizeDelta = new Vector2(24f, 24f);
                rect.anchoredPosition = new Vector2(-13f, -13f);
                star = go.AddComponent<WishlistStar>();
                star._image = go.GetComponent<Image>();
                star._image.raycastTarget = true;
                star._link = link;
            }

            star._id = id;
            star._added = added;
            star._pressed = star._hovered = false;
            var corner = star._image.rectTransform;
            corner.SetAsLastSibling();
            corner.localScale = Vector3.one;
            star.Refresh();
            star.gameObject.SetActive(true);
            return star;
        }

        private void OnDisable()
        {
            TooltipRuntimeScheduler.Unregister(this);
            if (Visible.Remove(this) && Visible.Count == 0)
            {
                try { Shutdown(); }
                catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("wishlist unsubscribe", ex); }
            }
            _dirty = _pressed = _hovered = false;
            _pendingUntil = _pulseStart = 0f;
        }

        private void Refresh()
        {
            _image.sprite = ObjectiveButtonIcons.Star(_added);
            _image.color = _added ? new Color(1f, .77f, .18f) :
                _hovered ? new Color(1f, .9f, .54f) : new Color(.94f, .92f, .82f, .94f);
            if (_hovered)
                _link.ShowStarHint(_added ? UiText.RemoveWishlist : UiText.AddWishlist);
        }

        public void OnPointerEnter(PointerEventData data)
        {
            _hovered = true;
            Sync();
            Refresh();
        }

        public void OnPointerExit(PointerEventData data)
        {
            _hovered = false;
            if (!isActiveAndEnabled || _link == null) return;
            _link.ShowStarHint(null);
            Refresh();
        }

        public void OnPointerDown(PointerEventData data)
        {
            // Rebinding a paged cell cancels an in-flight press in OnDisable.
            _pressed = _pendingUntil == 0f && data?.button == PointerEventData.InputButton.Left;
        }

        // If another view changed the item, refresh instead of reversing that change.
        internal static bool? ToggleTarget(bool displayed, bool actual) =>
            displayed == actual ? !actual : null;

        public void OnPointerClick(PointerEventData data)
        {
            if (data?.button == PointerEventData.InputButton.Middle)
            {
                ObjectiveCellInput.PinOpenPanel();
                return;
            }
            if (!_pressed || data?.button != PointerEventData.InputButton.Left) return;
            _pressed = false;
            data.Use();
            if (_pendingUntil > 0f || !ObjectiveCellInput.Expanded || !isActiveAndEnabled ||
                RuntimeApi.InRaid) return;
            try
            {
                var context = ItemUiContext.Instance;
                var manager = context?.WishlistManager;
                if (manager == null) return;
                bool actual = manager.IsInWishlist(_id, false, out _);
                bool? target = ToggleTarget(_added, actual);
                if (!target.HasValue)
                {
                    _added = actual;
                    Refresh();
                    return;
                }
                // Eligibility and the item limit apply only when adding.
                _targetAdded = target.Value;
                if (_targetAdded)
                {
                    if (!manager.IsAvailableForWishlist(_id)) return;
                    context.AddToWishList(_id, EWishlistGroup.Quests);
                }
                else context.RemoveFromWishList(_id);
                if (this == null || !isActiveAndEnabled) return;
                _image.rectTransform.localScale = Vector3.one;
                _pendingUntil = Time.unscaledTime + 2f;
                _dirty = true;
                TooltipRuntimeScheduler.Register(this);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.WarnOnce("wishlist toggle", ex);
                if (_hovered && _link != null) _link.ShowStarHint(UiText.WishlistFailed);
            }
        }

        private void Sync()
        {
            try
            {
                var manager = ItemUiContext.Instance?.WishlistManager;
                if (manager != null) _added = manager.IsInWishlist(_id, false, out _);
            }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("wishlist state", ex); }
        }

        internal static float PulseScale(float elapsed) =>
            elapsed <= 0f || elapsed >= PulseDuration ? 1f :
                1f + .24f * (float)Math.Sin(Math.PI * elapsed / PulseDuration);

        public void TickRuntime()
        {
            float now = Time.unscaledTime;
            if (_dirty || (_pendingUntil > 0f && now >= _pendingUntil))
            {
                _dirty = false;
                Sync();
                Refresh();
            }
            if (_pendingUntil > 0f)
            {
                if (_added != _targetAdded && now < _pendingUntil) return;
                _pendingUntil = 0f;
                if (_added != _targetAdded)
                {
                    TooltipRuntimeScheduler.Unregister(this);
                    Refresh();
                    if (_hovered) _link.ShowStarHint(UiText.WishlistFailed);
                    return;
                }
                _pulseStart = now;
                Refresh();
            }
            float elapsed = now - _pulseStart;
            _image.rectTransform.localScale = Vector3.one * PulseScale(elapsed);
            if (elapsed >= PulseDuration) TooltipRuntimeScheduler.Unregister(this);
        }
    }
}
#endif
