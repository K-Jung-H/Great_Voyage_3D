using System;
using GreatVoyage.Movement;
using GreatVoyage.Ships;
using UnityEngine;

namespace GreatVoyage.Zones
{
    // Connects the local player and visibility to independently owned ship spaces.
    [DefaultExecutionOrder(-50)]
    public sealed class ZoneSceneLoader : MonoBehaviour
    {
        public enum LoadState { Disabled, Loading, Ready, Failed }

        [SerializeField] private ShipInstance ship;
        [SerializeField] private Transform player;
        [SerializeField] private PlayerCameraMovement playerInput;
        [SerializeField] private string initialZoneId;
        private SimulationZone current;
        private ZonePortal[] currentPortals = Array.Empty<ZonePortal>();
        private bool inputCaptured, inputWasEnabled, attached;

        public string CurrentZoneId { get; private set; }
        public bool Ready => State == LoadState.Ready && ship && ship.Ready && player && playerInput;
        public LoadState State { get; private set; }
        public string LastError { get; private set; }
        public ShipDefinition Definition => ship ? ship.Definition : null;
        public Transform Carrier => ship ? ship.Carrier : null;
        public Transform Player => player;
        public PlayerCameraMovement PlayerInput => playerInput;
        public SimulationZone CurrentZone => current;
        public event Action<SimulationZone> CurrentZoneChanged;
        public event Action EnvironmentReleased;

        private void Awake()
        {
            if (ship && (Application.isEditor || Debug.isDebugBuild))
            {
                gameObject.AddComponent<GreatVoyage.Navigation.RoutePreview>().Bind(this, ship);
            }
        }

        private void OnEnable()
        {
            State = LoadState.Loading;
            LastError = null;
            if (!ship)
            {
                Fail("Player space connection requires a ship.");
                return;
            }
            ship.Prepared += Attach;
            ship.Releasing += Detach;
            CaptureInput();
            if (ship.Ready)
                Attach();
        }

        private void Attach()
        {
            if (!isActiveAndEnabled || attached)
                return;
            try
            {
                if (!player || !playerInput || playerInput.transform != player)
                    throw new InvalidOperationException("Player space connection requires matching player and input references.");
                if (!player.TryGetComponent<PlanarActor>(out var actor))
                    throw new InvalidOperationException("Player requires a PlanarActor.");
                var items = ship.Grid.Catalog.Items;
                actor.EnsureInventory(items, items.PlayerSlots);
                var initial = ResolveInitialZone();
                attached = true;
                foreach (var zone in ship.Zones)
                    foreach (var portal in zone.GetComponentsInChildren<ZonePortal>(true))
                        portal.Bind(this, zone);
                SetCurrent(initial);
                LastError = null;
                State = LoadState.Ready;
            }
            catch (Exception exception)
            {
                Fail(exception.Message);
            }
            finally
            {
                RestoreInput();
            }
        }

        private SimulationZone ResolveInitialZone()
        {
            if (!string.IsNullOrEmpty(CurrentZoneId))
            {
                if (ship.TryGetZone(CurrentZoneId, out var previous) && previous.Contains(player.position))
                    return previous;
                foreach (var zone in ship.Zones)
                    if (zone.Contains(player.position))
                        return zone;
            }
            if (string.IsNullOrEmpty(initialZoneId) || !ship.TryGetZone(initialZoneId, out var initial))
                throw new InvalidOperationException("Initial Zone ID is not loaded.");
            if (!initial.Contains(player.position))
                throw new InvalidOperationException("Player is outside the initial Zone.");
            return initial;
        }

        public bool TryGetPortal(ShipSpaceType type, string id, out ZonePortal portal)
        {
            portal = null;
            return ship && ship.TryGetPortal(type, id, out portal);
        }

        public bool TryTransition(string zoneId, Vector3 localArrival, Vector3 localForward, float lockSeconds)
        {
            if (!Ready || playerInput.TransitionLocked || !ship.TryGetZone(zoneId, out var destination))
                return false;
            var actor = player.GetComponent<PlanarActor>();
            if (!ship.TryMoveActor(actor, destination, localArrival, localForward))
                return false;
            playerInput.LockForTransition(Mathf.Max(.05f, lockSeconds));
            SetCurrent(destination);
            return true;
        }

        private void Update()
        {
            if (!ship)
            {
                if (State != LoadState.Failed)
                    Fail("Player space connection lost its ship.");
                return;
            }

            if (State == LoadState.Loading && ship.State == ShipInstance.LoadState.Failed)
                Fail(ship.LastError);
            if (attached && (!player || !playerInput))
                Fail("Player connection was lost; ship spaces remain loaded.");
        }

        private void LateUpdate()
        {
            if (!Ready || (current && current.Contains(player.position)))
                return;
            foreach (var zone in ship.Zones)
                if (zone && zone.Contains(player.position))
                {
                    SetCurrent(zone);
                    break;
                }
        }

        internal bool AtPortal()
        {
            foreach (var portal in currentPortals)
            {
                if (portal && portal.isActiveAndEnabled && portal.Contains(player.position))
                    return true;
            }
            return false;
        }

        private void SetCurrent(SimulationZone zone)
        {
            var actor = player.GetComponent<PlanarActor>();
            if (actor.CurrentSpace != zone)
                actor.BindSpace(zone);
            current = zone;
            currentPortals = zone.GetComponentsInChildren<ZonePortal>(true);
            CurrentZoneId = zone.Id;
            foreach (var item in ship.Zones)
                item.SetVisible(item == zone);
            CurrentZoneChanged?.Invoke(zone);
        }

        private void CaptureInput()
        {
            if (!playerInput || inputCaptured)
                return;
            inputWasEnabled = playerInput.enabled;
            inputCaptured = true;
            playerInput.enabled = false;
        }

        private void RestoreInput()
        {
            if (!inputCaptured)
                return;
            if (playerInput)
                playerInput.enabled = inputWasEnabled;
            inputCaptured = false;
        }

        private void Detach()
        {
            bool notify = attached;
            attached = false;
            current = null;
            currentPortals = Array.Empty<ZonePortal>();
            State = isActiveAndEnabled ? LoadState.Loading : LoadState.Disabled;
            RestoreInput();
            if (ship)
                foreach (var zone in ship.Zones)
                {
                    if (!zone)
                        continue;
                    foreach (var portal in zone.GetComponentsInChildren<ZonePortal>(true))
                        portal.Unbind(this);
                    zone.SetVisible(false);
                }
            if (notify)
                EnvironmentReleased?.Invoke();
        }

        private void Fail(string error)
        {
            Detach();
            LastError = error;
            State = LoadState.Failed;
            Debug.LogError(error, this);
        }

        public void Retry()
        {
            if (Application.isPlaying && isActiveAndEnabled && State == LoadState.Failed && ship && ship.Ready)
                Attach();
        }

        private void OnDisable()
        {
            if (ship)
            {
                ship.Prepared -= Attach;
                ship.Releasing -= Detach;
            }
            Detach();
        }
    }
}
