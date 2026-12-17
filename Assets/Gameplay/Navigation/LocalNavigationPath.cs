using System;
using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.AI;

namespace GreatVoyage.Navigation
{
    // A snapshot in one space's coordinates. World positions are resolved at consumption time.
    public sealed class LocalNavigationPath
    {
        private readonly LocalNavigation source;

        public SimulationZone Zone => source.Zone;
        public double Length { get; }
        public int Version { get; }
        public NavMeshPathStatus Status { get; }
        public IReadOnlyList<Vector3> Corners { get; }

        public bool IsCurrent => source.Ready && !source.Dirty && source.Version == Version;

        internal LocalNavigationPath(LocalNavigation source, NavMeshPathStatus status, Vector3[] corners)
        {
            this.source = source;
            Version = source.Version;
            Status = status;
            Corners = Array.AsReadOnly(corners);
            for (int i = 1; i < corners.Length; i++)
            {
                Length += Vector3.Distance(corners[i - 1], corners[i]);
            }
        }

        internal bool CanPassCorner(Vector3 position, int index)
        {
            return index > 0 && index + 1 < Corners.Count && IsCurrent &&
                source.CanWalkStraight(position, Corners[index + 1]);
        }

        public bool TryGetWorldCorner(int index, out Vector3 position)
        {
            position = default;
            if (!IsCurrent || index < 0 || index >= Corners.Count)
                return false;
            position = Zone.transform.TransformPoint(Corners[index]);
            return true;
        }
    }
}
