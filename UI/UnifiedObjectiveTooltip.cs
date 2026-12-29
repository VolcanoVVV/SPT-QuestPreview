using System;
using System.Collections.Generic;
using EFT.UI;
using ObjectsPreview.Integrations;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed class ObjectiveTooltipVisualPage
    {
        internal Sprite Sprite;
        internal string Title;
        internal string TemplateId;
        internal ObjectiveAreaPreview MapArea;
        internal DynamicMapPreviewLayer MapLayer;
    }

    /// <summary>
    /// Shared presentation for every non-combat tooltip created by this mod.
    /// Combat keeps its richer portrait/requirements layout, while this panel
    /// deliberately reuses the same palette, typography and screen positioning.
    /// </summary>
    internal static class UnifiedObjectiveTooltip
    {
        private const float VisualWidth = 180f;
        private const float MinimumHeight = 112f;
        private const float MaximumHeight = 620f;
        private const float HeaderHeight = 48f;
        private const float HorizontalPadding = 18f;
        private const float BottomPadding = 16f;
        private const float ThumbnailStripHeight = 116f;
        private static GameObject _current;

        internal static void Show(TooltipContent content, RectTransform anchor, TMP_Text styleSource)
        {
            Show(content, anchor, styleSource, null);
        }

        internal static void Show(
            TooltipContent content,
            RectTransform anchor,
            TMP_Text styleSource,
            IList<ObjectiveTooltipVisualPage> suppliedVisualPages)
        {
            Show(content, anchor, styleSource, suppliedVisualPages, false);
        }

        internal static void Show(
            TooltipContent content,
            RectTransform anchor,
            TMP_Text styleSource,
            IList<ObjectiveTooltipVisualPage> suppliedVisualPages,
            bool showThumbnailStrip)
        {
            Hide();
            if (content == null || anchor == null)
            {
                return;
            }

            Canvas canvas = anchor.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            string titleText = content.Title;
            Sprite previewSprite = content.ListOnly ? null : ResolvePreviewSprite(anchor);
            var visualPages = new List<ObjectiveTooltipVisualPage>();
            if (suppliedVisualPages != null)
            {
                for (int i = 0; i < suppliedVisualPages.Count; i++)
                {
                    ObjectiveTooltipVisualPage page = suppliedVisualPages[i];
                    if (page != null && (page.Sprite != null || !string.IsNullOrEmpty(page.TemplateId) ||
                        (page.MapArea != null && page.MapLayer != null && page.MapLayer.CanRender)))
                    {
                        visualPages.Add(page);
                    }
                }
            }
            if (visualPages.Count > 0)
            {
                previewSprite = visualPages[0].Sprite;
                if (!string.IsNullOrEmpty(visualPages[0].Title))
                {
                    titleText = visualPages[0].Title;
                }
            }
            Sprite firSprite = null;
            if (content.FoundInRaid)
            {
                FirIconResolver.TryGetSprite(out firSprite);
            }
            bool hasVisual = previewSprite != null || visualPages.Count > 0;
            bool itemCarousel = showThumbnailStrip && visualPages.Count > 1 &&
                visualPages.TrueForAll(page => !string.IsNullOrEmpty(page.TemplateId));
            Vector2 available = TooltipFrame.Available(canvas);
            bool maps = visualPages.Count > 0 && visualPages.TrueForAll(p => p.MapArea != null);
            bool points = maps && visualPages.Exists(p => p.MapArea.Kind == ObjectiveAreaKind.LocationPoint ||
                p.MapArea.Kind == ObjectiveAreaKind.ExtractionPoint);
            var mode = TooltipLayout.MapMode(maps && content.Groups.Count == 0, maps && !points, points, ObjectiveCellInput.Expanded,
                Settings.Overview, available.x, available.y);
            bool wide = mode != MapPresentation.Inline;
            float visualWidth = maps ? 242f : VisualWidth;
            float contentLeft = hasVisual && !wide ? visualWidth + 28f : HorizontalPadding;
            float width = TooltipLayout.Width(available.x, hasVisual ? 496f : 340f);
            if (wide) width = Mathf.Min(available.x, mode == MapPresentation.Overview ? 900f : 800f);
            float mapHeight = wide ? Mathf.Clamp(available.y * 0.4f, 190f, 332f) : 0f;
            _current = TooltipFrame.Create("ObjectsPreview.UnifiedTooltip", canvas);
            var panel = (RectTransform)_current.transform;
            TMP_FontAsset font = styleSource != null ? styleSource.font : null;
            Image itemPreview = null;
            TMP_Text visualCounter = null;
            TMP_Text title = content.ListOnly ? CreateTitle(panel, font, contentLeft, titleText) : null;
            var strips = new TooltipStrips();
            strips.Register(itemCarousel, ThumbnailStripHeight,
                offset => CreateThumbnailStrip(panel, font, visualPages, contentLeft, itemPreview, title, visualCounter, offset, null));
            strips.Register(content.Groups.Count > 0, ThumbnailStripHeight,
                offset => CreateThumbnailStrip(panel, font, null, contentLeft, null, null, null, offset, content.Groups));
            float thumbnailHeight = strips.Height;
            var body = content.ListOnly
                ? TooltipBody.CreateList(panel, content, font, available.x,
                    title.GetPreferredValues(titleText).x + 4f, HorizontalPadding, out width)
                : TooltipBody.Create(panel, content, font, width - contentLeft - HorizontalPadding);
            float contentHeight = body.Height;
            float top = HeaderHeight + 10f + (wide ? mapHeight + 10f : 0f);
            float bottom = BottomPadding + thumbnailHeight;
            float minimum = wide ? top + 88f :
                Mathf.Max(visualPages.Exists(page => page.MapArea != null) ? 300f : 0f, MinimumHeight + thumbnailHeight);
            float height = TooltipLayout.Height(Mathf.Min(MaximumHeight, top + bottom + contentHeight),
                available.y, minimum);
            TooltipFrame.Size(panel, canvas, width, height);
            body.Mount(panel, contentLeft, HorizontalPadding, top, bottom);
            var visualObjects = new List<GameObject>();
            if (hasVisual)
            {
                RectTransform visualRoot = CreateRect("Visual", panel);
                visualRoot.anchorMin = new Vector2(0f, 0f);
                visualRoot.anchorMax = new Vector2(0f, 1f);
                visualRoot.pivot = new Vector2(0f, 0.5f);
                visualRoot.anchoredPosition = new Vector2(12f, 0f);
                visualRoot.sizeDelta = new Vector2(visualWidth, -24f);
                if (wide)
                {
                    visualRoot.anchorMin = new Vector2(0f, 1f);
                    visualRoot.anchorMax = new Vector2(1f, 1f);
                    visualRoot.pivot = new Vector2(0.5f, 1f);
                    visualRoot.anchoredPosition = new Vector2(0f, -HeaderHeight - 8f);
                    visualRoot.sizeDelta = new Vector2(-HorizontalPadding * 2f, mapHeight);
                    visualWidth = width - 2f * HorizontalPadding;
                }

                int pageCount = itemCarousel ? 1 : visualPages.Count > 0 ? visualPages.Count : 1;
                for (int i = 0; i < pageCount; i++)
                {
                    ObjectiveTooltipVisualPage page = visualPages.Count > 0 ? visualPages[i] : null;
                    if (page != null && page.MapArea != null)
                    {
                        GameObject map = MapTooltipPage.Create(visualRoot, page, font, mode,
                            visualWidth, wide ? mapHeight : height - 24f, i == 0);
                        if (map != null)
                        {
                            map.SetActive(i == 0);
                            visualObjects.Add(map);
                            continue;
                        }
                    }
                    Image preview = CreateImage("Preview." + i, visualRoot);
                    preview.rectTransform.anchorMin = Vector2.zero;
                    preview.rectTransform.anchorMax = Vector2.one;
                    preview.rectTransform.offsetMin = new Vector2(8f, 8f);
                    preview.rectTransform.offsetMax = new Vector2(-8f, -8f);
                    preview.sprite = visualPages.Count > 0
                        ? visualPages[i].Sprite
                        : previewSprite;
                    preview.enabled = preview.sprite != null;
                    if (itemCarousel) itemPreview = preview;
                    else if (page == null && content.SingleItemId != null && ObjectiveCellInput.Expanded)
                        TooltipItemLink.Bind(preview, content.SingleItemId);
                    preview.color = Color.white;
                    preview.preserveAspect = true;
                    preview.gameObject.SetActive(i == 0);
                    visualObjects.Add(preview.gameObject);
                }

                if (visualObjects.Count > 1 || itemCarousel)
                {
                    visualCounter = CreateText(
                        "VisualCounter",
                        visualRoot,
                        font,
                        TextAlignmentOptions.TopRight,
                        14f,
                        new Color(0.96f, 0.82f, 0.38f));
                    visualCounter.rectTransform.anchorMin = Vector2.zero;
                    visualCounter.rectTransform.anchorMax = Vector2.one;
                    visualCounter.rectTransform.offsetMin = new Vector2(8f, 8f);
                    visualCounter.rectTransform.offsetMax = new Vector2(-8f, -8f);
                    visualCounter.text = "1/" + visualPages.Count;
                }

                if (firSprite != null)
                {
                    Image firBadge = CreateImage("FirPreviewBadge", visualRoot);
                    firBadge.rectTransform.anchorMin = new Vector2(1f, 0f);
                    firBadge.rectTransform.anchorMax = new Vector2(1f, 0f);
                    firBadge.rectTransform.pivot = new Vector2(1f, 0f);
                    firBadge.rectTransform.sizeDelta = new Vector2(28f, 28f);
                    firBadge.rectTransform.anchoredPosition = new Vector2(-10f, 10f);
                    firBadge.sprite = firSprite;
                    firBadge.color = Color.white;
                    firBadge.preserveAspect = true;
                }
            }

            title ??= CreateTitle(panel, font, contentLeft, titleText);
            if (visualObjects.Count > 1)
            {
                (_current.GetComponent<ObjectiveTooltipVisualRotator>() ??
                    _current.AddComponent<ObjectiveTooltipVisualRotator>()).Initialize(
                    visualObjects,
                    visualPages,
                    title,
                    visualCounter);
            }
            strips.Mount();

            Image divider = CreateImage("Divider", panel);
            divider.color = new Color(0.52f, 0.50f, 0.42f, 0.7f);
            divider.rectTransform.anchorMin = new Vector2(0f, 1f);
            divider.rectTransform.anchorMax = new Vector2(1f, 1f);
            divider.rectTransform.pivot = new Vector2(0.5f, 1f);
            divider.rectTransform.offsetMin = new Vector2(contentLeft, -HeaderHeight - 1f);
            divider.rectTransform.offsetMax = new Vector2(-HorizontalPadding, -HeaderHeight + 1f);
        }

        private static TMP_Text CreateTitle(RectTransform panel, TMP_FontAsset font, float contentLeft, string titleText)
        {
            RectTransform titleViewport = CreateRect("TitleViewport", panel);
            titleViewport.gameObject.AddComponent<RectMask2D>();
            titleViewport.anchorMin = new Vector2(0f, 1f);
            titleViewport.anchorMax = new Vector2(1f, 1f);
            titleViewport.pivot = new Vector2(0.5f, 1f);
            titleViewport.offsetMin = new Vector2(contentLeft, -HeaderHeight);
            titleViewport.offsetMax = new Vector2(-HorizontalPadding, 0f);

            var title = CreateText("Title", titleViewport, font, TextAlignmentOptions.MidlineLeft,
                24f, new Color(0.86f, 0.82f, 0.67f));
            title.rectTransform.anchorMin = Vector2.zero;
            title.rectTransform.anchorMax = new Vector2(0f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            title.rectTransform.sizeDelta = Vector2.zero;
            title.enableWordWrapping = false;
            title.overflowMode = TextOverflowModes.Overflow;
            title.text = titleText;
            ScrollingTitle.Attach(title, titleViewport);
            return title;
        }

        private static void CreateThumbnailStrip(
            RectTransform panel,
            TMP_FontAsset font,
            IList<ObjectiveTooltipVisualPage> pages,
            float contentLeft, Image preview, TMP_Text title, TMP_Text counter, float offset, List<TooltipGroup> groups)
        {
            RectTransform strip = CreateRect("ThumbnailStrip", panel);
            strip.anchorMin = new Vector2(0f, 0f);
            strip.anchorMax = new Vector2(1f, 0f);
            strip.pivot = new Vector2(0.5f, 0f);
            strip.offsetMin = new Vector2(contentLeft, offset + 10f);
            strip.offsetMax = new Vector2(-HorizontalPadding, offset + ThumbnailStripHeight - 8f);

            TMP_Text label = CreateText(
                "ThumbnailLabel",
                strip,
                font,
                TextAlignmentOptions.TopLeft,
                14f,
                new Color(0.96f, 0.82f, 0.38f));
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.pivot = new Vector2(0.5f, 1f);
            label.rectTransform.offsetMin = new Vector2(0f, -22f);
            label.rectTransform.offsetMax = Vector2.zero;
            label.text = UiText.Combine;
            label.rectTransform.offsetMax = new Vector2(-64f, 0);
            label.enableAutoSizing = true;
            label.fontSizeMin = 11;
            label.fontSizeMax = 14;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;

            TMP_Text range = CreateText(
                "ThumbnailRange",
                strip,
                font,
                TextAlignmentOptions.TopRight,
                13f,
                new Color(0.78f, 0.78f, 0.72f));
            range.rectTransform.anchorMin = new Vector2(0f, 1f);
            range.rectTransform.anchorMax = new Vector2(1f, 1f);
            range.rectTransform.pivot = new Vector2(0.5f, 1f);
            range.rectTransform.offsetMin = new Vector2(0f, -22f);
            range.rectTransform.offsetMax = Vector2.zero;

            var icons = new List<Image>();
            var names = new List<TMP_Text>();
            const float gap = 5f;
            float available = panel.sizeDelta.x - contentLeft - HorizontalPadding;
            int columns = TooltipLayout.Columns(available);
            float cellWidth = (available - gap * (columns - 1)) / columns;
            for (int slot = 0; slot < columns; slot++)
            {
                Image background = CreateImage("Thumbnail." + slot, strip);
                RectTransform cell = background.rectTransform;
                cell.anchorMin = Vector2.zero;
                cell.anchorMax = new Vector2(0f, 1f);
                cell.pivot = new Vector2(0f, 0.5f);
                cell.sizeDelta = new Vector2(cellWidth, -24f);
                cell.anchoredPosition = new Vector2(slot * (cellWidth + gap), -12f);
                background.color = new Color(0.12f, 0.105f, 0.065f, 0.96f);
                Outline outline = cell.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.92f, 0.72f, 0.08f, 0.95f);
                outline.effectDistance = new Vector2(1f, -1f);
                Image icon = CreateImage("Icon", cell);
                icon.rectTransform.anchorMin = Vector2.zero;
                icon.rectTransform.anchorMax = Vector2.one;
                icon.rectTransform.offsetMin = new Vector2(5f, 5f);
                icon.rectTransform.offsetMax = new Vector2(-5f, -5f);
                icon.color = Color.white;
                icon.preserveAspect = true;
                TMP_Text name = CreateText("Name", cell, font, TextAlignmentOptions.Center,
                    13f, new Color(0.78f, 0.78f, 0.72f));
                name.rectTransform.anchorMin = Vector2.zero;
                name.rectTransform.anchorMax = Vector2.one;
                name.rectTransform.offsetMin = new Vector2(4f, 4f);
                name.rectTransform.offsetMax = new Vector2(-4f, -4f);
                name.enableWordWrapping = true;
                name.overflowMode = TextOverflowModes.Ellipsis;
                icons.Add(icon);
                names.Add(name);
            }
            if (groups != null)
            {
                strip.gameObject.AddComponent<ItemTooltipCarousel>().InitializeGroups(groups, icons, names, label, range);
            }
            else if (preview != null)
            {
                ItemTooltipCarousel carousel = _current.GetComponent<ItemTooltipCarousel>() ??
                    _current.AddComponent<ItemTooltipCarousel>();
                carousel.Initialize(pages, icons, names, preview, title, counter, range);
            }
        }

        internal static void Hide()
        {
            if (_current == null)
            {
                return;
            }

            GameObject old = _current;
            _current = null;
            old.SetActive(false);
            TooltipFrame.Release(old);
        }

        internal static void Shutdown()
        {
            Hide();
        }

        private static TMP_Text CreateText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            TextAlignmentOptions alignment,
            float fontSize,
            Color color)
        {
            var gameObject = RuntimeApi.Create(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);
            TMP_Text text = gameObject.GetComponent<TMP_Text>();
            if (font != null)
            {
                text.font = font;
            }
            text.alignment = alignment;
            text.fontSize = fontSize;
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

        private static Sprite ResolvePreviewSprite(RectTransform anchor)
        {
            Image[] images = anchor.GetComponentsInChildren<Image>(false);
            string[] preferredNames =
            {
                "ObjectsPreview.ItemImage",
                "ObjectsPreview.ProgressIcon",
                "ObjectsPreview.ActionIcon"
            };
            for (int preferred = 0; preferred < preferredNames.Length; preferred++)
            {
                for (int i = 0; i < images.Length; i++)
                {
                    Image image = images[i];
                    if (image != null && image.enabled && image.sprite != null &&
                        string.Equals(image.gameObject.name, preferredNames[preferred], StringComparison.Ordinal))
                    {
                        return image.sprite;
                    }
                }
            }

            Image host = anchor.GetComponent<Image>();
            if (host != null && host.enabled && host.sprite != null)
            {
                return host.sprite;
            }

            QuestObjectiveView view = anchor.GetComponentInParent<QuestObjectiveView>();
            return view != null && view._icon != null && view._icon.enabled
                ? view._icon.sprite
                : null;
        }

    }

    internal sealed class ObjectiveTooltipVisualRotator : MonoBehaviour, ITooltipRuntimeTick, ITooltipPooledView
    {
#if IL2CPP
        public ObjectiveTooltipVisualRotator(System.IntPtr pointer) : base(pointer) { }
#endif
        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<ObjectiveTooltipVisualPage> _pages =
            new List<ObjectiveTooltipVisualPage>();
        private TMP_Text _title;
        private TMP_Text _counter;
        private int _index;
        private float _nextRotation;

        public void ResetForReuse()
        {
            _objects.Clear();
            _pages.Clear();
            _title = _counter = null;
            _index = 0;
            _nextRotation = 0;
        }

        internal void Initialize(
            IList<GameObject> objects,
            IList<ObjectiveTooltipVisualPage> pages,
            TMP_Text title,
            TMP_Text counter)
        {
            ResetForReuse();
            _objects.AddRange(objects);
            if (pages != null)
            {
                _pages.AddRange(pages);
            }
            _title = title;
            _counter = counter;
            _nextRotation = Time.unscaledTime + Settings.ItemRotationInterval;
        }

        private void OnEnable() => TooltipRuntimeScheduler.Register(this);

        private void OnDisable()
        {
            TooltipRuntimeScheduler.Unregister(this);
            ResetForReuse();
        }

        public void TickRuntime()
        {
            int step = ObjectiveCellInput.PageStep;
            if (_objects.Count <= 1 || (step == 0 && (!ObjectiveCellInput.AutoRotate || Time.unscaledTime < _nextRotation)))
            {
                return;
            }
            _objects[_index].SetActive(false);
            _index = HoverState.NextPage(_index, _objects.Count, step);
            _objects[_index].SetActive(true);
            if (_title != null && _index < _pages.Count &&
                !string.IsNullOrEmpty(_pages[_index].Title))
            {
                _title.text = _pages[_index].Title;
            }
            if (_counter != null)
            {
                _counter.text = (_index + 1) + "/" + _objects.Count;
            }
            _nextRotation = Time.unscaledTime + Settings.ItemRotationInterval;
        }
    }

}
