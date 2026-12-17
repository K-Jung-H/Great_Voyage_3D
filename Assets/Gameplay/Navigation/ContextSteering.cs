using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Navigation
{
    internal static class ContextSteering
    {
        internal static Vector3 Select(PlanarActor actor, Vector3 target, Vector3 previous, bool inspectAll, out int restricted)
        {
            restricted = 0;
            var up = actor.CurrentSpace.transform.up;
            var selected = Vector3.zero;
            float best = 0;
            float reach = actor.BodyRadius * .5f;
            // Try the best unobstructed heading first. Use its measured score to prune candidates.
            int first = -1;
            float expected = 0;
            for (int i = 0; i < 8; i++)
            {
                var input = PlanarActor.InputDirection(i);
                var projected = Vector3.ProjectOnPlane(input, up).normalized;
                float progress = Vector3.Dot(projected, target);
                float score = progress + .06f * Vector3.Dot(input, previous);
                if (progress > .001f && score > expected)
                {
                    expected = score;
                    first = i;
                }
            }

            if (first < 0)
                return Vector3.zero;

            var firstInput = PlanarActor.InputDirection(first);
            var firstMotion = actor.Probe(firstInput, reach) / reach;
            float firstProgress = Vector3.Dot(firstMotion, target);
            float threshold = firstProgress > .001f ? firstProgress + .06f * Vector3.Dot(firstInput, previous) : 0;
            for (int i = 0; i < 8; i++)
            {
                var input = PlanarActor.InputDirection(i);
                var motion = firstMotion;
                if (i != first)
                {
                    // At most two tangent projections precede the final sweep. The sum of
                    // squared changes across both projections and the target bounds lost progress.
                    var projected = Vector3.ProjectOnPlane(input, up).normalized;
                    float upper = 1f - (1f - Vector3.Dot(projected, target)) / PlanarActor.SweepLimit;
                    if (!inspectAll && upper + .06f * Vector3.Dot(input, previous) + .001f < threshold)
                        continue;

                    motion = actor.Probe(input, reach) / reach;
                }

                if (motion.sqrMagnitude < .98f)
                    restricted |= 1 << i;

                float progress = Vector3.Dot(motion, target);
                if (progress <= .001f)
                    continue;

                float score = progress + .06f * Vector3.Dot(input, previous);
                if (score > best)
                {
                    best = score;
                    selected = input;
                }
            }

            return selected;
        }
    }
}
