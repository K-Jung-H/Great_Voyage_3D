using UnityEngine;

namespace GreatVoyage.Movement
{
    // Planar integration is independent of wave sampling and Transform ownership.
    internal sealed class ShipPlanarMotion
    {
        public float Heading { get; private set; }
        public Vector3 Forward => Quaternion.Euler(0, Heading, 0) * Vector3.forward;

        public void Reset(float heading)
        {
            Heading = heading;
        }

        public Vector3 Advance(Vector3 position, float forwardSpeed, float turnRate, float deltaTime)
        {
            if (deltaTime <= 0)
                return position;
            Heading += turnRate * deltaTime;
            return position + Forward * (forwardSpeed * deltaTime);
        }
    }
}
