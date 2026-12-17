using UnityEngine;
namespace GreatVoyage.Movement
{
    public sealed class ActorMovementProfile : ScriptableObject
    {
        public const int EquipmentLayer = 29;
        public const int EquipmentMask = 1 << EquipmentLayer;

        [SerializeField] private LayerMask terrainMask = 1 << 30;
        [SerializeField] private float radius = .25f, height = 1.6f, maxStep = .25f, maxSlope = 45;
        [SerializeField, Min(.01f)] private float movingWeight = 4f;
        [SerializeField, Min(.01f)] private float idleWeight = 1f;
        [SerializeField, Range(1, 8)] private int contactLimit = 3;

        internal float MovingWeight => movingWeight;
        internal float IdleWeight => idleWeight;
        internal int ContactLimit => contactLimit;

        public int TerrainLayers => terrainMask.value;
        public float BodyRadius => radius;
        public float BodyHeight => height;
        public float MaxStep => maxStep;
        public float MaxSlope => maxSlope;
        public bool Validate(out string error)
        {
            bool valid = float.IsFinite(radius) && float.IsFinite(height) && float.IsFinite(maxStep) &&
                float.IsFinite(maxSlope) && radius > 0 && height >= radius * 2 && maxStep >= 0 &&
                maxSlope >= 0 && maxSlope < 90 && terrainMask.value != 0 &&
                float.IsFinite(movingWeight + idleWeight) && movingWeight > 0 && idleWeight > 0 &&
                contactLimit >= 1 && contactLimit <= 8;
            error = valid ? null : "Invalid actor movement profile.";
            return valid;
        }
    }
}
