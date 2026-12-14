using UnityEngine;

namespace GreatVoyage.Movement
{
    // Explicit command values; gameplay input or AI may supply them later.
    [DisallowMultipleComponent]
    public sealed class ShipMotionCommand : MonoBehaviour
    {
        [SerializeField] private float forwardSpeed;
        [SerializeField] private float turnRate;
        public float ForwardSpeed => isActiveAndEnabled ? forwardSpeed : 0;
        public float TurnRate => isActiveAndEnabled ? turnRate : 0;

        public void Set(float speed, float degreesPerSecond)
        {
            forwardSpeed = speed;
            turnRate = degreesPerSecond;
        }
    }
}
