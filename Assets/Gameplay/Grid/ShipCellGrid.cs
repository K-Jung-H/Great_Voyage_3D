using System;
using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Grid
{
    [DisallowMultipleComponent]
    public sealed class ShipCellGrid : MonoBehaviour
    {
        [Serializable]
        public struct Cell
        {
            public Vector3Int index;
            public string region;
            public Cell(Vector3Int index, string region)
            {
                this.index = index;
                this.region = region;
            }
        }

        [SerializeField] private Vector3 localOrigin;
        [SerializeField] private string ownerId;
        [SerializeField] private FurnitureCatalog catalog;
        [SerializeField, Min(.01f)] private float cellSize = .5f;
        private List<Cell> cells = new();
        private Dictionary<string, SimulationZone> loadedZones = new(StringComparer.Ordinal);
        private ShipGridTopology topology;
        private ShipGridTopology Topology => topology ??= new ShipGridTopology(cells, null);
        private readonly List<Vector3Int> placementBuffer = new();
        private FurnitureState state = new();
        private FurnitureObjects objects = new();
        private bool changing;
        private readonly List<BoxCollider> placementBoxes = new();

        public string OwnerId => ownerId;
        internal Items.KnownRecipes KnownRecipes { get; set; }
        public FurnitureCatalog Catalog => catalog;
        public bool FurnitureReady { get; private set; }

        internal Ships.ShipInventory Stock { get; } = new();

        public IEnumerable<FurniturePlacement> Furniture => objects.Items;
        public event Action FurnitureReset;
        public event Action<FurniturePlacement> FurnitureRemoved;
        public event Action<FurnitureChangeKind, string> GeometryChanged;

        private void Publish(Action handlers)
        {
            if (handlers == null)
                return;
            foreach (Action handler in handlers.GetInvocationList())
            {
                try
                {
                    handler();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        private void NotifyGeometryChanged(FurnitureChangeKind kind, string zoneId)
        {
            if (TryGetZone(zoneId, out var zone) && zone)
            {
                zone.NotifyChanged(SpaceChange.NavigationGeometry | SpaceChange.Visual);
            }

            if (GeometryChanged == null)
                return;

            foreach (Action<FurnitureChangeKind, string> handler in GeometryChanged.GetInvocationList())
            {
                try
                {
                    handler(kind, zoneId);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        private void NotifyRemoved(FurniturePlacement item)
        {
            if (FurnitureRemoved == null)
                return;
            foreach (Action<FurniturePlacement> handler in FurnitureRemoved.GetInvocationList())
            {
                try
                {
                    handler(item);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        public bool TryGetZone(string id, out SimulationZone zone)
        {
            zone = null;
            return id != null && loadedZones.TryGetValue(id, out zone);
        }

        public bool TryGetFurniture(string id, out FurniturePlacement item) => objects.TryGet(id, out item);

        private bool IsLoadedZone(SimulationZone zone) =>
            zone && loadedZones.TryGetValue(zone.Id, out var loaded) && loaded == zone;
        public bool CanOccupy(Vector3Int cell, FurniturePlacement self = null) =>
            TryGetRegion(cell, out _) && state.CanOccupy(cell, self && self.Owner == this ? self.InstanceId : null);
        public bool CanOccupyInZone(Vector3Int cell, SimulationZone zone, FurniturePlacement self = null) =>
            IsLoadedZone(zone) && Topology.ContainsInZone(cell, zone.Id) && CanOccupy(cell, self);
        public bool IsCellInZone(Vector3Int cell, SimulationZone zone) =>
            IsLoadedZone(zone) && Topology.ContainsInZone(cell, zone.Id);

        private bool Fail(PlacementFailureCode code, string message, out PlacementFailure failure)
        {
            failure = new PlacementFailure(code, message);
            return false;
        }

        private bool ReadyForChange(out PlacementFailure failure)
        {
            failure = default;
            if (changing)
                return Fail(PlacementFailureCode.Busy, "Furniture change in progress.", out failure);
            if (!FurnitureReady)
                return Fail(PlacementFailureCode.NotReady, "Furniture is not initialized.", out failure);
            return true;
        }

        public bool CheckPlacement(FurnitureDefinition definition, Vector3Int anchor, int turns,
            SimulationZone zone, string movingId, out PlacementFailure failure)
        {
            if (!ReadyForChange(out failure))
                return false;
            if (movingId != null && !state.TryGet(movingId, out _))
                return Fail(PlacementFailureCode.UnknownInstance, "Unknown furniture instance.", out failure);
            if (!ValidatePlacementCells(definition, anchor, turns, zone, placementBuffer, out failure))
                return false;
            foreach (var cell in placementBuffer)
            {
                if (!state.CanOccupy(cell, movingId))
                {
                    failure = new PlacementFailure(PlacementFailureCode.Occupied, "Cell occupied: " + cell, cell);
                    return false;
                }
            }

            if (zone.Actors.Count > 0 && OverlapsActor(definition, anchor, turns, zone))
                return Fail(PlacementFailureCode.ActorOverlap, "Character in placement area.", out failure);

            return true;
        }

        private bool OverlapsActor(FurnitureDefinition definition, Vector3Int anchor, int turns, SimulationZone zone)
        {
            var rotation = Quaternion.Euler(0, turns * 90, 0);
            var position = CellLocalCenter(anchor) - rotation * definition.Pivot * CellSize - zone.LocalOrigin;
            var root = definition.Prefab.transform;
            root.GetComponentsInChildren(false, placementBoxes);
            foreach (var box in placementBoxes)
            {
                if (!box.enabled || box.isTrigger)
                    continue;

                var center = root.InverseTransformPoint(box.transform.TransformPoint(box.center)) * CellSize;
                var scale = box.transform.lossyScale;
                var size = Vector3.Scale(box.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                var inverse = Quaternion.Inverse(rotation * Quaternion.Inverse(root.rotation) * box.transform.rotation);
                foreach (var actor in zone.Actors)
                {
                    var body = actor.Body;
                    var point = inverse * (actor.SpacePosition + body.center - position - rotation * center);
                    // Extend the upright furniture box by the capsule's straight section.
                    var bounds = new Bounds(Vector3.zero, size * CellSize);
                    bounds.Expand(Vector3.up * Mathf.Max(0, body.height - 2 * body.radius));
                    if (bounds.SqrDistance(point) < body.radius * body.radius - .00001f)
                        return true;
                }
            }

            return false;
        }

        public bool TryCreate(FurnitureDefinition definition, Vector3Int anchor, int turns,
            SimulationZone zone, out FurniturePlacement item, out PlacementFailure failure)
        {
            item = null;
            if (!CheckPlacement(definition, anchor, turns, zone, null, out failure))
                return false;
            GameObject staging = null;
            try
            {
                changing = true;
                staging = FurnitureObjects.CreateStaging();
                item = FurnitureObjects.PrepareCreate(definition, staging.transform);
            }
            catch (Exception exception)
            {
                if (staging)
                {
                    FurnitureObjects.DestroyOwned(staging);
                }

                item = null;
                return Fail(PlacementFailureCode.ObjectPreparationFailed, exception.Message, out failure);
            }
            finally
            {
                changing = false;
            }
            string id = Guid.NewGuid().ToString("N");
            if (!CommitPlacement(item, id, definition, anchor, turns, zone, true, out failure))
            {
                FurnitureObjects.DestroyOwned(item.gameObject);
                FurnitureObjects.DestroyOwned(staging);
                item = null;
                return false;
            }
            FurnitureObjects.DestroyOwned(staging);
            return true;
        }

        public bool TryMove(string instanceId, Vector3Int anchor, int turns,
            SimulationZone zone, out PlacementFailure failure)
        {
            if (!ReadyForChange(out failure))
                return false;
            if (!objects.TryGet(instanceId, out var item) || !item)
                return Fail(PlacementFailureCode.UnknownInstance, "Unknown furniture instance.", out failure);
            return CommitPlacement(item, instanceId, item.Definition, anchor, turns, zone, false, out failure);
        }

        private bool CommitPlacement(FurniturePlacement item, string id, FurnitureDefinition definition,
            Vector3Int anchor, int turns, SimulationZone zone, bool activate, out PlacementFailure failure)
        {
            if (!ReadyForChange(out failure))
                return false;
            if (!definition)
                return Fail(PlacementFailureCode.InvalidDefinition, "Furniture definition is missing.", out failure);
            if (item.Owner && item.Owner != this)
                return Fail(PlacementFailureCode.ForeignOwner, "Furniture belongs to another Grid.", out failure);
            if (objects.TryGet(id, out var duplicate) && duplicate != item)
                return Fail(PlacementFailureCode.DuplicateId, "Duplicate furniture instance_id.", out failure);
            state.TryGet(id, out var previous);
            if (previous != null && previous.TypeId != definition.TypeId)
                return Fail(PlacementFailureCode.InvalidDefinition, "Moving furniture cannot change type.", out failure);
            if (!CheckPlacement(definition, anchor, turns, zone, previous?.InstanceId, out failure))
                return false;
            if (previous != null && previous.Anchor == anchor && previous.Turns == turns && previous.ZoneId == zone.Id)
                return true;
            var next = new FurnitureState.Entry(id, definition.TypeId, zone.Id, anchor, turns, placementBuffer);
            var pose = new FurnitureObjects.Pose(item);
            bool committed = false;
            var oldZone = item.Zone;
            changing = true;
            try
            {
                try
                {
                    if (previous == null)
                        objects.Bind(this, item, next, definition, zone);
                    else
                        objects.Relocate(this, item, next, zone);
                    if (item.Machine is StorageStateMachine box && box.Number == 0)
                    {
                        var taken = new HashSet<int>();
                        foreach (var placed in Furniture)
                            if (placed.Machine is StorageStateMachine other && other != box)
                                taken.Add(other.Number);
                        box.Initialize(taken, null);
                        box.AttachStorage();
                    }
                    state.Commit(next);
                    committed = true;
                    if (activate)
                    {
                        item.gameObject.SetActive(true);
                    }
                    Physics.SyncTransforms();
                }
                catch (Exception exception)
                {
                    if (previous == null)
                    {
                        objects.Unbind(id);
                        state.Remove(id);
                    }
                    else
                    {
                        if (committed)
                            state.Commit(previous);
                        item.SetLocation(previous, oldZone);
                    }
                    pose.Restore(item);
                    Physics.SyncTransforms();
                    return Fail(PlacementFailureCode.ObjectPreparationFailed, exception.Message, out failure);
                }
                if (previous == null)
                    Stock.Register(item);
                else
                {
                    item.Machine?.Relocated();
                    Stock.Manager?.Changed(item);
                }
                var kind = previous == null ? FurnitureChangeKind.Create : FurnitureChangeKind.Move;
                if (previous != null && previous.ZoneId != next.ZoneId)
                {
                    NotifyGeometryChanged(kind, previous.ZoneId);
                }

                NotifyGeometryChanged(kind, next.ZoneId);
                failure = default;
                return true;
            }
            finally
            {
                changing = false;
            }
        }

        public bool TryRemove(string instanceId, out PlacementFailure failure)
        {
            if (!ReadyForChange(out failure))
                return false;
            if (!objects.TryGet(instanceId, out var item) || !item)
                return Fail(PlacementFailureCode.UnknownInstance, "Unknown furniture instance.", out failure);
            if (item.HasStock)
                return Fail(PlacementFailureCode.StorageNotEmpty, "Empty the storage before removal.", out failure);
            var go = item.gameObject;
            RemoveRegistered(instanceId, item);
            FurnitureObjects.DestroyOwned(go);
            return true;
        }

        internal void NotifyFurnitureDestroyed(string id, FurniturePlacement item)
        {
            if (changing || !objects.TryGet(id, out var registered) || !ReferenceEquals(registered, item))
                return;
            RemoveRegistered(id, item);
        }

        private void RemoveRegistered(string id, FurniturePlacement item)
        {
            state.TryGet(id, out var previous);
            changing = true;
            try
            {
                Stock.Unregister(item);
                state.Remove(id);
                objects.Unbind(id);
                if (item)
                {
                    item.gameObject.SetActive(false);
                    Physics.SyncTransforms();
                }
                NotifyGeometryChanged(FurnitureChangeKind.Remove, previous.ZoneId);
                NotifyRemoved(item);
            }
            finally
            {
                changing = false;
            }
        }

        public void ReleaseSpaces()
        {
            placementBoxes.Clear();
            if (changing)
            {
                throw new InvalidOperationException("Cannot release spaces during a furniture change.");
            }

            if (!FurnitureReady && loadedZones.Count == 0)
                return;
            changing = true;
            try
            {
                FurnitureReady = false;
                Stock.Clear();
                objects.Release();
                state = new FurnitureState();
                loadedZones.Clear();
                cells.Clear();
                topology = null;
                Publish(FurnitureReset);
            }
            finally
            {
                changing = false;
            }
        }

        private bool ValidatePlacement(FurnitureDefinition definition, Vector3Int anchor, int turns,
            SimulationZone zone, List<Vector3Int> target, out string error)
        {
            bool valid = ValidatePlacementCells(definition, anchor, turns, zone, target, out var failure);
            error = valid ? null : failure.Message;
            return valid;
        }

        private bool ValidatePlacementCells(FurnitureDefinition definition, Vector3Int anchor, int turns,
            SimulationZone zone, List<Vector3Int> target, out PlacementFailure failure)
        {
            target.Clear();
            failure = default;
            if (!definition || !catalog || !catalog.TryGet(definition.TypeId, out var known) || known != definition)
            {
                failure = new PlacementFailure(PlacementFailureCode.InvalidDefinition, "Definition is not in the furniture catalog.");
                return false;
            }
            if (turns < 0 || turns > 3)
            {
                failure = new PlacementFailure(PlacementFailureCode.InvalidRotation, "Rotation must be between 0 and 3.");
                return false;
            }
            if (!IsLoadedZone(zone))
            {
                failure = new PlacementFailure(PlacementFailureCode.UnknownZone, "Zone does not belong to this Grid.");
                return false;
            }
            definition.GetOccupiedCells(anchor, turns, target);
            if (target.Count == 0)
            {
                failure = new PlacementFailure(PlacementFailureCode.InvalidDefinition, "Empty furniture footprint.");
                return false;
            }
            foreach (var cell in target)
            {
                if (!Topology.ContainsInZone(cell, zone.Id))
                {
                    failure = new PlacementFailure(PlacementFailureCode.OutsideGrid, "Cell outside the specified Zone's placement area: " + cell, cell);
                    return false;
                }
            }

            return true;
        }

        private sealed class PreparedFurniture
        {
            public FurnitureState.Entry Entry;
            public FurnitureRecord Snapshot;
            public FurnitureDefinition Definition;
            public SimulationZone Zone;
            public FurniturePlacement Item;
        }

        public FurnitureLayout CaptureLayout()
        {
            if (!FurnitureReady)
            {
                throw new InvalidOperationException("Furniture is not initialized.");
            }

            var layout = new FurnitureLayout
            {
                version = 2, owner_id = ownerId, recipeVersion = KnownRecipes == null ? 0 : 1,
                recipes = KnownRecipes?.Capture()
            };
            foreach (var entry in state.Entries)
            {
                var record = new FurnitureRecord
                {
                    instance_id = entry.InstanceId,
                    type_id = entry.TypeId,
                    zone_id = entry.ZoneId,
                    anchor = entry.Anchor,
                    turns = entry.Turns
                };
                if (!TryGetFurniture(entry.InstanceId, out var item) || !item)
                    throw new InvalidOperationException("Missing furniture instance.");
                item.Machine?.Capture(record);
                layout.furniture.Add(record);
            }

            layout.furniture.Sort((a, b) => string.CompareOrdinal(a.instance_id, b.instance_id));
            return layout;
        }

        private bool BuildRestorePlan(FurnitureLayout layout, out List<PreparedFurniture> plan,
            out FurnitureState candidate, out string error, bool restoringInventory = false)
        {
            plan = new List<PreparedFurniture>();
            candidate = new FurnitureState();
            error = null;
            if (layout == null || layout.version is not (1 or 2) || layout.furniture == null ||
                string.IsNullOrWhiteSpace(ownerId) || layout.owner_id != ownerId || loadedZones.Count == 0)
            {
                error = "Unsupported layout, owner mismatch, or Zones not loaded.";
                return false;
            }
            if (!catalog)
            {
                error = "Furniture catalog missing.";
                return false;
            }
            if (!catalog.Validate(out error))
                return false;
            var target = new List<Vector3Int>();
            if (layout.recipeVersion is < 0 or > 1 || layout.recipeVersion == 1 &&
                (layout.recipes == null || layout.recipes.Exists(id => !catalog.Recipes.Find(id)) ||
                new HashSet<string>(layout.recipes).Count != layout.recipes.Count))
            {
                error = "Invalid recipe discoveries.";
                return false;
            }
            var workers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in layout.furniture)
            {
                if (record == null || string.IsNullOrWhiteSpace(record.instance_id) ||
                    candidate.TryGet(record.instance_id, out _))
                {
                    error = "Missing or duplicate instance_id.";
                    return false;
                }
                if (!catalog.TryGet(record.type_id, out var definition))
                {
                    error = "Unknown type_id: " + record.type_id;
                    return false;
                }
                if (layout.version == 2 && (!record.ValidState(definition, workers) ||
                    !CookingRecord.Validate(record, definition, catalog.Recipes, layout)))
                {
                    error = "Invalid furniture state: " + record.instance_id;
                    return false;
                }
                if (!TryGetZone(record.zone_id, out var zone))
                {
                    error = "Unknown zone_id: " + record.zone_id;
                    return false;
                }
                if (!ValidatePlacement(definition, record.anchor, record.turns, zone, target, out error))
                    return false;
                foreach (var cell in target)
                {
                    if (!candidate.CanOccupy(cell, null))
                    {
                        error = "Overlapping restored cells: " + cell;
                        return false;
                    }
                }

                var entry = new FurnitureState.Entry(record.instance_id, record.type_id,
                    record.zone_id, record.anchor, record.turns, target);
                candidate.Commit(entry);
                plan.Add(new PreparedFurniture
                {
                    Entry = entry, Definition = definition, Zone = zone,
                    Snapshot = layout.version == 2 ? record : null
                });
            }
            if (FurnitureReady && !restoringInventory)
            {
                foreach (var current in Furniture)
                {
                    if (current.HasStock &&
                        (!candidate.TryGet(current.InstanceId, out var next) || next.TypeId != current.Definition.TypeId))
                    {
                        error = "Cannot replace occupied storage: " + current.InstanceId;
                        return false;
                    }
                }
            }
            return true;
        }

        public bool ValidateLayout(FurnitureLayout layout, out string error) =>
            BuildRestorePlan(layout, out _, out _, out error);

        public void RegisterInitialFurniture(IEnumerable<SimulationZone> zones)
        {
            if (changing || FurnitureReady)
            {
                throw new InvalidOperationException("Furniture is already initialized or changing.");
            }

            var layout = new FurnitureLayout { owner_id = ownerId };
            var initial = new List<FurniturePlacement>();
            foreach (var zone in zones)
            {
                if (!IsLoadedZone(zone))
                {
                    throw new InvalidOperationException("Initial furniture Zone is not loaded.");
                }

                foreach (var item in zone.GetComponentsInChildren<FurniturePlacement>(true))
                {
                    if (item.Owner && item.Owner != this)
                    {
                        throw new InvalidOperationException("Initial furniture belongs to another Grid.");
                    }

                    string id = string.IsNullOrWhiteSpace(item.InstanceId) ? Guid.NewGuid().ToString("N") : item.InstanceId;
                    initial.Add(item);
                    layout.furniture.Add(new FurnitureRecord
                    {
                        instance_id = id,
                        type_id = item.TypeId,
                        zone_id = zone.Id,
                        anchor = item.Anchor,
                        turns = item.Turns
                    });
                }
            }
            if (!BuildRestorePlan(layout, out var plan, out var candidate, out var error))
            {
                throw new InvalidOperationException(error);
            }

            for (int i = 0; i < plan.Count; i++)
            {
                if (initial[i].Definition != plan[i].Definition)
                {
                    throw new InvalidOperationException("Initial furniture definition is not the catalog entry.");
                }

                plan[i].Item = initial[i];
            }
            if (!CommitReplacement(plan, candidate, false, out error))
            {
                throw new InvalidOperationException(error);
            }
        }

        public bool TryRestoreLayout(FurnitureLayout layout, out string error) =>
            TryRestoreLayout(layout, null, out error);

        internal bool TryRestoreLayout(FurnitureLayout layout, Ships.ShipInstance.RestorePlan restore, out string error)
        {
            error = null;
            if (!Application.isPlaying)
            {
                error = "Restore is a runtime operation.";
                return false;
            }
            if (!ReadyForChange(out var failure))
            {
                error = failure.Message;
                return false;
            }
            if (!BuildRestorePlan(layout, out var plan, out var candidate, out error, restore != null))
                return false;
            GameObject staging = null;
            changing = true;
            try
            {
                staging = FurnitureObjects.CreateStaging();
                foreach (var prepared in plan)
                {
                    prepared.Item = FurnitureObjects.PrepareCreate(prepared.Definition, staging.transform);
                }
            }
            catch (Exception exception)
            {
                if (staging)
                {
                    FurnitureObjects.DestroyOwned(staging);
                }

                error = "Furniture preparation failed; existing layout retained: " + exception.Message;
                return false;
            }
            finally
            {
                changing = false;
            }
            bool success = CommitReplacement(plan, candidate, true, out error, restore, layout);
            if (!success)
            {
                foreach (var prepared in plan)
                {
                    if (prepared.Item)
                    {
                        FurnitureObjects.DestroyOwned(prepared.Item.gameObject);
                    }
                }
            }

            FurnitureObjects.DestroyOwned(staging);
            return success;
        }

        private bool CommitReplacement(List<PreparedFurniture> plan, FurnitureState candidate,
            bool replaceExisting, out string error, Ships.ShipInstance.RestorePlan restore = null,
            FurnitureLayout layout = null)
        {
            error = null;
            var previousObjects = objects;
            var previousState = state;
            bool wasReady = FurnitureReady;
            var replacement = new FurnitureObjects();
            var poses = new List<(FurniturePlacement item, FurnitureObjects.Pose pose)>();
            foreach (var prepared in plan)
            {
                poses.Add((prepared.Item, new FurnitureObjects.Pose(prepared.Item)));
            }

            var previous = new List<(FurniturePlacement item, FurnitureObjects.Pose pose)>();
            foreach (var item in previousObjects.Items)
            {
                if (item)
                {
                    previous.Add((item, new FurnitureObjects.Pose(item)));
                }
            }

            changing = true;
            try
            {
                try
                {
                    foreach (var prepared in plan)
                    {
                        if (restore != null && prepared.Definition.StorageSlots > 0)
                        {
                            prepared.Item.RetainStorage(restore.Stores.Storage(prepared.Entry.InstanceId, prepared.Definition.PrimaryKey),
                                prepared.Definition is not CookingDefinition ? null : restore.Stores.Storage(prepared.Entry.InstanceId, CookingDefinition.FoodKey));
                        }
                        else if (replaceExisting && prepared.Definition.StorageSlots > 0 &&
                            previousObjects.TryGet(prepared.Entry.InstanceId, out var prior) &&
                            prior.Definition == prepared.Definition)
                        {
                            prepared.Item.RetainStorage(prior.Storage, prior.FoodStorage);
                            if (prior.Machine is StorageStateMachine oldBox && prepared.Snapshot == null)
                            {
                                prepared.Snapshot = new FurnitureRecord();
                                oldBox.Capture(prepared.Snapshot);
                            }
                        }
                        replacement.Bind(this, prepared.Item, prepared.Entry, prepared.Definition, prepared.Zone);
                    }

                    var numbers = new HashSet<int>();
                    foreach (var prepared in plan)
                        if (prepared.Item.Machine is StorageStateMachine box && prepared.Snapshot?.storageNumber > 0)
                            box.Initialize(numbers, prepared.Snapshot);
                    foreach (var prepared in plan)
                        if (prepared.Item.Machine is StorageStateMachine box && box.Number == 0)
                            box.Initialize(numbers, prepared.Snapshot);

                    if (replaceExisting)
                    {
                        foreach (var old in previous)
                        {
                            old.item.gameObject.SetActive(false);
                        }
                    }

                    state = candidate;
                    objects = replacement;
                    FurnitureReady = true;
                    if (replaceExisting)
                    {
                        foreach (var prepared in plan)
                        {
                            prepared.Item.gameObject.SetActive(true);
                        }
                    }

                    Physics.SyncTransforms();
                    if (replaceExisting)
                    {
                        var actors = new Dictionary<string, Movement.PlanarActor>();
                        if (restore?.People != null)
                            restore.People.BindActors(actors);
                        else
                        {
                            foreach (var space in loadedZones.Values)
                            {
                                foreach (var actor in space.Actors)
                                {
                                    if (actor && actor.MovementReady && actor.Human != null)
                                        actors.Add(actor.Human.Id, actor);
                                }
                            }
                        }
                        foreach (var prepared in plan)
                        {
                            if (prepared.Snapshot != null)
                                prepared.Item.RestoreWork(prepared.Snapshot, actors);
                        }
                        restore?.ValidateWorkers(actors);
                    }
                }
                catch (Exception exception)
                {
                    state = previousState;
                    objects = previousObjects;
                    FurnitureReady = wasReady;
                    replacement.Release();
                    foreach (var saved in poses)
                    {
                        if (saved.item)
                        {
                            saved.pose.Restore(saved.item);
                        }
                    }

                    foreach (var old in previous)
                    {
                        if (old.item)
                        {
                            old.pose.Restore(old.item);
                        }
                    }

                    Physics.SyncTransforms();
                    error = "Furniture replacement failed; existing layout retained: " + exception.Message;
                    return false;
                }
                Stock.Clear();
                Stock.Manager ??= new Ships.TransportManager(Stock);
                previousObjects.Release();
                foreach (var prepared in plan)
                {
                    if (prepared.Item.Machine is StorageStateMachine box)
                        box.AttachStorage();
                    Stock.Register(prepared.Item);
                }
                if (replaceExisting)
                {
                    if (restore != null)
                        restore.Commit();
                    else
                    {
                        if (layout.recipeVersion == 1)
                            KnownRecipes?.Restore(layout.recipes);
                        foreach (var prepared in plan)
                            prepared.Item.Machine?.AttachWorkers();
                    }

                    foreach (var zoneId in previousState.FindChangedZones(candidate))
                    {
                        NotifyGeometryChanged(FurnitureChangeKind.ReplaceAll, zoneId);
                    }

                    foreach (var old in previous)
                    {
                        if (old.item)
                        {
                            FurnitureObjects.DestroyOwned(old.item.gameObject);
                        }
                    }
                }

                Publish(FurnitureReset);
                return true;
            }
            finally
            {
                changing = false;
            }
        }

        public Vector3 LocalOrigin => localOrigin;
        public float CellSize => cellSize;
        public IReadOnlyList<Cell> Cells => Topology.Cells;

        private void OnValidate()
        {
            cellSize = Mathf.Max(.01f, cellSize);
            if (!Application.isPlaying)
            {
                topology = null;
            }
        }

        public bool TryGetRegion(Vector3Int index, out string region) => Topology.TryGetRegion(index, out region);

        public Vector3 CellLocalCenter(Vector3Int index) => localOrigin + ((Vector3)index + Vector3.one * .5f) * cellSize;

        public Vector3 CellWorldCenter(Vector3Int index) => transform.TransformPoint(CellLocalCenter(index));

        public Vector3Int WorldToCell(Vector3 world) => Vector3Int.FloorToInt((transform.InverseTransformPoint(world) - localOrigin) / cellSize);

        public void LoadPlatforms(IEnumerable<SimulationZone> platforms)
        {
            if (FurnitureReady || changing)
            {
                throw new InvalidOperationException("Release spaces before reloading Grid topology.");
            }

            var candidateZones = new Dictionary<string, SimulationZone>(StringComparer.Ordinal);
            var combined = new Dictionary<Vector3Int, string>();
            var owners = new Dictionary<Vector3Int, string>();
            foreach (var platform in platforms)
            {
                if (!platform || string.IsNullOrWhiteSpace(platform.Id) || !candidateZones.TryAdd(platform.Id, platform))
                {
                    throw new InvalidOperationException("Missing or duplicate zone_id.");
                }

                var definitions = platform.GetComponentsInChildren<PlatformGridDefinition>(true);
                Vector3 offset = (platform.LocalOrigin - localOrigin) / cellSize;
                var integerOffset = Vector3Int.RoundToInt(offset);
                if ((offset - (Vector3)integerOffset).sqrMagnitude > .000001f)
                {
                    throw new InvalidOperationException("Platform origin must align with ship cells.");
                }

                foreach (var definition in definitions)
                {
                    foreach (var cell in definition.GetPlaceableCells(platform, cellSize))
                    {
                        var index = integerOffset + cell.index;
                        if (!combined.TryAdd(index, cell.region))
                        {
                            throw new InvalidOperationException("Overlapping platform cells: " + index);
                        }

                        owners.Add(index, platform.Id);
                    }
                }
            }
            var candidateCells = new List<Cell>(combined.Count);
            foreach (var pair in combined)
            {
                candidateCells.Add(new Cell(pair.Key, pair.Value));
            }

            var candidateTopology = new ShipGridTopology(candidateCells, owners);
            cells = candidateCells;
            loadedZones = candidateZones;
            topology = candidateTopology;
        }
    }
}
