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
            public WorkingType work;
            public LivingType living;
            public Transform anchor;
            public bool active;
        }

        private readonly List<Assignment> assignments = new();
        private readonly Dictionary<(WorkingType, Transform), (float seconds, int frame)> progress = new();
        private readonly Dictionary<WorkingType, int> demand = new();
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

        protected virtual int RequiredWorkers(WorkingRequirement work)
        {
            if (work.Type == WorkingType.Repair)
                return repairRequested ? work.MaxUsers : 0;

            return disabled ? 0 : work.MaxUsers;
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
                    progress.Remove((WorkingType.Repair, null));
                }
            }
            else if (Item.CurrentHp * 100L <= (long)Item.Definition.MaxHp * Item.Definition.RepairPercent)
            {
                // Keep the request open across handovers even after crossing the threshold.
                repairRequested = true;
            }
            UpdateState();
            if (disabled || Item.CurrentHp == 0)
            {
                for (int i = assignments.Count - 1; i >= 0; i--)
                {
                    if (assignments[i].living != LivingType.None)
                        Remove(i);
                }
            }
            foreach (var work in Item.Definition.WorkingRequirements)
            {
                int required = Item.CurrentHp == 0 ? 0 : Mathf.Clamp(RequiredWorkers(work), 0, work.MaxUsers);
                demand[work.Type] = required;

                int excess = Assigned(work.Type) - required;
                excess = ReleaseExcess(work.Type, excess, false);
                ReleaseExcess(work.Type, excess, true);
            }
            UpdateState();
        }

        private int ReleaseExcess(WorkingType state, int excess, bool active)
        {
            for (int i = assignments.Count - 1; i >= 0 && excess > 0; i--)
            {
                var entry = assignments[i];
                if (entry.work == state && entry.active == active)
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
                assignments.Exists(entry => entry.active) ? FurnitureStateType.Operating : FurnitureStateType.Idle;
        }

        public int Required(WorkingType state)
        {
            return demand.TryGetValue(state, out int count) ? count : 0;
        }

        public int Assigned(WorkingType state)
        {
            if (state == WorkingType.None)
                return 0;
            int count = 0;
            foreach (var entry in assignments)
            {
                if (entry.work == state)
                {
                    count++;
                }
            }
            return count;
        }

        public int Available(WorkingType state)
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

        public WorkingType GetWork(PlanarActor actor)
        {
            return Find(actor)?.work ?? WorkingType.None;
        }

        public bool IsWorking(PlanarActor actor)
        {
            var entry = Find(actor);
            return entry != null && entry.active && entry.work != WorkingType.None;
        }

        public LivingType GetLiving(PlanarActor actor)
        {
            return Find(actor)?.living ?? LivingType.None;
        }

        public int Available(LivingType type)
        {
            if (closed || disabled || Item.CurrentHp == 0 || type == LivingType.None)
                return 0;

            foreach (var requirement in Item.Definition.LivingRequirements)
            {
                if (requirement.Type != type)
                    continue;

                int free = requirement.MaxUsers;
                foreach (var entry in assignments)
                {
                    if (entry.living == type)
                        free--;
                }
                return Mathf.Max(0, free);
            }
            return 0;
        }

        // 생활 행동은 시설 범위 안에서 시작한다. 업무 진행도와 자리를 공유하지 않는다.
        public bool TryBeginLiving(PlanarActor actor, LivingType type)
        {
            if (!CanAssign(actor) || Available(type) == 0 || actor.CurrentSpace != Item.Zone ||
                !Item.isActiveAndEnabled || !Item.InRange(actor))
                return false;

            assignments.Add(new Assignment { actor = actor, living = type, active = true });
            actor.Assignment = this;
            UpdateState();
            return true;
        }

        private static (WorkingType, Transform) ProgressKey(Assignment entry)
        {
            return (entry.work, entry.work == WorkingType.Fishing ? entry.anchor : null);
        }

        public float WorkSeconds(WorkingType state, Transform anchor = null)
        {
            return progress.TryGetValue((state, state == WorkingType.Fishing ? anchor : null), out var value)
                ? value.seconds : 0;
        }

        public float WorkSeconds(PlanarActor actor)
        {
            var entry = Find(actor);
            return entry == null ? 0 : WorkSeconds(entry.work, entry.anchor);
        }

        internal Transform GetAnchor(PlanarActor actor) => Find(actor)?.anchor;

        internal Vector3 LocalSlot(Transform anchor)
        {
            // 직속 자식은 선박의 월드 이동·회전에 따른 왕복 변환 오차를 피한다.
            return anchor.parent == Item.transform ? anchor.localPosition :
                Item.transform.InverseTransformPoint(anchor.position);
        }

        private WorkRecord Describe(WorkingType state, Transform anchor)
        {
            return new WorkRecord
            {
                state = state,
                hasSlot = anchor,
                localSlot = anchor ? LocalSlot(anchor) : default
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
                if (entry.living != LivingType.None)
                    continue;

                var work = Describe(entry.work, entry.anchor);
                work.actorId = entry.actor.Human.Id;
                work.working = entry.active;
                record.work.Add(work);
            }
        }

        private bool ResolveSlot(WorkRecord work, out Transform anchor)
        {
            anchor = null;
            if (string.IsNullOrEmpty(work.actorId) && work.state != WorkingType.Fishing)
                return !work.hasSlot;

            bool designated = false;
            foreach (var slot in Item.Footprint.Slots)
            {
                if (slot.state != work.state)
                    continue;
                designated = true;
                if (work.hasSlot && (LocalSlot(slot.anchor) - work.localSlot).sqrMagnitude < 1e-6f)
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
                    if (work.state == WorkingType.Repair && !repairRequested)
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

                var assignment = new Assignment { actor = actor, work = work.state, anchor = anchor };
                assignment.active = work.working && AtWorkPosition(assignment);
                if (actor.IsPlayer && work.working && !assignment.active)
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
                if (assignments[i].actor.IsPlayer || assignments[i].living != LivingType.None)
                {
                    Remove(i);
                }
                else
                {
                    assignments[i].active = false;
                }
            }
            RefreshDemand();
        }

        internal void TickWork(PlanarActor actor, float deltaTime)
        {
            if (closed || GameTime.IsPaused(PauseTarget.Furniture) || deltaTime <= 0)
                return;

            var entry = Find(actor);
            if (entry == null || !entry.active)
                return;

            if (!AtWorkPosition(entry))
            {
                entry.active = false;
                if (actor.IsPlayer || entry.living != LivingType.None)
                {
                    Release(actor);
                }
                else
                {
                    RefreshDemand();
                }
                return;
            }

            if (entry.living != LivingType.None || entry.work == WorkingType.Storage)
                return;

            // Shared work advances once per game frame, independent of participant count.
            var key = ProgressKey(entry);
            if (progress.TryGetValue(key, out var value) && value.frame == Time.frameCount)
                return;
            progress[key] = (value.seconds + deltaTime, Time.frameCount);
            if (entry.work == WorkingType.Repair)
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

        private bool CanAssign(PlanarActor actor)
        {
            return !closed && actor && actor.MovementReady && actor.Assignment == null &&
                (actor.IsPlayer ? Item.Definition.PlayerInteractable : Item.Definition.CrewInteractable);
        }

        public bool TryAssign(PlanarActor actor, WorkingType state, out Transform anchor, HashSet<Transform> excluded = null,
            Vector3? preferredSlot = null)
        {
            anchor = null;
            if (!CanAssign(actor) || Available(state) == 0)
                return false;

            bool designated = false;
            float nearest = float.PositiveInfinity;
            foreach (var slot in Item.Footprint.Slots)
            {
                if (slot.state != state)
                    continue;

                designated = true;
                if (!slot.anchor || excluded != null && excluded.Contains(slot.anchor) || assignments.Exists(entry => entry.anchor == slot.anchor))
                    continue;

                if (preferredSlot.HasValue && (LocalSlot(slot.anchor) - preferredSlot.Value).sqrMagnitude < 1e-6f)
                {
                    anchor = slot.anchor;
                    break;
                }

                float distance = (slot.anchor.position - actor.transform.position).sqrMagnitude;
                if (distance < nearest)
                {
                    anchor = slot.anchor;
                    nearest = distance;
                }
            }

            if (designated && !anchor)
                return false;

            assignments.Add(new Assignment { actor = actor, work = state, anchor = anchor });
            actor.Assignment = this;
            RefreshDemand();
            return actor.Assignment == this;
        }

        public bool TryBegin(PlanarActor actor)
        {
            if (closed || !actor || !actor.MovementReady || actor.CurrentSpace != Item.Zone)
                return false;

            var entry = Find(actor);
            if (entry == null || entry.living != LivingType.None || !AtWorkPosition(entry))
                return false;

            entry.active = true;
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
