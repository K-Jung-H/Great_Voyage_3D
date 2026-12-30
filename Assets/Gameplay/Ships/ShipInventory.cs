using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Items;

namespace GreatVoyage.Ships
{
    internal sealed class ShipInventory
    {
        internal sealed class Store
        {
            internal readonly FurniturePlacement Owner;
            internal readonly Inventory Bag;
            internal readonly string Key;
            private readonly ShipInventory index;
            private readonly int[] previous;

            internal Store(ShipInventory index, FurniturePlacement owner, Inventory bag, string key)
            {
                this.index = index;
                Owner = owner;
                Bag = bag;
                Key = key;
                previous = new int[bag.Capacity];
                Array.Fill(previous, -1);
                for (int i = 0; i < previous.Length; i++)
                    Changed(i);
                bag.SlotChanged += Changed;
            }

            private void Changed(int at)
            {
                int old = previous[at];
                int item = Bag[at].IsEmpty ? -1 : Bag[at].ItemIndex;
                if (old != item)
                {
                    if (old >= 0 && Bag.CountOf(old) == 0)
                        index.Remove(old, Bag);
                    if (item >= 0)
                    {
                        if (!index.sources.TryGetValue(item, out var set))
                            index.sources.Add(item, set = new HashSet<Inventory>());
                        set.Add(Bag);
                    }
                    previous[at] = item;
                }
                index.Manager?.Reconcile(Bag);
                index.Manager?.Changed(Owner);
            }

            internal void Detach()
            {
                Bag.SlotChanged -= Changed;
                foreach (int item in previous)
                    if (item >= 0)
                        index.Remove(item, Bag);
            }
        }

        private readonly Dictionary<int, HashSet<Inventory>> sources = new();
        private readonly Dictionary<Inventory, Store> stores = new();
        internal TransportManager Manager { get; set; }
        internal IEnumerable<Store> Stores => stores.Values;
        internal Store Find(Inventory bag) => bag != null && stores.TryGetValue(bag, out var store) ? store : null;
        internal IEnumerable<Inventory> Sources(int item) =>
            sources.TryGetValue(item, out var set) ? set : Array.Empty<Inventory>();

        private void Remove(int item, Inventory bag)
        {
            if (sources.TryGetValue(item, out var set) && set.Remove(bag) && set.Count == 0)
                sources.Remove(item);
        }

        internal void Register(FurniturePlacement owner)
        {
            void Add(Inventory bag, string key)
            {
                if (bag != null && !stores.ContainsKey(bag))
                    stores.Add(bag, new Store(this, owner, bag, key));
            }
            Add(owner.Storage, owner.PrimaryKey);
            Add(owner.FoodStorage, CookingDefinition.FoodKey);
            Manager?.Changed(owner);
        }

        internal void Unregister(FurniturePlacement owner)
        {
            if (owner.Storage != null && stores.Remove(owner.Storage, out var main))
                main.Detach();
            if (owner.FoodStorage != null && stores.Remove(owner.FoodStorage, out var food))
                food.Detach();
            Manager?.Forget(owner);
        }

        internal void Clear()
        {
            foreach (var store in stores.Values)
                store.Detach();
            stores.Clear();
            sources.Clear();
            Manager?.Clear();
        }
    }
}
