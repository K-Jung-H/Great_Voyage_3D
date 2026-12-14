using GreatVoyage.Ships;
using UnityEngine;

namespace GreatVoyage.Zones
{
    // Explicit local trigger volume avoids requiring a new physics controller on the player.
    public sealed class ZonePortal : MonoBehaviour
    {
        public enum Activation
        {
            Interact,
            Trigger
        }

        // Destination is resolved within the owning ship during initialization.
        [SerializeField] private string portalId;
        [SerializeField] private ShipSpaceType destinationSpace;
        [SerializeField] private string destinationPortalId;
        [SerializeField] private Vector3 arrivalLocalPosition;
        [SerializeField] private Vector3 arrivalLocalForward = Vector3.forward;
        public string PortalId => portalId;
        public ShipSpaceType DestinationSpace => destinationSpace;
        public string DestinationPortalId => destinationPortalId;
        public Vector3 ArrivalLocalPosition => arrivalLocalPosition;
        public Vector3 ArrivalLocalForward => arrivalLocalForward;
        public Vector3 ArrivalWorldPosition => transform.TransformPoint(arrivalLocalPosition);
        [SerializeField] private Activation activation;
        [SerializeField] private Bounds triggerBounds = new(Vector3.zero, new Vector3(2, 2, 2));
        [SerializeField] private float lockSeconds = .35f;
        private ZoneSceneLoader loader;
        private SimulationZone zone;
        private bool mustExit;
        private ZonePortal target;
        private SimulationZone destinationZone;
        public void Connect(ZonePortal destination)
        {
            target = destination;
            destinationZone = destination.GetComponentInParent<SimulationZone>();
        }

        public void Bind(ZoneSceneLoader owner, SimulationZone source)
        {
            loader = owner;
            zone = source;
            mustExit = false;
        }

        public void Unbind(ZoneSceneLoader owner)
        {
            if (loader != owner)
                return;
            loader = null;
            mustExit = false;
        }

        private void Update()
        {
            if (GameTime.IsPaused || !loader || !loader.Ready)
                return;
            bool inside = triggerBounds.Contains(transform.InverseTransformPoint(loader.Player.position));
            if (!inside)
            {
                mustExit = false;
                return;
            }

            if (loader.CurrentZoneId != zone.Id)
                return;
            if (loader.PlayerInput.TransitionLocked)
            {
                mustExit = true;
                return;
            }

            if (mustExit)
                return;
            if (activation == Activation.Interact && !loader.PlayerInput.InteractPressed)
                return;
            if (!target)
                return;
            var destination = destinationZone;
            if (loader.TryTransition(destination.Id, destination.transform.InverseTransformPoint(target.ArrivalWorldPosition), destination.transform.InverseTransformDirection(target.transform.TransformDirection(target.ArrivalLocalForward)), lockSeconds))
                mustExit = true;
        }
    }
}
