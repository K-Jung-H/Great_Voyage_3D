using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Items;
using GreatVoyage.Movement;

namespace GreatVoyage.Ships
{
    internal enum TransportRequestType { Supply, Export, Organize }

    internal sealed class TransportRequest
    {
        internal readonly ShipInventory.Store Store;
        internal readonly int Item;
        internal readonly TransportRequestType Type;
        internal long Quantity { get; private set; }

        internal TransportRequest(ShipInventory.Store store, int item, TransportRequestType type)
        {
            Store = store;
            Item = item;
            Type = type;
        }

        internal void Update(long amount) => Quantity = amount;
    }

    internal sealed partial class TransportManager
    {
        private readonly ShipInventory stock;
        private readonly HashSet<FurniturePlacement> dirty = new();
        private readonly List<TransportRequest> requests = new();
        internal TransportManager(ShipInventory stock)
        {
            this.stock = stock;
        }

        internal void Changed(FurniturePlacement owner)
        {
            if (owner && stock.Find(owner.Storage) != null)
                dirty.Add(owner);
        }

        internal void Clear()
        {
            dirty.Clear();
            requests.Clear();
            orders.Clear();
        }

        internal void Forget(FurniturePlacement owner)
        {
            dirty.Remove(owner);
            requests.RemoveAll(r => r.Store.Owner == owner);
        }

        internal IReadOnlyList<TransportRequest> Requests
        {
            get
            {
                foreach (var owner in dirty)
                    Refresh(owner);
                dirty.Clear();
                return requests;
            }
        }

        private void Refresh(FurniturePlacement owner)
        {
            foreach (var request in requests)
                if (request.Store.Owner == owner)
                    request.Update(0);
            if (owner && owner.Machine.Required(WorkingType.Transport) > 0)
            {
                var store = stock.Find(owner.Storage);
                if (owner.Machine is CookingStateMachine cooking)
                {
                    var needs = cooking.Orders.Supply();
                    for (int i = 0; i < needs.Count; i++)
                        if (needs[i] > 0)
                            Set(store, i, TransportRequestType.Supply, needs[i]);
                }
                else
                {
                    var box = owner.Machine as StorageStateMachine;
                    for (int i = 0; i < store.Bag.Capacity; i++)
                    {
                        var stack = store.Bag[i];
                        if (stack.IsEmpty)
                            continue;
                        if (box != null && !box.Locked && box.Mismatch(i))
                            Set(store, stack.ItemIndex, TransportRequestType.Organize, stack.Count);
                        else if (owner.Machine is FishingStateMachine)
                            Set(store, stack.ItemIndex, TransportRequestType.Export, stack.Count);
                    }
                }
            }
            requests.RemoveAll(r => r.Quantity == 0);
        }

        private void Set(ShipInventory.Store store, int item, TransportRequestType type, long amount)
        {
            foreach (var request in requests)
                if (request.Store == store && request.Item == item && request.Type == type)
                {
                    request.Update(request.Quantity + amount);
                    return;
                }
            var created = new TransportRequest(store, item, type);
            created.Update(amount);
            requests.Add(created);
        }
    }
}
