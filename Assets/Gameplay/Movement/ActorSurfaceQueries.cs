using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Movement
{
    // Reuses query buffers; a saturated buffer falls back to a complete query.
    internal sealed class ActorSurfaceQueries
    {
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly Collider[] overlaps = new Collider[32];

        private static bool BelongsTo(Collider collider, SimulationZone space)
        {
            return collider && collider.GetComponentInParent<SimulationZone>() == space;
        }

        private static bool Closest(RaycastHit[] results, int count, SimulationZone space, out RaycastHit hit)
        {
            hit = default;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (results[i].distance >= distance || !BelongsTo(results[i].collider, space))
                    continue;
                hit = results[i];
                distance = hit.distance;
            }
            return distance < float.PositiveInfinity;
        }

        public bool Raycast(Vector3 origin, Vector3 direction, float distance, int mask,
            SimulationZone space, out RaycastHit hit)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, hits, distance, mask, QueryTriggerInteraction.Ignore);
            if (count < hits.Length)
                return Closest(hits, count, space, out hit);
            var all = Physics.RaycastAll(origin, direction, distance, mask, QueryTriggerInteraction.Ignore);
            return Closest(all, all.Length, space, out hit);
        }

        public bool CapsuleCast(Vector3 bottom, Vector3 top, float radius, Vector3 direction,
            float distance, int mask, SimulationZone space, out RaycastHit hit)
        {
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, direction, hits,
                distance, mask, QueryTriggerInteraction.Ignore);
            if (count < hits.Length)
                return Closest(hits, count, space, out hit);
            var all = Physics.CapsuleCastAll(bottom, top, radius, direction, distance, mask, QueryTriggerInteraction.Ignore);
            return Closest(all, all.Length, space, out hit);
        }

        public bool CheckCapsule(Vector3 bottom, Vector3 top, float radius, int mask, SimulationZone space)
        {
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, overlaps, mask, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length)
            {
                var all = Physics.OverlapCapsule(bottom, top, radius, mask, QueryTriggerInteraction.Ignore);
                foreach (var collider in all)
                    if (BelongsTo(collider, space))
                        return true;
                return false;
            }
            for (int i = 0; i < count; i++)
                if (BelongsTo(overlaps[i], space))
                    return true;
            return false;
        }
    }
}