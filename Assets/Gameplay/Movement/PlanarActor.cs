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
                radius*.95f,terrainMask,QueryTriggerInteraction.Ignore);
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
                Vector3 start = transform.position;
                Vector3 next = start + direction * distance;
                if (!Ground(next, out Vector3 grounded)) break;
                next = grounded;
                Vector3 displacement = next - start;
                Vector3 bottom = start + Up * (radius + maxStep + .02f);
                Vector3 top = start + Up * (height - radius);
                if (Physics.CapsuleCast(bottom, top, radius, displacement.normalized,
                    displacement.magnitude, terrainMask, QueryTriggerInteraction.Ignore)) break;
                transform.position = next;
                IsMoving = true;
                remaining -= distance;
            }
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
