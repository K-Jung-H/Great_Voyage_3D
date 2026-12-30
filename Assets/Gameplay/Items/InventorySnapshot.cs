using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Ships;
using UnityEngine;

namespace GreatVoyage.Items
{
    [Serializable]
    public sealed class InventorySnapshot : InventoryData
    {
        public FurnitureLayout layout;

        internal static InventorySnapshot Capture(ShipInstance ship)
        {
            var saved = new InventorySnapshot { layout = ship.Grid.CaptureLayout() };
            saved.ReadShip(ship, saved.layout);
            return saved;
        }
    }

    [Serializable]
    public class InventoryData
    {
        public int version;
        public List<ContainerRecord> containers;
        public List<DropRecord> drops;
        public List<DeliveryRecord> deliveries;
        public int dropCount;
        public int deliveryCount;

        internal void ReadShip(ShipInstance ship, FurnitureLayout layout)
        {
            if (!ship.Ready)
                throw new InvalidOperationException("Ship is not ready.");

            version = 5;
            containers = new();
            drops = new();
            deliveries = new();
            foreach (var item in ship.Grid.Furniture)
            {
                if (item.Storage != null)
                {
                    Add("storage", item.InstanceId, item.Storage, item.PrimaryKey);
                    if (item.FoodStorage != null)
                        Add("storage", item.InstanceId, item.FoodStorage, CookingDefinition.FoodKey);
                }
            }
            foreach (var zone in ship.Zones)
            {
                foreach (var actor in zone.Actors)
                {
                    if (actor.IsPlayer)
                    {
                        Add("player", "player", actor.Inventory);
                    }
                }
                foreach (var drop in zone.FieldItems)
                {
                    drops.Add(new DropRecord
                    {
                        id = drop.InstanceId, zone = zone.Id, local = drop.LocalPosition,
                        item = ship.Grid.Catalog.Items[drop.Stack.ItemIndex].ItemId, count = drop.Stack.Count
                    });
                }
            }
            var storageWorkers = new HashSet<string>();
            foreach (var member in ship.Crew.Members)
            {
                Add("crew", member.Human.Id, member.Human.Inventory);
                var order = member.Work.CaptureDelivery(member.Human.Id);
                if (order != null)
                {
                    deliveries.Add(order);
                    if (!order.field)
                        storageWorkers.Add(order.crew);
                }
            }
            // A stack can change between the last crew tick and capture.
            foreach (var item in layout.furniture)
                item.work.RemoveAll(w => w.state == Movement.WorkingType.Transport &&
                    !string.IsNullOrEmpty(w.actorId) && !storageWorkers.Contains(w.actorId));
            deliveries.Sort((a, b) => ship.Transport.Position(a.crew).CompareTo(ship.Transport.Position(b.crew)));
            dropCount = drops.Count;
            deliveryCount = deliveries.Count;
            containers.Sort((a, b) => string.CompareOrdinal(a.owner, b.owner));
            drops.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        }

        internal void Add(string kind, string owner, Inventory inventory, string key = "bag")
        {
            var container = new ContainerRecord
            {
                kind = kind, owner = owner, key = key,
                capacity = inventory.Capacity, occupied = inventory.Occupied, slots = new()
            };
            var marked = new HashSet<int>();
            for (int i = 0; i < inventory.Capacity; i++)
            {
                var stack = inventory[i];
                if (!stack.IsEmpty)
                {
                    container.slots.Add(new SlotRecord
                    {
                        slot = i, item = inventory.Catalog[stack.ItemIndex].ItemId, count = stack.Count,
                        pending = marked.Add(stack.ItemIndex) ? inventory.PendingStorage(stack.ItemIndex) : 0
                    });
                }
            }
            containers.Add(container);
        }
    }

    [Serializable]
    public sealed class ContainerRecord
    {
        public string kind;
        public string owner;
        public string key;
        public int capacity;
        public int occupied;
        public List<SlotRecord> slots;
    }

    [Serializable]
    public sealed class SlotRecord
    {
        public int slot;
        public long pending;
        public string item;
        public int count;
    }

    [Serializable]
    public sealed class DropRecord
    {
        public string id;
        public string zone;
        public Vector3 local;
        public string item;
        public int count;
    }

    [Serializable]
    public sealed class DeliveryRecord
    {
        public bool automatic;
        public string destination, destinationKey;
        public int phase;
        public float elapsed, blocked;
        public string crew;
        public string target;
        public bool field;
        public bool deliver;
        public string storageKey;
        public int slot;
        public string item;
        public int expected;
        public int count;
    }
}
