using System;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    // Bind to the cell background, so a late icon cannot change the item being inspected.
    internal sealed class TooltipItemLink : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
#if IL2CPP
        public TooltipItemLink(IntPtr pointer) : base(pointer) { }
#endif
        private string _templateId;
        private bool _hovered;
        private TMP_Text _label;
        private RectTransform _hint;
        private static readonly TileClicks Clicks = new();
#if IL2CPP
        private WishlistStar _star;
        private string _starHint;

        internal void ShowStarHint(string hint)
        {
            Clicks.Reset();
            _starHint = hint;
            if (_hovered) ShowHint();
        }
#endif

        internal static void Bind(Image cell, string templateId, bool allowWishlist = true)
        {
            if (cell == null) return;
            var link = cell.GetComponent<TooltipItemLink>() ?? cell.gameObject.AddComponent<TooltipItemLink>();
            cell.raycastTarget = !string.IsNullOrWhiteSpace(templateId);
#if IL2CPP
            if (allowWishlist || link._star != null)
            {
                try
                {
                    link._starHint = null;
                    link._star = WishlistStar.Bind(link._star, link, allowWishlist ? templateId : null);
                }
                catch (Exception ex)
                {
                    if (link._star != null) link._star.gameObject.SetActive(false);
                    ObjectsPreviewPlugin.WarnOnce("wishlist binding", ex);
                }
            }
#endif
            if (link._templateId == templateId && !link._hovered) return;
            link._templateId = templateId;
            if (link._hovered) link.ShowHint();
            Clicks.Reset();
        }

        private void OnDisable()
        {
#if IL2CPP
            _starHint = null;
#endif
            Clicks.Reset();
            OnPointerExit(null);
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (!isActiveAndEnabled || !ObjectiveCellInput.Expanded) return;
            _hovered = true;
            ShowHint();
        }

        public void OnPointerExit(PointerEventData data)
        {
            _hovered = false;
            if (_hint != null) _hint.gameObject.SetActive(false);
        }

        private void ShowHint()
        {
            if (_hint != null) _hint.gameObject.SetActive(false);
            if (string.IsNullOrWhiteSpace(_templateId)) return;
            try
            {
                var follower = GetComponentInParent<TooltipPointerFollower>();
                if (follower == null) return;
                var panel = follower.GetComponent<RectTransform>();
                if (_hint == null)
                {
                    // The panel owns this non-interactive label, outside any clipped cell.
                    var source = panel.GetComponentInChildren<TMP_Text>();
                    var box = RuntimeApi.Create("ItemHint", typeof(RectTransform), typeof(Image));
                    _hint = box.GetComponent<RectTransform>();
                    _hint.SetParent(panel, false);
                    _hint.anchorMin = _hint.anchorMax = panel.pivot;
                    var bg = box.GetComponent<Image>();
                    bg.color = new Color(0.025f, 0.031f, 0.03f, 0.98f);
                    bg.raycastTarget = false;
                    var label = RuntimeApi.Create("ItemName", typeof(RectTransform), typeof(TextMeshProUGUI));
                    label.transform.SetParent(_hint, false);
                    _label = label.GetComponent<TMP_Text>();
                    if (source != null) _label.font = source.font;
                    _label.fontSize = 16f;
                    _label.enableWordWrapping = true;
                    _label.alignment = TextAlignmentOptions.Center;
                    _label.raycastTarget = false;
                    _label.rectTransform.anchorMin = Vector2.zero;
                    _label.rectTransform.anchorMax = Vector2.one;
                    _label.rectTransform.offsetMin = new Vector2(9f, 4f);
                    _label.rectTransform.offsetMax = new Vector2(-9f, -4f);
                }

                string name = ItemName(_templateId).Replace("<", "＜").Replace(">", "＞");
                var factory = Singleton<ItemFactory>.Instance;
                string suffix = Settings.Hints && factory != null && factory.ItemTemplates.ContainsKey(_templateId)
                    ? UiText.InspectHint : string.Empty;
#if IL2CPP
                if (Settings.Hints && MenuEnabled && suffix.Length > 0)
                    suffix += "\n" + UiText.MenuHint;
                if (_starHint != null)
                    suffix = "\n<color=#F6CF68>" + _starHint + "</color>";
#endif
                _label.text = name + suffix;
                _hint.gameObject.SetActive(true);
                _hint.SetAsLastSibling();
                Rect bounds = panel.rect;
                float width = Mathf.Min(bounds.width - 12f, Mathf.Clamp(_label.preferredWidth + 24f, 96f, 350f));
                float height = _label.GetPreferredValues(_label.text, width - 18f, 999f).y + 12f;
                var cell = GetComponent<RectTransform>();
                Vector3 top = panel.InverseTransformPoint(cell.TransformPoint(new Vector3(cell.rect.center.x, cell.rect.yMax, 0)));
                float y = top.y + 5f;
                if (y + height > bounds.yMax)
                    y = panel.InverseTransformPoint(cell.TransformPoint(new Vector3(0, cell.rect.yMin, 0))).y - height - 5f;
                _hint.sizeDelta = new Vector2(width, height);
                _hint.anchoredPosition = new Vector2(
                    Mathf.Clamp(top.x, bounds.xMin + width / 2 + 4, bounds.xMax - width / 2 - 4),
                    Mathf.Clamp(y, bounds.yMin + 4, bounds.yMax - height - 4) + height / 2);
            }
            catch (Exception ex)
            {
                if (_hint != null) _hint.gameObject.SetActive(false);
                ObjectsPreviewPlugin.LogDebug("Item hint unavailable: " + ex.Message);
            }
        }

        private static string ItemName(string id)
        {
            foreach (string suffix in new[] { " Name", " ShortName" })
            {
                string key = id + suffix;
                string value = ObjectivePreviewController.SafeLocalize(key);
                if (!string.IsNullOrWhiteSpace(value) && value != key) return value;
            }
            return id;
        }

#if IL2CPP
        private static bool MenuEnabled => Settings.Enabled && Settings.ItemContextMenu &&
            ObjectiveCellInput.Expanded && !RuntimeApi.InRaid;

        private static SimpleContextMenu _previewMenu;
        private static Il2CppSystem.Action _unsubscribeMenu;
        internal static bool MenuOpen => _previewMenu is not null &&
            _previewMenu != null && _previewMenu.gameObject.activeInHierarchy;

        // EFT reuses this menu for other screens. Never treat a later opening by
        // the inventory or another mod as a QuestPreview right-click.
        internal static void ReleaseMenu()
        {
            _previewMenu = null;
            var unsubscribe = _unsubscribeMenu;
            _unsubscribeMenu = null;
            try { unsubscribe?.Invoke(); }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("item menu unsubscribe", ex); }
        }

        private void OpenMenu(Vector2 position)
        {
            try
            {
                var ui = ItemUiContext.Instance;
                if (ui == null || !ItemIconCache.CanRender(_templateId)) return;
                var factory = Singleton<ItemFactory>.Instance;
                if (factory == null || !factory.ItemTemplates.ContainsKey(_templateId)) return;
                var item = factory.GetPresetItem(_templateId);
                if (item == null) return;
                var context = new DefaultItemContext(item, EItemViewType.Quest);
                ObjectiveCellInput.CloseActive();
                ReleaseMenu();
                ui.ShowContextMenu(context, position);
                var menu = ui.ContextMenu;
                if (menu == null || !menu.gameObject.activeInHierarchy) return;
                _unsubscribeMenu = menu.OnMenuClosed?.Subscribe((Action)ReleaseMenu);
                if (_unsubscribeMenu != null) _previewMenu = menu;
            }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("quest item context menu", ex); }
        }
#endif

        public void OnPointerClick(PointerEventData data)
        {
            if (data?.button == PointerEventData.InputButton.Middle)
            {
                ObjectiveCellInput.PinOpenPanel();
                return;
            }
#if IL2CPP
            if (data?.button == PointerEventData.InputButton.Right && isActiveAndEnabled && MenuEnabled)
            {
                Clicks.Reset();
                data.Use();
                OpenMenu(data.position);
                return;
            }
#endif
            if (data == null || data.button != PointerEventData.InputButton.Left ||
                !isActiveAndEnabled || string.IsNullOrEmpty(_templateId)) return;
            data.Use();
            if (!Clicks.Click(GetInstanceID() + "/" + _templateId, Time.unscaledTime, Settings.DoubleClickWindow))
                return;
            try
            {
                ItemFactory factory = Singleton<ItemFactory>.Instance;
                if (factory == null || !factory.ItemTemplates.ContainsKey(_templateId)) return;
                Item item = factory.GetPresetItem(_templateId);
                if (item != null) Inspect(item);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Item preview unavailable for " + _templateId + ": " + ex.Message);
            }
        }

#if IL2CPP
        // Clone both native objects. Changing the preset or the factory's shared template
        // would affect other UI and could outlive the inspection window.
        internal static Item InspectionCopy(Item source)
        {
            var original = source.Template;
            if (original == null || source.ExaminedByDefault) return source;
            var template = original.MemberwiseClone().Cast<ItemTemplate>();
            var copy = source.MemberwiseClone().Cast<Item>();
            if (template.Pointer == original.Pointer || copy.Pointer == source.Pointer) return source;
            template.ExaminedByDefault = true;
            copy._Template_k__BackingField = template;
            if (!copy.ExaminedByDefault)
                ObjectsPreviewPlugin.LogDebug("Preview item does not honor its local examination flag: " + source.TemplateId);
            return copy;
        }
#endif

        internal static bool Inspect(Item item)
        {
            if (item == null || ItemUiContext.Instance == null) return false;
            try
            {
#if IL2CPP
                if (Settings.AllowUnexaminedPreview)
                {
                    try { item = InspectionCopy(item); }
                    catch (Exception ex)
                    {
                        ObjectsPreviewPlugin.LogDebug("Using normal item inspection: " + ex.Message);
                    }
                }
#endif
                var context = new DefaultItemContext(item, EItemViewType.Quest);
                var interactions = context.GetItemContextInteractions(null);
                ObjectiveCellInput.CloseActive();
                ItemUiContext.Instance.Inspect(context, interactions);
                return true;
            }
            catch (Exception ex)
            {
                // EFT may check a detached preset's owner after opening the native inspector.
                for (Exception current = ex; current != null; current = current.InnerException)
                    if (current.Message?.IndexOf("Trying to get owner of discarded item",
                        StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                ObjectsPreviewPlugin.LogWarning("Unable to inspect objective item: " + ex);
                return false;
            }
        }
    }
}
