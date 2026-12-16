using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.Serialization;

namespace GreatVoyage.Grid
{
    public sealed class FurniturePlacement : MonoBehaviour
    {
        [SerializeField] private string instanceId;
        [FormerlySerializedAs("<Definition>k__BackingField"), SerializeField]
        private FurnitureDefinition definition;
        [FormerlySerializedAs("<Anchor>k__BackingField"), SerializeField]
        private Vector3Int anchor;
        [FormerlySerializedAs("<Turns>k__BackingField"), SerializeField, Range(0, 3)]
        private int turns;
        private FurnitureState.Entry entry;
        private FurnitureDefinition boundDefinition;
        public string InstanceId => entry?.InstanceId ?? instanceId;
        public FurnitureDefinition Definition => entry != null ? boundDefinition : definition;
        public string TypeId => entry?.TypeId ?? (definition ? definition.TypeId : null);
        public Vector3Int Anchor => entry?.Anchor ?? anchor;
        public int Turns => entry?.Turns ?? turns;
        public ShipCellGrid Owner { get; private set; }
        public SimulationZone Zone { get; private set; }

        internal void Bind(ShipCellGrid owner, FurnitureState.Entry state,
            FurnitureDefinition type, SimulationZone zone)
        {
            entry = state;
            boundDefinition = type;
            Owner = owner;
            Zone = zone;
        }

        internal void Unbind()
        {
            entry = null;
            boundDefinition = null;
            Owner = null;
            Zone = null;
        }

        private void OnDestroy()
        {
            if (Owner)
            {
                Owner.NotifyFurnitureDestroyed(InstanceId, this);
            }
        }
    }
}
