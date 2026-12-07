using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Ships
{
    [DisallowMultipleComponent, RequireComponent(typeof(SimulationZone))]
    public sealed class ShipSpaceDefinition : MonoBehaviour
    {
        [SerializeField] private ShipSpaceType spaceType;
        public ShipSpaceType SpaceType => spaceType;
        public SimulationZone Zone => GetComponent<SimulationZone>();
        public ZonePortal[] Portals => GetComponentsInChildren<ZonePortal>(true);
    }
}
