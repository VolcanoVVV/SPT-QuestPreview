using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.InventoryLogic;

namespace ObjectsPreview.UI
{
    // Shared only for the lifetime of bound rows. The game still filters ConditionItem.
    internal sealed class InventoryIndex
    {
        private static readonly Dictionary<ItemController, InventoryIndex> Active = new();
        private readonly ItemController _owner;
        private readonly Dictionary<string, Item[]> _items = new(StringComparer.Ordinal);
        private readonly Action<AddItemEventArgs> _added;
        private readonly Action<RemoveItemEventArgs> _removed;
        private readonly Action<RefreshItemEventArgs> _refreshed;
        private event Action Changed;
        internal static int Count => Active.Count;

        private InventoryIndex(ItemController owner)
        {
            _owner = owner;
            _added = _ => Invalidate();
            _removed = _ => Invalidate();
            _refreshed = _ => Invalidate();
            owner.AddItemEvent += _added;
            owner.RemoveItemEvent += _removed;
            owner.RefreshItemEvent += _refreshed;
        }

        internal static InventoryIndex Attach(ItemController owner, Action callback)
        {
            if (!Active.TryGetValue(owner, out var index))
                Active.Add(owner, index = new InventoryIndex(owner));
            index.Changed += callback;
            return index;
        }

        internal void Detach(Action callback)
        {
            Changed -= callback;
            if (Changed != null) return;
            Active.Remove(_owner);
            Release();
        }

        internal static void Shutdown()
        {
            foreach (var index in Active.Values) index.Release();
            Active.Clear();
        }

        private void Release()
        {
            Changed = null;
            _owner.AddItemEvent -= _added;
            _owner.RemoveItemEvent -= _removed;
            _owner.RefreshItemEvent -= _refreshed;
            _items.Clear();
        }

        private void Invalidate()
        {
            _items.Clear();
            Changed?.Invoke();
        }

        internal static IEnumerable<Item> Items(InventoryController controller, string id)
        {
            if (controller?.Inventory == null || string.IsNullOrEmpty(id)) return Array.Empty<Item>();
            if (!Active.TryGetValue(controller, out var index))
                return controller.Inventory.GetAllItemByTemplate(id);
            if (!index._items.TryGetValue(id, out var items))
                index._items[id] = items = controller.Inventory.GetAllItemByTemplate(id)?.ToArray() ?? Array.Empty<Item>();
            return items;
        }
    }
}
