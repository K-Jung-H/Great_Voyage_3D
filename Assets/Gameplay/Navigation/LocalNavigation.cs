using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.AI;

namespace GreatVoyage.Navigation
{
    // Query-only NavMesh in Zone-local coordinates. No NavMeshAgent, world-following bake,
    // occupancy-cell geometry, or hidden duplicate scene is involved.
    [DisallowMultipleComponent]
    public sealed class LocalNavigation : MonoBehaviour
    {
        [SerializeField] private ShipCellGrid grid;
        [SerializeField] private PlanarActor actor;
        [SerializeField] private ShipPlacementMode editing;
        [SerializeField] private string zoneId = "deck";
        private NavMeshBuildSettings settings;
        private bool hasSettings;
        private IDisposable refreshPause;
        private NavMeshData data;
        private NavMeshDataInstance instance;
        private readonly List<NavMeshBuildSource> sources = new();
        private readonly List<NavMeshBuildMarkup> markups = new();
        public SimulationZone Zone { get; private set; }
        public bool Dirty { get; private set; } = true;
        public int Version { get; private set; }
        public string LastError { get; private set; }
        public bool Ready => instance.valid && Zone;
        public event Action Rebuilt;
        public NavMeshQueryFilter Filter => new() { agentTypeID = settings.agentTypeID, areaMask = 1 };
        public void Configure(ShipCellGrid owner, PlanarActor body, string id)
        {
            if (grid) grid.GeometryChanged -= MarkDirty;
            grid = owner; actor = body; zoneId = id; editing = owner.GetComponent<ShipPlacementMode>();
            if (isActiveAndEnabled) OnEnable();
        }
        private void OnEnable()
        { if (grid) { grid.GeometryChanged -= MarkDirty; grid.GeometryChanged += MarkDirty; } }
        private void MarkDirty(SimulationZone zone)
        { if (!zone || zone.Id == zoneId) Invalidate(); }
        public void Invalidate() { Dirty = true; LastError = null; }
        private void Start()
        {
            // Loader may still be asynchronously loading the Zone scenes.
            if (grid.FurnitureReady) TryRefresh(out _);
        }
        private void Update()
        {
            // Initial load only. Subsequent changes are committed at explicit safe boundaries.
            if (!Ready && Dirty && LastError == null && grid.FurnitureReady) TryRefresh(out _);
        }
        private void LateUpdate()
        {
            if (!Dirty || !grid.FurnitureReady || (editing && editing.IsEditing)) return;
            refreshPause ??= GameTime.Pause();
            if (LastError == null) TryRefresh(out _);
        }
        public bool TryRefresh(out string error)
        {
            error = null;
            if (!Dirty && Ready) return true;
            if (!grid || !actor || !grid.FurnitureReady || !grid.TryGetZone(zoneId, out var zone) || !zone)
            { LastError = error = "Navigation Zone is not ready."; return false; }
            NavMeshData candidate = null;
            NavMeshDataInstance added = default;
            try
            {
                if (!hasSettings) { settings = NavMesh.CreateSettings(); hasSettings = true; }
                settings.agentRadius = actor.BodyRadius;
                settings.agentHeight = actor.BodyHeight;
                settings.agentClimb = actor.MaxStep;
                settings.agentSlope = actor.MaxSlope;
                settings.overrideVoxelSize = true;
                settings.voxelSize = Mathf.Max(.01f, actor.BodyRadius / 4);
                settings.minRegionArea = 0;
                settings.overrideTileSize = true;
                settings.tileSize = 64;
                Physics.SyncTransforms();
                sources.Clear(); markups.Clear();
                NavMeshBuilder.CollectSources(zone.transform, actor.TerrainLayers | PlanarActor.EquipmentMask,
                    NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
                Matrix4x4 local = zone.transform.worldToLocalMatrix;
                for (int i = sources.Count - 1; i >= 0; i--)
                {
                    var source = sources[i];
                    var collider = source.component as Collider;
                    if (!collider || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy ||
                        collider.GetComponentInParent<SimulationZone>() != zone || collider.GetComponentInParent<PlanarActor>())
                    { sources.RemoveAt(i); continue; }
                    source.transform = local * source.transform;
                    // Equipment must never become climbable support, even if its top is low.
                    if (collider.gameObject.layer == PlanarActor.EquipmentLayer) source.area = 1;
                    sources[i] = source;
                }
                if (sources.Count == 0) throw new InvalidOperationException("No physical navigation sources.");
                var bounds = zone.LocalBounds;
                bounds.Expand(new Vector3(0, actor.BodyHeight * 2, 0));
                candidate = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                if (!candidate) throw new InvalidOperationException("NavMesh build failed.");
                // A distinct query agent ID isolates this local space from other loaded NavMeshes.
                added = NavMesh.AddNavMeshData(candidate);
                if (!added.valid) throw new InvalidOperationException("NavMesh registration failed.");
                if (instance.valid) instance.Remove();
                if (data) ReleaseData(data);
                instance = added; data = candidate; Zone = zone;
                Dirty = false; LastError = null; Version++;
            }
            catch (Exception exception)
            {
                if (added.valid) added.Remove();
                if (candidate) ReleaseData(candidate);
                LastError = error = exception.Message;
                return false;
            }
            Rebuilt?.Invoke();
            refreshPause?.Dispose(); refreshPause = null;
            return true;
        }

        public bool CalculatePath(Vector3 localStart, Vector3 localGoal, NavMeshPath path, out string error)
        {
            error = null; path.ClearCorners();
            if (!Ready || Dirty) { error = "Navigation needs rebuilding."; return false; }
            float snap = Mathf.Max(.1f, settings.voxelSize * 2);
            if (!NavMesh.SamplePosition(localStart, out var start, snap, Filter))
            { error = "Start is outside the walkable area."; return false; }
            if (!NavMesh.SamplePosition(localGoal, out var goal, snap, Filter))
            { error = "Goal is outside the walkable area."; return false; }
            if (!NavMesh.CalculatePath(start.position, goal.position, Filter, path))
            { error = "No path."; return false; }
            return true;
        }
        private void OnDisable()
        {
            Release();
        }
        public void Release()
        {
            refreshPause?.Dispose(); refreshPause = null;
            if (grid) grid.GeometryChanged -= MarkDirty;
            if (instance.valid) instance.Remove();
            if (data) ReleaseData(data);
            if (hasSettings) NavMesh.RemoveSettings(settings.agentTypeID);
            hasSettings = false; data = null; Zone = null; Dirty = true; LastError = null;
        }
        private static void ReleaseData(NavMeshData value)
        { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
    }
}
