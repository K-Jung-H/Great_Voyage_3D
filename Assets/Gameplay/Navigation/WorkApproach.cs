using GreatVoyage.Grid;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Navigation
{
    // Final approach in the destination space. The caller owns routing, cancellation and retries.
    internal sealed class WorkApproach
    {
        private readonly PlanarActor actor;
        private readonly FurnitureStateMachine machine;
        private readonly bool designated;
        private Vector3 previousInput;
        private float bestDistance = float.PositiveInfinity;

        internal Transform Anchor { get; }
        internal FurniturePlacement Item => machine.Item;
        internal float StalledSeconds { get; private set; }
        internal bool Working => machine.IsWorking(actor);

        internal void Reset()
        {
            previousInput = Vector3.zero;
            bestDistance = float.PositiveInfinity;
            StalledSeconds = 0;
        }

        internal WorkApproach(PlanarActor actor, FurnitureStateMachine machine, Transform anchor)
        {
            this.actor = actor;
            this.machine = machine;
            Anchor = anchor;
            designated = anchor;
        }

        private bool Valid => actor && actor.MovementReady && actor.Assignment == machine &&
            Item && Item.isActiveAndEnabled && actor.CurrentSpace == Item.Zone && (!designated || Anchor);

        internal void Advance(float deltaTime)
        {
            if (deltaTime <= 0 || !Valid || !designated || Working)
                return;

            var offset = Anchor.position - actor.transform.position;
            float distance = offset.magnitude;
            if (distance <= FurnitureStateMachine.PositionTolerance)
                return;

            if (distance < bestDistance - .01f)
            {
                bestDistance = distance;
                StalledSeconds = 0;
            }
            else
            {
                StalledSeconds += deltaTime;
            }

            var direction = Vector3.ProjectOnPlane(offset, Item.Zone.transform.up);
            previousInput = ContextSteering.Select(actor, direction.normalized, previousInput, false, out _);
            float travel = Mathf.Min(direction.magnitude, actor.BodyRadius * .5f);
            actor.Move(previousInput, Mathf.Min(deltaTime, travel / actor.Speed));
        }

        // Evaluate after contact displacement, including on the initial assignment frame.
        internal bool TryContinue()
        {
            if (!Valid)
                return false;

            if (designated)
            {
                if (Vector3.Distance(actor.transform.position, Anchor.position) > FurnitureStateMachine.PositionTolerance)
                    return !Working;

                actor.Face(Anchor.forward);
            }

            return Working ? Item.InRange(actor) : machine.TryBegin(actor);
        }

        internal void Release()
        {
            machine.Release(actor);
        }
    }
}
