using System;
using System.Collections.Generic;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.AI;

namespace GreatVoyage.Navigation
{
    // Query-only NavMesh in Zone-local coordinates. No NavMeshAgent, world-following bake,
    // occupancy-cell geometry, or hidden duplicate scene is involved.
    public sealed class LocalNavigation : IDisposable
    {
        private readonly ActorMovementProfile movementProfile;
        private readonly NavMeshPath queryPath = new();
        private bool disposed;
        private NavMeshBuildSettings settings;
        private bool hasSettings;
        private NavMeshData data;
        private NavMeshDataInstance instance;
        private readonly List<NavMeshBuildSource> sources = new();
        private readonly List<NavMeshBuildMarkup> markups = new();
        public SimulationZone Zone { get; }

        public bool Dirty { get; private set; } = true;
        public int Version { get; private set; }
        public string LastError { get; private set; }

        public bool Ready => !disposed && instance.valid && Zone;
        private NavMeshQueryFilter Filter => new() { agentTypeID = settings.agentTypeID, areaMask = 1 };

        public LocalNavigation(SimulationZone zone, ActorMovementProfile profile)
        {
            Zone = zone ? zone : throw new ArgumentNullException(nameof(zone));
            movementProfile = profile ? profile : throw new ArgumentNullException(nameof(profile));
        }

        internal void OnSpaceChanged(SpaceChange changes)
        {
            if (disposed || (changes & SpaceChange.NavigationGeometry) == 0)
                return;

            Dirty = true;
            LastError = null;
        }

        private void ConfigureBuildSettings()
        {
            if (!hasSettings)
            {
                settings = NavMesh.CreateSettings();
                hasSettings = true;
            }
            settings.agentRadius = movementProfile.BodyRadius;
            settings.agentHeight = movementProfile.BodyHeight;
            settings.agentClimb = movementProfile.MaxStep;
            settings.agentSlope = movementProfile.MaxSlope;
            settings.overrideVoxelSize = true;
            settings.voxelSize = Mathf.Max(.01f, movementProfile.BodyRadius / 4);
            settings.minRegionArea = 0;
            settings.overrideTileSize = true;
            settings.tileSize = 64;
        }

        private void CollectLocalSources()
        {
            var zone = Zone;
            Physics.SyncTransforms();
            sources.Clear();
            markups.Clear();
            NavMeshBuilder.CollectSources(zone.transform, movementProfile.TerrainLayers | ActorMovementProfile.EquipmentMask,
                NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            Matrix4x4 local = zone.transform.worldToLocalMatrix;
            int kept = 0;
            for (int i = 0; i < sources.Count; i++)
            {
                var source = sources[i];
                var collider = source.component as Collider;
                if (!collider || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy ||
                    collider.GetComponentInParent<SimulationZone>() != zone || collider.GetComponentInParent<PlanarActor>())
                {
                    continue;
                }
                source.transform = local * source.transform;
                // Equipment must never become climbable support, even if its top is low.
                if (collider.gameObject.layer == ActorMovementProfile.EquipmentLayer)
                {
                    source.area = 1;
                }

                sources[kept++] = source;
            }

            sources.RemoveRange(kept, sources.Count - kept);
            if (kept == 0)
            {
                throw new InvalidOperationException("No physical navigation sources.");
            }
        }

        public bool TryRefresh(out string error)
        {
            error = null;
            if (!Dirty && Ready)
                return true;
            if (disposed || !Zone || !movementProfile || !movementProfile.Validate(out _))
            {
                LastError = error = "Navigation Zone is not ready.";
                return false;
            }
            Dirty = true;
            NavMeshData candidate = null;
            NavMeshDataInstance added = default;
            try
            {
                ConfigureBuildSettings();
                CollectLocalSources();

                var bounds = Zone.LocalBounds;
                bounds.Expand(new Vector3(0, movementProfile.BodyHeight * 2, 0));
                candidate = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                if (!candidate)
                {
                    throw new InvalidOperationException("NavMesh build failed.");
                }
                // A distinct query agent ID isolates this local space from other loaded NavMeshes.
                added = NavMesh.AddNavMeshData(candidate);
                if (!added.valid)
                {
                    throw new InvalidOperationException("NavMesh registration failed.");
                }

                if (instance.valid)
                {
                    instance.Remove();
                }

                if (data)
                {
                    ReleaseData(data);
                }

                instance = added;
                data = candidate;
                Dirty = false;
                LastError = null;
                Version++;
            }
            catch (Exception exception)
            {
                if (added.valid)
                {
                    added.Remove();
                }

                if (candidate)
                {
                    ReleaseData(candidate);
                }

                LastError = error = exception.Message;
                return false;
            }
            return true;
        }

        // Success means a query produced a path; callers must inspect Complete versus Partial.
        public bool TryCalculateLocalPath(Vector3 localStart, Vector3 localGoal, out LocalNavigationPath result, out string error)
        {
            result = null;
            error = null;
            queryPath.ClearCorners();
            if (!Ready || Dirty)
            {
                error = "Navigation needs rebuilding.";
                return false;
            }
            if (!IsFinite(localStart) || !IsFinite(localGoal))
            {
                error = "Path positions must be finite.";
                return false;
            }
            float snap = Mathf.Max(.1f, settings.voxelSize * 2);
            if (!NavMesh.SamplePosition(localStart, out var start, snap, Filter))
            {
                error = "Start is outside the walkable area.";
                return false;
            }
            if (!NavMesh.SamplePosition(localGoal, out var goal, snap, Filter))
            {
                error = "Goal is outside the walkable area.";
                return false;
            }
            if (!NavMesh.CalculatePath(start.position, goal.position, Filter, queryPath) || queryPath.status == NavMeshPathStatus.PathInvalid)
            {
                error = "No path.";
                return false;
            }
            result = new LocalNavigationPath(this, queryPath.status, queryPath.corners);
            return true;
        }

        internal bool CanWalkStraight(Vector3 position, Vector3 goal)
        {
            float snap = Mathf.Max(.1f, settings.voxelSize * 2);
            return Ready && !Dirty && NavMesh.SamplePosition(position, out var start, snap, Filter) &&
                !NavMesh.Raycast(start.position, goal, out _, Filter);
        }

        public bool TryCalculateWorldPath(Vector3 worldStart, Vector3 worldGoal, out LocalNavigationPath result, out string error)
        {
            result = null;
            if (!Ready || Dirty)
            {
                error = "Navigation needs rebuilding.";
                return false;
            }
            return TryCalculateLocalPath(Zone.transform.InverseTransformPoint(worldStart),
                Zone.transform.InverseTransformPoint(worldGoal), out result, out error);
        }

        internal static bool IsFinite(Vector3 point) =>
            float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z);

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            if (instance.valid)
            {
                instance.Remove();
            }

            if (data)
            {
                ReleaseData(data);
            }

            if (hasSettings)
            {
                NavMesh.RemoveSettings(settings.agentTypeID);
            }

            hasSettings = false;
            instance = default;
            data = null;
            Dirty = true;
        }

        private static void ReleaseData(NavMeshData value)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(value);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(value);
            }
        }
    }
}
