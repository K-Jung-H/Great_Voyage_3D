using GreatVoyage.Grid;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using GreatVoyage.Ships;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Navigation
{
    internal sealed class CrewWork
    {
        private const float Timeout = 10f;
        private readonly float transportTimeout;
        private readonly ShipInstance ship;
        private readonly GameRule rules;
        internal TransportOrder Order { get; private set; }
        private readonly CrewMovement movement;
        private PlanarActor Actor => movement.Actor;
        private string instanceId;
        private FurnitureStateMachine machine;
        private WorkApproach approach;
        private Vector3Int cell;
        private int turns;
        private SimulationZone zone;
        private float best;
        private float stalled;
        internal bool TimedOut { get; private set; }
        private float retry;
        private bool closing;
        private bool wasWorking;
        internal string FurnitureId => instanceId;
        internal WorkingType Requested { get; private set; }
        private FieldItem pickup;
        private float pickupTime;
        private bool storePickup;
        private Inventory source;
        private Inventory destination;
        private ItemStack expected;
        private int sourceSlot;
        private int quantity;
        internal Inventory Bag => Actor ? Actor.Inventory : null;
        internal bool Collecting => !ReferenceEquals(pickup, null);
        internal bool Active => machine != null || Collecting;
        internal string Delivery => Collecting ? "Pick up" : Order != null ?
            $"{Order.State} · {Bag.Catalog[Order.Item].DisplayName} ×{Order.Quantity}" : null;
        internal bool Working => approach != null && approach.Working;
        internal bool Waiting => approach == null || !closing && !movement.Running && !Working;
        internal float Seconds => Working ? machine.WorkSeconds(Actor) : 0;

        internal CrewWork(ShipInstance ship, CrewMovement movement, GameRule rules)
        {
            this.ship = ship;
            this.rules = rules;
            transportTimeout = (float)(1800 / rules.Time.CreateRules().WorldSecondsPerSecond);
            this.movement = movement;
        }

        internal DeliveryRecord CaptureDelivery(string owner)
        {
            if (pickup && pickup.isActiveAndEnabled && Bag.SpaceFor(pickup.Stack.ItemIndex) > 0)
                return new DeliveryRecord { crew = owner, target = pickup.InstanceId, field = true, automatic = storePickup, elapsed = pickupTime };
            if (Order is { Direct: false } order && ship.Transport.Current(Actor.Human) == order)
            {
                var target = ship.Inventory.Find(order.Target);
                var end = ship.Inventory.Find(order.Destination);
                if (target == null || end == null)
                    return null;
                return new DeliveryRecord
                {
                    crew = owner, automatic = true, target = target.Owner.InstanceId, storageKey = target.Key,
                    destination = end.Owner.InstanceId, destinationKey = end.Key, deliver = order.HasCargo,
                    phase = (int)order.State, elapsed = order.Elapsed, blocked = stalled,
                    item = Bag.Catalog[order.Item].ItemId, count = order.Quantity
                };
            }
            if (Order == null || source == null || !machine.Item || machine.Item.Machine != machine ||
                machine is StorageStateMachine policy && !policy.CanTransfer(expected.ItemIndex, source == Bag) ||
                source[sourceSlot].ItemIndex != expected.ItemIndex || source[sourceSlot].Count != expected.Count ||
                destination.SpaceFor(expected.ItemIndex) < quantity || machine.Required(WorkingType.Transport) == 0)
                return null;

            return new DeliveryRecord
            {
                crew = owner, target = instanceId, deliver = source == Bag, slot = sourceSlot,
                elapsed = Order.Elapsed, phase = (int)Order.State,
                storageKey = (source == Bag ? destination : source) == machine.Item.FoodStorage ? "food" : machine.Item.PrimaryKey,
                item = source.Catalog[expected.ItemIndex].ItemId, expected = expected.Count, count = quantity
            };
        }

        internal void RestoreAssignment(FurniturePlacement item, WorkingType type)
        {
            if (Request(item, type) && Actor.Assignment == machine)
                approach = new WorkApproach(Actor, machine, machine.GetAnchor(Actor));
        }

        internal void RestoreDelivery(DeliveryRecord order, FurniturePlacement box, FieldItem drop)
        {
            if (order.field)
            {
                Collect(drop, order.automatic);
                pickupTime = order.elapsed;
                return;
            }
            bool food = order.storageKey == "food";
            if (order.automatic)
            {
                var restored = ship.Transport.Restore(Actor.Human, order, food ? box.FoodStorage : box.Storage);
                if (StartOrder(restored))
                {
                    stalled = order.blocked;
                    if (Actor.Assignment == machine)
                        approach = new WorkApproach(Actor, machine, machine.GetAnchor(Actor));
                }
                return;
            }
            var from = order.deliver ? Bag : food ? box.FoodStorage : box.Storage;
            if (RequestTransfer(box, order.deliver, order.slot, from[order.slot], order.count, food) &&
                Actor.Assignment == machine)
            {
                approach = new WorkApproach(Actor, machine, machine.GetAnchor(Actor));
                if (order.elapsed > 0)
                    Order.Advance(order.deliver ? TransportStateType.Delivering : TransportStateType.Collecting, order.elapsed);
            }
        }

        internal bool CanTransfer(FurniturePlacement box, bool deliver, int slot, ItemStack stack, int count, bool food)
        {
            if (!box || box.Storage == null || Bag == null || stack.IsEmpty || count < 1 || count > Actor.Human.MaxCarryAmount || count > stack.Count)
                return false;
            var storage = food ? box.FoodStorage : box.Storage;
            if (storage == null)
                return false;
            var from = deliver ? Bag : storage;
            if (box.Machine is StorageStateMachine policy && !policy.CanTransfer(stack.ItemIndex, deliver))
                return false;
            var to = deliver ? storage : Bag;
            if (slot < 0 || slot >= from.Capacity || from[slot].ItemIndex != stack.ItemIndex ||
                from[slot].Count != stack.Count || to.SpaceFor(stack.ItemIndex) < count ||
                box.Owner != ship.Grid || !box.Machine.CanStart(Actor, WorkingType.Transport) ||
                !ship.Transport.Usable(storage, stack.ItemIndex, deliver))
                return false;
            return ship.Transport.Room(to, stack.ItemIndex, Order) >= count &&
                from.CountOf(stack.ItemIndex) - ship.Transport.Reserved(from, stack.ItemIndex, false, Order) >= count;
        }

        internal bool RequestTransfer(FurniturePlacement box, bool deliver, int slot, ItemStack stack, int count, bool food = false)
        {
            if (!CanTransfer(box, deliver, slot, stack, count, food))
                return false;
            var storage = food ? box.FoodStorage : box.Storage;
            var from = deliver ? Bag : storage;
            var to = deliver ? storage : Bag;
            if (Order != null)
                Cancel();
            if (!Request(box, WorkingType.Transport))
                return false;
            Order = ship.Transport.Reserve(Actor.Human, from, to, stack.ItemIndex, count, true);
            if (Order == null)
            {
                Cancel();
                return false;
            }
            source = from;
            destination = to;
            sourceSlot = slot;
            expected = stack;
            quantity = count;
            return true;
        }

        internal bool Collect(FieldItem item, bool store = false)
        {
            if (!item || !item.isActiveAndEnabled || Bag == null || Bag.SpaceFor(item.Stack.ItemIndex) == 0)
                return false;
            Cancel();
            movement.ClearGoal();
            pickup = item;
            pickup.Collector = Actor;
            pickupTime = 0;
            storePickup = store;
            best = float.PositiveInfinity;
            movement.MoveTo(item.Zone, item.LocalPosition);
            movement.Resume();
            return true;
        }

        internal bool Request(FurniturePlacement item, WorkingType state)
        {
            if (!item || !Actor || item.Owner != ship.Grid || !item.Definition.CrewInteractable ||
                item.Machine == null || item.Machine.Required(state) == 0 || !item.Machine.CanStart(Actor, state))
                return false;
            if (item.Machine == machine && state == Requested)
                return true;

            Cancel();
            movement.ClearGoal();
            machine = item.Machine;
            instanceId = item.InstanceId;
            Requested = state;
            return true;
        }

        internal bool StartOrder(TransportOrder order)
        {
            if (order == null)
                return false;
            var target = ship.Inventory.Find(order.Target);
            if (target == null || !Request(target.Owner, WorkingType.Transport))
            {
                ship.Transport.End(order);
                return false;
            }
            Order = order;
            source = order.HasCargo ? Bag : order.Source;
            destination = order.HasCargo ? order.Destination : Bag;
            sourceSlot = -1;
            quantity = order.Quantity;
            expected = new ItemStack(order.Item, quantity);
            return true;
        }

        internal void Cancel()
        {
            if (Order != null)
            {
                if (Order.HasCargo && ship.Transport.Current(Order.Worker) == Order && !Order.Direct)
                    Bag.MarkForStorage(Order.Item, Order.Quantity);
                ship.Transport.End(Order);
                Order = null;
            }
            if (!Active)
                return;
            approach?.Release();
            movement.ClearGoal();
            approach = null;
            machine = null;
            if (pickup && pickup.Collector == Actor)
                pickup.Collector = null;
            pickup = null;
            source = destination = null;
            instanceId = null;
            zone = null;
            Requested = WorkingType.None;
            closing = wasWorking = false;
            stalled = retry = 0;
        }

        private readonly System.Collections.Generic.HashSet<Transform> blockedSlots = new();

        internal bool TryStartAutomatic(FurniturePlacement item, WorkingType type, Vector3? preferredSlot = null)
        {
            blockedSlots.Clear();
            while (Request(item, type))
            {
                if (!machine.TryAssign(Actor, type, out var anchor, blockedSlots, preferredSlot))
                {
                    Cancel();
                    return false;
                }

                approach = new WorkApproach(Actor, machine, anchor);
                Prepare(0);
                if (Working || closing || movement.Path != null)
                    return true;

                // Return unreachable seats before another crew member is evaluated.
                Cancel();
                if (!anchor || !blockedSlots.Add(anchor))
                    break;
            }
            return false;
        }

        internal void Prepare(float deltaTime)
        {
            TimedOut = false;
            if (Collecting)
            {
                if (!pickup || !pickup.isActiveAndEnabled || !Actor.MovementReady ||
                    Bag.SpaceFor(pickup.Stack.ItemIndex) == 0)
                {
                    Cancel();
                }
                else if (pickup.InRange(Actor))
                {
                    pickupTime += deltaTime;
                    if (pickupTime < rules.TransferSeconds)
                        return;
                    int itemIndex = pickup.Stack.ItemIndex;
                    int moved = pickup.TryCollect(Actor);
                    if (storePickup && moved > 0)
                        Bag.MarkForStorage(itemIndex, moved);
                    Cancel();
                }
                else
                {
                    TrackProgress(movement.RemainingDistance(), deltaTime);
                }
                return;
            }
            var restored = Actor.Assignment;
            if (restored != null && restored != machine && Actor.AssignedWork != WorkingType.None &&
                Request(restored.Item, Actor.AssignedWork))
            {
                approach = new WorkApproach(Actor, restored, restored.GetAnchor(Actor));
            }
            if (!Active)
                return;
            if (Requested == WorkingType.Transport && (Order == null || ship.Transport.Current(Actor.Human) != Order ||
                !ship.Transport.Usable(Order.Target, Order.Item, Order.HasCargo) ||
                Order.Direct && (source == null ||
                machine is StorageStateMachine policy && !policy.CanTransfer(expected.ItemIndex, source == Bag) ||
                source[sourceSlot].ItemIndex != expected.ItemIndex || source[sourceSlot].Count != expected.Count ||
                destination.SpaceFor(expected.ItemIndex) < quantity)))
            {
                Cancel();
                return;
            }
            if (!ship.Grid.TryGetFurniture(instanceId, out var item) || !item || !item.isActiveAndEnabled ||
                item.Machine != machine || machine.Required(Requested) == 0 || !Actor.MovementReady ||
                approach != null && Actor.Assignment != machine)
            {
                Cancel();
                return;
            }

            if (approach == null)
            {
                if (!machine.CanStart(Actor, Requested))
                {
                    Cancel();
                    return;
                }
                if (!machine.TryAssign(Actor, Requested, out var anchor))
                {
                    if (Order != null)
                        TrackProgress(float.PositiveInfinity, deltaTime);
                    return;
                }
                approach = new WorkApproach(Actor, machine, anchor);
            }

            var target = machine.WorkTarget(Actor);
            if (approach.Anchor != target)
            {
                approach = new WorkApproach(Actor, machine, target);
                wasWorking = true;
            }
            if (Working)
                return;

            if (zone != item.Zone || cell != item.Anchor || turns != item.Turns || wasWorking)
            {
                zone = item.Zone;
                cell = item.Anchor;
                turns = item.Turns;
                wasWorking = false;
                best = float.PositiveInfinity;
                stalled = 0;
                Plan();
            }

            if (Working || TryStart())
                return;

            retry -= deltaTime;
            if (closing ? approach.StalledSeconds >= 1f : !movement.Running && retry <= 0)
            {
                Plan();
            }

            float remaining = closing ? Vector3.Distance(Actor.transform.position, approach.Anchor.position) :
                movement.RemainingDistance();
            TrackProgress(remaining, deltaTime);
        }

        private void TrackProgress(float remaining, float deltaTime)
        {
            if (remaining < best - .025f)
            {
                best = remaining;
                stalled = 0;
            }
            else
            {
                stalled += deltaTime;
                if (stalled >= (Order != null || Collecting ? transportTimeout : Timeout))
                {
                    TimedOut = true;
                    Cancel();
                }
            }
        }

        private void Plan()
        {
            movement.ClearGoal();
            approach.Reset();
            closing = false;
            retry = 1f;
            if (!approach.Anchor && TryStart())
                return;

            if (approach.Anchor)
            {
                var goal = zone.transform.InverseTransformPoint(approach.Anchor.position);
                movement.MoveTo(zone, goal);
            }
            else if (TryFindGoal(approach.Item, movement.Zone, movement.Position, out var goal))
            {
                movement.MoveTo(zone, goal);
            }

            if (movement.Destination)
            {
                movement.Resume();
            }
        }

        internal void Commit(float deltaTime)
        {
            if (approach == null)
                return;

            if (!Working)
            {
                if (closing)
                {
                    approach.Advance(deltaTime);
                }
                TryStart();
            }
            if (!Working || Order == null)
                return;
            var order = Order;
            bool carrying = order.HasCargo;
            if (!approach.Item.CanAccessStorage(Actor) ||
                !ship.Transport.Step(order, deltaTime, rules.TransferSeconds, sourceSlot))
            {
                Cancel();
                return;
            }
            if (!carrying && order.HasCargo)
            {
                Order = null;
                Cancel();
                if (!StartOrder(order))
                    Bag.MarkForStorage(order.Item, order.Quantity);
            }
        }

        private bool TryStart()
        {
            if (movement.Zone != zone)
                return false;

            if (approach.Anchor)
            {
                if (Vector3.Distance(Actor.transform.position, approach.Anchor.position) > Actor.BodyRadius * 2)
                    return false;

                if (!closing)
                {
                    movement.ClearGoal();
                    closing = true;
                }
            }
            else if (!approach.Item.InteractionArea)
            {
                var up = zone.transform.up;
                var eye = Actor.transform.position + up * (Actor.BodyHeight * .5f);
                var forward = Vector3.ProjectOnPlane(approach.Item.NearestPoint(eye) - eye, up);
                if (!approach.Item.CanSee(eye, forward, Actor.TerrainLayers, out _))
                    return false;
                if (forward.sqrMagnitude > .0001f)
                {
                    Actor.Face(forward);
                }
            }

            if (!approach.TryContinue() || !Working)
                return false;

            movement.ClearGoal();
            closing = false;
            wasWorking = true;
            return true;
        }

        internal bool CanReach(FurniturePlacement source, FurniturePlacement destination)
        {
            var origin = movement.Zone;
            var start = movement.Position;
            if (source)
            {
                if (!TryFindGoal(source, origin, start, out start, true))
                    return false;
                origin = source.Zone;
            }
            return TryFindGoal(destination, origin, start, out _, true);
        }

        private bool TryFindGoal(FurniturePlacement item, SimulationZone from, Vector3 start,
            out Vector3 goal, bool first = false)
        {
            var zone = item.Zone;
            var area = item.InteractionArea;
            var origin = area ? area.bounds.center : item.transform.position;
            var frame = zone.transform;
            var up = frame.up;
            origin -= up * (Vector3.Dot(origin - item.transform.position, up) + item.Owner.CellSize * .5f);
            float radius = area ? area.bounds.extents.magnitude : FurniturePlacement.InteractionDistance;
            Vector3 bestPoint = default;
            double shortest = double.PositiveInfinity;

            // Sample the walkable part of an offset work area or the perimeter of a solid item.
            for (int ring = 0; ring <= 3; ring++)
            {
                int count = ring == 0 ? 1 : 8;
                for (int i = 0; i < count; i++)
                {
                    var direction = frame.TransformDirection(PlanarActor.InputDirection(i));
                    var point = origin + direction * (radius * ring / 3f);
                    if (!area && ring > 0)
                    {
                        var edge = item.NearestPoint(origin + direction * zone.LocalBounds.size.magnitude + up * (Actor.BodyHeight * .5f));
                        point = origin + Vector3.ProjectOnPlane(edge - origin, up) + direction * (radius * ring / 3f);
                    }
                    if (!Actor.TryGetArrival(point, zone, out var feet))
                        continue;

                    if (area)
                    {
                        if (!Physics.ComputePenetration(Actor.Body, feet, frame.rotation, area,
                            area.transform.position, area.transform.rotation, out _, out _))
                            continue;
                    }
                    else
                    {
                        var eye = feet + up * (Actor.BodyHeight * .5f);
                        if (!item.CanSee(eye, item.NearestPoint(eye) - eye, Actor.TerrainLayers, out _))
                            continue;
                    }

                    var local = frame.InverseTransformPoint(feet);
                    if (from == zone && Vector3.Distance(start, local) >= shortest)
                        continue;
                    if (ship.PlanRoute(from, start, zone, local, out var route) == RouteStatus.Success &&
                        route.TotalLength < shortest)
                    {
                        if (first)
                        {
                            goal = local;
                            return true;
                        }
                        shortest = route.TotalLength;
                        bestPoint = local;
                    }
                }
            }

            goal = bestPoint;
            return !double.IsInfinity(shortest);
        }
    }
}
