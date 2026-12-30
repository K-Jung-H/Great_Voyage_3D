using System;
using System.Collections.Generic;

namespace GreatVoyage.Items
{
    public readonly struct ItemStack
    {
        public int ItemIndex { get; }
        public int Count { get; }
        public bool IsEmpty => Count == 0;

        internal ItemStack(int index, int count)
        {
            ItemIndex = count == 0 ? 0 : index;
            Count = count;
        }
    }

    public sealed class Inventory
    {
        private Dictionary<int, long> pendingStorage;
        private HashSet<int> reducedItems;
        private readonly ItemStack[] slots;
        private readonly Predicate<ItemDefinition> accepts;
        public ItemCatalog Catalog { get; }
        public int Capacity => slots.Length;
        public ItemStack this[int slot] => slots[slot];
        public int Occupied { get; private set; }
        internal int Revision { get; private set; }
        public event Action<int> SlotChanged;

        public Inventory(ItemCatalog catalog, int capacity, Predicate<ItemDefinition> accepts = null)
        {
            if (!catalog)
                throw new ArgumentNullException(nameof(catalog));
            if (capacity < 1)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            Catalog = catalog;
            slots = new ItemStack[capacity];
            this.accepts = accepts;
        }

        internal Predicate<ItemDefinition> DepositFilter { get; set; }

        internal bool CanReceive(int index)
        {
            return Allows(index) && (DepositFilter == null || DepositFilter(Catalog[index]));
        }

        internal bool Allows(int index)
        {
            return index >= 0 && index < Catalog.Count && (accepts == null || accepts(Catalog[index]));
        }

        public long CountOf(int index)
        {
            long count = 0;
            foreach (var stack in slots)
            {
                if (stack.ItemIndex == index)
                {
                    count += stack.Count;
                }
            }
            return count;
        }

        internal long RequiredEmptySlots(int index, long units)
        {
            int limit = Catalog[index].MaxStack;
            long emptySpace = (long)(Capacity - Occupied) * limit;
            long partial = System.Math.Max(0, SpaceFor(index) - emptySpace);
            return units <= partial ? 0 : 1 + (units - partial - 1) / limit;
        }

        public long SpaceFor(int index)
        {
            if (!CanReceive(index))
                return 0;
            int limit = Catalog[index].MaxStack;
            long space = 0;
            foreach (var stack in slots)
            {
                if (stack.IsEmpty || stack.ItemIndex == index)
                {
                    space += limit - stack.Count;
                }
            }
            return space;
        }

        internal long PendingStorage(int index)
        {
            return pendingStorage != null && pendingStorage.TryGetValue(index, out long count) ? count : 0;
        }

        internal void MarkForStorage(int index, long amount = 1)
        {
            pendingStorage ??= new();
            pendingStorage[index] = Math.Min(CountOf(index), PendingStorage(index) + amount);
        }

        internal void Stored(int index, int amount)
        {
            if (pendingStorage == null || !pendingStorage.TryGetValue(index, out long count))
                return;
            if (count <= amount)
                pendingStorage.Remove(index);
            else
                pendingStorage[index] = count - amount;
        }

        internal Inventory EmptyCopy() => new Inventory(Catalog, Capacity, accepts);

        internal void Restore(Inventory saved)
        {
            Array.Copy(saved.slots, slots, Capacity);
            Occupied = saved.Occupied;
            Revision++;
            reducedItems?.Clear();
            pendingStorage = saved.pendingStorage == null ? null : new Dictionary<int, long>(saved.pendingStorage);
        }

        internal void Write(int slot, ItemStack stack)
        {
            var previous = slots[slot];
            if (!previous.IsEmpty && (stack.ItemIndex != previous.ItemIndex || stack.Count < previous.Count) &&
                PendingStorage(previous.ItemIndex) > 0)
                (reducedItems ??= new()).Add(previous.ItemIndex);
            if (previous.IsEmpty != stack.IsEmpty)
            {
                Occupied += stack.IsEmpty ? -1 : 1;
            }
            slots[slot] = stack;
            Revision++;
        }

        internal void Notify(int slot)
        {
            // Reconcile after all slot writes, including moves inside the same bag.
            if (reducedItems is { Count: > 0 })
            {
                foreach (int i in reducedItems)
                {
                    if (!pendingStorage.TryGetValue(i, out long pending))
                        continue;
                    long count = CountOf(i);
                    if (count == 0)
                        pendingStorage.Remove(i);
                    else if (count < pending)
                        pendingStorage[i] = count;
                }
                reducedItems.Clear();
            }
            SlotChanged?.Invoke(slot);
        }

        public bool TryConsume(int slot, int index, int count)
        {
            if (slot < 0 || slot >= Capacity || count <= 0 ||
                slots[slot].ItemIndex != index || count > slots[slot].Count)
                return false;

            Write(slot, new ItemStack(index, slots[slot].Count - count));
            Notify(slot);
            return true;
        }
    }
}
