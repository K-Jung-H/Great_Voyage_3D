using UnityEngine;
using GreatVoyage.Zones;
namespace GreatVoyage.Grid
{
    public sealed class FurniturePlacement : MonoBehaviour
    {
        [SerializeField] private string instanceId;
        public string InstanceId => instanceId;
        public string TypeId => Definition ? Definition.TypeId : null;
        public ShipCellGrid Owner => grid;
        internal void EnsureIdentity() { if (string.IsNullOrWhiteSpace(instanceId)) instanceId = System.Guid.NewGuid().ToString("N"); }
        internal void RestoreIdentity(string id) { instanceId = id; }
        [field: SerializeField] public FurnitureDefinition Definition { get; private set; }
        [field: SerializeField] public Vector3Int Anchor { get; private set; }
        [field: SerializeField, Range(0, 3)] public int Turns { get; private set; }
        public SimulationZone Zone { get; private set; }
        internal Vector3Int[] Cells = System.Array.Empty<Vector3Int>();
        private ShipCellGrid grid;
        internal void SetState(ShipCellGrid owner, FurnitureDefinition definition, Vector3Int anchor,
            int turns, SimulationZone zone, Vector3Int[] cells)
        {
            EnsureIdentity();
            grid = owner; Definition = definition; Anchor = anchor;
            Turns = turns; Zone = zone; Cells = cells;
        }
        private void OnDestroy() { if (grid) grid.RemoveFurniture(this); }
    }
}

