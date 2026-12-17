using GreatVoyage.Ships;
using UnityEngine;

namespace GreatVoyage.Zones
{
    // Explicit local trigger volume avoids requiring a new physics controller on the player.
    public sealed class ZonePortal : MonoBehaviour
    {
        // Destination is resolved within the owning ship during initialization.
        [SerializeField] private string portalId;
        [SerializeField] private ShipSpaceType destinationSpace;
        [SerializeField] private string destinationPortalId;
        [SerializeField] private Vector3 arrivalLocalForward = Vector3.forward;
        public string PortalId => portalId;
        public ShipSpaceType DestinationSpace => destinationSpace;
        public string DestinationPortalId => destinationPortalId;
        public Vector3 ArrivalLocalForward => arrivalLocalForward;
        [SerializeField] private Bounds triggerBounds = new(Vector3.zero, new Vector3(2, 2, 2));
        [SerializeField] private float lockSeconds = .35f;
        private ZoneSceneLoader loader;
        private SimulationZone zone;
        private ZonePortal target;
        private SimulationZone destinationZone;

        public Bounds TriggerBounds => triggerBounds;
        public Vector3 TriggerCenter => transform.TransformPoint(triggerBounds.center);

        public bool Contains(Vector3 worldPosition)
        {
            return triggerBounds.Contains(transform.InverseTransformPoint(worldPosition));
        }

        public void Connect(ZonePortal destination)
        {
            target = destination;
            destinationZone = destination.GetComponentInParent<SimulationZone>();
        }

        public void Bind(ZoneSceneLoader owner, SimulationZone source)
        {
            loader = owner;
            zone = source;
        }

        public void Unbind(ZoneSceneLoader owner)
        {
            if (loader != owner)
                return;
            loader = null;
        }

        private void Update()
        {
            if (!loader || !loader.Ready || loader.CurrentZone != zone || !target || !destinationZone)
                return;
            if (!loader.PlayerInput.InteractPressed || !Contains(loader.Player.position))
                return;

            var destination = destinationZone.transform;
            var arrival = destination.InverseTransformPoint(target.TriggerCenter);
            var forward = destination.InverseTransformDirection(target.transform.TransformDirection(target.ArrivalLocalForward));
            loader.TryTransition(destinationZone.Id, arrival, forward, lockSeconds);
        }
    }
}
