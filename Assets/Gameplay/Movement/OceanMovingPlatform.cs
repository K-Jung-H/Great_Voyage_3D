using GreatVoyage.Ocean;
using UnityEngine;

namespace GreatVoyage.Movement
{
    // Applies commanded travel and sampled DWT pose through one Transform writer.
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(WaterInteractor))]
    public sealed class OceanMovingPlatform : MonoBehaviour
    {
        [SerializeField] private DwtWaveField waveField;
        [SerializeField] private float deckHeight = .65f;
        [SerializeField] private float response = 4;
        [SerializeField] private ShipMotionCommand command;
        private WaterInteractor interactor;
        private readonly ShipPlanarMotion motion = new();
        private Object physicsSyncOwner;

        internal float Heading => motion.Heading;

        internal void RestoreHeading(float heading)
        {
            motion.Reset(heading);
        }

        public int PhysicsSyncCount { get; private set; }
        public bool ValidateConfiguration(out string error)
        {
            var contact = GetComponent<WaterInteractor>();
            error = !waveField ? "Moving ship requires a Wave Field." :
                !contact || contact.WaveField != waveField ? "Ship motion and water interaction must share one Wave Field." :
                !command ? "Moving ship requires a motion command." : null;
            return error == null;
        }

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
        public void ConfigureWaveField(DwtWaveField field)
        {
            waveField = field;
            GetComponent<WaterInteractor>().SetWaveField(field);
        }
        private void OnEnable()
        {
            interactor = GetComponent<WaterInteractor>();
            interactor.SampleWakeAttitude = true;
            motion.Reset(transform.eulerAngles.y);
        }
        private void OnDisable()
        {
            if (interactor) interactor.SampleWakeAttitude = false;
        }
        private void Update()
        {
            float dt = GameTime.DeltaTime;
            var field = waveField;
            if (dt <= 0 || !ValidateConfiguration(out _)) return;
            Vector3 position = motion.Advance(transform.position,
                command ? command.ForwardSpeed : 0, command ? command.TurnRate : 0, dt);
            Vector3 forward = motion.Forward;
            Quaternion rotation = Quaternion.Euler(0, motion.Heading, 0);
            if (field.TryGetSurfacePose(interactor, out float level, out Vector3 normal))
                ShipSurfacePose.Apply(ref position, ref rotation, forward, level, normal, deckHeight, response, dt);
            transform.SetPositionAndRotation(position,
                Quaternion.Slerp(transform.rotation, rotation, 1 - Mathf.Exp(-response * dt)));
            // Child colliders must be up to date before the actor's support/capsule queries.
            if (!physicsSyncOwner)
            {
                Physics.SyncTransforms();
                PhysicsSyncCount++;
            }
        }
    }
}
