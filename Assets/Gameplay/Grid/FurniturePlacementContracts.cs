using UnityEngine;

namespace GreatVoyage.Grid
{
    public enum FurnitureChangeKind { Create, Move, Remove, ReplaceAll, Initialize, Release }

    public readonly struct FurnitureSnapshot
    {
        public string InstanceId { get; }
        public string TypeId { get; }
        public string ZoneId { get; }
        public Vector3Int Anchor { get; }
        public int Turns { get; }
        internal FurnitureSnapshot(FurnitureState.Entry entry)
        {
            InstanceId = entry.InstanceId;
            TypeId = entry.TypeId;
            ZoneId = entry.ZoneId;
            Anchor = entry.Anchor;
            Turns = entry.Turns;
        }
    }

    public readonly struct FurnitureZoneChange
    {
        public string ZoneId { get; }
        public Bounds? BeforeBounds { get; }
        public Bounds? AfterBounds { get; }
        public bool WholeZone { get; }
        public FurnitureZoneChange(string zoneId, Bounds? before, Bounds? after, bool wholeZone)
        {
            ZoneId = zoneId;
            BeforeBounds = before;
            AfterBounds = after;
            WholeZone = wholeZone;
        }
    }

    public sealed class FurnitureChange
    {
        public FurnitureChangeKind Kind { get; }
        public long Revision { get; }
        public FurnitureSnapshot? Before { get; }
        public FurnitureSnapshot? After { get; }
        public System.Collections.Generic.IReadOnlyList<FurnitureZoneChange> Zones { get; }
        internal FurnitureChange(FurnitureChangeKind kind, long revision,
            FurnitureState.Entry before, FurnitureState.Entry after,
            System.Collections.Generic.IEnumerable<FurnitureZoneChange> zones)
        {
            Kind = kind;
            Revision = revision;
            Before = before == null ? null : new FurnitureSnapshot(before);
            After = after == null ? null : new FurnitureSnapshot(after);
            Zones = new System.Collections.Generic.List<FurnitureZoneChange>(zones).AsReadOnly();
        }
    }

    public enum PlacementFailureCode
    {
        None,
        NotReady,
        Busy,
        InvalidDefinition,
        InvalidRotation,
        UnknownZone,
        UnknownInstance,
        ForeignOwner,
        OutsideGrid,
        Occupied,
        DuplicateId,
        ObjectPreparationFailed
    }

    public readonly struct PlacementFailure
    {
        public PlacementFailureCode Code { get; }
        public string Message { get; }
        public Vector3Int? Cell { get; }
        public string InstanceId { get; }

        public PlacementFailure(PlacementFailureCode code, string message,
            Vector3Int? cell = null, string instanceId = null)
        {
            Code = code;
            Message = message;
            Cell = cell;
            InstanceId = instanceId;
        }
    }
}
