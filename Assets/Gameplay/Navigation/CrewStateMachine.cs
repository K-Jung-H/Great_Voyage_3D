using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using GreatVoyage.Ships;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Navigation
{
    internal enum ForceSource
    {
        None,
        Individual,
        Group
    }

    internal enum CommandType
    {
        Autonomous,
        Direct,
        Forced
    }

    internal sealed class CrewStateMachine
    {
        private readonly GameRule rules;
        private LivingType interruptedBy;
        private (string id, WorkingType type, Vector3? slot) interruptedWork;
        private (string id, WorkingType type) stalledWork;
        private float retryDelay;
        internal WorkingType InterruptedType => interruptedWork.type;
        internal LivingType DesiredLiving { get; private set; }
        internal bool WaitingForRelief => Command == CommandType.Autonomous && interruptedBy != LivingType.None;
        private readonly ShipInstance ship;
        private readonly CrewMovement movement;
        private readonly CrewWork work;
        private readonly People.CrewAffiliation role;
        private readonly List<(FurniturePlacement item, WorkingType type, int priority, int floors, float distance)> candidates = new();
        private readonly Dictionary<SimulationZone, int> transfers = new();
        private readonly Queue<SimulationZone> frontier = new();
        private WorkingType previousDuty;
        private float searchDelay;
        private float restTime;
        private float wanderRemaining;
        private int wanderStep;
        internal bool Wandering => Command == CommandType.Autonomous && !work.Active && wanderRemaining > 0 && movement.Active;
        private ForceSource forceOwner;

        internal static bool TryReadSource(string key, out ForceSource source)
        {
            source = ForceSource.None;
            return !string.IsNullOrEmpty(key) && System.Enum.TryParse(key, true, out source) &&
                source != ForceSource.None && System.Enum.IsDefined(typeof(ForceSource), source) &&
                source.ToString().ToLowerInvariant() == key;
        }
        private bool detached;
        private People.PendingCommand deferredCommand;
        private bool CanInterrupt => work.Order?.HasCargo != true &&
            (Actor.Assignment == null || Actor.Assignment.AllowsInterruption(Actor));
        internal int CarryLimit => Actor.Human.MaxCarryAmount;

        internal CrewStateMachine(ShipInstance ship, CrewMovement movement, CrewWork work, People.CrewAffiliation role, GameRule rules)
        {
            this.ship = ship;
            this.movement = movement;
            this.work = work;
            this.role = role;
            this.rules = rules;
            previousDuty = role.MainWork;
            searchDelay = (movement.Actor.ContactId % 20) * .05f;
        }

        private PlanarActor Actor => movement.Actor;
        private bool Ready => !detached && Actor && Actor.MovementReady && Actor.Human != null && ship && ship.Ready;
        internal Inventory Bag => Ready ? work.Bag : null;
        internal CommandType Command { get; private set; }
        internal ActorStateType State => Ready ? Actor.CurrentState : ActorStateType.None;
        internal bool CanDirect => Ready && forceOwner == ForceSource.None;

        private enum CommandDecision { Reject, Defer, Execute }

        private CommandDecision Decide(CommandType source)
        {
            if (!CanDirect)
                return CommandDecision.Reject;
            if (source == CommandType.Direct)
                return CanInterrupt ? CommandDecision.Execute : CommandDecision.Defer;
            return source == CommandType.Autonomous && Command == CommandType.Autonomous && CanInterrupt
                ? CommandDecision.Execute : CommandDecision.Reject;
        }

        private bool Defer(People.PendingCommand command)
        {
            deferredCommand = command;
            return true;
        }

        private bool Accept(CommandType source)
        {
            deferredCommand = null;
            Command = source;
            return true;
        }

        private bool ValidGoal(SimulationZone zone, Vector3 point) => zone &&
            ship.TryGetZone(zone.Id, out var owned) && owned == zone && zone.LocalBounds.Contains(point);

        private bool ValidWork(FurniturePlacement item, WorkingType type) =>
            item && item.isActiveAndEnabled && item.Owner == ship.Grid && item.Definition.CrewInteractable &&
            item.Machine != null && type != WorkingType.Transport && item.Machine.Required(type) > 0 &&
            WorkRestriction(type) == null;

        internal string WorkRestriction(WorkingType type)
        {
            if (rules.RequiresMainWork(type) && role.MainWork != type)
                return type == WorkingType.Repair ? "수리 주 업무 필요" : "해당 주 업무 필요";
            if (type == WorkingType.Repair && (Bag == null || !Bag.Catalog.TryGetIndex("repair_tool", out int tool) ||
                Bag.CountOf(tool) == 0))
                return "수리 도구 필요";
            return null;
        }

        internal bool RequestMove(SimulationZone zone, Vector3 point, bool start = false,
            CommandType source = CommandType.Direct)
        {
            var decision = Decide(source);
            if (decision == CommandDecision.Reject || !ValidGoal(zone, point))
                return false;
            if (decision == CommandDecision.Defer)
                return Defer(new() { kind = "move", target = zone.Id, point = point, start = start });

            work.Cancel();
            Actor.Assignment?.Release(Actor);
            movement.MoveTo(zone, point);
            if (start)
                movement.Resume();
            return Accept(source);
        }

        internal bool RequestWork(FurniturePlacement item, WorkingType type, CommandType source = CommandType.Direct)
        {
            var decision = Decide(source);
            if (decision == CommandDecision.Reject || !ValidWork(item, type))
                return false;
            if (decision == CommandDecision.Defer)
                return Defer(new() { kind = "work", target = item.InstanceId, work = type });
            return work.Request(item, type) && Accept(source);
        }

        internal bool RequestTransfer(FurniturePlacement box, bool deliver, int slot, ItemStack stack, int count, bool food = false)
        {
            var decision = Decide(CommandType.Direct);
            if (decision == CommandDecision.Reject)
                return false;
            if (decision == CommandDecision.Defer)
                return work.CanTransfer(box, deliver, slot, stack, count, food) && Defer(new()
                {
                    kind = "transfer", target = box.InstanceId, deliver = deliver, slot = slot, food = food,
                    item = Bag.Catalog[stack.ItemIndex].ItemId, expected = stack.Count, count = count
                });
            return work.RequestTransfer(box, deliver, slot, stack, count, food) && Accept(CommandType.Direct);
        }

        internal bool Collect(FieldItem item)
        {
            var decision = Decide(CommandType.Direct);
            if (decision == CommandDecision.Reject || !item || !item.Zone)
                return false;
            if (decision == CommandDecision.Defer)
                return item.CanClaim(Actor) && Bag.SpaceFor(item.Stack.ItemIndex) > 0 &&
                    Defer(new() { kind = "collect", target = item.InstanceId, item = item.Zone.Id });
            return work.Collect(item) && Accept(CommandType.Direct);
        }

        internal void CancelWork()
        {
            var decision = Decide(CommandType.Direct);
            if (decision == CommandDecision.Reject || !work.Active && Actor.Assignment == null)
                return;
            if (decision == CommandDecision.Defer)
                Defer(new() { kind = "cancel" });
            else
                ResetAction();
        }

        internal void Recalculate()
        {
            if (CanDirect && !work.Active && movement.Destination)
                movement.Recalculate();
        }

        internal void Resume()
        {
            if (!CanDirect || work.Active || !movement.Destination)
                return;
            movement.Resume();
            if (movement.Active)
                Command = CommandType.Direct;
        }

        internal void Stop()
        {
            if (!CanDirect)
                return;
            if (work.Active || Actor.Assignment != null)
                CancelWork();
            else if (movement.Active)
                movement.Stop();
        }

        private void RememberAutomaticWork()
        {
            var machine = Actor.Assignment;
            if (Command != CommandType.Autonomous || !work.Active || work.Order != null || machine == null ||
                work.FurnitureId == null || machine.Item.InstanceId != work.FurnitureId)
                return;

            var anchor = machine.GetAnchor(Actor);
            interruptedWork = (work.FurnitureId, work.Requested, anchor ? machine.LocalSlot(anchor) : (Vector3?)null);
        }

        private void ResetAction()
        {
            deferredCommand = null;
            work.Cancel();
            Actor.Assignment?.Release(Actor);
            movement.ClearGoal();
            Command = CommandType.Autonomous;
        }

        // Only the issuing source can replace or release its command.
        internal bool ForceState(ForceSource owner, ActorStateType state, SimulationZone zone = null,
            Vector3 goal = default, FurniturePlacement item = null, WorkingType type = WorkingType.None)
        {
            if (owner == ForceSource.None || !System.Enum.IsDefined(typeof(ForceSource), owner) ||
                !Ready || forceOwner != ForceSource.None && owner != forceOwner)
                return false;

            bool valid = state switch
            {
                ActorStateType.Idle => true,
                ActorStateType.Move => ValidGoal(zone, goal),
                ActorStateType.Working => ValidWork(item, type),
                _ => false
            };
            if (!valid)
                return false;

            RememberAutomaticWork();
            ResetAction();
            forceOwner = owner;
            Command = CommandType.Forced;
            if (state == ActorStateType.Move)
            {
                movement.MoveTo(zone, goal);
                movement.Resume();
            }
            else if (state == ActorStateType.Working)
                work.Request(item, type);
            return true;
        }

        internal bool ReleaseForcedState(ForceSource owner)
        {
            if (forceOwner == ForceSource.None || owner != forceOwner)
                return false;
            forceOwner = ForceSource.None;
            ResetAction();
            searchDelay = 0;
            return true;
        }

        internal void Detach()
        {
            detached = true;
            forceOwner = ForceSource.None;
            ResetAction();
        }

        private void CountTransfers()
        {
            transfers.Clear();
            transfers.Add(movement.Zone, 0);
            frontier.Enqueue(movement.Zone);
            while (frontier.Count > 0)
            {
                var from = frontier.Dequeue();
                foreach (var link in ship.Connections)
                {
                    if (link.From == from && link.IsCurrent && transfers.TryAdd(link.To, transfers[from] + 1))
                        frontier.Enqueue(link.To);
                }
            }
        }

        private bool CanPerform(WorkingType type)
        {
            return type is WorkingType.Fishing or WorkingType.Cooking or WorkingType.Repair &&
                WorkRestriction(type) == null;
        }

        private int Priority(WorkingType type) => role.MainWork == type ? 0 : type == WorkingType.Repair ? 1 : 2;

        private bool TrySupply()
        {
            if (retryDelay > 0 && stalledWork.type == WorkingType.Transport)
                return false;
            var manager = ship.Transport;
            var requests = manager.Requests;
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < requests.Count; i++)
            {
                var request = requests[i];
                if (request.Type != TransportRequestType.Supply ||
                    request.Quantity <= manager.Reserved(request.Store.Bag, request.Item, true))
                    continue;
                foreach (var source in ship.Inventory.Sources(request.Item))
                {
                    var owner = ship.Inventory.Find(source).Owner;
                    if (pass == 0 ? owner.Machine is not FishingStateMachine : owner.Machine is not StorageStateMachine)
                        continue;
                    var order = manager.TryCreateOrder(Actor.Human, source, request.Store.Bag, request.Item);
                    if (order == null)
                        continue;
                    if (work.CanReach(owner, request.Store.Owner) && work.StartOrder(order))
                        return true;
                    manager.End(order);
                }
            }
            return false;
        }

        private readonly List<(Inventory bag, int category, int floors, float distance, int number)> destinations = new();

        private bool StoreCargo(Inventory from, int item, long quantity)
        {
            var manager = ship.Transport;
            var source = ship.Inventory.Find(from)?.Owner;
            destinations.Clear();
            CountTransfers();
            foreach (var store in ship.Inventory.Stores)
            {
                var owner = store.Owner;
                if (owner == source || !transfers.TryGetValue(owner.Zone, out int floors))
                    continue;
                var box = owner.Machine as StorageStateMachine;
                if (box == null && (store.Key != "food" || !from.Catalog[item].FoodStorage))
                    continue;
                if (!manager.Usable(store.Bag, item, true) || manager.Room(store.Bag, item) <= 0)
                    continue;
                int category = box == null || box.Filtered ? 0 : 2;
                if (store.Bag.SpaceFor(item) == (long)(store.Bag.Capacity - store.Bag.Occupied) * from.Catalog[item].MaxStack)
                    category++;
                var origin = source ? source.transform.position : Actor.transform.position;
                destinations.Add((store.Bag, category, floors, (owner.transform.position - origin).sqrMagnitude, box?.Number ?? 0));
            }
            destinations.Sort((a, b) => (a.category, a.floors, a.distance, a.number)
                .CompareTo((b.category, b.floors, b.distance, b.number)));
            foreach (var option in destinations)
            {
                var order = from == Bag
                    ? manager.Reserve(Actor.Human, from, option.bag, item, (int)System.Math.Min(quantity, int.MaxValue), false)
                    : manager.TryCreateOrder(Actor.Human, from, option.bag, item);
                if (order == null)
                    continue;
                if (work.CanReach(source, ship.Inventory.Find(option.bag).Owner) && work.StartOrder(order))
                    return true;
                manager.End(order);
            }
            return false;
        }

        private bool TryStorePending()
        {
            for (int i = 0; i < Bag.Capacity; i++)
            {
                if (Bag[i].IsEmpty)
                    continue;
                int item = Bag[i].ItemIndex;
                long count = Bag.PendingStorage(item);
                if (count > 0 && StoreCargo(Bag, item, count))
                    return true;
            }
            return false;
        }

        private bool TryExport()
        {
            if (retryDelay > 0 && stalledWork.type == WorkingType.Transport)
                return false;
            var manager = ship.Transport;
            var requests = manager.Requests;
            for (int pass = 0; pass < 4; pass++)
            {
                if (pass == 1)
                {
                    foreach (var zone in ship.Zones)
                        foreach (var drop in zone.FieldItems)
                            if (drop && drop.Available && work.Collect(drop, true))
                                return true;
                    continue;
                }
                foreach (var request in requests)
                {
                    var from = request.Store.Bag;
                    int rank = request.Type == TransportRequestType.Organize ? 3 :
                        from.Occupied == from.Capacity ? 0 : 2;
                    if (request.Type == TransportRequestType.Supply || rank != pass ||
                        request.Quantity <= manager.Reserved(from, request.Item, false))
                        continue;
                    if (StoreCargo(from, request.Item, request.Quantity))
                        return true;
                }
            }
            return false;
        }

        private void Search(bool continuing = false)
        {
            // A failed return gets no special priority on subsequent searches.
            var resume = interruptedWork;
            interruptedWork = default;
            candidates.Clear();
            foreach (var item in ship.Grid.Furniture)
            {
                if (!item || !item.isActiveAndEnabled || !item.Definition.CrewInteractable || item.Machine == null)
                    continue;

                foreach (var requirement in item.Definition.WorkingRequirements)
                {
                    var type = requirement.Type;
                    if (retryDelay > 0 && stalledWork.type == type && stalledWork.id == item.InstanceId)
                        continue;
                    if (item.Machine.Available(type) == 0 || !CanPerform(type) || !item.Machine.CanStart(Actor, type))
                        continue;
                    if (candidates.Count == 0)
                        CountTransfers();
                    if (!transfers.TryGetValue(item.Zone, out var floors))
                        continue;

                    var target = item.InteractionArea ? item.InteractionArea.bounds.center : item.transform.position;
                    var delta = item.Zone.transform.InverseTransformPoint(target) - movement.Position;
                    int priority = item.Machine.HasFixedSeat(Actor, type) ? -2 : Priority(type);
                    if (continuing && (Actor.Assignment?.HasFixedSeat(Actor, work.Requested) == true ||
                        priority >= Priority(work.Requested)))
                        continue;
                    if (priority >= 0 && type == resume.type && item.InstanceId == resume.id)
                        priority = -1;
                    candidates.Add((item, type, priority, floors, delta.x * delta.x + delta.z * delta.z));
                }
            }

            candidates.Sort((a, b) =>
            {
                int order = a.priority.CompareTo(b.priority);
                if (order == 0)
                    order = a.floors.CompareTo(b.floors);
                if (order == 0)
                    order = a.distance.CompareTo(b.distance);
                if (order == 0)
                    order = string.CompareOrdinal(a.item.InstanceId, b.item.InstanceId);
                return order != 0 ? order : a.type.CompareTo(b.type);
            });
            bool checkedSupply = continuing;
            bool checkedExport = continuing;
            foreach (var candidate in candidates)
            {
                if (!checkedExport && role.MainWork == WorkingType.Transport && candidate.priority >= 0)
                {
                    checkedSupply = checkedExport = true;
                    if (TrySupply() || TryExport())
                        break;
                }
                if (!checkedSupply && candidate.priority > 0)
                {
                    checkedSupply = true;
                    if (TrySupply())
                        break;
                }
                var preferred = candidate.priority == -1 ? resume.slot : null;
                if (work.TryStartAutomatic(candidate.item, candidate.type, preferred))
                    break;
            }
            if (!checkedSupply && !work.Active)
                TrySupply();
            if (!checkedExport && !work.Active)
                TryExport();
            candidates.Clear();
        }

        private void TryWander()
        {
            restTime = 0;
            var zone = movement.Zone;
            // Rotate the next attempt without consuming the world random sequence.
            float angle = (Actor.ContactId * 71f + wanderStep++ * 137f) * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var goal = movement.Position + direction * 1.5f;
            if (!ValidGoal(zone, goal) || !Actor.TryGetArrival(zone.transform.TransformPoint(goal), out var grounded))
                return;

            movement.MoveTo(zone, zone.transform.InverseTransformPoint(grounded));
            if (movement.Path == null || Actor.RemainingTransfers != 0 || movement.RemainingDistance() > 2.5f)
            {
                movement.ClearGoal();
                return;
            }

            movement.Resume();
            wanderRemaining = 3f;
        }

        private static LivingType Strongest(People.Needs needs)
        {
            var best = LivingType.None;
            if (needs.Hunger > 0)
                best = LivingType.Eating;
            if (needs.Fatigue > needs.Value(best))
                best = LivingType.Sleeping;
            if (needs.Bladder > needs.Value(best))
                best = LivingType.Toilet;
            if (needs.Hygiene > needs.Value(best))
                best = LivingType.Washing;
            if (needs.Recreation > needs.Value(best))
                best = LivingType.Resting;
            return best;
        }

        private bool PrioritizeNeed()
        {
            DesiredLiving = LivingType.None;
            if (Command != CommandType.Autonomous || Actor.Human.Health <= 0 ||
                Actor.Human.Personality != People.PersonalityType.FreeSpirited)
                return false;

            var needs = Actor.Human.Needs;
            var settings = rules.Personality.FreeSpirited;
            if (interruptedBy != LivingType.None && needs.Value(interruptedBy) <= settings.ResumeThreshold)
            {
                interruptedBy = LivingType.None;
                searchDelay = 0;
            }

            if (interruptedBy == LivingType.None)
            {
                var strongest = Strongest(needs);
                if (needs.Value(strongest) < settings.InterruptThreshold)
                    return false;

                interruptedBy = strongest;
                RememberAutomaticWork();
                ResetAction();
                wanderRemaining = restTime = 0;
            }
            DesiredLiving = interruptedBy;
            return true;
        }

        private void UpdateDuty(float deltaTime, bool completed)
        {
            if (previousDuty != role.MainWork)
            {
                previousDuty = role.MainWork;
                searchDelay = 0;
            }

            if (completed && Command == CommandType.Autonomous && work.Active &&
                ship.Grid.FurnitureReady && Actor.Human.Health > 0)
            {
                if (CanPerform(work.Requested))
                {
                    Search(true);
                    if (work.Active)
                        return;
                }
                else
                    ResetAction();
                searchDelay = 0;
            }

            if (Command != CommandType.Autonomous || work.Active || Actor.Assignment != null ||
                !ship.Grid.FurnitureReady || Actor.Human.Health <= 0)
            {
                if (Wandering)
                    movement.ClearGoal();
                wanderRemaining = restTime = 0;
                return;
            }

            if (wanderRemaining > 0)
            {
                wanderRemaining -= deltaTime;
                if (!movement.Running || movement.Arrived || wanderRemaining <= 0 ||
                    Actor.RemainingTransfers != 0 || movement.RemainingDistance() > 2.5f)
                {
                    movement.ClearGoal();
                    wanderRemaining = 0;
                }
            }
            else if (movement.Active)
                return;
            else
                restTime += deltaTime;

            searchDelay -= deltaTime;
            if (searchDelay > 0)
                return;

            searchDelay = 1f + (Actor.ContactId % 7) * .05f;
            if (!(retryDelay > 0 && stalledWork.type == WorkingType.Transport) && !TryStorePending())
                Search();
            if (work.Active)
                wanderRemaining = restTime = 0;
            else if (!movement.Active && restTime >= 4f + (Actor.ContactId % 5) * .5f)
                TryWander();
        }

        internal void Prepare(float deltaTime)
        {
            if (retryDelay > 0)
                retryDelay -= deltaTime;
            if (work.Order != null && Actor.Human.Health <= 0)
                ResetAction();
            if (interruptedWork.id != null && ship.Grid.FurnitureReady &&
                (!ship.Grid.TryGetFurniture(interruptedWork.id, out var target) || !ValidWork(target, interruptedWork.type)))
                interruptedWork = default;

            if (Actor.Assignment != null && Command == CommandType.Autonomous && !work.Active)
                Command = CommandType.Direct;
            if (deferredCommand != null && CanInterrupt)
            {
                var command = deferredCommand;
                deferredCommand = null;
                if (CanDirect && Actor.Human.Health > 0)
                    ResumeCommand(command);
            }
            bool completed = Actor.Assignment?.ConsumeCompletion(Actor) == true;
            bool checkNeeds = completed || CanInterrupt;
            if (!checkNeeds || !PrioritizeNeed())
            {
                UpdateDuty(deltaTime, completed);
                if (Command == CommandType.Autonomous && !work.Active && !movement.Active &&
                    Actor.Assignment == null && Actor.Human.Health > 0)
                    DesiredLiving = Strongest(Actor.Human.Needs);
            }
            var current = (work.FurnitureId, work.Requested);
            work.Prepare(deltaTime);
            if (work.TimedOut && Command == CommandType.Autonomous)
            {
                stalledWork = current;
                retryDelay = 3f;
                searchDelay = 0;
            }
            movement.Prepare(deltaTime);
        }

        internal void Commit(float deltaTime)
        {
            movement.Commit();
            work.Commit(deltaTime);
            if (Command == CommandType.Direct && !work.Active && Actor.Assignment == null &&
                (!movement.Destination || movement.Arrived))
                Command = CommandType.Autonomous;
        }

        // Decode the saved identifier only when replaying a deferred command.
        private void ResumeCommand(People.PendingCommand command)
        {
            switch (command.kind)
            {
                case "move" when ship.TryGetZone(command.target, out var zone):
                    RequestMove(zone, command.point, command.start);
                    break;
                case "work" when ship.Grid.TryGetFurniture(command.target, out var item):
                    RequestWork(item, command.work);
                    break;
                case "transfer" when ship.Grid.TryGetFurniture(command.target, out var box) &&
                    Bag.Catalog.TryGetIndex(command.item, out int index):
                    RequestTransfer(box, command.deliver, command.slot, new ItemStack(index, command.expected),
                        command.count, command.food);
                    break;
                case "collect" when ship.TryGetZone(command.item, out var space):
                    foreach (var drop in space.FieldItems)
                        if (drop && drop.InstanceId == command.target)
                        {
                            Collect(drop);
                            break;
                        }
                    break;
                case "cancel":
                    CancelWork();
                    break;
            }
        }

        internal void CaptureBehavior(People.ActorRecord row)
        {
            row.command = Command;
            row.pending = deferredCommand;
            if (Actor.Assignment is FishingStateMachine fishing)
                fishing.Capture(Actor, row);
            if (forceOwner != ForceSource.None)
                row.forceSource = forceOwner.ToString().ToLowerInvariant();
            row.interruptedBy = interruptedBy;
            row.interruptedFurniture = interruptedWork.id;
            row.interruptedWork = interruptedWork.type;
            row.hasSlot = interruptedWork.slot.HasValue;
            row.localSlot = interruptedWork.slot.GetValueOrDefault();
            if (retryDelay > 0)
            {
                row.stalledFurniture = stalledWork.id;
                row.stalledWork = stalledWork.type;
                row.retryDelay = retryDelay;
            }
            row.searchDelay = Mathf.Max(0, searchDelay);
            row.restTime = restTime;
            row.wanderRemaining = Wandering ? wanderRemaining : 0;
            row.wanderStep = wanderStep;
        }

        internal void RestoreBehavior(People.ActorRecord row, bool legacy)
        {
            if (row.work != WorkingType.None && row.work != WorkingType.Transport &&
                ship.Grid.TryGetFurniture(row.furniture, out var item))
                work.RestoreAssignment(item, row.work);
            else if (!string.IsNullOrEmpty(row.destination) && ship.TryGetZone(row.destination, out var zone))
            {
                movement.MoveTo(zone, row.goal);
                if (row.moving)
                    movement.Resume();
            }

            if (legacy)
            {
                Command = work.Active || movement.Destination ? CommandType.Direct : CommandType.Autonomous;
                return;
            }

            Command = row.command;
            if (!string.IsNullOrEmpty(row.pending?.kind))
                deferredCommand = row.pending;
            if (Actor.Assignment is FishingStateMachine fishing)
                fishing.Restore(Actor, row);
            TryReadSource(row.forceSource, out forceOwner);
            interruptedBy = row.interruptedBy;
            interruptedWork = (row.interruptedFurniture, row.interruptedWork, row.hasSlot ? row.localSlot : (Vector3?)null);
            stalledWork = (row.stalledFurniture, row.stalledWork);
            retryDelay = row.retryDelay;
            searchDelay = row.searchDelay;
            restTime = row.restTime;
            wanderRemaining = row.wanderRemaining;
            wanderStep = row.wanderStep;
        }

        internal void RestoreDelivery(DeliveryRecord order, FurniturePlacement box, FieldItem drop)
        {
            if (!CanDirect)
                return;
            work.RestoreDelivery(order, box, drop);
            if (work.Active)
                Command = order.automatic ? CommandType.Autonomous : CommandType.Direct;
            else
                Actor.Assignment?.Release(Actor);
        }
    }
}
