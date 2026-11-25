using GreatVoyage.Ocean;
using UnityEngine;

namespace GreatVoyage.Movement
{
    // Development platform: prescribed travel, sampled DWT heave/attitude, no ship gameplay rules.
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(WaterInteractor))]
    public sealed class OceanMovingPlatform : MonoBehaviour
    {
        [SerializeField] private DwtWaterInteractions water;
        [SerializeField] private float travelSpeed = .8f;
        [SerializeField] private float turnSpeed = 4;
        [SerializeField] private float deckHeight = .65f;
        [SerializeField] private float response = 4;
        private WaterInteractor interactor;
        private float heading;
        private Object physicsSyncOwner;
        public int PhysicsSyncCount { get; private set; }
        public bool TryOwnPhysicsSync(Object owner)
        {
            if (!owner || (physicsSyncOwner && physicsSyncOwner != owner)) return false;
            physicsSyncOwner = owner;
            return true;
        }
        public void ReleasePhysicsSync(Object owner)
        {
            if (physicsSyncOwner == owner) physicsSyncOwner = null;
        }
        public void Configure(DwtWaterInteractions surface) { water = surface; }
        private void OnEnable()
        {
            interactor = GetComponent<WaterInteractor>();
            interactor.SampleWakeAttitude = true;
            heading = transform.eulerAngles.y;
        }
        private void OnDisable()
        {
            if (interactor) interactor.SampleWakeAttitude = false;
        }
        private void Update()
        {
            float dt = Time.deltaTime;
            if (!water || dt <= 0) return;
            heading += turnSpeed * dt;
            Vector3 forward = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            Vector3 position = transform.position + forward * (travelSpeed * dt);
            Quaternion rotation = Quaternion.Euler(0, heading, 0);
            if (water.TryGetSurfacePose(interactor, out float level, out Vector3 normal))
            {
                float blend = 1 - Mathf.Exp(-response * dt);
                position.y = Mathf.Lerp(position.y, level + deckHeight, blend);
                rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, normal), normal);
            }
            transform.SetPositionAndRotation(position,
                Quaternion.Slerp(transform.rotation, rotation, 1 - Mathf.Exp(-response * dt)));
            Transform window = water.transform;
            window.position = new Vector3(Mathf.Round(position.x / 4) * 4,
                window.position.y, Mathf.Round(position.z / 4) * 4);
            // Child colliders must be up to date before the actor's support/capsule queries.
            if (!physicsSyncOwner)
            {
                Physics.SyncTransforms();
                PhysicsSyncCount++;
            }
        }
    }
}
