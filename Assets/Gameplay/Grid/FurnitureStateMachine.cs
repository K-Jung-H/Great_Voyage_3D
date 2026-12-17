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
            {
                bool damaged = Item.CurrentHp < Item.Definition.MaxHp;
                bool needsRepair = Item.CurrentHp * 100L <= (long)Item.Definition.MaxHp * Item.Definition.RepairPercent;
                return damaged && (needsRepair || Assigned(work.state) > 0) ? work.maxWorkers : 0;
            }

            return disabled ? 0 : work.maxWorkers;
        }

        protected internal void RefreshDemand()
        {
            if (closed)
                return;

            if (Item.CurrentHp == 0)
            {
                progress.Clear();
            }
            else if (Item.CurrentHp == Item.Definition.MaxHp)
            {
                progress.Remove((ActorStateType.Repair, null));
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

            // Shared work advances once per game frame, independent of participant count.
            var key = ProgressKey(entry);
            if (progress.TryGetValue(key, out var value) && value.frame == Time.frameCount)
                return;
            progress[key] = (value.seconds + deltaTime, Time.frameCount);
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
            if (actor)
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
