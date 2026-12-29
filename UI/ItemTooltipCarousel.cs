using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    // One large image and two to four reusable cells, regardless of candidate count.
    internal sealed class ItemTooltipCarousel : MonoBehaviour, ITooltipPooledView, ITooltipRuntimeTick
    {
#if IL2CPP
        public ItemTooltipCarousel(System.IntPtr pointer) : base(pointer) { }
#endif
        private IList<ObjectiveTooltipVisualPage> _items;
        private IList<Image> _icons;
        private IList<TMP_Text> _names;
        private Image _preview;
        private TMP_Text _title;
        private TMP_Text _counter;
        private TMP_Text _range;
        private List<TooltipGroupPage> _groups;
        private int _index;
        private int _pageStart = -1;
        private readonly ItemIconCache.Batch _iconsBatch = new();
        private readonly TooltipPageLoadState _load = new TooltipPageLoadState();

        public void ResetForReuse()
        {
            _iconsBatch.Cancel();
            _load.Reset();
            _groups = null;
            _items = null;
            _icons = null;
            _names = null;
            _preview = null;
            _title = null;
            _counter = null;
            _range = null;
            _index = 0;
            _pageStart = -1;
        }

        private void OnEnable() => TooltipRuntimeScheduler.Register(this);

        private void OnDisable()
        {
            TooltipRuntimeScheduler.Unregister(this);
            _iconsBatch.Cancel();
            _load.Reset();
        }

        internal void Initialize(IList<ObjectiveTooltipVisualPage> items,
            IList<Image> icons, IList<TMP_Text> names, Image preview,
            TMP_Text title, TMP_Text counter, TMP_Text range)
        {
            ResetForReuse();
            _items = items;
            _icons = icons;
            _names = names;
            _preview = preview;
            _title = title;
            _counter = counter;
            _range = range;
            ShowCurrent();
        }

        internal void InitializeGroups(List<TooltipGroup> groups, IList<Image> icons, IList<TMP_Text> names,
            TMP_Text label, TMP_Text range)
        {
            ResetForReuse();
            _groups = TooltipGroupPage.Paginate(groups, icons.Count);
            _icons = icons;
            _names = names;
            _title = label;
            _range = range;
            if (_groups.Count > 0) ShowGroup();
        }

        private void ShowGroup()
        {
            var page = _groups[_index];
            _title.text = page.Group.Label;
            _title.color = page.Group.Forbidden ? new Color(1,.48f,.38f) : new Color(.94f,.80f,.40f);
            _range.text = _groups.Count > 1 ? $"{_index+1}/{_groups.Count}" : "";
            _iconsBatch.Cancel();
            int version = _load.Begin(page.Count, Time.unscaledTime, Settings.ItemRotationInterval);
            for (int i = 0; i < _icons.Count; i++)
            {
                Image icon = _icons[i];
                TMP_Text name = _names[i];
                var cell = icon.transform.parent;
                cell.gameObject.SetActive(i < page.Count);
                if (i >= page.Count) continue;
                cell.GetComponent<Outline>().effectColor = _title.color;
                string id = page.Group.Ids[page.Start + i];
                TooltipItemLink.Bind(cell.GetComponent<Image>(), id, !page.Group.Forbidden);
                string key = id + " ShortName";
                string value = ObjectivePreviewController.SafeLocalize(key);
                name.text = value == key ? id : value;
                name.gameObject.SetActive(true);
                icon.sprite = null;
                icon.enabled = false;
                _iconsBatch.Request(id, sprite =>
                {
                    if (this == null || !isActiveAndEnabled || version != _load.Version || icon == null) return;
                    if (sprite != null)
                    {
                        icon.sprite = sprite;
                        icon.enabled = true;
                        name.gameObject.SetActive(false);
                    }
                    _load.Complete(version, Time.unscaledTime, Settings.ItemRotationInterval);
                }, true);
            }
        }

        private void ShowCurrent()
        {
            int start = _index / _icons.Count * _icons.Count;
            int count = Math.Min(_icons.Count, _items.Count - start);
            _title.text = _items[_index].Title;
            _counter.text = (_index + 1) + "/" + _items.Count;
            TooltipItemLink.Bind(_preview, _items[_index].TemplateId, false);
            _preview.sprite = _items[_index].Sprite;
            _preview.enabled = _preview.sprite != null;
            if (start == _pageStart)
            {
                _load.RestartInterval(Time.unscaledTime, Settings.ItemRotationInterval);
                return;
            }
            _pageStart = start;
            _iconsBatch.Cancel();
            int version = _load.Begin(count, Time.unscaledTime, Settings.ItemRotationInterval);
            _range.text = TooltipLayout.Range(start, _icons.Count, _items.Count);
            for (int slot = 0; slot < _icons.Count; slot++)
            {
                Image icon = _icons[slot];
                TMP_Text name = _names[slot];
                icon.transform.parent.gameObject.SetActive(slot < count);
                if (slot >= count) continue;
                int itemIndex = start + slot;
                ObjectiveTooltipVisualPage item = _items[itemIndex];
                TooltipItemLink.Bind(icon.transform.parent.GetComponent<Image>(), item.TemplateId);
                icon.sprite = null;
                icon.enabled = false;
                name.text = item.Title;
                name.gameObject.SetActive(true);
                if (item.Sprite != null)
                {
                    Apply(itemIndex, icon, name, item.Sprite, version);
                }
                else
                {
                    _iconsBatch.Request(item.TemplateId,
                        sprite => Apply(itemIndex, icon, name, sprite, version), true);
                }
            }

            // Request only the next page, without retaining UI callbacks.
            if (_items.Count > _icons.Count)
            {
                int next = start + _icons.Count;
                if (next >= _items.Count) next = 0;
                for (int i = next; i < Math.Min(next + _icons.Count, _items.Count); i++)
                    if (_items[i].Sprite == null) ItemIconCache.Request(_items[i].TemplateId, null, false);
            }
        }

        private void Apply(int index, Image icon, TMP_Text name, Sprite sprite, int version)
        {
            if (this == null || !isActiveAndEnabled || version != _load.Version) return;
            if (sprite != null)
            {
                _items[index].Sprite = sprite;
                icon.sprite = sprite;
                icon.enabled = true;
                name.gameObject.SetActive(false);
                if (index == _index)
                {
                    _preview.sprite = sprite;
                    _preview.enabled = true;
                }
            }
            _load.Complete(version, Time.unscaledTime, Settings.ItemRotationInterval);
        }

        public void TickRuntime()
        {
            int step = ObjectiveCellInput.PageStep;
            if (_groups != null)
            {
                if (_groups.Count > 1 && (step != 0 || (ObjectiveCellInput.AutoRotate && _load.CanAdvance(Time.unscaledTime))))
                {
                    _index = HoverState.NextPage(_index, _groups.Count, step);
                    ShowGroup();
                }
                return;
            }
            if (_items == null || _items.Count <= 1 ||
                (step == 0 && (!ObjectiveCellInput.AutoRotate || !_load.CanAdvance(Time.unscaledTime)))) return;
            _index = HoverState.NextPage(_index, _items.Count, step);
            ShowCurrent();
        }
    }
}
