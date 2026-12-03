using System;
using System.Collections;
using System.Collections.Generic;
using GreatVoyage.Movement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Zones
{
    [DefaultExecutionOrder(-50)]
    public sealed class ZoneSceneLoader : MonoBehaviour
    {
        public enum LoadState { Disabled, Loading, Ready, Failed }
        [SerializeField] private Transform carrier;
        [SerializeField] private Transform player;
        [SerializeField] private PlayerCameraMovement playerInput;
        [SerializeField] private string[] scenePaths;
        [SerializeField] private string initialZoneId;
        private readonly List<SimulationZone> zones=new();
        private readonly Dictionary<string,SimulationZone> byId=new();
        private readonly Dictionary<SimulationZone,SimulationZone.VisibilitySnapshot> snapshots=new();
        private readonly List<Scene> ownedScenes=new();
        private readonly List<AsyncOperation> unloading=new();
        private OceanMovingPlatform movingPlatform;
        private SimulationZone current;
        private Coroutine routine;
        private AsyncOperation pendingLoad;
        private bool inputCaptured, inputWasEnabled, ownsSync, destroyed, quitting;
        private int generation;
        public string CurrentZoneId { get; private set; }
        public bool Ready => State==LoadState.Ready;
        public LoadState State { get; private set; }
        public string LastError { get; private set; }
        public int PhysicsSyncCount { get; private set; }
        public Transform Player => player;
        public PlayerCameraMovement PlayerInput => playerInput;
        public event Action<SimulationZone> CurrentZoneChanged;
        public SimulationZone CurrentZone => current;
        public event Action EnvironmentReleased;
        public bool TryTransition(string zoneId, Vector3 localArrival, Vector3 localForward, float lockSeconds)
        {
            if(!Ready || playerInput.TransitionLocked || !byId.TryGetValue(zoneId,out var destination)) return false;
            Vector3 world=destination.transform.TransformPoint(localArrival);
            if(!destination.Contains(world)) return false;
            var actor=player.GetComponent<PlanarActor>();
            if(!actor) return false;
            if(!TryMoveActor(actor,destination,localArrival,localForward)) return false;
            playerInput.LockForTransition(Mathf.Max(.05f,lockSeconds));
            SetCurrent(destination);
            return true;
        }
        // Entity movement is independent of player input and camera visibility.
        public bool TryMoveActor(PlanarActor actor,SimulationZone destination,Vector3 localArrival,Vector3 localForward)
        {
            if(!Ready || !actor || !destination || !zones.Contains(destination)) return false;
            Vector3 world=destination.transform.TransformPoint(localArrival);
            if(!destination.Contains(world) || !actor.TryGetArrival(world,out world) || !destination.Contains(world)) return false;
            actor.Teleport(world,destination.transform.TransformDirection(localForward));
            return true;
        }
        public void Configure(Transform platform, Transform actor, PlayerCameraMovement input, string[] paths, string initial)
        { carrier=platform; player=actor; playerInput=input; scenePaths=paths; initialZoneId=initial; }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += RejectDuplicateScene;
            routine=StartCoroutine(Initialize());
        }
        private void RejectDuplicateScene(Scene loaded, LoadSceneMode mode)
        {
            if (!Ready) return;
            foreach (var zone in zones)
            {
                if (!zone) continue;
                var existing = zone.gameObject.scene;
                if (existing.path != loaded.path || existing == loaded) continue;
                Debug.LogWarning("Duplicate Zone scene unloaded: " + loaded.path, this);
                SceneManager.UnloadSceneAsync(loaded);
                return;
            }
        }
        private IEnumerator Initialize()
        {
            State=LoadState.Loading;
            LastError=null;
            // OnEnable runs before Unity has published every Scene from the Editor's
            // initial multi-scene setup. Wait before deciding which Scenes to load.
            yield return null;
            // An uncancellable load from a previous activation must finish and unload first.
            while(pendingLoad!=null || HasPendingUnloads()) yield return null;
            if(!ValidateConfiguration(out string error)) { Fail(error); yield break; }
            inputWasEnabled=playerInput.enabled;
            inputCaptured=true;
            playerInput.enabled=false;
            movingPlatform=carrier.GetComponent<OceanMovingPlatform>();
            if(movingPlatform)
            {
                ownsSync=movingPlatform.TryOwnPhysicsSync(this);
                if(!ownsSync) { Fail("Carrier physics synchronization already has an owner."); yield break; }
            }
            foreach(string path in scenePaths)
            {
                Scene scene=SceneManager.GetSceneByPath(path);
                if(!scene.isLoaded)
                {
                    if(!BeginLoad(path,out error)) { Fail(error); yield break; }
                    yield return pendingLoad;
                    scene=SceneManager.GetSceneByPath(path);
                }
                if(!Collect(scene,out error)) { Fail(error); yield break; }
            }
            if(!byId.TryGetValue(initialZoneId,out var initial))
            { Fail("Initial Zone ID is not loaded."); yield break; }
            // Loading yields across carrier updates. Publish all current poses
            // before testing membership against the player's current pose.
            foreach(var zone in zones) zone.Follow(carrier);
            Physics.SyncTransforms();
            PhysicsSyncCount++;
            if(!string.IsNullOrEmpty(CurrentZoneId))
            {
                if(byId.TryGetValue(CurrentZoneId,out var previous) && previous.Contains(player.position)) initial=previous;
                else foreach(var zone in zones) if(zone.Contains(player.position)) { initial=zone; break; }
            }
            if(!initial.Contains(player.position)) { Fail("Player is outside the initial Zone."); yield break; }
            try { var grid = carrier.GetComponent<GreatVoyage.Grid.ShipCellGrid>(); if (grid) { grid.LoadPlatforms(zones); grid.RegisterInitialFurniture(zones); } }
            catch(Exception exception) { Fail(exception.Message); yield break; }
            SetCurrent(initial);
            State=LoadState.Ready;
            // Input resumes in Update after all physics poses have been synchronized.
        }
        private bool ValidateConfiguration(out string error)
        {
            error=null;
            if(!carrier || !player || !playerInput || scenePaths==null || scenePaths.Length==0 || string.IsNullOrEmpty(initialZoneId))
                error="Zone loader requires carrier/player/input/scenes/initial ID.";
            else if((carrier.lossyScale-Vector3.one).sqrMagnitude>.000001f)
                error="Zone carrier requires unit world scale; scale the authored geometry instead.";
            if(error!=null) return false;
            var paths=new HashSet<string>();
            foreach(string path in scenePaths)
                if(string.IsNullOrEmpty(path) || !paths.Add(path) || path==gameObject.scene.path ||
                    (!SceneManager.GetSceneByPath(path).isLoaded && !Application.CanStreamedLevelBeLoaded(path)))
                { error="Invalid, duplicate, or unavailable Zone scene: "+path; return false; }
            return true;
        }
        private bool BeginLoad(string path,out string error)
        {
            error=null;
            try
            {
                int requestedGeneration=generation;
                pendingLoad=SceneManager.LoadSceneAsync(path,LoadSceneMode.Additive);
                if(pendingLoad==null) { error="Unable to load Zone: "+path; return false; }
                pendingLoad.completed += operation =>
                {
                    var scene=SceneManager.GetSceneByPath(path);
                    if(!quitting && scene.isLoaded)
                    {
                        if(destroyed || generation!=requestedGeneration || State==LoadState.Failed)
                            UnloadOwned(scene);
                        else ownedScenes.Add(scene);
                    }
                    if(pendingLoad==operation) pendingLoad=null;
                };
                return true;
            }
            catch(Exception exception) { error="Zone load failed: "+exception.Message; return false; }
        }
        private bool Collect(Scene scene,out string error)
        {
            error=null;
            if(!scene.isLoaded) { error="Zone scene failed to activate."; return false; }
            int count=0;
            foreach(var root in scene.GetRootGameObjects())
            foreach(var zone in root.GetComponentsInChildren<SimulationZone>(true))
            {
                if(!zone.isActiveAndEnabled || string.IsNullOrEmpty(zone.Id) || byId.ContainsKey(zone.Id))
                { error="Zone must be active and have a unique non-empty ID."; return false; }
                if(!zone.ValidatePhysics(out error)) return false;
                snapshots.Add(zone,zone.CaptureVisibility());
                zones.Add(zone);
                byId.Add(zone.Id,zone);
                foreach(var portal in zone.GetComponentsInChildren<ZonePortal>(true)) portal.Bind(this,zone);
                zone.Follow(carrier);
                zone.SetVisible(false);
                count++;
            }
            if(count==0) error="No Zone found in "+scene.path;
            return error==null;
        }
        private void Update()
        {
            if(State!=LoadState.Loading && State!=LoadState.Ready) return;
            foreach(var zone in zones) if(zone) zone.Follow(carrier);
            // One publication point after carrier, Zone bodies and local simulation poses.
            if(ownsSync || !movingPlatform)
            {
                Physics.SyncTransforms();
                PhysicsSyncCount++;
            }
            if(Ready) RestoreInput();
        }
        private void LateUpdate()
        {
            if(!Ready || (current && current.Contains(player.position))) return;
            foreach(var zone in zones)
                if(zone && zone.Contains(player.position)) { SetCurrent(zone); break; }
        }
        private void SetCurrent(SimulationZone zone)
        {
            current=zone;
            CurrentZoneId=zone.Id;
            foreach(var item in zones) item.SetVisible(item==zone);
            CurrentZoneChanged?.Invoke(zone);
        }
        private void RestoreInput()
        {
            if(!inputCaptured) return;
            if(playerInput) playerInput.enabled=inputWasEnabled;
            inputCaptured=false;
        }
        private void Fail(string error)
        {
            LastError=error;
            State=LoadState.Failed;
            Debug.LogError(error,this);
            ReleaseEnvironment();
        }
        [ContextMenu("Retry Zone Loading")]
        public void Retry()
        {
            if(!Application.isPlaying || !isActiveAndEnabled || State!=LoadState.Failed) return;
            routine=StartCoroutine(Initialize());
        }
        [ContextMenu("Report Zone Loading State")]
        private void Report()
        {
            Debug.Log($"State={State}, Zone={CurrentZoneId}, error={LastError}, ownedScenes={ownedScenes.Count}, pendingLoad={pendingLoad!=null}, ownsSync={ownsSync}, loaderSyncs={PhysicsSyncCount}, platformSyncs={(movingPlatform ? movingPlatform.PhysicsSyncCount : 0)}",this);
        }
        private bool HasPendingUnloads()
        {
            unloading.RemoveAll(operation=>operation==null || operation.isDone);
            return unloading.Count!=0;
        }
        private void UnloadOwned(Scene scene)
        {
            if(quitting || !scene.isLoaded) return;
            var operation=SceneManager.UnloadSceneAsync(scene);
            if(operation!=null && !destroyed) unloading.Add(operation);
        }
        private void ReleaseEnvironment()
        {
            EnvironmentReleased?.Invoke();
            if (carrier) carrier.GetComponent<GreatVoyage.Grid.ShipCellGrid>()?.ClearFurniture();
            generation++;
            foreach(var pair in snapshots) if(pair.Key) pair.Key.RestoreVisibility(pair.Value);
            snapshots.Clear(); zones.Clear(); byId.Clear(); current=null;
            RestoreInput();
            if(movingPlatform && ownsSync) movingPlatform.ReleasePhysicsSync(this);
            ownsSync=false;
            foreach(var scene in ownedScenes) UnloadOwned(scene);
            ownedScenes.Clear();
        }
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= RejectDuplicateScene;
            if(routine!=null) StopCoroutine(routine);
            routine=null;
            State=LoadState.Disabled;
            ReleaseEnvironment();
        }
        private void OnApplicationQuit() { quitting=true; }
        private void OnDestroy() { destroyed=true; }
    }
}


