using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using GreatVoyage.People;

namespace GreatVoyage.Ships
{
    internal enum TransportStateType { MovingToSource, Collecting, MovingToDestination, Delivering }

    internal sealed class TransportOrder
    {
        internal readonly Human Worker;
        internal readonly Inventory Source, Destination;
        internal readonly int Item;
        internal readonly bool Direct;
        internal int Quantity { get; private set; }
        internal TransportStateType State { get; private set; }
        internal float Elapsed { get; private set; }
        internal bool HasCargo => State is TransportStateType.MovingToDestination or TransportStateType.Delivering;
        internal Inventory Target => HasCargo ? Destination : Source;

        internal TransportOrder(Human worker, Inventory source, Inventory destination, int item, bool direct)
        {
            Worker = worker;
            Source = source;
            Destination = destination;
            Item = item;
            Direct = direct;
            State = source == worker.Inventory ? TransportStateType.MovingToDestination : TransportStateType.MovingToSource;
        }

        internal void SetQuantity(int count) => Quantity = count;

        internal void Advance(TransportStateType state, float elapsed = 0)
        {
            State = state;
            Elapsed = elapsed;
        }
    }

    internal sealed partial class TransportManager
    {
        private readonly List<TransportOrder> orders = new();
        private readonly Dictionary<int, long> incoming = new();

        internal int Position(string person) => orders.FindIndex(order => order.Worker.Id == person);

        internal TransportOrder Restore(Human worker, DeliveryRecord record, Inventory target)
        {
            if (!worker.Inventory.Catalog.TryGetIndex(record.item, out int item))
                return null;
            var bag = worker.Inventory;
            TransportOrder order;
            if (record.deliver)
            {
                if (Current(worker) != null || !Usable(target, item, true) || Room(target, item) < record.count)
                {
                    bag.MarkForStorage(item, record.count);
                    return null;
                }
                order = new TransportOrder(worker, bag, target, item, false);
                order.SetQuantity(record.count);
                orders.Add(order);
            }
            else
            {
                if (!stock.Find(target).Owner.Owner.TryGetFurniture(record.destination, out var destination))
                    return null;
                var to = record.destinationKey == "food" ? destination.FoodStorage : destination.Storage;
                order = Reserve(worker, target, to, item, record.count, false);
                if (order == null)
                    return null;
            }
            order.Advance((TransportStateType)record.phase, record.elapsed);
            return order;
        }

        internal TransportOrder Current(Human person)
        {
            foreach (var order in orders)
                if (order.Worker == person)
                    return order;
            return null;
        }

        internal long Reserved(Inventory bag, int item, bool deposit, TransportOrder except = null)
        {
            long count = 0;
            foreach (var order in orders)
                if (order != except && order.Item == item &&
                    (deposit ? order.Destination == bag : !order.HasCargo && order.Source == bag))
                    count += order.Quantity;
            return count;
        }

        // Subtract partial stacks before counting shared empty slots.
        internal long Room(Inventory bag, int item, TransportOrder except = null)
        {
            incoming.Clear();
            foreach (var order in orders)
                if (order != except && order.Destination == bag && order.Item != item)
                {
                    incoming.TryGetValue(order.Item, out long previous);
                    incoming[order.Item] = previous + order.Quantity;
                }
            long empty = bag.Capacity - bag.Occupied;
            long space = bag.SpaceFor(item) - Reserved(bag, item, true, except);
            foreach (var pair in incoming)
            {
                int stack = bag.Catalog[pair.Key].MaxStack;
                long partial = Math.Max(0, bag.SpaceFor(pair.Key) - empty * stack);
                long slots = (Math.Max(0, pair.Value - partial) + stack - 1) / stack;
                space -= slots * bag.Catalog[item].MaxStack;
            }
            return Math.Max(0, space);
        }

        internal bool Usable(Inventory bag, int item, bool deposit)
        {
            var owner = stock.Find(bag)?.Owner;
            return owner && owner.Machine.Required(WorkingType.Transport) > 0 &&
                (owner.Machine is not StorageStateMachine box || box.CanTransfer(item, deposit)) &&
                (!deposit || bag.CanReceive(item));
        }

        private long Limit(TransportOrder order, long requested)
        {
            var from = order.Source;
            var to = order.Destination;
            int item = order.Item;
            var bag = order.Worker.Inventory;
            if (from == to || from != bag && !Usable(from, item, false) ||
                to != bag && !Usable(to, item, true))
                return 0;
            long available = from.CountOf(item) - Reserved(from, item, false, order);
            long capacity = Math.Min(order.Worker.MaxCarryAmount, Room(to, item, order));
            if (from != bag)
                capacity = Math.Min(capacity, bag.SpaceFor(item));
            return Math.Min(requested, Math.Min(available, capacity));
        }

        internal TransportOrder Reserve(Human worker, Inventory from, Inventory to, int item,
            int quantity, bool direct)
        {
            if (worker == null || from == null || to == null || Current(worker) != null ||
                quantity <= 0 || (uint)item >= from.Catalog.Count)
                return null;
            var order = new TransportOrder(worker, from, to, item, direct);
            long count = Limit(order, quantity);
            if (count <= 0 || direct && count != quantity)
                return null;
            order.SetQuantity((int)count);
            orders.Add(order);
            return order;
        }

        internal TransportOrder TryCreateOrder(Human worker, Inventory from, Inventory to, int item)
        {
            if (from == null || to == null || from == to)
                return null;
            long amount = int.MaxValue;
            bool matched = false;
            foreach (var request in Requests)
            {
                if (request.Item != item)
                    continue;
                bool supply = request.Type == TransportRequestType.Supply;
                var inventory = supply ? to : from;
                if (request.Store.Bag != inventory)
                    continue;
                matched = true;
                amount = Math.Min(amount, request.Quantity - Reserved(inventory, item, supply));
            }
            if (!matched || amount <= 0 || stock.Find(from)?.Owner.Machine is CookingStateMachine)
                return null;
            return Reserve(worker, from, to, item, (int)amount, false);
        }

        internal bool Step(TransportOrder order, float delta, float duration, int slot)
        {
            if (Current(order.Worker) != order)
                return false;
            bool delivering = order.HasCargo;
            order.Advance(delivering ? TransportStateType.Delivering : TransportStateType.Collecting,
                order.Elapsed + delta);
            if (order.Elapsed < duration || delta <= 0)
                return true;

            var bag = order.Worker.Inventory;
            var from = delivering ? bag : order.Source;
            var to = delivering ? order.Destination : bag;
            int item = order.Item;
            if (!Usable(order.Target, item, delivering))
                return false;
            long amount = order.Quantity;
            if (!delivering && !order.Direct)
            {
                long wanted = int.MaxValue;
                bool linked = false;
                foreach (var request in Requests)
                {
                    bool supply = request.Type == TransportRequestType.Supply;
                    var end = supply ? order.Destination : from;
                    if (request.Item != item || request.Store.Bag != end)
                        continue;
                    linked = true;
                    wanted = Math.Min(wanted, request.Quantity - Reserved(end, item, supply, order));
                }
                amount = linked ? Limit(order, wanted) : 0;
            }
            if (delivering && !order.Direct)
                amount = Math.Min(amount, Room(to, item, order));
            if (amount <= 0)
                return false;
            bool completed = delivering || to == order.Destination;
            var result = InventoryTransfer.MoveBatch(from, to, item, (int)amount, slot, () =>
            {
                if (completed)
                {
                    if (delivering && order.Source == bag)
                        bag.Stored(item, (int)amount);
                    if (order.Source != bag && amount < order.Quantity)
                        bag.MarkForStorage(item, order.Quantity - (int)amount);
                    End(order);
                }
                else
                {
                    order.SetQuantity((int)amount);
                    order.Advance(TransportStateType.MovingToDestination);
                }
            });
            return result.Moved > 0 && !completed;
        }

        internal void Reconcile(Inventory source)
        {
            for (int i = 0; i < orders.Count; i++)
            {
                var order = orders[i];
                if (order.HasCargo || order.Source != source)
                    continue;
                long left = source.CountOf(order.Item);
                for (int j = 0; j < i; j++)
                    if (orders[j].Source == source && orders[j].Item == order.Item && !orders[j].HasCargo)
                        left -= orders[j].Quantity;
                if (left <= 0 || order.Direct && left < order.Quantity)
                    orders.RemoveAt(i--);
                else if (left < order.Quantity)
                    order.SetQuantity((int)left);
            }
        }

        internal void End(TransportOrder order)
        {
            if (order != null)
                orders.Remove(order);
        }
    }
}
