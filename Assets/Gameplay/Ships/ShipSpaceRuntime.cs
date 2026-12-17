using System;
using System.Collections.Generic;
using GreatVoyage.Navigation;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Ships
{
    // Owns one ship's instantiated spaces; it has no player, input, or grid dependency.
    public sealed class ShipSpaceRuntime
    {
        private readonly List<Connection> connections = new();
        private readonly List<Scene> scenes = new();
        private readonly List<AsyncOperation> unloads = new();
        private readonly List<SimulationZone> zones = new();
        private readonly Dictionary<string, SimulationZone> zonesById = new(StringComparer.Ordinal);
        private readonly Dictionary<(ShipSpaceType, string), ZonePortal> portals = new();

        public IReadOnlyList<Connection> Connections => connections;
        public IReadOnlyList<SimulationZone> Zones => zones;
        public bool HasPendingUnloads
        {
            get
            {
                unloads.RemoveAll(operation => operation == null || operation.isDone);
                return unloads.Count > 0;
            }
        }

        public bool TryGetZone(string id, out SimulationZone zone)
        {
            zone = null;
            return id != null && zonesById.TryGetValue(id, out zone) && zone;
        }

        public bool TryGetPortal(ShipSpaceType type, string id, out ZonePortal portal) => portals.TryGetValue((type, id), out portal);

        public void Create(ShipDefinition definition, string ownerId)
        {
            if (scenes.Count > 0 || HasPendingUnloads)
                throw new InvalidOperationException("Release existing ship spaces before creating new ones.");

            var ordered = new List<ZonePortal>();
            foreach (var entry in definition.Spaces)
            {
                // Record ownership first so partial creation can always be released.
                var scene = SceneManager.CreateScene($"ShipSpace-{ownerId}-{entry.type}");
                scenes.Add(scene);
                var space = UnityEngine.Object.Instantiate(entry.prefab);
                SceneManager.MoveGameObjectToScene(space.gameObject, scene);
                var zone = space.Zone;
                if (!zone.ValidatePhysics(out string error))
                    throw new InvalidOperationException(error);
                if (string.IsNullOrWhiteSpace(zone.Id) || !zonesById.TryAdd(zone.Id, zone))
                    throw new InvalidOperationException("Space requires a unique, non-empty Zone ID.");
                zones.Add(zone);
                foreach (var portal in space.Portals)
                {
                    portals.Add((entry.type, portal.PortalId), portal);
                    ordered.Add(portal);
                }
            }


            // Keep the authored space and portal order for equal-length routes.
            foreach (var portal in ordered)
            {
                if (!TryGetPortal(portal.DestinationSpace, portal.DestinationPortalId, out var target))
                    throw new InvalidOperationException($"Unresolved portal: {portal.PortalId}");
                portal.Connect(target);
                connections.Add(new Connection(portal, target));
            }
        }

        public void Release(bool quitting)
        {
            connections.Clear();
            portals.Clear();
            zonesById.Clear();
            zones.Clear();
            foreach (var scene in scenes)
            {
                if (quitting || !scene.isLoaded)
                    continue;
                // Prevent a deferred unload from leaving live portals/colliders behind.
                foreach (var root in scene.GetRootGameObjects())
                    root.SetActive(false);
                var operation = SceneManager.UnloadSceneAsync(scene);
                if (operation != null)
                    unloads.Add(operation);
            }

            scenes.Clear();
        }
    }
}
