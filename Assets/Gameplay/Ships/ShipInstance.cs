using System;
using System.Collections;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Movement;
using GreatVoyage.Navigation;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Ships
{
    [RequireComponent(typeof(SpaceNavigation))]
    [DefaultExecutionOrder(-60), DisallowMultipleComponent]
    public sealed class ShipInstance : MonoBehaviour
    {
        public enum LoadState { Disabled, Loading, Ready, Failed }

        [SerializeField] private Transform carrier;
        [SerializeField] private ShipDefinition definition;
        [SerializeField] private ShipCellGrid grid;
        [SerializeField] private ActorMovementProfile movementProfile;
        private readonly ShipSpaceRuntime runtime = new();
        private SpaceNavigation navigation;
        private OceanMovingPlatform movingPlatform;
        private Coroutine initialization;
        private bool ownsSync, quitting, acquired;

        public Transform Carrier => carrier;
        internal ShipCellGrid Grid => grid;
        internal ShipInventory Inventory => grid.Stock;
        internal TransportManager Transport => Inventory.Manager;
        internal CrewGroup Crew { get; } = new();
        public ShipDefinition Definition => definition;
        internal IReadOnlyList<Connection> Connections => runtime.Connections;
        public IReadOnlyList<SimulationZone> Zones => runtime.Zones;
        public LoadState State { get; private set; }
        public bool ShipSimulationActive { get; private set; } = true;

        public void SetShipSimulationActive(bool active)
        {
            ShipSimulationActive = active;
            foreach (var zone in Zones)
                zone.ShipSimulationActive = active;
        }

        public bool Ready => State == LoadState.Ready;
        public string LastError { get; private set; }
        public int PhysicsSyncCount { get; private set; }
        public event Action Prepared;
        public event Action Releasing;

        public Items.InventorySnapshot CaptureInventory() => Items.InventorySnapshot.Capture(this);

        public bool TryRestoreInventory(Items.InventorySnapshot snapshot, out string error)
        {
            if (!Application.isPlaying || !Ready || snapshot == null)
            {
                error = "Inventory restore requires a snapshot and an active ship.";
                return false;
            }
            return grid.TryRestoreInventory(new Items.InventoryRestore(this, snapshot), out error);
        }

        public bool TryGetZone(string id, out SimulationZone zone) => runtime.TryGetZone(id, out zone);
        public bool TryGetPortal(ShipSpaceType type, string id, out ZonePortal portal) => runtime.TryGetPortal(type, id, out portal);

        public RouteStatus PlanRoute(SimulationZone origin, Vector3 localStart,
            SimulationZone destination, Vector3 localGoal, out Route route,
            Dictionary<LocalNavigation, int> dependencies = null)
        {
            route = null;
            if (!Ready)
                return RouteStatus.NotReady;

            return RoutePlanner.Plan(navigation, runtime.Connections, origin, localStart,
                destination, localGoal, out route, dependencies);
        }

        public bool TryMoveActor(PlanarActor actor, SimulationZone destination, Vector3 localArrival, Vector3 localForward)
        {
            if (!Ready || !actor || actor.MovementPaused || !destination ||
                !runtime.TryGetZone(destination.Id, out var owned) || owned != destination)
                return false;
            Vector3 world = destination.transform.TransformPoint(localArrival);
            if (!destination.Contains(world) || !actor.TryGetArrival(world, destination, out world) || !destination.Contains(world))
                return false;
            actor.BindSpace(destination);
            actor.Teleport(world, destination.transform.TransformDirection(localForward));
            return true;
        }
        private void OnEnable()
        {
            initialization = StartCoroutine(Initialize());
        }

        private IEnumerator Initialize()
        {
            State = LoadState.Loading;
            LastError = null;
            yield return null;
            while (runtime.HasPendingUnloads)
                yield return null;

            try
            {
                ValidateConfiguration();
                movingPlatform = carrier.GetComponent<OceanMovingPlatform>();
                if (movingPlatform)
                {
                    ownsSync = movingPlatform.TryOwnPhysicsSync(this);
                    if (!ownsSync)
                        throw new InvalidOperationException("Carrier physics synchronization already has an owner.");
                }
                acquired = true;
                runtime.Create(definition, GetEntityId().ToString());
                PublishPoses();
                foreach (var zone in Zones)
                    zone.SetVisible(false);
                if (grid)
                {
                    grid.LoadPlatforms(Zones);
                    grid.RegisterInitialFurniture(Zones);
                }
                navigation = GetComponent<SpaceNavigation>();
                navigation.Initialize(Zones, movementProfile);
                SetShipSimulationActive(ShipSimulationActive);
                State = LoadState.Ready;
            }
            catch (Exception exception)
            {
                LastError = exception.Message;
                State = LoadState.Failed;
                Release();
                Debug.LogError(LastError, this);
            }
            initialization = null;
            if (Ready)
                Prepared?.Invoke();
        }

        private void ValidateConfiguration()
        {
            if (!carrier || !definition)
                throw new InvalidOperationException("Ship requires a carrier and definition.");
            if (!movementProfile || !movementProfile.Validate(out _))
                throw new InvalidOperationException("Ship navigation requires a valid movement profile.");
            if ((carrier.lossyScale - Vector3.one).sqrMagnitude > .000001f)
                throw new InvalidOperationException("Ship carrier requires unit scale.");
            if (grid && grid.transform != carrier)
                throw new InvalidOperationException("The current grid contract requires the carrier coordinate frame.");
            var motion = carrier.GetComponent<OceanMovingPlatform>();
            if (motion && !motion.ValidateConfiguration(out var motionError))
                throw new InvalidOperationException(motionError);
            var errors = new List<string>();
            if (!definition.Validate(errors))
                throw new InvalidOperationException(string.Join("\n", errors));
        }

        private void Update()
        {
            if (Ready)
                PublishPoses();
        }

        private void LateUpdate()
        {
            if (Ready && ShipSimulationActive)
            {
                Crew.Tick(GameTime.DeltaFor(PauseTarget.Crew));
            }
        }

        private void PublishPoses()
        {
            foreach (var zone in Zones)
                if (zone)
                    zone.Follow(carrier);
            Physics.SyncTransforms();
            PhysicsSyncCount++;
        }

        public void Retry()
        {
            if (Application.isPlaying && isActiveAndEnabled && State == LoadState.Failed)
                initialization = StartCoroutine(Initialize());
        }

        private void Release()
        {
            if (!acquired)
                return;
            acquired = false;
            Crew.Clear();
            try
            {
                Releasing?.Invoke();
            }
            finally
            {
                if (navigation)
                {
                    navigation.Release();
                }

                try
                {
                    if (grid)
                        grid.ReleaseSpaces();
                }
                finally
                {
                    if (movingPlatform && ownsSync)
                        movingPlatform.ReleasePhysicsSync(this);
                    ownsSync = false;
                    runtime.Release(quitting);
                }
            }
        }

        private void OnDisable()
        {
            if (initialization != null)
                StopCoroutine(initialization);
            initialization = null;
            State = LoadState.Disabled;
            Release();
        }

        private void OnApplicationQuit() => quitting = true;
    }
}
