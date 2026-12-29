using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Movement;
using GreatVoyage.Navigation;
using GreatVoyage.Ships;
using UnityEngine;

namespace GreatVoyage.Items
{
    internal sealed class InventoryRestore : IDisposable
    {
        private readonly ShipInstance ship;
        private readonly InventorySnapshot snapshot;
        private readonly ItemCatalog catalog;
        private readonly Dictionary<(string kind, string owner, string key), Inventory> containers = new();
        private readonly Dictionary<Inventory, Inventory> personal = new();
        private readonly Dictionary<string, CrewGroup.Member> crew = new();
        private readonly Dictionary<string, FieldItem> drops = new();
        private readonly List<GameObject> staged = new();
        private readonly List<FieldItem> previous = new();
        internal People.PopulationRestore Population { get; }
        internal FurnitureLayout Layout => snapshot.layout;

        internal InventoryRestore(ShipInstance ship, InventorySnapshot snapshot, People.PopulationRestore population = null)
        {
            this.ship = ship;
            this.snapshot = snapshot;
            Population = population;
            catalog = ship.Grid.Catalog.Items;
        }

        internal Inventory Storage(string id, string key) => containers[("storage", id, key)];

        internal void Prepare()
        {
            if (snapshot.version is not (1 or 2 or 3 or 4 or 5) || Layout.version != 2 || snapshot.containers == null ||
                snapshot.drops == null || snapshot.dropCount != snapshot.drops.Count ||
                snapshot.deliveries == null || snapshot.deliveryCount != snapshot.deliveries.Count)
                throw new ArgumentException("Incomplete inventory snapshot or unsupported version.");

            Camera camera = null;
            foreach (var zone in ship.Zones)
            {
                previous.AddRange(zone.FieldItems);
                foreach (var actor in zone.Actors)
                {
                    if (actor.IsPlayer)
                    {
                        camera = actor.GetComponent<PlayerCameraMovement>().ViewCamera;
                        AddBag("player", "player", Population?.Player.Inventory ?? actor.Inventory);
                    }
                }
            }
            Population?.Stage();
            foreach (var member in Population?.Members ?? ship.Crew.Members)
            {
                crew.Add(member.Human.Id, member);
                AddBag("crew", member.Human.Id, member.Human.Inventory);
            }
            if (Population != null)
            {
                foreach (var person in Population.People.Values)
                {
                    if (person != Population.Player && !crew.ContainsKey(person.Id))
                        AddBag("crew", person.Id, person.Inventory);
                }
            }
            foreach (var record in Layout.furniture)
            {
                if (ship.Grid.Catalog.TryGet(record.type_id, out var type) && type.StorageSlots > 0)
                {
                    if (type is CookingDefinition cooking)
                    {
                        containers.Add(("storage", record.instance_id, "ingredient"),
                            new Inventory(catalog, type.StorageSlots) { DepositFilter = ship.Grid.Catalog.Recipes.Accepts });
                        containers.Add(("storage", record.instance_id, "food"),
                            new Inventory(catalog, cooking.FoodSlots, item => item.FoodStorage));
                    }
                    else
                        containers.Add(("storage", record.instance_id, "main"), new Inventory(catalog, type.StorageSlots));
                }
            }
            ReadContainers();
            foreach (var record in snapshot.drops)
            {
                PrepareDrop(record, camera);
            }
            ValidateOrders();
        }

        private void AddBag(string kind, string id, Inventory current)
        {
            var saved = current.EmptyCopy();
            containers.Add((kind, id, "bag"), saved);
            personal.Add(current, saved);
        }

        private ItemStack ReadStack(string item, int count)
        {
            if (!catalog.TryGetIndex(item, out int index) || count <= 0 || count > catalog[index].MaxStack)
                throw new ArgumentException("Unknown item or invalid stack: " + item);
            return new ItemStack(index, count);
        }

        private void ReadContainers()
        {
            var missing = new HashSet<(string, string, string)>(containers.Keys);
            // v1 fishing spots predate onboard catch storage.
            if (snapshot.version == 1)
                foreach (var furniture in Layout.furniture)
                    if (ship.Grid.Catalog.TryGet(furniture.type_id, out var type) && type is FishingDefinition &&
                        !snapshot.containers.Exists(row => row != null && row.kind == "storage" && row.owner == furniture.instance_id))
                        missing.Remove(("storage", furniture.instance_id, "main"));
            foreach (var record in snapshot.containers)
            {
                if (record == null || record.slots == null || record.occupied != record.slots.Count ||
                    !missing.Remove((record.kind, record.owner, record.key)))
                    throw new ArgumentException("Missing, unknown or duplicate inventory owner.");

                var target = containers[(record.kind, record.owner, record.key)];
                if (target.Capacity != record.capacity)
                    throw new ArgumentException("Inventory capacity mismatch.");
                foreach (var slot in record.slots)
                {
                    if (slot == null || slot.slot < 0 || slot.slot >= target.Capacity || !target[slot.slot].IsEmpty)
                        throw new ArgumentException("Invalid or duplicate inventory slot.");
                    var stack = ReadStack(slot.item, slot.count);
                    if (!target.Allows(stack.ItemIndex))
                        throw new ArgumentException("Item not allowed in inventory.");
                    target.Write(slot.slot, stack);
                }
                foreach (var slot in record.slots)
                {
                    int index = target[slot.slot].ItemIndex;
                    if (slot.pending < 0 || slot.pending > target.CountOf(index) ||
                        slot.pending > 0 && target.PendingStorage(index) > 0)
                        throw new ArgumentException("Invalid pending storage quantity.");
                    if (slot.pending > 0)
                        target.MarkForStorage(index, slot.pending);
                }
            }
            if (missing.Count > 0)
                throw new ArgumentException("Missing inventory data.");
        }

        private void PrepareDrop(DropRecord record, Camera camera)
        {
            if (record == null || !camera || string.IsNullOrWhiteSpace(record.id) || drops.ContainsKey(record.id) ||
                !ship.TryGetZone(record.zone, out var zone) || !zone.LocalBounds.Contains(record.local))
                throw new ArgumentException("Invalid field item identity or location.");
            var stack = ReadStack(record.item, record.count);
            var sprite = catalog[stack.ItemIndex].FieldSprite;
            if (!sprite)
                throw new ArgumentException("Missing field sprite.");

            var contents = new Inventory(catalog, 1);
            contents.Write(0, stack);
            var obj = new GameObject("Field Item");
            staged.Add(obj);
            drops.Add(record.id, FieldItem.Prepare(obj, zone, record.local, record.id, camera,
                contents, sprite, stack.Count));
        }

        private void ValidateOrders()
        {
            var assigned = new HashSet<string>();
            foreach (var order in snapshot.deliveries)
            {
                if (order == null || string.IsNullOrEmpty(order.crew) || !crew.ContainsKey(order.crew) ||
                    !assigned.Add(order.crew) || string.IsNullOrEmpty(order.target))
                    throw new ArgumentException("Invalid delivery owner or target.");
                var bag = containers[("crew", order.crew, "bag")];
                if (!float.IsFinite(order.elapsed) || order.elapsed < 0 || !float.IsFinite(order.blocked) || order.blocked < 0)
                    throw new ArgumentException("Invalid transport time.");
                if (order.field)
                {
                    if (!drops.TryGetValue(order.target, out var drop) || bag.SpaceFor(drop.Stack.ItemIndex) == 0)
                        throw new ArgumentException("Invalid pickup.");
                    continue;
                }
                if (!containers.TryGetValue(("storage", order.target, string.IsNullOrEmpty(order.storageKey) ? "main" : order.storageKey), out var box))
                    throw new ArgumentException("Unknown delivery storage.");
                var source = order.deliver ? bag : box;
                var target = order.deliver ? box : bag;
                if (order.automatic)
                {
                    if (!catalog.TryGetIndex(order.item, out int index) || order.count < 1 ||
                        order.phase is < 0 or > 3 || order.deliver != (order.phase >= 2) ||
                        source.CountOf(index) < order.count ||
                        !order.deliver && !containers.ContainsKey(("storage", order.destination, order.destinationKey)))
                        throw new ArgumentException("Invalid automatic transport.");
                    if (order.deliver && bag.PendingStorage(index) < order.count)
                    {
                        // v4 tagged retries but not the first trip from a production facility.
                        if (snapshot.version >= 5)
                            throw new ArgumentException("Missing carried quantity.");
                        bag.MarkForStorage(index, order.count - bag.PendingStorage(index));
                    }
                    continue;
                }
                var stack = ReadStack(order.item, order.expected);
                if (order.slot < 0 || order.slot >= source.Capacity || order.count < 1 ||
                    order.count > stack.Count || source[order.slot].Count != stack.Count ||
                    source[order.slot].ItemIndex != stack.ItemIndex || target.SpaceFor(stack.ItemIndex) < order.count)
                    throw new ArgumentException("Delivery does not match saved inventory.");
            }
        }

        // All fallible decoding and object creation precede the grid's commit boundary.
        internal void Commit()
        {
            Population?.Commit();
            foreach (var member in crew.Values)
            {
                member.StateMachine.CancelWork();
            }
            foreach (var pair in personal)
            {
                pair.Key.Restore(pair.Value);
            }
            foreach (var drop in previous)
            {
                drop.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(drop.gameObject);
            }
            foreach (var obj in staged)
            {
                obj.SetActive(true);
            }
            staged.Clear();
        }

        internal void ResumeDeliveries()
        {
            Population?.Resume();
            foreach (var order in snapshot.deliveries)
            {
                ship.Grid.TryGetFurniture(order.target, out var box);
                drops.TryGetValue(order.target, out var drop);
                crew[order.crew].StateMachine.RestoreDelivery(order, box, drop);
            }
        }

        public void Dispose()
        {
            foreach (var obj in staged)
            {
                UnityEngine.Object.Destroy(obj);
            }
        }
    }
}
