using System;
using System.Collections.Generic;
using ObjectsPreview.Integrations;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    /// <summary>
    /// Rich tooltip used by objectives that have several map-area pages. The
    /// left side rotates through the native condition icon and every resolved map.
    /// </summary>
    internal static class AreaObjectiveTooltip
    {
        private static GameObject _current;

        internal static void Show(
            TooltipContent content,
            TMP_Text styleSource,
            RectTransform anchor,
            Sprite conditionIcon,
            IList<ObjectiveAreaPreview> areas)
        {
            Hide();
            UnifiedObjectiveTooltip.Hide();
            CombatObjectiveTooltip.Hide();
            if (content == null || anchor == null)
            {
                return;
            }
            Canvas canvas = anchor.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return;
            }

            _current = TooltipFrame.Create("ObjectsPreview.AreaObjectiveTooltip", canvas);
            AreaObjectiveTooltipView view = _current.GetComponent<AreaObjectiveTooltipView>() ??
                _current.AddComponent<AreaObjectiveTooltipView>();
            view.Initialize(
                content,
                styleSource,
                conditionIcon,
                areas);
        }

        internal static void Hide()
        {
            if (_current == null)
            {
                return;
            }
            GameObject old = _current;
            _current = null;
            TooltipFrame.Release(old);
        }

        internal static void Shutdown()
        {
            Hide();
        }

        private sealed class AreaObjectiveTooltipView : MonoBehaviour, ITooltipPooledView, ITooltipRuntimeTick
        {
#if IL2CPP
            public AreaObjectiveTooltipView(System.IntPtr pointer) : base(pointer) { }
#endif
            private const float Height = 440f;
            private const float VisualWidth = 240f;
            private readonly List<GameObject> _pages = new List<GameObject>();
            private int _pageIndex;
            private float _nextRotation;

            public void ResetForReuse()
            {
                _pages.Clear();
                _pageIndex = 0;
                _nextRotation = 0f;
            }

            private void OnEnable() => TooltipRuntimeScheduler.Register(this);

            private void OnDisable() => TooltipRuntimeScheduler.Unregister(this);

            internal void Initialize(
                TooltipContent content,
                TMP_Text styleSource,
                Sprite conditionIcon,
                IList<ObjectiveAreaPreview> areas)
            {
                RectTransform panel = GetComponent<RectTransform>();
                Canvas canvas = GetComponentInParent<Canvas>();
                Vector2 available = TooltipFrame.Available(canvas);
                float width = TooltipLayout.Width(available.x, 550f);
                float panelHeight = TooltipLayout.Height(Height, available.y, 300f);
                TooltipFrame.Size(panel, canvas, width, panelHeight);

                TMP_FontAsset font = styleSource != null ? styleSource.font : null;
                RectTransform visualRoot = CreateRect("Visual", panel);
                visualRoot.anchorMin = new Vector2(0f, 0f);
                visualRoot.anchorMax = new Vector2(0f, 1f);
                visualRoot.pivot = new Vector2(0f, 0.5f);
                visualRoot.anchoredPosition = new Vector2(12f, 0f);
                visualRoot.sizeDelta = new Vector2(VisualWidth, -24f);

                RectTransform primary = CreateRect("PrimaryVisual", visualRoot);
                Stretch(primary);
                _pages.Add(primary.gameObject);
                if (conditionIcon != null)
                {
                    Image icon = CreateImage("ConditionIcon", primary);
                    icon.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                    icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    icon.rectTransform.sizeDelta = new Vector2(138f, 138f);
                    icon.rectTransform.anchoredPosition = new Vector2(0f, 18f);
                    icon.sprite = conditionIcon;
                    icon.color = new Color(1f, 0.72f, 0.36f, 1f);
                    icon.preserveAspect = true;
                }
                else
                {
                    TMP_Text fallback = CreateText(
                        "Fallback",
                        primary,
                        font,
                        TextAlignmentOptions.Center,
                        46f,
                        new Color(1f, 0.62f, 0.22f));
                    Stretch(fallback.rectTransform);
                    fallback.text = UiText.Shelling;
                }
                TMP_Text primaryCaption = CreateText(
                    "Caption",
                    primary,
                    font,
                    TextAlignmentOptions.Bottom,
                    16f,
                    new Color(1f, 0.70f, 0.30f));
                primaryCaption.rectTransform.anchorMin = new Vector2(0f, 0f);
                primaryCaption.rectTransform.anchorMax = new Vector2(1f, 0f);
                primaryCaption.rectTransform.pivot = new Vector2(0.5f, 0f);
                primaryCaption.rectTransform.sizeDelta = new Vector2(0f, 34f);
                primaryCaption.rectTransform.anchoredPosition = new Vector2(0f, 12f);
                primaryCaption.text = UiText.UnderFire;

                if (areas != null)
                {
                    for (int i = 0; i < areas.Count; i++)
                    {
                        GameObject page = AreaMapPreviewFactory.Build(visualRoot, areas[i], font);
                        if (page == null)
                        {
                            continue;
                        }
                        page.SetActive(false);
                        _pages.Add(page);
                    }
                }
                if (_pages.Count > 1)
                {
                    _nextRotation = Time.unscaledTime + Settings.ItemRotationInterval;
                }

                string titleText = content.Title;
                RectTransform details = CreateRect("Details", panel);
                details.anchorMin = Vector2.zero;
                details.anchorMax = Vector2.one;
                details.offsetMin = new Vector2(VisualWidth + 28f, 14f);
                details.offsetMax = new Vector2(-16f, -14f);

                RectTransform titleViewport = CreateRect("TitleViewport", details);
                titleViewport.gameObject.AddComponent<RectMask2D>();
                titleViewport.anchorMin = new Vector2(0f, 1f);
                titleViewport.anchorMax = new Vector2(1f, 1f);
                titleViewport.pivot = new Vector2(0.5f, 1f);
                titleViewport.sizeDelta = new Vector2(0f, 44f);
                TMP_Text title = CreateText(
                    "Title",
                    titleViewport,
                    font,
                    TextAlignmentOptions.MidlineLeft,
                    24f,
                    new Color(0.86f, 0.82f, 0.67f));
                title.rectTransform.anchorMin = new Vector2(0f, 0f);
                title.rectTransform.anchorMax = new Vector2(0f, 1f);
                title.rectTransform.pivot = new Vector2(0f, 0.5f);
                title.rectTransform.sizeDelta = Vector2.zero;
                title.enableWordWrapping = false;
                title.overflowMode = TextOverflowModes.Overflow;
                title.text = titleText;
                ScrollingTitle.Attach(title, titleViewport);

                Image divider = CreateImage("Divider", details);
                divider.rectTransform.anchorMin = new Vector2(0f, 1f);
                divider.rectTransform.anchorMax = new Vector2(1f, 1f);
                divider.rectTransform.pivot = new Vector2(0.5f, 1f);
                divider.rectTransform.sizeDelta = new Vector2(0f, 2f);
                divider.rectTransform.anchoredPosition = new Vector2(0f, -46f);
                divider.color = new Color(0.52f, 0.50f, 0.42f, 0.7f);

                TooltipBody.Create(panel, content, font, details.rect.width).Mount(details, 0f, 0f, 56f, 0f);
            }

            public void TickRuntime()
            {
                int step = ObjectiveCellInput.PageStep;
                if (_pages.Count <= 1 || (step == 0 && (!ObjectiveCellInput.AutoRotate || Time.unscaledTime < _nextRotation)))
                {
                    return;
                }
                _pages[_pageIndex].SetActive(false);
                _pageIndex = HoverState.NextPage(_pageIndex, _pages.Count, step);
                _pages[_pageIndex].SetActive(true);
                _nextRotation = Time.unscaledTime + Settings.ItemRotationInterval;
            }

            private static RectTransform CreateRect(string name, Transform parent)
            {
                var gameObject = RuntimeApi.Create(name, typeof(RectTransform));
                gameObject.transform.SetParent(parent, false);
                return gameObject.GetComponent<RectTransform>();
            }

            private static Image CreateImage(string name, Transform parent)
            {
                var gameObject = RuntimeApi.Create(
                    name,
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                gameObject.transform.SetParent(parent, false);
                Image image = gameObject.GetComponent<Image>();
                image.raycastTarget = false;
                return image;
            }

            private static TMP_Text CreateText(
                string name,
                Transform parent,
                TMP_FontAsset font,
                TextAlignmentOptions alignment,
                float size,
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
                text.fontSize = size;
                text.color = color;
                text.raycastTarget = false;
                return text;
            }

            private static void Stretch(RectTransform rect)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
        }
    }

}
