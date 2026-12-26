#if IL2CPP
using System;
using EFT.Quests;
using EFT.UI.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    // Bind only the row the game actually shows. Never walk a chapter's hidden branches.
    internal sealed class StoryObjectiveBinding : MonoBehaviour, IRuntimeComponentTick
    {
        public StoryObjectiveBinding(IntPtr pointer) : base(pointer) { }

        private MainQuestTaskView _row;
        private MainQuest _quest;
        private Condition _condition;
        private IChaptersViewController _controller;
        private ObjectivePreviewController _preview;
        private RectTransform _slot;
        private TMP_Text _title;
        private float _nextLayout;
        private bool _pending;
        private RectTransform _host;
        private HorizontalLayoutGroup _header;
        private LayoutElement _height;
        private LayoutElement _markers;
        private TextAnchor _alignment;
        private float _originalHeight;
        private float _originalMarkerHeight;
        private const float Gap = 6f;

        internal static void Attach(MainQuestTaskView row, MainQuest quest, Condition condition,
            IChaptersViewController controller)
        {
            var binding = row.GetComponent<StoryObjectiveBinding>() ?? row.gameObject.AddComponent<StoryObjectiveBinding>();
            binding.Release();
            binding._row = row;
            binding._quest = quest;
            binding._condition = condition;
            binding._controller = controller;
            binding.Schedule();
        }

        private void OnEnable() => Schedule();
        internal void Schedule()
        {
            _pending = true;
            if (isActiveAndEnabled && _row != null) RuntimeComponentScheduler.Register(this);
        }

        private void OnDisable()
        {
            RuntimeComponentScheduler.Unregister(this);
            Release();
        }

        private void Release()
        {
            RestoreHeight();
            _title = null;
            if (_preview != null) _preview.ReleaseBinding();
            if (_slot != null) _slot.gameObject.SetActive(false);
        }

        public void TickRuntimeComponent()
        {
            try
            {
                if (_pending)
                {
                    _pending = false;
                    BindVisibleRow();
                    if (_title == null)
                    {
                        RuntimeComponentScheduler.Unregister(this);
                        return;
                    }
                    PositionAfterTitle(true);
                    _nextLayout = 0f;
                }
                else if (Time.unscaledTime >= _nextLayout)
                {
                    // A layout pass, a live counter or a resolution change can move the last line.
                    _nextLayout = Time.unscaledTime + 0.2f;
                    PositionAfterTitle(false);
                }
            }
            catch
            {
                Release();
                throw;
            }
        }

        private void BindVisibleRow()
        {
            // Wait until native Show/visibility and the optional nested objective have finished.
            Release();
            if (_row == null || _quest == null || _condition == null || _controller == null ||
                _row._quest?.Pointer != _quest.Pointer || _row._condition?.Pointer != _condition.Pointer) return;
            var title = _row._titleField;
            if (title == null || !title.isActiveAndEnabled || string.IsNullOrWhiteSpace(title.text)) return;
            var nested = _row._conditionView;
            if (nested != null && nested.isActiveAndEnabled &&
                nested.GetComponent<ObjectivePreviewController>()?.HasPreview == true) return;

            if (_slot == null)
            {
                var slot = RuntimeApi.Create("ObjectsPreview.StorySlot", typeof(RectTransform), typeof(LayoutElement));
                slot.GetComponent<LayoutElement>().ignoreLayout = true;
                _slot = slot.GetComponent<RectTransform>();
                _slot.sizeDelta = Vector2.zero;
                var host = RuntimeApi.Create("ObjectsPreview.StoryPreview", typeof(RectTransform), typeof(Image));
                _host = host.GetComponent<RectTransform>();
                _host.SetParent(_slot, false);
                host.SetActive(false);
                _preview = host.AddComponent<ObjectivePreviewController>();
            }
            _title = title;
            _slot.SetParent(title.transform, false);
            _slot.anchorMin = _slot.anchorMax = title.rectTransform.pivot;
            _slot.gameObject.SetActive(true);
            _preview.Bind(_row, _quest, _condition, _controller.QuestController, _controller.ItemController,
                title, null);
        }

        // The 5.0 Info group owns the title, counter and dialog buttons. Give it
        // vertical space only. The independent overlay never competes for text width.
        internal static float HeaderHeight(float cell, float nativeMinimum) =>
            Math.Max(nativeMinimum, cell + 4f);

        private void ReserveHeight(float cell)
        {
            if (_header == null)
            {
                _header = _title.transform.parent.GetComponent<HorizontalLayoutGroup>();
                if (_header == null) return;
                _alignment = _header.childAlignment;
                _header.childAlignment = (TextAnchor)((int)TextAnchor.MiddleLeft + (int)_alignment % 3);
                _height = _header.GetComponent<LayoutElement>() ?? _header.gameObject.AddComponent<LayoutElement>();
                _originalHeight = _height.minHeight;
                var check = _row._checkMarkBorder;
                if (check != null && check.transform.parent != null)
                {
                    _markers = check.transform.parent.GetComponent<LayoutElement>();
                    if (_markers != null) _originalMarkerHeight = _markers.minHeight;
                }
            }
            float minimum = HeaderHeight(cell, _originalHeight);
            if (_height.minHeight != minimum) _height.minHeight = minimum;
            if (_markers != null)
            {
                float markerHeight = Math.Max(_originalMarkerHeight, minimum);
                if (_markers.minHeight != markerHeight) _markers.minHeight = markerHeight;
            }
        }

        private void RestoreHeight()
        {
            if (_height != null) _height.minHeight = _originalHeight;
            if (_markers != null) _markers.minHeight = _originalMarkerHeight;
            if (_header != null) _header.childAlignment = _alignment;
            _header = null;
            _height = _markers = null;
        }

        private void PositionAfterTitle(bool force)
        {
            if (_title == null || !_title.isActiveAndEnabled || !_preview.HasPreview)
            {
                RestoreHeight();
                return;
            }
            float cell = _host.sizeDelta.y;
            if (cell <= 0f) return;
            ReserveHeight(cell);
            if (force) _title.ForceMeshUpdate(false, false);
            RectTransform rect = _title.rectTransform;
            if (rect.rect.width <= 0f) return;

            // Use the furthest visible line for naturally wrapped titles, and
            // stay clear of native counters or dialog controls following them.
            float right = _title.textBounds.max.x;
            if (_header != null)
            {
                Transform parent = rect.parent;
                int count = parent.childCount;
                for (int i = rect.GetSiblingIndex() + 1; i < count; ++i)
                {
                    Transform sibling = parent.GetChild(i);
                    if (!sibling.gameObject.activeInHierarchy) continue;
                    var edge = sibling.GetComponent<RectTransform>();
                    if (edge == null || edge.rect.width <= 0f) continue;
                    var layout = sibling.GetComponent<LayoutElement>();
                    if (layout != null && layout.ignoreLayout) continue;
                    right = Math.Max(right, rect.InverseTransformPoint(
                        edge.TransformPoint(new Vector3(edge.rect.xMax, 0f, 0f))).x);
                }
            }
            var target = new Vector2(right + Gap + cell * 0.5f, rect.rect.center.y);
            if (_slot.anchoredPosition != target) _slot.anchoredPosition = target;
        }
    }
}
#endif
