using UnityEngine;
using UnityEngine.InputSystem;

namespace GreatVoyage
{
    [DefaultExecutionOrder(-120), DisallowMultipleComponent]
    public sealed class WorldClock : MonoBehaviour
    {
        [SerializeField] private GameRule gameRule;
        public GameClock Clock { get; private set; }

        private void Awake()
        {
            enabled = false;
            if (!gameRule)
            {
                Debug.LogError("WorldClock requires a GameRule.", this);
                return;
            }
            Clock = gameRule.CreateClock();
            GameTime.ResetSpeed();
            enabled = true;
        }

        public TimeSnapshot CaptureTime() => Clock.Capture();

        public bool TryRestoreTime(TimeSnapshot snapshot, out string error)
        {
            if (Clock == null)
            {
                error = "World clock is not initialized.";
                return false;
            }
            if (!Clock.TryRestore(snapshot, out error))
                return false;

            GameTime.ResetSpeed();
            return true;
        }

        internal void Apply(GameClock candidate)
        {
            Clock.Apply(candidate);
            GameTime.ResetSpeed();
        }

        private System.IDisposable debugPause;

        private void OnDisable() => ReleaseDebugPause();

        private void ReleaseDebugPause()
        {
            debugPause?.Dispose();
            debugPause = null;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (Debug.isDebugBuild && keyboard?.f10Key.wasPressedThisFrame == true)
            {
                if (debugPause != null)
                    ReleaseDebugPause();
                else if (!GameTime.IsPaused(PauseTarget.Gameplay))
                    debugPause = GameTime.Pause(PauseType.Debug);
            }
            else if (keyboard != null && !GameTime.IsPaused(PauseTarget.Interaction))
            {
                bool faster = keyboard.equalsKey.wasPressedThisFrame;
                bool slower = keyboard.minusKey.wasPressedThisFrame;
                if (faster != slower)
                    GameTime.StepSpeed(Clock.Rules, faster ? 1 : -1);
            }
            Clock.Advance(GameTime.DeltaTime);
        }
    }
}
