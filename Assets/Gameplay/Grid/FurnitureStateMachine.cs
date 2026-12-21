using System.Collections.Generic;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Grid
{
    public enum FurnitureStateType
    {
        Idle = 0,
        Operating = 1,
        Disabled = 2,
        Destroyed = 3
    }

    public class FurnitureStateMachine
    {
        internal const float PositionTolerance = .1f;
        private const float FacingThreshold = .99f;

        private sealed class Assignment
        {
            public PlanarActor actor;
            public ActorStateType state;
            public Transform anchor;
            public bool working;
        }

        private readonly List<Assignment> assignments = new();
        private readonly Dictionary<(ActorStateType, Transform), (float seconds, int frame)> progress = new();
        private readonly Dictionary<ActorStateType, int> demand = new();
        private bool disabled;
        private bool repairRequested;
        private double repairFraction;
        private bool closed;
        public FurniturePlacement Item { get; }
        public FurnitureStateType State { get; private set; }

        protected internal FurnitureStateMachine(FurniturePlacement item)
        {
            Item = item;
        }

        public void SetDisabled(bool value)
        {
            disabled = value;
            RefreshDemand();
        }

        protected virtual int RequiredWorkers(WorkRequirement work)
        {
            if (work.state == ActorStateType.Repair)
                return repairRequested ? work.maxWorkers : 0;

            return disabled ? 0 : work.maxWorkers;
        }

        protected internal void RefreshDemand()
        {
            if (closed)
                return;

            if (Item.CurrentHp == 0 || Item.CurrentHp == Item.Definition.MaxHp)
            {
                repairRequested = false;
                repairFraction = 0;
                if (Item.CurrentHp == 0)
                {
                    progress.Clear();
                }
                else
                {
                    progress.Remove((ActorStateType.Repair, null));
                }
            }
            else if (Item.CurrentHp * 100L <= (long)Item.Definition.MaxHp * Item.Definition.RepairPercent)
            {
                // Keep the request open across handovers even after crossing the threshold.
                repairRequested = true;
            }
            UpdateState();
            foreach (var work in Item.Definition.Requirements)
            {
                int required = Item.CurrentHp == 0 ? 0 : Mathf.Clamp(RequiredWorkers(work), 0, work.maxWorkers);
                demand[work.state] = required;

                int excess = Assigned(work.state) - required;
                excess = ReleaseExcess(work.state, excess, false);
                ReleaseExcess(work.state, excess, true);
            }
            UpdateState();
        }

        private int ReleaseExcess(ActorStateType state, int excess, bool working)
        {
            for (int i = assignments.Count - 1; i >= 0 && excess > 0; i--)
            {
                var entry = assignments[i];
                if (entry.state == state && entry.working == working)
                {
                    Remove(i);
                    excess--;
                }
            }
            return excess;
        }

        private void UpdateState()
        {
            State = Item.CurrentHp == 0 ? FurnitureStateType.Destroyed :
                disabled ? FurnitureStateType.Disabled :
                assignments.Exists(entry => entry.working) ? FurnitureStateType.Operating : FurnitureStateType.Idle;
        }

        public int Required(ActorStateType state)
        {
            return demand.TryGetValue(state, out int count) ? count : 0;
        }

        public int Assigned(ActorStateType state)
        {
            int count = 0;
            foreach (var entry in assignments)
            {
                if (entry.state == state)
                {
                    count++;
                }
            }
            return count;
        }

        public int Available(ActorStateType state)
        {
            return Mathf.Max(0, Required(state) - Assigned(state));
        }

        private Assignment Find(PlanarActor actor)
        {
            foreach (var entry in assignments)
            {
                if (entry.actor == actor)
                    return entry;
            }
            return null;
        }

        public ActorStateType GetWork(PlanarActor actor)
        {
            return Find(actor)?.state ?? ActorStateType.None;
        }

        public bool IsWorking(PlanarActor actor)
        {
            return Find(actor)?.working == true;
        }

        private static (ActorStateType, Transform) ProgressKey(Assignment entry)
        {
            return (entry.state, entry.state == ActorStateType.Fishing ? entry.anchor : null);
        }

        public float WorkSeconds(ActorStateType state, Transform anchor = null)
        {
            return progress.TryGetValue((state, state == ActorStateType.Fishing ? anchor : null), out var value)
                ? value.seconds : 0;
        }

        public float WorkSeconds(PlanarActor actor)
        {
            var entry = Find(actor);
            return entry == null ? 0 : WorkSeconds(entry.state, entry.anchor);
        }

        internal Transform GetAnchor(PlanarActor actor) => Find(actor)?.anchor;

        private WorkRecord Describe(ActorStateType state, Transform anchor)
        {
            return new WorkRecord
            {
                state = state,
                hasSlot = anchor,
                localSlot = anchor ? Item.transform.InverseTransformPoint(anchor.position) : default
            };
        }

        internal void Capture(FurnitureRecord record)
        {
            record.hp = Item.CurrentHp;
            record.disabled = disabled;
            record.repairRequested = repairRequested;
            record.repairFraction = repairFraction;
            foreach (var pair in progress)
            {
                var work = Describe(pair.Key.Item1, pair.Key.Item2);
                work.seconds = pair.Value.seconds;
                record.work.Add(work);
            }
            foreach (var entry in assignments)
            {
                var work = Describe(entry.state, entry.anchor);
                work.actorId = entry.actor.WorkId;
                work.working = entry.working;
                record.work.Add(work);
            }
        }

        private bool ResolveSlot(WorkRecord work, out Transform anchor)
        {
            anchor = null;
            if (string.IsNullOrEmpty(work.actorId) && work.state != ActorStateType.Fishing)
                return !work.hasSlot;

            bool designated = false;
            foreach (var slot in Item.Footprint.Slots)
            {
                if (slot.state != work.state)
                    continue;
                designated = true;
                if (work.hasSlot && (Item.transform.InverseTransformPoint(slot.anchor.position) -
                    work.localSlot).sqrMagnitude < 1e-6f)
                {
                    anchor = slot.anchor;
                    return true;
                }
            }
            return !designated && !work.hasSlot;
        }

        internal void Restore(FurnitureRecord record, Dictionary<string, PlanarActor> actors)
        {
            disabled = record.disabled;
            repairRequested = record.repairRequested;
            repairFraction = record.repairFraction;
            RefreshDemand();
            if (Item.CurrentHp == 0)
                return;

            foreach (var work in record.work)
            {
                if (!demand.ContainsKey(work.state) || !ResolveSlot(work, out var anchor))
                    continue;
                if (string.IsNullOrEmpty(work.actorId))
                {
                    if (work.state == ActorStateType.Repair && !repairRequested)
                        continue;
                    if (!progress.TryAdd((work.state, anchor), (work.seconds, Time.frameCount)))
                        throw new System.ArgumentException("Duplicate work progress.");
                    continue;
                }
                if (!actors.TryGetValue(work.actorId, out var actor) || Available(work.state) == 0 ||
                    anchor && assignments.Exists(entry => entry.anchor == anchor))
                    continue;
                if (actor.IsPlayer ? !Item.Definition.PlayerInteractable || !Item.InRange(actor) :
                    !Item.Definition.CrewInteractable)
                    continue;

                var assignment = new Assignment { actor = actor, state = work.state, anchor = anchor };
                assignment.working = work.working && AtWorkPosition(assignment);
                if (actor.IsPlayer && work.working && !assignment.working)
                    continue;
                assignments.Add(assignment);
                actors.Remove(work.actorId);
            }
            UpdateState();
        }

        // Publish only after every replacement succeeded and the old machines released their actors.
        internal void AttachWorkers()
        {
            foreach (var entry in assignments)
            {
                entry.actor.Assignment = this;
            }
        }

        internal void Relocated()
        {
            for (int i = assignments.Count - 1; i >= 0; i--)
            {
                if (assignments[i].actor.IsPlayer)
                {
                    Remove(i);
                }
                else
                {
                    assignments[i].working = false;
                }
            }
            RefreshDemand();
        }

        internal void TickWork(PlanarActor actor, float deltaTime)
        {
            if (closed || GameTime.IsPaused(PauseTarget.Furniture) || deltaTime <= 0)
                return;

            var entry = Find(actor);
            if (entry == null || !entry.working)
                return;

            if (!AtWorkPosition(entry))
            {
                entry.working = false;
                if (actor.IsPlayer)
                {
                    Release(actor);
                }
                else
                {
                    RefreshDemand();
                }
                return;
            }

            if (entry.state == ActorStateType.Storage)
                return;

            // Shared work advances once per game frame, independent of participant count.
            var key = ProgressKey(entry);
            if (progress.TryGetValue(key, out var value) && value.frame == Time.frameCount)
                return;
            progress[key] = (value.seconds + deltaTime, Time.frameCount);
            if (entry.state == ActorStateType.Repair)
            {
                repairFraction += (double)deltaTime * Item.Definition.RepairHpPerSecond;
                int amount = (int)System.Math.Min(repairFraction, Item.Definition.MaxHp - Item.CurrentHp);
                if (amount > 0)
                {
                    repairFraction -= amount;
                    Item.ApplyRepair(amount);
                }
            }
        }

        private bool AtWorkPosition(Assignment entry)
        {
            var actor = entry.actor;
            return Item.isActiveAndEnabled && Item.InRange(actor) &&
                (!entry.anchor || Vector3.Distance(entry.anchor.position, actor.transform.position) <= PositionTolerance &&
                Vector3.Dot(entry.anchor.forward, actor.Facing) >= FacingThreshold);
        }

        public bool TryAssign(PlanarActor actor, ActorStateType state, out Transform anchor)
        {
            anchor = null;
            if (closed || !actor || !actor.MovementReady || actor.Assignment != null || Available(state) == 0)
                return false;
            if (actor.IsPlayer ? !Item.Definition.PlayerInteractable : !Item.Definition.CrewInteractable)
                return false;

            bool designated = false;
            float nearest = float.PositiveInfinity;
            foreach (var slot in Item.Footprint.Slots)
            {
                if (slot.state != state)
                    continue;

                designated = true;
                if (!slot.anchor || assignments.Exists(entry => entry.anchor == slot.anchor))
                    continue;

                float distance = (slot.anchor.position - actor.transform.position).sqrMagnitude;
                if (distance < nearest)
                {
                    anchor = slot.anchor;
                    nearest = distance;
                }
            }

            if (designated && !anchor)
                return false;

            assignments.Add(new Assignment { actor = actor, state = state, anchor = anchor });
            actor.Assignment = this;
            RefreshDemand();
            return actor.Assignment == this;
        }

        public bool TryBegin(PlanarActor actor)
        {
            if (closed || !actor || !actor.MovementReady || actor.CurrentSpace != Item.Zone)
                return false;

            var entry = Find(actor);
            if (entry == null || !AtWorkPosition(entry))
                return false;

            entry.working = true;
            RefreshDemand();
            return IsWorking(actor);
        }

        public void Release(PlanarActor actor)
        {
            for (int i = 0; i < assignments.Count; i++)
            {
                if (assignments[i].actor == actor)
                {
                    Remove(i);
                    RefreshDemand();
                    return;
                }
            }
        }

        private void Remove(int index)
        {
            var actor = assignments[index].actor;
            if (actor && actor.Assignment == this)
            {
                actor.Assignment = null;
            }
            assignments.RemoveAt(index);
        }

        internal void Close()
        {
            closed = true;
            progress.Clear();
            while (assignments.Count > 0)
            {
                Remove(assignments.Count - 1);
            }
            demand.Clear();
        }
    }
}
