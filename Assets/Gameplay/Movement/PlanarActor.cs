using UnityEngine;

namespace GreatVoyage.Movement
{
    // Position is the feet position. Terrain supplies height; there is no falling state.
    public sealed class PlanarActor : MonoBehaviour
    {
        [SerializeField] private LayerMask terrainMask;
        [SerializeField] private float speed = 3;
        [SerializeField] private float radius = .25f;
        [SerializeField] private float height = 1.6f;
        [SerializeField] private float maxStep = .25f;
        [SerializeField] private float maxSlope = 45;
        public const int EquipmentLayer = 29;
        public const int EquipmentMask = 1 << EquipmentLayer;
        public float BodyRadius => radius;
        public float BodyHeight => height;
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public bool IsMoving { get; private set; }
        public LayerMask TerrainMask { set => terrainMask = value; }
        private Vector3 Up => transform.parent ? transform.parent.up : Vector3.up;
        public void Teleport(Vector3 position, Vector3 forward)
        {
            transform.position=position;
            Facing=Vector3.ProjectOnPlane(forward,Up).normalized;
            IsMoving=false;
        }
        public bool TryGetArrival(Vector3 requested,out Vector3 grounded)
        {
            if(!Ground(requested,out grounded)) return false;
            return !Physics.CheckCapsule(grounded+Up*(radius+.03f),grounded+Up*(height-radius),
                radius*.95f,terrainMask.value | EquipmentMask,QueryTriggerInteraction.Ignore);
        }

        public void Move(Vector3 direction, float deltaTime)
        {
            direction.y = 0;
            IsMoving = false;
            if (direction.sqrMagnitude < .001f || deltaTime <= 0) return;
            direction.Normalize();
            direction = Vector3.ProjectOnPlane(direction, Up).normalized;
            Facing = direction;
            float remaining = speed * deltaTime;
            // Substeps prevent low frame rates from stepping over gaps.
            while (remaining > 0)
            {
                float distance = Mathf.Min(remaining, radius * .5f);
                if (!MoveWithSlide(direction * distance)) break;
                remaining -= distance;
            }
        }

        private bool MoveWithSlide(Vector3 remaining)
        {
            const float skin = .005f;
            Vector3 origin = transform.position;
            Vector3 previousNormal = Vector3.zero;
            // Bounded sweeps handle a wall and a corner without unbounded contact iteration.
            for (int contact = 0; contact < 3 && remaining.sqrMagnitude > .00000001f; contact++)
            {
                Vector3 start = transform.position;
                float length = remaining.magnitude;
                bool blocked = Sweep(start, remaining, length + skin, out RaycastHit hit);
                float travel = blocked ? Mathf.Clamp(hit.distance - skin, 0, length) : length;
                Vector3 attempted = remaining * (travel / length);
                if (travel > .00001f)
                {
                    if (!Ground(start + attempted, out Vector3 grounded)) break;
                    Vector3 groundedMove = grounded - start;
                    // Ground following can add height: validate the actual 3D path too.
                    if (groundedMove.sqrMagnitude > .00000001f &&
                        Sweep(start, groundedMove, groundedMove.magnitude, out _)) break;
                    transform.position = grounded;
                }
                if (!blocked) break;
                remaining -= attempted;
                // Use the carrier's up axis; a tilted wall must not push the actor upward.
                Vector3 normal = Vector3.ProjectOnPlane(hit.normal, Up);
                if (normal.sqrMagnitude < .0001f) break;
                normal.Normalize();
                float inward = Vector3.Dot(remaining, normal);
                if (inward >= -.000001f) break;
                remaining -= normal * inward; // Preserve tangential speed; do not normalize.
                if (previousNormal.sqrMagnitude > 0 && Vector3.Dot(remaining, previousNormal) < -.000001f)
                    break; // A second wall must not redirect movement back through the first.
                previousNormal = normal;
            }
            bool moved = (transform.position - origin).sqrMagnitude > .00000001f;
            IsMoving |= moved;
            return moved;
        }

        private bool Sweep(Vector3 feet, Vector3 displacement, float distance, out RaycastHit hit)
        {
            Vector3 bottom = feet + Up * (radius + maxStep + .02f);
            Vector3 top = feet + Up * (height - radius);
            bool terrainHit = Physics.CapsuleCast(bottom, top, radius, displacement.normalized,
                out hit, distance, terrainMask, QueryTriggerInteraction.Ignore);
            // Terrain permits steps. Occupied volumes block from the feet upwards.
            Vector3 equipmentBottom = feet + Up * radius;
            bool equipmentHit = Physics.CapsuleCast(equipmentBottom, top, radius,
                displacement.normalized, out var obstacle, distance, EquipmentMask,
                QueryTriggerInteraction.Ignore);
            if (equipmentHit && (!terrainHit || obstacle.distance < hit.distance))
            {
                hit = obstacle;
                return true;
            }
            return terrainHit;
        }

        private bool Ground(Vector3 point, out Vector3 grounded)
        {
            grounded = point;
            if (!Support(point, out RaycastHit center)) return false;
            // The actor's footprint must remain on connected walkable support.
            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = i == 0 ? Vector3.right : i == 1 ? Vector3.left :
                    i == 2 ? Vector3.forward : Vector3.back;
                offset = Vector3.ProjectOnPlane(offset, Up).normalized;
                if (!Support(point + offset * radius, out _)) return false;
            }
            grounded = center.point;
            return true;
        }

        private bool Support(Vector3 point, out RaycastHit hit)
        {
            point += Up * (maxStep + .02f);
            return Physics.Raycast(point, -Up, out hit, maxStep * 2 + .04f,
                terrainMask, QueryTriggerInteraction.Ignore) &&
                Vector3.Angle(hit.normal, Up) <= maxSlope;
        }
    }
}


