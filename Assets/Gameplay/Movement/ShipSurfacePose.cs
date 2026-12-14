using UnityEngine;

namespace GreatVoyage.Movement
{
    internal static class ShipSurfacePose
    {
        public static void Apply(ref Vector3 position, ref Quaternion rotation, Vector3 forward,
            float waterLevel, Vector3 normal, float deckHeight, float response, float deltaTime)
        {
            float blend = 1 - Mathf.Exp(-response * deltaTime);
            position.y = Mathf.Lerp(position.y, waterLevel + deckHeight, blend);
            rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, normal), normal);
        }
    }
}
