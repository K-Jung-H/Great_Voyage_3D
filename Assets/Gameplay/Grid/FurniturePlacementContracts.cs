using UnityEngine;

namespace GreatVoyage.Grid
{
    public enum FurnitureChangeKind
    {
        Create, Move, Remove, ReplaceAll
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
        ObjectPreparationFailed,
        ActorOverlap,
        StorageNotEmpty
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
