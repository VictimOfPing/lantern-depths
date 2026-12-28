using System;
using System.Collections.Generic;

namespace LanternDepths.Core.Items
{
    public sealed class ItemStack
    {
        public ItemStack(ItemId id, int count)
        {
            Id = id;
            Count = count;
        }

        public ItemId Id { get; }
        public int Count { get; internal set; }
        public ItemDef Def => ItemCatalog.Get(Id);
    }

    /// <summary>Ten backpack slots plus one equipped weapon, armor and charm.</summary>
    public sealed class Inventory
    {
        public const int Capacity = 10;

        private readonly List<ItemStack> _slots = new List<ItemStack>();
        private readonly Dictionary<ItemCategory, ItemId> _equipped = new Dictionary<ItemCategory, ItemId>();

        public IReadOnlyList<ItemStack> Slots => _slots;

        public ItemDef? Weapon => EquippedIn(ItemCategory.Weapon);
        public ItemDef? Armor => EquippedIn(ItemCategory.Armor);
        public ItemDef? Charm => EquippedIn(ItemCategory.Charm);

        public ItemDef? EquippedIn(ItemCategory category) =>
            _equipped.TryGetValue(category, out ItemId id) ? ItemCatalog.Get(id) : null;

        public bool IsEquipped(ItemId id) =>
            _equipped.TryGetValue(ItemCatalog.Get(id).Category, out ItemId current) && current == id;

        public bool CanAdd(ItemId id) =>
            _slots.Count < Capacity || (ItemCatalog.Get(id).Stacks && IndexOf(id) >= 0);

        /// <summary>Adds the items, merging into an existing stack when possible. False when the pack is full.</summary>
        public bool TryAdd(ItemId id, int count = 1)
        {
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (!CanAdd(id))
            {
                return false;
            }

            int index = ItemCatalog.Get(id).Stacks ? IndexOf(id) : -1;
            if (index >= 0)
            {
                _slots[index].Count += count;
            }
            else
            {
                _slots.Add(new ItemStack(id, count));
            }

            return true;
        }

        public int IndexOf(ItemId id) => _slots.FindIndex(s => s.Id == id);

        public int CountOf(ItemId id)
        {
            int index = IndexOf(id);
            return index < 0 ? 0 : _slots[index].Count;
        }

        /// <summary>Takes one item out of a slot; the slot disappears when it becomes empty.</summary>
        public ItemId RemoveOne(int slot)
        {
            ItemStack stack = _slots[slot];
            stack.Count--;
            if (stack.Count == 0)
            {
                _slots.RemoveAt(slot);
            }

            return stack.Id;
        }

        /// <summary>Removes a whole stack, for dropping it.</summary>
        public ItemStack RemoveStack(int slot)
        {
            ItemStack stack = _slots[slot];
            _slots.RemoveAt(slot);
            return stack;
        }

        /// <summary>
        /// Wears the item in the slot. The previous piece takes over the same slot, so swapping gear
        /// works even with a full pack.
        /// </summary>
        public void Equip(int slot)
        {
            ItemDef def = _slots[slot].Def;
            if (!def.IsEquipment)
            {
                throw new InvalidOperationException(def.Name + " cannot be equipped.");
            }

            bool hadPrevious = _equipped.TryGetValue(def.Category, out ItemId previous);
            _equipped[def.Category] = def.Id;
            if (hadPrevious)
            {
                _slots[slot] = new ItemStack(previous, 1);
            }
            else
            {
                _slots.RemoveAt(slot);
            }
        }

        /// <summary>Puts equipment on directly: starting gear and loading a save.</summary>
        internal void SetEquipped(ItemId id) => _equipped[ItemCatalog.Get(id).Category] = id;
    }
}
