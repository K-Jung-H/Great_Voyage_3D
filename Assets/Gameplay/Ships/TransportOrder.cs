using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using GreatVoyage.People;

namespace GreatVoyage.Ships
{
    internal enum TransportStateType { MovingToSource, Collecting, MovingToDestination, Delivering }

    internal enum TransportResult { Running, Redirect, Completed, Failed }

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

        internal void TickTransfer(float delta)
        {
            State = HasCargo ? TransportStateType.Delivering : TransportStateType.Collecting;
            Elapsed += delta;
        }

        internal void PickedUp(int amount)
        {
            Worker.Inventory.MarkForStorage(Item, amount);
            Quantity = amount;
            State = TransportStateType.MovingToDestination;
            Elapsed = 0;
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
            var from = record.deliver ? worker.Inventory : target;
            var to = target;
            if (!record.deliver)
            {
                if (!stock.Find(target).Owner.Owner.TryGetFurniture(record.destination, out var destination))
                    return null;
                to = record.destinationKey == "food" ? destination.FoodStorage : destination.Storage;
            }
            var order = Reserve(worker, from, to, item, record.count, false);
            if (record.phase is (int)TransportStateType.Collecting or (int)TransportStateType.Delivering)
                order?.TickTransfer(record.elapsed);
            return order;
        }

        internal bool Valid(TransportOrder order)
        {
            if (order == null || Current(order.Worker) != order || !Usable(order.Target, order.Item, order.HasCargo))
                return false;
            if (order.Direct)
                return true;
            return order.HasCargo
                ? order.Worker.Inventory.PendingStorage(order.Item) >= order.Quantity
                : Usable(order.Destination, order.Item, true);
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

        internal TransportResult Step(TransportOrder order, float delta, float duration, int slot)
        {
            if (!Valid(order))
                return TransportResult.Failed;
            bool delivering = order.HasCargo;
            order.TickTransfer(delta);
            if (order.Elapsed < duration || delta <= 0)
                return TransportResult.Running;

            var bag = order.Worker.Inventory;
            var from = delivering ? bag : order.Source;
            var to = delivering ? order.Destination : bag;
            int item = order.Item;
            long amount = order.Quantity;
            if (!delivering && !order.Direct)
            {
                long wanted = order.Quantity;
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
                return TransportResult.Failed;
            bool completed = delivering || to == order.Destination;
            var result = InventoryTransfer.MoveBatch(from, to, item, (int)amount, slot, () =>
            {
                if (completed)
                {
                    if (delivering)
                        bag.Stored(item, (int)amount);
                    End(order);
                }
                else
                {
                    order.PickedUp((int)amount);
                }
            });
            if (result.Moved == 0)
                return TransportResult.Failed;
            return completed ? TransportResult.Completed : TransportResult.Redirect;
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
