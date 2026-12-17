using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.AI;

namespace GreatVoyage.Navigation
{
    public sealed class RoutePlanner
    {
        private readonly SpaceNavigation navigation;
        private readonly IReadOnlyList<Connection> connections;
        private readonly SimulationZone destination;
        private readonly Vector3 goal;
        private readonly HashSet<(SimulationZone zone, string entrance)> active = new();
        private readonly Dictionary<(LocalNavigation space, Vector3 start, Vector3 end), LocalNavigationPath> paths = new();
        private readonly List<RouteSegment> segments = new();
        private Route best;
        private Dictionary<LocalNavigation, int> dependencies;
        private bool pending;

        private RoutePlanner(SpaceNavigation navigation, IReadOnlyList<Connection> connections,
            SimulationZone destination, Vector3 goal)
        {
            this.navigation = navigation;
            this.connections = connections;
            this.destination = destination;
            this.goal = goal;
        }

        public static RouteStatus Plan(SpaceNavigation navigation, IReadOnlyList<Connection> connections,
            SimulationZone origin, Vector3 start, SimulationZone destination, Vector3 goal, out Route route,
            Dictionary<LocalNavigation, int> dependencies = null)
        {
            route = null;
            dependencies?.Clear();
            if (!navigation || connections == null || !origin || !destination ||
                !LocalNavigation.IsFinite(start) || !LocalNavigation.IsFinite(goal) ||
                !origin.LocalBounds.Contains(start) || !destination.LocalBounds.Contains(goal))
                return RouteStatus.InvalidRequest;

            if (!navigation.Ready)
                return RouteStatus.NotReady;

            var search = new RoutePlanner(navigation, connections, destination, goal);
            if (!search.TryResolve(origin, out var first) || !search.TryResolve(destination, out var last))
                return RouteStatus.InvalidRequest;

            if (dependencies != null)
                dependencies[last] = last.Version;

            if (!last.Ready || last.Dirty)
                return RouteStatus.NotReady;

            search.dependencies = dependencies;
            search.Explore(first, start, 0);
            // An unresolved branch can still beat a completed route.
            if (search.pending)
                return RouteStatus.NotReady;

            route = search.best;
            return route == null ? RouteStatus.NoRoute : RouteStatus.Success;
        }

        private bool TryResolve(SimulationZone zone, out LocalNavigation space)
        {
            return navigation.TryGet(zone.Id, out space) && space.Zone == zone;
        }

        private void Explore(LocalNavigation space, Vector3 start, double length)
        {
            // Failed branches can reopen after a geometry change even when there is no Route.
            if (dependencies != null)
                dependencies[space] = space.Version;

            if (!space.Ready || space.Dirty)
            {
                pending = true;
                return;
            }

            if (space.Zone == destination)
            {
                var final = FindWalk(space, start, goal);
                if (final != null)
                {
                    double total = length + final.Length;
                    if (best == null || total < best.TotalLength)
                    {
                        segments.Add(new RouteSegment(final));
                        best = new Route(segments, total);
                        segments.RemoveAt(segments.Count - 1);
                    }
                }
            }

            foreach (var link in connections)
            {
                if (link == null || link.From != space.Zone || !link.IsCurrent ||
                    !TryResolve(link.To, out var next))
                {
                    continue;
                }

                var entry = (link.To, link.EntranceId);
                if (active.Contains(entry))
                {
                    continue;
                }

                var walk = FindWalk(space, start, link.Goal);
                if (walk == null || !link.ContainsExit(walk.Corners[walk.Corners.Count - 1]))
                {
                    continue;
                }

                double distance = length + walk.Length;
                if (best != null && distance >= best.TotalLength)
                {
                    continue;
                }

                // Only the current branch owns this entry. Sibling routes may share it.
                active.Add(entry);
                segments.Add(new RouteSegment(walk));
                segments.Add(new RouteSegment(link));
                Explore(next, link.Arrival, distance);
                segments.RemoveRange(segments.Count - 2, 2);
                active.Remove(entry);
            }
        }

        private LocalNavigationPath FindWalk(LocalNavigation space, Vector3 start, Vector3 end)
        {
            var key = (space, start, end);
            if (paths.TryGetValue(key, out var walk))
                return walk;

            if (!space.TryCalculateLocalPath(start, end, out walk, out _) ||
                walk.Status != NavMeshPathStatus.PathComplete || walk.Corners.Count == 0)
            {
                walk = null;
            }

            paths.Add(key, walk);
            return walk;
        }
    }
}
