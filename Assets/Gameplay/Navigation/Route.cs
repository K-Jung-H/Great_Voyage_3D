using System;
using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Navigation
{
    public enum RouteStatus
    {
        InvalidRequest,
        NotReady,
        NoRoute,
        Success
    }

    public sealed class Connection
    {
        private readonly ZonePortal exit;
        private readonly ZonePortal entrance;

        public SimulationZone From { get; }
        public SimulationZone To { get; }
        public string ExitId { get; }
        public string EntranceId { get; }
        public Vector3 Goal { get; }
        public Vector3 Arrival { get; }
        public Vector3 Forward { get; }
        public bool IsCurrent => From && To && exit && entrance &&
            exit.isActiveAndEnabled && entrance.isActiveAndEnabled;

        public Connection(ZonePortal exit, ZonePortal entrance)
        {
            this.exit = exit;
            this.entrance = entrance;
            From = exit.GetComponentInParent<SimulationZone>();
            To = entrance.GetComponentInParent<SimulationZone>();
            ExitId = exit.PortalId;
            EntranceId = entrance.PortalId;
            Goal = From.transform.InverseTransformPoint(exit.TriggerCenter);
            Arrival = To.transform.InverseTransformPoint(entrance.TriggerCenter);
            Forward = To.transform.InverseTransformDirection(
                entrance.transform.TransformDirection(entrance.ArrivalLocalForward));
        }

        internal bool ContainsExit(Vector3 localPoint)
        {
            return exit.Contains(From.transform.TransformPoint(localPoint));
        }
    }

    public readonly struct RouteSegment
    {
        public LocalNavigationPath Walk { get; }
        public Connection Transition { get; }
        public bool IsTransition => Transition != null;

        internal RouteSegment(LocalNavigationPath walk)
        {
            Walk = walk;
            Transition = null;
        }

        internal RouteSegment(Connection transition)
        {
            Walk = null;
            Transition = transition;
        }
    }

    public sealed class Route
    {
        public IReadOnlyList<RouteSegment> Segments { get; }
        public double TotalLength { get; }

        internal Route(List<RouteSegment> segments, double length)
        {
            Segments = Array.AsReadOnly(segments.ToArray());
            TotalLength = length;
        }

        public bool IsCurrent
        {
            get
            {
                foreach (var segment in Segments)
                {
                    if (segment.IsTransition ? !segment.Transition.IsCurrent : !segment.Walk.IsCurrent)
                        return false;
                }

                return true;
            }
        }
    }
}
