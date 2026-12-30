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
        [SerializeField] private People.HumanRegistry population;
        public People.HumanRegistry Population => population;
        internal Items.KnownRecipes KnownRecipes { get; private set; }
        private SimulationZone current;
        private ZonePortal[] currentPortals = Array.Empty<ZonePortal>();
        private bool inputCaptured, inputWasEnabled, attached;

        public string CurrentZoneId { get; private set; }
        public SaveManager Saves { get; private set; }
        public bool Ready => State == LoadState.Ready && ship && ship.Ready && player && playerInput;
        public LoadState State { get; private set; }
        public string LastError { get; private set; }
        internal ShipInstance Ship => ship;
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
            if (population && population.Rules && ship.Grid)
            {
                KnownRecipes ??= population.Rules.CreateKnownRecipes();
                ship.Grid.KnownRecipes = KnownRecipes;
            }
            ship.Prepared += Attach;
            ship.Releasing += Detach;
            CaptureInput();
            if (ship.Ready)
                Attach();
        }

        public bool TryBoard(People.Human human, Vector3 point) =>
            human != null && SpawnCrew(point, human) != null;

        internal Navigation.CrewGroup.Member SpawnCrew(Vector3 point, People.Human human = null)
        {
            if (!Ready || (human != null && population.ShipOf(human) != ship))
                return null;
            foreach (var member in ship.Crew.Members)
            {
                if (member.Human == human)
                    return null;
            }

            var actor = player.GetComponent<PlanarActor>();
            var template = actor.GetComponentInChildren<ActorSpriteView>(true);
            if (!template)
                return null;

            var candidate = Navigation.CrewGroup.CreateActor(actor.Profile);
            if (!ship.TryMoveActor(candidate, current, point, Vector3.forward))
            {
                Destroy(candidate.gameObject);
                return null;
            }

            if (human == null)
            {
                human = population.CreateRandom("start");
                population.TryEnroll(human, ship);
            }
            candidate.Human = human;
            return ship.Crew.Add(ship, candidate, template, population.AffiliationOf(human), population.Rules);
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
                if (!population)
                    throw new InvalidOperationException("Missing world population.");
                population.Initialize(items);
                actor.Human = population.Player;
                var initial = ResolveInitialZone();
                attached = true;
                foreach (var zone in ship.Zones)
                    foreach (var portal in zone.GetComponentsInChildren<ZonePortal>(true))
                        portal.Bind(this, zone);
                SetCurrent(initial);
                LastError = null;
                State = LoadState.Ready;
                var world = FindAnyObjectByType<WorldClock>();
                if (world && world.Clock != null)
                {
                    Saves = new SaveManager(this, world);
                    Saves.ContinueWorld();
                }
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
            Saves?.EndFrame();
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

        internal void SetCurrent(SimulationZone zone)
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
            Saves?.Dispose();
            Saves = null;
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
