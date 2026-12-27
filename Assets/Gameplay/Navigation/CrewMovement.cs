using System.Collections.Generic;
using GreatVoyage.Movement;
using GreatVoyage.Ships;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Navigation
{
    internal sealed class CrewMovement
    {
        private const float ArrivalRadius = .1f;
        private readonly ShipInstance ship;
        private readonly PlanarActor actor;
        private readonly Dictionary<LocalNavigation, int> dependencies = new();
        private readonly List<Connection> inactiveLinks = new();
        private int segment;
        private int corner;
        private float bestDistance;
        private float stalled;
        private int retries;
        private Vector3 retreatPoint;
        private bool retreating;

        internal CrewMovement(ShipInstance ship, PlanarActor actor)
        {
            this.ship = ship;
            this.actor = actor;
        }

        internal PlanarActor Actor => actor;
        internal SimulationZone Zone => actor.CurrentSpace;
        internal Vector3 Position => actor.SpacePosition;
        internal Route Path { get; private set; }
        internal SimulationZone Destination { get; private set; }
        internal Vector3 Goal { get; private set; }
        internal bool Active { get; private set; }
        internal bool Arrived => Path != null && segment >= Path.Segments.Count;
        internal bool Running => Active && Path != null;

        internal float RemainingDistance()
        {
            if (Path == null)
                return float.PositiveInfinity;

            float length = 0;
            for (int i = segment; i < Path.Segments.Count; i++)
            {
                var step = Path.Segments[i];
                if (step.IsTransition)
                    continue;
                if (i != segment)
                {
                    length += (float)step.Walk.Length;
                    continue;
                }
                var points = step.Walk.Corners;
                var from = Position;
                for (int j = corner; j < points.Count; j++)
                {
                    length += Vector3.Distance(from, points[j]);
                    from = points[j];
                }
            }
            return length;
        }

        internal void ClearGoal()
        {
            Stop("Idle");
            Path = null;
            Destination = null;
            dependencies.Clear();
            inactiveLinks.Clear();
            actor.RemainingTransfers = 0;
            actor.RemainingCorners = 0;
            pendingTransfer = null;
            moveTime = 0;
        }
        internal string State { get; private set; } = "Idle";
        internal Vector3 TargetDirection { get; private set; }
        internal Vector3 Input { get; private set; }
        internal Vector3 Travel { get; private set; }
        internal bool InspectDirections { get; set; }
        internal int Restricted { get; private set; }

        internal void MoveTo(SimulationZone zone, Vector3 point)
        {
            retries = 0;
            Destination = zone;
            Goal = point;
            Recalculate();
        }

        internal void Recalculate()
        {
            inactiveLinks.Clear();
            var result = ship.PlanRoute(Zone, Position, Destination, Goal, out var path, dependencies);
            Path = path;
            actor.RemainingTransfers = 0;
            actor.RemainingCorners = 0;
            if (path != null)
            {
                foreach (var step in path.Segments)
                {
                    if (step.IsTransition)
                        actor.RemainingTransfers++;
                    else
                        actor.RemainingCorners += Mathf.Max(0, step.Walk.Corners.Count - 2);
                }
            }
            segment = 0;
            BeginWalk();
            if (result == RouteStatus.InvalidRequest)
            {
                Stop("Invalid request");
                return;
            }

            if (Path == null)
            {
                WaitForChange(result.ToString());
                return;
            }

            ResetInput();
            State = Active ? "Moving" : "Ready";
        }

        internal void Resume()
        {
            if (!Destination || Running || Arrived)
                return;

            Active = true;
            if (Path == null || !Path.IsCurrent)
            {
                Recalculate();
                return;
            }

            State = "Moving";
            stalled = 0;
        }

        private void WaitForChange(string reason)
        {
            // Portal availability can change without rebuilding the navigation mesh.
            inactiveLinks.Clear();
            foreach (var link in ship.Connections)
                if (link != null && !link.IsCurrent)
                    inactiveLinks.Add(link);
            Path = null;
            actor.RemainingTransfers = 0;
            actor.RemainingCorners = 0;
            ResetInput();
            State = Active ? "Waiting / " + reason : reason;
        }

        private bool CanRetry()
        {
            foreach (var link in inactiveLinks)
                if (link.IsCurrent)
                    return true;

            foreach (var entry in dependencies)
            {
                var space = entry.Key;
                if (space.Ready && !space.Dirty && space.Version != entry.Value)
                    return true;
            }

            return false;
        }

        internal void Stop(string state = "Stopped")
        {
            Active = false;
            State = state;
            ResetInput();
        }

        private void ResetInput()
        {
            actor.PushMultiplier = 1;
            retreating = false;
            Input = TargetDirection = Travel = Vector3.zero;
            Restricted = 0;
            actor.Move(Vector3.zero, 0);
        }

        private void BeginWalk()
        {
            corner = 0;
            bestDistance = float.PositiveInfinity;
            stalled = 0;
        }

        private Connection pendingTransfer;
        private float moveTime;

        internal void Prepare(float deltaTime)
        {
            actor.PushMultiplier = 1;
            actor.HasIntent = false;
            pendingTransfer = null;
            moveTime = 0;
            if (!Active || GameTime.IsPaused(PauseTarget.Crew) || deltaTime <= 0)
                return;

            if (Path == null)
            {
                if (CanRetry())
                    Recalculate();
                return;
            }

            if (!Path.IsCurrent)
            {
                Recalculate();
                return;
            }

            while (segment < Path.Segments.Count)
            {
                var step = Path.Segments[segment];
                if (step.IsTransition)
                {
                    pendingTransfer = step.Transition;
                    return;
                }

                var walk = step.Walk;
                if (walk.Zone != Zone)
                {
                    Stop("Wrong space");
                    return;
                }

                while (corner < walk.Corners.Count)
                {
                    var offset = walk.Corners[corner] - Position;
                    offset.y = 0;
                    // Avoid forcing two actors through the exact same intermediate point.
                    float clearance = actor.BodyRadius * 2;
                    if (offset.sqrMagnitude > ArrivalRadius * ArrivalRadius &&
                        !(offset.sqrMagnitude <= clearance * clearance && walk.CanPassCorner(Position, corner)))
                    {
                        Advance(Zone.transform.TransformVector(offset), deltaTime);
                        return;
                    }

                    if (corner > 0 && corner < walk.Corners.Count - 1)
                        actor.RemainingCorners--;
                    retreating = false;
                    corner++;
                    bestDistance = float.PositiveInfinity;
                    stalled = 0;
                }

                segment++;
            }

            Stop("Arrived");
        }

        private void Advance(Vector3 offset, float deltaTime)
        {
            float distance = offset.magnitude;
            if (distance < bestDistance - .015f)
            {
                bestDistance = distance;
                stalled = 0;
                retreating = false;
            }
            else
            {
                stalled += deltaTime;
            }

            // Keep one timing offset throughout a retry, independent of frame rate.
            int seed = actor.ContactId * 17 + retries * 13;
            float phase = stalled - (seed % 11 - 5) * .04f;
            var direction = offset.normalized;
            State = "Moving";
            if (phase >= 6)
            {
                retries++;
                Recalculate();
                return;
            }

            if (phase >= 4)
            {
                if (!retreating)
                {
                    var walk = Path.Segments[segment].Walk;
                    retreatPoint = corner > 0 ? walk.Corners[corner - 1] :
                        Position - Zone.transform.InverseTransformDirection(direction) * 1.5f;
                    retreating = true;
                }

                var back = retreatPoint - Position;
                back.y = 0;
                distance = back.magnitude;
                if (distance <= ArrivalRadius)
                {
                    retries++;
                    Recalculate();
                    return;
                }

                direction = Zone.transform.TransformDirection(back.normalized);
                State = "Backing up";
            }
            else if (phase >= 3)
            {
                direction = Vector3.Cross(Zone.transform.up, direction);
                if ((seed & 1) != 0)
                    direction = -direction;
                State = "Sidestep";
            }
            else if (phase >= 1)
            {
                actor.PushMultiplier = phase >= 2 ? 2f : 1.5f;
                State = phase >= 2 ? "Push x2" : "Push x1.5";
            }

            TargetDirection = direction;
            Input = ContextSteering.Select(actor, direction, Input, InspectDirections, out int restricted);
            Restricted = restricted;
            if (Input == Vector3.zero)
            {
                actor.PushMultiplier = 1;
                Travel = Vector3.zero;
                actor.Move(Vector3.zero, 0);
                return;
            }

            actor.HasIntent = true;
            moveTime = Mathf.Min(deltaTime, distance / actor.Speed);
        }

        internal void Commit()
        {
            if (pendingTransfer != null)
            {
                Transfer(pendingTransfer);
                return;
            }

            if (moveTime <= 0)
                return;

            var before = actor.transform.position;
            actor.Move(Input, moveTime);
            Travel = actor.transform.position - before;
        }

        private void Transfer(Connection link)
        {
            if (link.From != Zone || !link.ContainsExit(Position) ||
                !ship.TryMoveActor(actor, link.To, link.Arrival, link.Forward))
            {
                WaitForChange("Transfer blocked");
                return;
            }

            actor.RemainingTransfers--;
            segment++;
            BeginWalk();
            ResetInput();
        }
    }
}
