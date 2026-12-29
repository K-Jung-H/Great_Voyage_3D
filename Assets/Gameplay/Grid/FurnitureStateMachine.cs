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
            public Transform destination;
            public bool active;
            public bool unitCompleted;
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
                    OnDestroyed();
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
            Item.Owner.Stock.Manager?.Changed(Item);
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

        public virtual int Available(WorkingType state)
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
            return (entry.work, entry.work is WorkingType.Fishing or WorkingType.Cooking ? entry.anchor : null);
        }

        public float WorkSeconds(WorkingType state, Transform anchor = null)
        {
            return progress.TryGetValue((state, state is WorkingType.Fishing or WorkingType.Cooking ? anchor : null), out var value)
                ? value.seconds : 0;
        }

        public float WorkSeconds(PlanarActor actor)
        {
            var entry = Find(actor);
            return entry == null ? 0 : WorkSeconds(entry.work, entry.anchor);
        }

        private readonly Dictionary<Transform, (string humanId, bool locked)> designations = new();

        internal string WorkerId(Transform anchor)
        {
            foreach (var entry in assignments)
                if (entry.anchor == anchor && !entry.actor.IsPlayer)
                    return entry.actor.Human.Id;
            return null;
        }

        internal bool SetSeat(Transform anchor, string humanId, bool locked)
        {
            if (closed || !anchor || !Item.Owner)
                return false;
            bool found = false;
            foreach (var seat in Item.Footprint.Slots)
                if (seat.anchor == anchor)
                    found = true;
            if (!found)
                return false;

            if (locked || string.IsNullOrEmpty(humanId))
            {
                if (!string.IsNullOrEmpty(humanId))
                    foreach (var furniture in Item.Owner.Furniture)
                        furniture.Machine?.Unpin(humanId, anchor);
                for (int i = assignments.Count - 1; i >= 0; i--)
                    if (assignments[i].anchor == anchor && assignments[i].actor.Human.Id != humanId)
                        Remove(i);
            }
            return Designate(anchor, humanId, locked);
        }

        private void Unpin(string humanId, Transform except)
        {
            foreach (var slot in Item.Footprint.Slots)
            {
                var seat = Designation(slot.anchor);
                if (slot.anchor == except || !seat.locked || seat.humanId != humanId)
                    continue;
                designations.Remove(slot.anchor);
                for (int i = assignments.Count - 1; i >= 0; i--)
                    if (assignments[i].anchor == slot.anchor)
                        Remove(i);
            }
        }

        internal bool Designate(Transform anchor, string humanId, bool locked)
        {
            if (!anchor || closed || !string.IsNullOrEmpty(humanId) && string.IsNullOrWhiteSpace(humanId))
                return false;
            foreach (var slot in Item.Footprint.Slots)
            {
                if (slot.anchor != anchor)
                    continue;
                if (locked && !string.IsNullOrEmpty(humanId))
                    foreach (var other in designations)
                        if (other.Key != anchor && other.Value.locked && other.Value.humanId == humanId)
                            return false;
                if (locked)
                    foreach (var entry in assignments)
                        if ((entry.anchor == anchor || entry.destination == anchor) &&
                            (string.IsNullOrEmpty(humanId) || entry.actor.Human.Id != humanId))
                            return false;
                if (!locked && string.IsNullOrEmpty(humanId))
                    designations.Remove(anchor);
                else
                    designations[anchor] = (humanId, locked);
                Item.Owner.Stock.Manager?.Changed(Item);
                return true;
            }
            return false;
        }

        internal (string humanId, bool locked) Designation(Transform anchor)
            => anchor && designations.TryGetValue(anchor, out var value) ? value : default;

        protected virtual bool Permitted(Transform anchor, PlanarActor actor)
        {
            var seat = Designation(anchor);
            return !seat.locked || !actor.IsPlayer && !string.IsNullOrEmpty(seat.humanId) && seat.humanId == actor.Human.Id;
        }

        internal bool HasFixedSeat(PlanarActor actor, WorkingType work)
        {
            if (designations.Count == 0 || actor.IsPlayer)
                return false;
            foreach (var slot in Item.Footprint.Slots)
            {
                var seat = Designation(slot.anchor);
                if (slot.state == work && seat.locked && seat.humanId == actor.Human.Id)
                    return true;
            }
            return false;
        }

        internal bool HasCrew(Transform anchor)
        {
            foreach (var entry in assignments)
                if (entry.anchor == anchor && !entry.actor.IsPlayer)
                    return true;
            return false;
        }

        internal Transform GetAnchor(PlanarActor actor) => Find(actor)?.anchor;

        internal Transform WorkTarget(PlanarActor actor)
        {
            var entry = Find(actor);
            return entry?.destination ?? entry?.anchor;
        }

        protected virtual bool AllowsPlayerWork(WorkingType type) => Item.Definition.PlayerInteractable;

        internal virtual bool OffersPlayerWork(PlanarActor player, WorkingType type)
        {
            return Available(type) > 0 && CanStart(player, type);
        }

        internal bool PlayerChoices(PlanarActor player, List<WorkingType> choices = null)
        {
            choices?.Clear();
            var requirements = Item.Definition.WorkingRequirements;
            for (int i = 0; i < requirements.Count; i++)
            {
                var type = requirements[i].Type;
                if (!OffersPlayerWork(player, type))
                    continue;
                if (choices == null)
                    return true;
                choices.Add(type);
            }
            return choices != null && choices.Count > 0;
        }

        internal virtual bool CanStart(PlanarActor actor, WorkingType type)
        {
            if (actor.IsPlayer && !AllowsPlayerWork(type))
                return false;
            if (designations.Count == 0)
                return true;
            bool designated = false;
            bool fixedSeat = HasFixedSeat(actor, type);
            foreach (var slot in Item.Footprint.Slots)
            {
                if (slot.state != type)
                    continue;
                designated = true;
                if (Permitted(slot.anchor, actor) && (!fixedSeat || Designation(slot.anchor).locked) &&
                    (!Occupied(slot.anchor) || GetAnchor(actor) == slot.anchor))
                    return true;
            }
            return !designated;
        }

        protected bool Occupied(Transform point)
        {
            foreach (var entry in assignments)
                if (entry.anchor == point || entry.destination == point)
                    return true;
            return false;
        }

        protected bool Redirect(PlanarActor actor, Transform destination)
        {
            var entry = Find(actor);
            if (entry == null || destination && (Occupied(destination) || !Permitted(destination, actor)))
                return false;
            entry.destination = destination;
            entry.active = false;
            UpdateState();
            return true;
        }

        protected virtual void OnReleased(PlanarActor actor, WorkingType type, Transform anchor) { }

        protected void ResetProgress(WorkingType type, Transform anchor) => progress.Remove((type, anchor));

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

        internal virtual void Capture(FurnitureRecord record)
        {
            foreach (var slot in Item.Footprint.Slots)
                if (slot.anchor && designations.TryGetValue(slot.anchor, out var seat))
                    record.seats.Add(new SeatRecord
                    {
                        type = slot.state, point = LocalSlot(slot.anchor), humanId = seat.humanId, locked = seat.locked
                    });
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
            if (string.IsNullOrEmpty(work.actorId) && work.state is not (WorkingType.Fishing or WorkingType.Cooking))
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

        internal virtual void Restore(FurnitureRecord record, Dictionary<string, PlanarActor> actors)
        {
            if (record.seats != null)
                foreach (var seat in record.seats)
                    foreach (var slot in Item.Footprint.Slots)
                        if (slot.anchor && seat.type == slot.state && (seat.point - LocalSlot(slot.anchor)).sqrMagnitude < 1e-6f)
                            Designate(slot.anchor, seat.humanId, seat.locked);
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
                if (!actors.TryGetValue(work.actorId, out var actor) || Available(work.state) == 0 || !Permitted(anchor, actor) ||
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
            for (int i = assignments.Count - 1; i >= 0; i--)
            {
                var entry = assignments[i];
                // Validate legacy workers before retiring obsolete player interactions.
                if (entry.actor.IsPlayer && !AllowsPlayerWork(entry.work))
                {
                    Remove(i);
                    continue;
                }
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

        // Production rules belong to the facility. Repairs and transfers retain their own completion rules.
        protected virtual bool CanInterrupt(PlanarActor actor, WorkingType work) => true;

        protected virtual void OnDestroyed() { }

        protected virtual float WorkRate(PlanarActor actor, WorkingType work) => 1f;

        protected virtual bool AdvanceProduction(PlanarActor actor, WorkingType work, Transform anchor,
            float elapsed, float deltaTime) => false;

        internal bool AllowsInterruption(PlanarActor actor)
        {
            var entry = Find(actor);
            return entry == null || entry.unitCompleted || entry.work == WorkingType.None ||
                entry.work == WorkingType.Repair || entry.work == WorkingType.Transport ||
                CanInterrupt(actor, entry.work);
        }

        internal bool ConsumeCompletion(PlanarActor actor)
        {
            var entry = Find(actor);
            if (entry == null || !entry.unitCompleted)
                return false;
            entry.unitCompleted = false;
            return true;
        }

        internal void TickWork(PlanarActor actor, float deltaTime)
        {
            if (closed || GameTime.IsPaused(PauseTarget.Furniture) || deltaTime <= 0)
                return;

            var entry = Find(actor);
            if (entry == null || !entry.active || entry.unitCompleted)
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

            if (entry.living != LivingType.None || entry.work == WorkingType.Transport)
                return;

            // Shared work advances once per game frame, independent of participant count.
            var key = ProgressKey(entry);
            if (progress.TryGetValue(key, out var value) && value.frame == Time.frameCount)
                return;
            float elapsed = value.seconds + deltaTime * WorkRate(actor, entry.work);
            progress[key] = (elapsed, Time.frameCount);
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
            else if (AdvanceProduction(actor, entry.work, entry.anchor, elapsed, deltaTime))
            {
                // Keep the frame stamp so another worker cannot advance the next unit this frame.
                progress[key] = (0, Time.frameCount);
                foreach (var participant in assignments)
                    if (!participant.actor.IsPlayer && (participant.active || participant == entry) && ProgressKey(participant) == key)
                        participant.unitCompleted = true;
                RefreshDemand();
            }
        }

        private bool AtWorkPosition(Assignment entry)
        {
            var actor = entry.actor;
            var target = entry.destination ?? entry.anchor;
            return Item.isActiveAndEnabled && Item.InRange(actor) &&
                (!target || Vector3.Distance(target.position, actor.transform.position) <= PositionTolerance &&
                Vector3.Dot(target.forward, actor.Facing) >= FacingThreshold);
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
            if (!CanAssign(actor) || Available(state) == 0 || !CanStart(actor, state))
                return false;

            bool designated = false;
            bool fixedSeat = HasFixedSeat(actor, state);
            float nearest = float.PositiveInfinity;
            foreach (var slot in Item.Footprint.Slots)
            {
                if (slot.state != state)
                    continue;

                designated = true;
                if (!slot.anchor || excluded != null && excluded.Contains(slot.anchor) || Occupied(slot.anchor) ||
                    !Permitted(slot.anchor, actor) || fixedSeat && !Designation(slot.anchor).locked)
                    continue;

                if (preferredSlot.HasValue && (LocalSlot(slot.anchor) - preferredSlot.Value).sqrMagnitude < 1e-6f)
                {
                    anchor = slot.anchor;
                    break;
                }

                if (!actor.IsPlayer && Designation(slot.anchor).humanId == actor.Human.Id)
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
            var removed = assignments[index];
            var actor = removed.actor;
            OnReleased(actor, removed.work, removed.anchor);
            if (actor && actor.Assignment == this)
            {
                actor.Assignment = null;
            }
            assignments.RemoveAt(index);
        }

        internal virtual void Close()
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
