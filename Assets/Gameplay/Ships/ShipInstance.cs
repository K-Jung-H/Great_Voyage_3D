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
    [DefaultExecutionOrder(-60), DisallowMultipleComponent]
    public sealed class ShipInstance : MonoBehaviour
    {
        public enum LoadState { Disabled, Loading, Ready, Failed }

        [SerializeField] private Transform carrier;
        [SerializeField] private ShipDefinition definition;
        [SerializeField] private ShipCellGrid grid;
        [SerializeField] private ActorMovementProfile movementProfile;
        private readonly ShipSpaceRuntime runtime = new();
        private readonly Dictionary<string, LocalNavigation> navigation = new(StringComparer.Ordinal);
        private OceanMovingPlatform movingPlatform;
        private Coroutine initialization;
        private bool ownsSync, quitting, acquired;

        public Transform Carrier => carrier;
        public ShipDefinition Definition => definition;
        public IReadOnlyList<SimulationZone> Zones => runtime.Zones;
        public LoadState State { get; private set; }
        public bool Ready => State == LoadState.Ready;
        public string LastError { get; private set; }
        public int PhysicsSyncCount { get; private set; }
        public event Action Prepared;
        public event Action Releasing;

        public bool TryGetZone(string id, out SimulationZone zone) => runtime.TryGetZone(id, out zone);
        public bool TryGetPortal(ShipSpaceType type, string id, out ZonePortal portal) => runtime.TryGetPortal(type, id, out portal);

        public bool TryGetNavigation(string zoneId, out LocalNavigation value)
        {
            value = null;
            return Ready && zoneId != null && navigation.TryGetValue(zoneId, out value);
        }

        public bool TryRefreshNavigation(out string error)
        {
            error = null;
            if (!Ready) { error = "Ship spaces are not ready."; return false; }
            return RefreshNavigation(out error);
        }

        private bool RefreshNavigation(out string error)
        {
            foreach (var entry in navigation)
                if (!entry.Value.TryRefresh(out error))
                {
                    error = $"Space {entry.Key}: {error}";
                    return false;
                }
            error = null;
            return true;
        }

        private void OnGeometryChanged(FurnitureChange change)
        {
            foreach (var zone in change.Zones)
                if (navigation.TryGetValue(zone.ZoneId, out var target))
                    target.Invalidate();
        }

        public bool TryMoveActor(PlanarActor actor, SimulationZone destination, Vector3 localArrival, Vector3 localForward)
        {
            if (GameTime.IsPaused || !Ready || !actor || !destination ||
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
                foreach (var zone in Zones)
                    navigation.Add(zone.Id, new LocalNavigation(zone, movementProfile));
                if (!RefreshNavigation(out string navigationError))
                    throw new InvalidOperationException(navigationError);
                if (grid)
                    grid.GeometryChanged += OnGeometryChanged;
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
            try
            {
                Releasing?.Invoke();
            }
            finally
            {
                if (grid)
                    grid.GeometryChanged -= OnGeometryChanged;
                foreach (var target in navigation.Values)
                    target.Dispose();
                navigation.Clear();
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
