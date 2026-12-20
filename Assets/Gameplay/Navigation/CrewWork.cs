using GreatVoyage.Grid;
using GreatVoyage.Movement;
using GreatVoyage.Ships;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Navigation
{
    internal sealed class CrewWork
    {
        private const float Timeout = 10f;
        private readonly ShipInstance ship;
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
        private float retry;
        private bool closing;
        private bool wasWorking;
        internal ActorStateType Requested { get; private set; }
        internal bool Active => machine != null;
        internal bool Working => approach != null && approach.Working;
        internal bool Waiting => approach == null || !closing && !movement.Running && !Working;
        internal float Seconds => Working ? machine.WorkSeconds(Actor) : 0;

        internal CrewWork(ShipInstance ship, CrewMovement movement)
        {
            this.ship = ship;
            this.movement = movement;
        }

        internal bool Request(FurniturePlacement item, ActorStateType state)
        {
            if (!item || !Actor || item.Owner != ship.Grid || !item.Definition.CrewInteractable ||
                item.Machine == null || item.Machine.Required(state) == 0)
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

        internal void Cancel()
        {
            if (!Active)
                return;
            approach?.Release();
            movement.ClearGoal();
            approach = null;
            machine = null;
            instanceId = null;
            zone = null;
            Requested = ActorStateType.None;
            closing = wasWorking = false;
            stalled = retry = 0;
        }

        internal void Prepare(float deltaTime)
        {
            var restored = Actor.Assignment;
            if (restored != null && restored != machine && Request(restored.Item, restored.GetWork(Actor)))
            {
                approach = new WorkApproach(Actor, restored, restored.GetAnchor(Actor));
            }
            if (!Active)
                return;
            if (!ship.Grid.TryGetFurniture(instanceId, out var item) || !item || !item.isActiveAndEnabled ||
                item.Machine != machine || machine.Required(Requested) == 0 || !Actor.MovementReady ||
                approach != null && Actor.Assignment != machine)
            {
                Cancel();
                return;
            }

            if (approach == null)
            {
                if (!machine.TryAssign(Actor, Requested, out var anchor))
                    return;
                approach = new WorkApproach(Actor, machine, anchor);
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
            if (remaining < best - .025f)
            {
                best = remaining;
                stalled = 0;
            }
            else
            {
                stalled += deltaTime;
                if (stalled >= Timeout)
                {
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
            else if (TryFindGoal(out var goal))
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
            if (approach == null || Working)
                return;

            if (closing)
            {
                approach.Advance(deltaTime);
            }
            TryStart();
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

        private bool TryFindGoal(out Vector3 goal)
        {
            var item = approach.Item;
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
                    if (movement.Zone == zone && Vector3.Distance(movement.Position, local) >= shortest)
                        continue;
                    if (ship.PlanRoute(movement.Zone, movement.Position, zone, local, out var route) == RouteStatus.Success &&
                        route.TotalLength < shortest)
                    {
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
