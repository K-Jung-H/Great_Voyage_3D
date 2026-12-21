using UnityEngine;
using UnityEngine.InputSystem;

namespace GreatVoyage.Movement
{
    [RequireComponent(typeof(PlanarActor))]
    public sealed class PlayerCameraMovement : MonoBehaviour
    {
        [SerializeField] private InputActionAsset input;
        [SerializeField] private Camera view;
        public Camera ViewCamera => view;
        internal bool ChoosingWork { get; set; }
        internal bool InventoryOpen { get; set; }
        internal bool MoveRequested { get; private set; }
        [SerializeField] private float distance = 12;
        [SerializeField] private float pitch = 45;
        [SerializeField] private float sensitivity = .2f;
        [SerializeField, Min(0)] private float verticalSensitivity = .15f;
        [SerializeField, Min(.01f)] private float minimumHorizontalDistance = 2;
        [SerializeField, Min(0)] private float minimumHeightAbovePlayer = .1f;
        [SerializeField, Range(0,89)] private float minimumPitch = 5;
        [SerializeField, Range(0,89)] private float maximumPitch = 80;
        [SerializeField, Min(.1f)] private float inertiaDamping = 7;
        [SerializeField, Min(1)] private float snapStartSpeed = 25;
        [SerializeField, Min(.01f)] private float snapSmoothTime = .22f;
        [SerializeField, Min(1)] private float maxAngularSpeed = 360;
        private InputActionAsset ownedInput;
        private InputAction move;
        private InputAction interact;
        private float inputLock;
        public bool TransitionInProgress => inputLock > 0;
        public bool TransitionLocked => TransitionInProgress || GameTime.IsPaused(PauseTarget.Interaction);
        public bool InteractPressed => !TransitionLocked && interact != null && interact.WasPressedThisFrame();
        public void LockForTransition(float seconds)
        {
            inputLock = Mathf.Max(inputLock, seconds);
            rotating = dragging = snapping = false;
            angularVelocity = 0;
            yaw = Mathf.Repeat(Mathf.Round(yaw / 45) * 45, 360);
        }
        private PlanarActor actor;
        private float yaw = 45;
        private int cameraSector;
        private bool rotating;
        private bool dragging;
        private bool snapping;
        private float angularVelocity;
        private float snapTarget;
        public void Configure(InputActionAsset actions, Camera camera) { input = actions; view = camera; }

        private void OnEnable()
        {
            actor = GetComponent<PlanarActor>();
            if (!input || !view) { enabled = false; return; }
            ownedInput = Instantiate(input);
            move = ownedInput.FindAction("Player/Move", true);
            move.Enable();
            interact = ownedInput.FindAction("Player/Interact", true);
            interact.Enable();
            rotating = dragging = snapping = false;
            angularVelocity = 0;
            UpdateMapping();
        }
        private void OnDisable()
        {
            move?.Disable();
            interact?.Disable();
            if (ownedInput)
                Destroy(ownedInput);

            ownedInput = null;
            move = null;
            interact = null;
        }
        private void Update()
        {
            MoveRequested = false;
            if (InventoryOpen)
                return;
            if (move == null) return;
            if(inputLock > 0)
            {
                inputLock = Mathf.Max(0, inputLock - GameTime.DeltaFor(PauseTarget.PlayerMovement));
                actor.Move(Vector3.zero, GameTime.DeltaFor(PauseTarget.PlayerMovement));
                if(inputLock == 0) UpdateMapping();
                return;
            }
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0) return;
            bool rotate = Mouse.current != null && Mouse.current.rightButton.isPressed;
            if (rotate)
            {
                if (!dragging) angularVelocity = 0;
                snapping = false;
                Vector2 dragDelta = Mouse.current.delta.ReadValue();
                pitch += dragDelta.y * verticalSensitivity;
                ClampCameraPitch();
                float delta = dragDelta.x * sensitivity;
                float speed = Mathf.Clamp(delta / dt, -maxAngularSpeed, maxAngularSpeed);
                yaw = Mathf.Repeat(yaw + speed * dt, 360);
                angularVelocity = Mathf.Lerp(angularVelocity, speed, 1 - Mathf.Exp(-20 * dt));
                rotating = true;
            }
            else if (rotating)
            {
                if (!snapping)
                {
                    // Integrate exponential drag exactly so coast distance is frame-rate independent.
                    float decay = Mathf.Exp(-inertiaDamping * dt);
                    yaw = Mathf.Repeat(yaw + angularVelocity * (1 - decay) / inertiaDamping, 360);
                    angularVelocity *= decay;
                    if (Mathf.Abs(angularVelocity) <= snapStartSpeed)
                    {
                        snapTarget = Mathf.Round(yaw / 45) * 45;
                        snapping = true;
                    }
                }
                if (snapping)
                {
                    yaw = Mathf.Repeat(Mathf.SmoothDampAngle(yaw, snapTarget, ref angularVelocity,
                        snapSmoothTime, maxAngularSpeed, dt), 360);
                    if (Mathf.Abs(Mathf.DeltaAngle(yaw, snapTarget)) < .05f && Mathf.Abs(angularVelocity) < .1f)
                    {
                        yaw = Mathf.Repeat(snapTarget, 360);
                        angularVelocity = 0;
                        rotating = snapping = false;
                        UpdateMapping();
                    }
                }
            }
            dragging = rotate;
            if (GameTime.IsPaused(PauseTarget.PlayerMovement))
                return;

            Vector2 raw = move.ReadValue<Vector2>();
            MoveRequested = !ChoosingWork && (Mathf.Abs(raw.x) > .25f || Mathf.Abs(raw.y) > .25f);
            if (MoveRequested && GameTime.Speed != 1)
                GameTime.ResetSpeed();

            if (rotating || ChoosingWork)
                actor.Move(Vector3.zero, GameTime.DeltaFor(PauseTarget.PlayerMovement));
            else
            {
                Vector2 digital = new(Mathf.Abs(raw.x) > .25f ? Mathf.Sign(raw.x) : 0,
                    Mathf.Abs(raw.y) > .25f ? Mathf.Sign(raw.y) : 0);
                Vector3 direction = ResolveDirection(digital, cameraSector);
                // Unity의 deltaTime은 배속 전환 직전 프레임의 값을 유지한다.
                actor.Move(direction, Mathf.Min(GameTime.DeltaFor(PauseTarget.PlayerMovement), Time.unscaledDeltaTime));
            }
        }
        private void UpdateMapping()
        {
            // LateUpdate applies this orbit after input and any space transition.
            cameraSector = Mathf.FloorToInt((Mathf.Repeat(yaw, 360) + 22.5f) / 45) % 8;
        }
        public static Vector3 ResolveDirection(Vector2 input, int sector)
        {
            if (input.sqrMagnitude < .001f) return Vector3.zero;
            int inputSector = Mathf.RoundToInt(Mathf.Atan2(input.x, input.y) * Mathf.Rad2Deg / 45);
            int worldSector = ((inputSector + sector) % 8 + 8) % 8;
            return PlanarActor.InputDirection(worldSector);
        }
        private void LateUpdate()
        {
            if (!view) return;
            float orbitDistance = ClampCameraPitch();
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 focus = transform.position + Vector3.up * .8f;
            view.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * orbitDistance, rotation);
        }
        private float ClampCameraPitch()
        {
            // Keep both a positive XZ radius and a height above the player, even with invalid Inspector values.
            float horizontal = Mathf.Max(.01f, minimumHorizontalDistance);
            float rise = Mathf.Max(0, minimumHeightAbovePlayer - .8f);
            float radius = Mathf.Max(distance, Mathf.Sqrt(horizontal * horizontal + rise * rise) + .01f);
            float ceiling = Mathf.Min(Mathf.Clamp(maximumPitch,0,89),
                Mathf.Acos(Mathf.Clamp01(horizontal / radius)) * Mathf.Rad2Deg);
            float heightFloor = Mathf.Asin(Mathf.Clamp01(rise / radius)) * Mathf.Rad2Deg;
            ceiling = Mathf.Max(ceiling,heightFloor);
            float floor = Mathf.Clamp(Mathf.Max(minimumPitch,heightFloor),heightFloor,ceiling);
            pitch = Mathf.Clamp(pitch,floor,ceiling);
            return radius;
        }
    }
}

