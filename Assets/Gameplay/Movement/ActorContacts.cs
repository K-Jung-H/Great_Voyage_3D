using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Movement
{
    internal static class ActorContacts
    {
        private const float Epsilon = .0001f;

        private static float Share(PlanarActor source, PlanarActor target)
        {
            // Share is the fraction of normal displacement assigned to the target.
            float high = source.Profile.MovingWeight;
            float low = source.Profile.IdleWeight;
            float strong = high / (high + low);
            float weak = low / (high + low);
            if (target.IsPlayer)
                return !target.HasIntent && source.HasIntent ? weak : 0;
            if (source.IsPlayer)
                return !source.HasIntent && target.HasIntent ? strong : 1;

            int order = target.HasIntent.CompareTo(source.HasIntent);
            if (source.HasIntent && target.HasIntent)
            {
                order = source.RemainingTransfers.CompareTo(target.RemainingTransfers);
                if (order == 0)
                    order = source.RemainingCorners.CompareTo(target.RemainingCorners);
            }

            float a = (order < 0 ? high : low) * source.PushMultiplier;
            float b = (order > 0 ? high : low) * target.PushMultiplier;
            return a / (a + b);
        }

        // SpacePosition is updated immediately after every step, including chained pushes.
        private static bool WithinReach(PlanarActor a, PlanarActor b, float travel)
        {
            var offset = b.SpacePosition - a.SpacePosition;
            float reach = a.BodyRadius + b.BodyRadius + travel + Epsilon;
            return offset.x * offset.x + offset.z * offset.z <= reach * reach;
        }

        private static bool SameHeight(PlanarActor a, PlanarActor b)
        {
            float dy = b.SpacePosition.y - a.SpacePosition.y;
            return dy < a.BodyHeight && dy > -b.BodyHeight;
        }

        // Only the first contact splits voluntary motion. A chain transmits at most
        // the remaining normal displacement and reports the actual room back upstream.
        internal static Vector3 Step(PlanarActor actor, Vector3 displacement, int depth, bool pushed = false)
        {
            var start = actor.transform.position;
            var next = actor.ResolveSlide(start, displacement);
            var zone = actor.CurrentSpace;
            if (!zone || zone.Actors.Count < 2)
                return next;

            var up = zone.transform.up;
            float travel = displacement.magnitude;
            float budget = travel;
            actor.Resolving = true;
            try
            {
                foreach (var other in zone.Actors)
                {
                    if (other == actor || other.Resolving || !WithinReach(actor, other, travel) || !SameHeight(actor, other))
                        continue;

                    var offset = Vector3.ProjectOnPlane(other.transform.position - start, up);
                    float radius = actor.BodyRadius + other.BodyRadius;
                    var delta = Vector3.ProjectOnPlane(next - start, up);
                    if ((offset - delta).sqrMagnitude >= radius * radius || Vector3.Dot(offset, delta) <= 0)
                        continue;

                    float distance = offset.magnitude;
                    var normal = offset / distance;
                    float excess = Vector3.Dot(delta, normal) - Mathf.Max(0, distance - radius);
                    if (excess <= Epsilon)
                        continue;

                    float received = 0;
                    if (depth > 0 && budget > Epsilon && !(pushed && other.IsPlayer))
                    {
                        float request = Mathf.Min(budget, excess * (pushed ? 1 : Share(actor, other)));
                        received = Shift(other, normal, request, depth - 1);
                        budget -= received;
                    }

                    float blocked = excess - received;
                    delta -= normal * blocked;
                    if (!pushed && !actor.IsPlayer && blocked > Epsilon)
                    {
                        var right = Vector3.Cross(up, normal);
                        delta += right * blocked;
                        delta = Vector3.ClampMagnitude(delta, displacement.magnitude);
                    }

                    next = actor.ResolveSlide(start, delta);
                }
            }
            finally
            {
                actor.Resolving = false;
            }

            return next;
        }

        private static float Shift(PlanarActor actor, Vector3 normal, float amount, int depth)
        {
            if (actor.MovementPaused || (actor.IsPlayer && actor.HasIntent) || amount <= Epsilon)
                return 0;

            var before = actor.transform.position;
            var next = Step(actor, normal * amount, depth, true);
            float progress = Mathf.Clamp(Vector3.Dot(next - before, normal), 0, amount);
            if (progress > Epsilon)
                actor.ApplyCorrection(next);
            return progress;
        }

        // Teleports and spawns can start inside another body, without a movement request.
        internal static void Separate(SimulationZone zone)
        {
            var actors = zone.Actors;
            var up = zone.transform.up;
            int limit = actors[0].Profile.ContactLimit;
            for (int pass = 0; pass < limit; pass++)
            {
                bool changed = false;
                for (int i = 0; i < actors.Count; i++)
                {
                    for (int j = i + 1; j < actors.Count; j++)
                    {
                        if (WithinReach(actors[i], actors[j], 0))
                            changed |= Split(actors[i], actors[j], up);
                    }
                }

                if (!changed)
                    break;
            }
        }

        private static bool Split(PlanarActor a, PlanarActor b, Vector3 up)
        {
            if (!SameHeight(a, b))
                return false;

            // Keep the player's displacement capped even if the crew member is pinned.
            if (a.IsPlayer)
                (a, b) = (b, a);

            var offset = Vector3.ProjectOnPlane(b.transform.position - a.transform.position, up);
            float radius = a.BodyRadius + b.BodyRadius;
            if (offset.sqrMagnitude >= radius * radius)
                return false;

            float gap = radius - offset.magnitude;
            if (gap <= Epsilon)
                return false;

            var normal = offset.sqrMagnitude > Epsilon * Epsilon ? offset.normalized : Escape(a, b, up);
            float amount = Mathf.Min(gap, Mathf.Min(a.BodyRadius, b.BodyRadius));
            float movedB = Shift(b, normal, amount * Share(a, b), 0);
            float movedA = Shift(a, -normal, amount - movedB, 0);
            float remainder = amount - movedA - movedB;
            if (!b.IsPlayer && remainder > Epsilon)
                movedB += Shift(b, normal, remainder, 0);
            return movedA + movedB > Epsilon;
        }

        private static Vector3 Escape(PlanarActor a, PlanarActor b, Vector3 up)
        {
            var first = a.ContactId < b.ContactId ? a : b;
            var preferred = first == a ? a.Facing : -b.Facing;
            float best = -1;
            var result = preferred;
            for (int i = 0; i < 8; i++)
            {
                var direction = Quaternion.AngleAxis(i * 45, up) * preferred;
                float free = 0;
                if (!a.IsPlayer)
                    free += Vector3.Dot(a.ResolveSlide(a.transform.position, -direction * a.BodyRadius) - a.transform.position, -direction);
                if (!b.IsPlayer)
                    free += Vector3.Dot(b.ResolveSlide(b.transform.position, direction * b.BodyRadius) - b.transform.position, direction);
                if (free > best + Epsilon)
                {
                    result = direction;
                    best = free;
                }
            }

            return result;
        }
    }
}
