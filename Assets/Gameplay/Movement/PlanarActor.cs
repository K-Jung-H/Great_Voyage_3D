using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Movement
{
    // Position is the feet position. Terrain supplies height; there is no falling state.
    [DefaultExecutionOrder(-55)]
    public sealed class PlanarActor : MonoBehaviour
    {
        [SerializeField]
        private ActorMovementProfile movementProfile;
        [SerializeField]
        private float speed = 3;
        internal ActorMovementProfile Profile => movementProfile;
        internal float Speed => speed;

        public float BodyRadius => movementProfile.BodyRadius;
        public float BodyHeight => movementProfile.BodyHeight;
        public float MaxStep => movementProfile.MaxStep;
        public float MaxSlope => movementProfile.MaxSlope;
        public int TerrainLayers => movementProfile.TerrainLayers;
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public bool IsMoving { get; private set; }
        public People.Human Human { get; internal set; }
        internal event System.Action<PlanarActor> Disabled;
        public Items.Inventory Inventory => Human?.Inventory;
        public Grid.FurnitureStateMachine Assignment { get; internal set; }
        public WorkingType AssignedWork => Assignment?.GetWork(this) ?? WorkingType.None;
        public WorkingType Work => Assignment != null && Assignment.IsWorking(this) ? AssignedWork : WorkingType.None;
        public LivingType Living => Assignment?.GetLiving(this) ?? LivingType.None;
        public ActorStateType CurrentState => Work != WorkingType.None ? ActorStateType.Working :
            Living != LivingType.None ? ActorStateType.Living :
            IsMoving ? ActorStateType.Move : ActorStateType.Idle;
        public bool MovementReady => isActiveAndEnabled && movementProfile && movementProfile.Validate(out _);

        public void ConfigureMovement(ActorMovementProfile profile)
        {
            if (!profile) throw new System.ArgumentNullException(nameof(profile));
            if (!profile.Validate(out var error)) throw new System.ArgumentException(error);
            movementProfile = profile;
            ConfigureBody();
        }
        internal bool MovementPaused => GameTime.IsPaused(IsPlayer ? PauseTarget.PlayerMovement : PauseTarget.Crew) ||
            (!IsPlayer && space && !space.ShipSimulationActive);
        internal bool IsPlayer { get; private set; }
        internal bool HasIntent { get; set; }
        internal int RemainingTransfers { get; set; }
        internal int RemainingCorners { get; set; }
        internal bool Resolving { get; set; }
        internal float PushMultiplier { get; set; } = 1f;
        internal int ContactId { get; set; }

        internal const int SweepLimit = 3;
        internal const int ActorLayer = 28;
        internal CapsuleCollider Body { get; private set; }


        private void ConfigureBody()
        {
            IsPlayer = TryGetComponent<PlayerCameraMovement>(out _);
            if (!Body)
            {
                var child = new GameObject("Actor Body") { layer = ActorLayer };
                child.transform.SetParent(transform, false);
                Body = child.AddComponent<CapsuleCollider>();
            }

            Body.radius = BodyRadius;
            Body.height = BodyHeight;
            Body.center = Vector3.up * (BodyHeight * .5f);
        }

        private void OnEnable()
        {
            if (space)
                space.Actors.Add(this);
        }

        private void OnDisable()
        {
            Assignment?.Release(this);
            Disabled?.Invoke(this);
            if (space)
                space.Actors.Remove(this);
        }

        private float radius => BodyRadius;
        private float height => BodyHeight;
        private float maxStep => MaxStep;
        private float maxSlope => MaxSlope;
        private int terrainMask => TerrainLayers;
        private void Start()
        {
            if (!movementProfile || !movementProfile.Validate(out _))
                Debug.LogError("Actor requires a valid movement profile.", this);
        }

        private readonly ActorSurfaceQueries queries = new();
        private SimulationZone space;
        private Vector3 localPosition;
        private Vector3 localFacing;
        private bool hasSpaceBinding;
        public SimulationZone CurrentSpace => space;
        public Vector3 SpacePosition => localPosition;
        private Vector3 Up => space ? space.transform.up : Vector3.up;
        public void BindSpace(SimulationZone destination)
        {
            if (!destination)
                throw new System.ArgumentNullException(nameof(destination));
            if (!Body)
                ConfigureBody();
            if (space)
                space.Actors.Remove(this);
            space = destination;
            if (isActiveAndEnabled)
                space.Actors.Add(this);
            Body.transform.rotation = space.transform.rotation;
            hasSpaceBinding = true;
            CapturePose();
        }

        internal Vector3 SpaceFacing => localFacing;

        // Preserve local coordinates exactly when a staged restore rolls back.
        internal void RestorePose(SimulationZone zone, Vector3 point, Vector3 forward,
            bool intent = false, bool moving = false)
        {
            if (space != zone)
                BindSpace(zone);
            localPosition = point;
            localFacing = forward;
            transform.position = space.transform.TransformPoint(point);
            Facing = space.transform.TransformDirection(forward);
            HasIntent = intent;
            IsMoving = moving;
        }

        private void CapturePose()
        {
            if (!space)
                return;
            localPosition = space.transform.InverseTransformPoint(transform.position);
            localFacing = space.transform.InverseTransformDirection(Facing);
        }

        private void Update()
        {
            if (!space)
                return;
            Body.transform.rotation = space.transform.rotation;
            transform.position = space.transform.TransformPoint(localPosition);
            Facing = space.transform.TransformDirection(localFacing);
        }

        internal void Face(Vector3 forward)
        {
            Facing = Vector3.ProjectOnPlane(forward, Up).normalized;
            CapturePose();
        }

        public void Teleport(Vector3 position, Vector3 forward)
        {
            transform.position = position;
            HasIntent = false;
            IsMoving = false;
            Face(forward);
        }

        public bool TryGetArrival(Vector3 requested, out Vector3 grounded)
        {
            return TryGetArrival(requested, space, out grounded);
        }

        public bool TryGetArrival(Vector3 requested, SimulationZone destination, out Vector3 grounded)
            => CheckArrival(requested, destination, out grounded, false);

        internal bool TryRestoreGround(Vector3 point, out Vector3 grounded)
            => CheckArrival(point, space, out grounded, true);

        private bool CheckArrival(Vector3 requested, SimulationZone destination, out Vector3 grounded, bool restoring)
        {
            grounded = requested;
            if (!MovementReady) return false;
            Vector3 up = destination ? destination.transform.up : Vector3.up;
            // Older saves sampled world axes, which could be diagonal to the deck.
            if (!Ground(requested, destination, up, out grounded) &&
                !(restoring && Ground(requested, destination, up, out grounded, true)))
                return false;
            return !queries.CheckCapsule(grounded + up * (radius + .03f), grounded + up * (height - radius), radius * .95f, terrainMask | ActorMovementProfile.EquipmentMask, destination);
        }

        internal static Vector3 InputDirection(int sector)
        {
            int x = sector == 0 || sector == 4 ? 0 : sector < 4 ? 1 : -1;
            int z = sector == 2 || sector == 6 ? 0 : sector < 2 || sector > 6 ? 1 : -1;
            return new Vector3(x, 0, z).normalized;
        }

        public void Move(Vector3 direction, float deltaTime)
        {
            HasIntent = false;
            direction.y = 0;
            IsMoving = false;
            if (!MovementReady || (hasSpaceBinding && !space) || MovementPaused || direction.sqrMagnitude < .001f || deltaTime <= 0)
                return;
            direction.Normalize();
            direction = Vector3.ProjectOnPlane(direction, Up).normalized;
            HasIntent = true;
            Facing = direction;
            CapturePose();
            float remaining = speed * deltaTime;
            // Substeps prevent low frame rates from stepping over gaps.
            while (remaining > 0)
            {
                float distance = Mathf.Min(remaining, radius * .5f);
                var next = ActorContacts.Step(this, direction * distance, Profile.ContactLimit);
                if ((next - transform.position).sqrMagnitude <= .00000001f)
                    break;

                transform.position = next;
                CapturePose();
                IsMoving = true;
                remaining -= distance;
            }

        }

        internal void ApplyCorrection(Vector3 position)
        {
            transform.position = position;
            CapturePose();
        }

        // Probe the same contacts as Move without publishing a pose or changing Facing.
        internal Vector3 Probe(Vector3 input, float distance)
        {
            var direction = Vector3.ProjectOnPlane(input, Up).normalized;
            return ResolveSlide(transform.position, direction * distance) - transform.position;
        }

        internal Vector3 ResolveSlide(Vector3 position, Vector3 remaining)
        {
            const float skin = .005f;
            Vector3 previousNormal = Vector3.zero;
            // Bounded sweeps handle a wall and a corner without unbounded contact iteration.
            for (int contact = 0; contact < SweepLimit && remaining.sqrMagnitude > .00000001f; contact++)
            {
                Vector3 start = position;
                float length = remaining.magnitude;
                bool blocked = Sweep(start, remaining, length + skin, out RaycastHit hit);
                float travel = blocked ? Mathf.Clamp(hit.distance - skin, 0, length) : length;
                Vector3 attempted = remaining * (travel / length);
                if (travel > .00001f)
                {
                    if (!Ground(start + attempted, space, Up, out Vector3 grounded))
                        break;
                    Vector3 groundedMove = grounded - start;
                    // Ground following can add height: validate the actual 3D path too.
                    if (groundedMove.sqrMagnitude > .00000001f && Sweep(start, groundedMove, groundedMove.magnitude, out _))
                        break;
                    position = grounded;
                }

                if (!blocked)
                    break;
                remaining -= attempted;
                // Use the carrier's up axis; a tilted wall must not push the actor upward.
                Vector3 normal = Vector3.ProjectOnPlane(hit.normal, Up);
                if (normal.sqrMagnitude < .0001f)
                    break;
                normal.Normalize();
                float inward = Vector3.Dot(remaining, normal);
                if (inward >= -.000001f)
                    break;
                remaining -= normal * inward; // Preserve tangential speed; do not normalize.
                if (previousNormal.sqrMagnitude > 0 && Vector3.Dot(remaining, previousNormal) < -.000001f)
                    break; // A second wall must not redirect movement back through the first.
                previousNormal = normal;
            }

            return position;
        }

        private bool Sweep(Vector3 feet, Vector3 displacement, float distance, out RaycastHit hit)
        {
            Vector3 bottom = feet + Up * (radius + maxStep + .02f);
            Vector3 top = feet + Up * (height - radius);
            bool terrainHit = queries.CapsuleCast(bottom, top, radius, displacement.normalized, distance, terrainMask, space, out hit);
            // Terrain permits steps. Occupied volumes block from the feet upwards.
            Vector3 equipmentBottom = feet + Up * radius;
            bool equipmentHit = queries.CapsuleCast(equipmentBottom, top, radius, displacement.normalized, distance, ActorMovementProfile.EquipmentMask, space, out var obstacle);
            if (equipmentHit && (!terrainHit || obstacle.distance < hit.distance))
            {
                hit = obstacle;
                return true;
            }

            return terrainHit;
        }

        private bool Ground(Vector3 point, SimulationZone destination, Vector3 up, out Vector3 grounded, bool diagonal = false)
        {
            grounded = point;
            if (destination && !destination.Contains(point))
                return false;
            if (!Support(point, destination, up, out RaycastHit center))
                return false;
            // Keep the support samples fixed relative to the deck as the ship turns.
            var right = destination ? destination.transform.right : Vector3.right;
            var forward = destination ? destination.transform.forward : Vector3.forward;
            if (diagonal)
            {
                var side = (right + forward).normalized;
                forward = (forward - right).normalized;
                right = side;
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = i == 0 ? right : i == 1 ? -right : i == 2 ? forward : -forward;
                if (!Support(point + offset * radius, destination, up, out _))
                    return false;
            }

            grounded = center.point;
            return true;
        }

        private bool Support(Vector3 point, SimulationZone destination, Vector3 up, out RaycastHit hit)
        {
            point += up * (maxStep + .02f);
            return queries.Raycast(point, -up, maxStep * 2 + .04f, terrainMask, destination, out hit) && Vector3.Angle(hit.normal, up) <= maxSlope;
        }
    }
}
