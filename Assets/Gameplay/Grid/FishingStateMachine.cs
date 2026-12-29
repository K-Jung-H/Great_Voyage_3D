using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Grid
{
    internal sealed class FishingStateMachine : FurnitureStateMachine
    {
        private enum FishingStateType
        {
            Preparing,
            Waiting,
            Hooked,
            Storing
        }

        private sealed class Cycle
        {
            public FishingStateType phase;
            public float remaining;
            public FishDefinition fish;
            public int index;
            public long previous;
        }

        private readonly FishingDefinition rules;
        private readonly Dictionary<PlanarActor, Cycle> cycles = new();

        internal FishingStateMachine(FurniturePlacement item, FishingDefinition definition) : base(item)
        {
            rules = definition;
        }

        public override int Available(WorkingType state)
        {
            return state == WorkingType.Fishing && !rules.Table.HasRoom(Item.Storage, false)
                ? 0 : base.Available(state);
        }

        internal override bool CanStart(PlanarActor actor, WorkingType type)
        {
            return base.CanStart(actor, type) && (type != WorkingType.Fishing || actor.IsPlayer ||
                rules.Table.HasRoom(Item.Storage, false) && rules.Table.HasRoom(actor.Inventory, true));
        }

        protected override bool CanInterrupt(PlanarActor actor, WorkingType work)
        {
            return !cycles.TryGetValue(actor, out var cycle) || cycle.phase < FishingStateType.Hooked;
        }

        protected override void OnReleased(PlanarActor actor, WorkingType type, Transform anchor)
        {
            if (type == WorkingType.Fishing && !actor.IsPlayer)
            {
                if (cycles.Remove(actor, out var cycle) && cycle.phase == FishingStateType.Storing)
                    PreserveCatch(actor.Inventory, cycle);
                ResetProgress(type, anchor);
            }
        }

        internal void Capture(PlanarActor actor, People.ActorRecord row)
        {
            if (!cycles.TryGetValue(actor, out var cycle))
                return;
            row.fishingPhase = cycle.phase.ToString();
            row.fishingTime = cycle.remaining;
            row.fish = cycle.fish?.ItemId;
            row.previousCatch = cycle.previous;
        }

        internal void Restore(PlanarActor actor, People.ActorRecord row)
        {
            if (!System.Enum.TryParse<FishingStateType>(row.fishingPhase, out var phase) ||
                !System.Enum.IsDefined(typeof(FishingStateType), phase) || !float.IsFinite(row.fishingTime))
                return;
            var cycle = new Cycle { phase = phase, remaining = row.fishingTime, previous = row.previousCatch };
            if (phase >= FishingStateType.Hooked)
            {
                var catalog = actor.Inventory.Catalog;
                if (!catalog.TryGetIndex(row.fish, out cycle.index) || catalog[cycle.index] is not FishDefinition fish)
                    return;
                cycle.fish = fish;
                if (phase == FishingStateType.Storing)
                {
                    if (cycle.previous < 0 || actor.Inventory.CountOf(cycle.index) <= cycle.previous)
                        return;
                    foreach (var slot in Item.Footprint.Slots)
                        if (slot.state == WorkingType.Transport && Redirect(actor, slot.anchor))
                            break;
                }
            }
            cycles[actor] = cycle;
        }

        internal string Describe(PlanarActor actor)
        {
            return cycles.TryGetValue(actor, out var cycle)
                ? $"Fishing {cycle.phase} {Mathf.Max(0, cycle.remaining):F1}s" : null;
        }

        internal float Tilt(PlanarActor actor)
        {
            if (!cycles.TryGetValue(actor, out var cycle) || !IsWorking(actor))
                return 0;
            return cycle.phase switch
            {
                FishingStateType.Preparing => 12 * Mathf.Sin(Mathf.PI * cycle.remaining / rules.Preparation),
                FishingStateType.Hooked => -8,
                FishingStateType.Storing => 16 * Mathf.Sin(Mathf.PI * cycle.remaining / rules.Stowing),
                _ => 0
            };
        }

        protected override bool AdvanceProduction(PlanarActor actor, WorkingType work, Transform anchor,
            float elapsed, float deltaTime)
        {
            if (actor.IsPlayer || work != WorkingType.Fishing)
                return false;
            if (!cycles.TryGetValue(actor, out var cycle))
                cycles.Add(actor, cycle = new Cycle { remaining = rules.Preparation });

            if (cycle.phase < FishingStateType.Hooked && !CanStart(actor, work))
            {
                Release(actor);
                return false;
            }

            cycle.remaining -= deltaTime;
            if (cycle.remaining > 0)
                return false;

            switch (cycle.phase)
            {
                case FishingStateType.Preparing:
                    cycle.phase = FishingStateType.Waiting;
                    cycle.remaining = rules.Interval;
                    break;
                case FishingStateType.Waiting:
                    cycle.remaining += rules.Interval;
                    if (rules.Bite())
                    {
                        cycle.phase = FishingStateType.Hooked;
                        cycle.fish = rules.Table.Roll();
                        cycle.remaining = cycle.fish.RollDuration();
                    }
                    break;
                case FishingStateType.Hooked:
                    var bag = actor.Inventory;
                    bag.Catalog.TryGetIndex(cycle.fish.ItemId, out cycle.index);
                    cycle.previous = bag.CountOf(cycle.index);
                    if (InventoryTransfer.Add(bag, cycle.index, 1).Moved == 0)
                    {
                        Release(actor);
                        return false;
                    }
                    cycle.phase = FishingStateType.Storing;
                    cycle.remaining = 0;
                    goto case FishingStateType.Storing;
                case FishingStateType.Storing:
                    if (WorkTarget(actor) == anchor)
                    {
                        foreach (var slot in Item.Footprint.Slots)
                        {
                            if (slot.state == WorkingType.Transport && Redirect(actor, slot.anchor))
                            {
                                cycle.remaining = rules.Stowing;
                                return false;
                            }
                        }
                        // A blocked station must not hold the worker indefinitely.
                        if (cycle.remaining > -10)
                            return false;
                    }
                    else
                    {
                        Deposit(actor.Inventory, cycle);
                        Redirect(actor, null);
                    }
                    PreserveCatch(actor.Inventory, cycle);
                    cycles.Remove(actor);
                    return true;
            }
            return false;
        }

        private static void PreserveCatch(Inventory bag, Cycle cycle)
        {
            if (bag != null && bag.CountOf(cycle.index) > cycle.previous)
                bag.MarkForStorage(cycle.index);
        }

        private void Deposit(Inventory bag, Cycle cycle)
        {
            if (bag.CountOf(cycle.index) <= cycle.previous)
                return;
            for (int i = 0; i < bag.Capacity; i++)
            {
                var stack = bag[i];
                if (stack.IsEmpty || stack.ItemIndex != cycle.index)
                    continue;
                InventoryTransfer.MoveToFreeSpace(bag, i, stack, Item.Storage, 1);
                return;
            }
        }
    }
}
