using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.Grid
{
    // Authoritative serialized cells; hash lookup is derived once, never rebuilt for vessel movement.
    [DisallowMultipleComponent]
    public sealed partial class ShipCellGrid : MonoBehaviour
    {
        [Serializable] public struct Cell
        {
            public Vector3Int index;
            public string region;
            public Cell(Vector3Int index, string region) { this.index=index; this.region=region; }
        }
        [SerializeField] private Vector3 localOrigin;
        [SerializeField] private string ownerId;
        [SerializeField] private FurnitureCatalog catalog;
        public string OwnerId => ownerId;
        public FurnitureCatalog Catalog => catalog;
        public bool FurnitureReady { get; private set; }
        public event Action FurnitureReset;
        public event Action<FurniturePlacement> FurnitureRemoved;
        private readonly Dictionary<string, FurniturePlacement> byInstance = new(StringComparer.Ordinal);
        private readonly Dictionary<string, GreatVoyage.Zones.SimulationZone> loadedZones = new(StringComparer.Ordinal);
        private Dictionary<Vector3Int, GreatVoyage.Zones.SimulationZone> cellZones = new();
        public bool TryGetFurniture(string id, out FurniturePlacement item)
        { item = null; return id != null && byInstance.TryGetValue(id, out item); }
        [SerializeField, Min(.01f)] private float cellSize=.5f;
        [SerializeField, HideInInspector] private List<Cell> cells=new();
        private Dictionary<Vector3Int,string> regions;
        private readonly Dictionary<Vector3Int, FurniturePlacement> occupancy = new();
        private readonly HashSet<FurniturePlacement> furniture = new();
        public IEnumerable<FurniturePlacement> Furniture => furniture;
        public bool CanOccupy(Vector3Int cell, FurniturePlacement self = null) =>
            TryGetRegion(cell, out _) && (!occupancy.TryGetValue(cell, out var owner) || !owner || owner == self);
        public bool CanOccupyInZone(Vector3Int cell, GreatVoyage.Zones.SimulationZone zone, FurniturePlacement self = null) =>
            cellZones.TryGetValue(cell, out var owner) && owner == zone && CanOccupy(cell, self);

        public bool TryPlace(FurniturePlacement item, FurnitureDefinition definition, Vector3Int anchor,
            int turns, GreatVoyage.Zones.SimulationZone zone)
        {
            if (!item || !definition || !zone || (item.Owner && item.Owner != this)) return false;
            if (!catalog || !catalog.TryGet(definition.TypeId, out var known) || known != definition) return false;
            item.EnsureIdentity();
            if (byInstance.TryGetValue(item.InstanceId, out var duplicate) && duplicate != item) return false;
            var target = new List<Vector3Int>();
            if (!ValidatePlacement(definition, anchor, turns, zone, target, out _)) return false;
            foreach (var cell in target) if (!CanOccupy(cell, item)) return false;
            RemoveFurniture(item, false);
            item.SetState(this, definition, anchor, turns, zone, target.ToArray());
            ApplyFurniturePose(item, zone);
            foreach (var cell in target) occupancy[cell] = item;
            furniture.Add(item);
            byInstance[item.InstanceId] = item;
            return true;
        }
        public void ClearFurniture()
        {
            FurnitureReady = false;
            occupancy.Clear();
            furniture.Clear();
            byInstance.Clear();
            FurnitureReset?.Invoke();
        }

        public void RegisterInitialFurniture(IEnumerable<GreatVoyage.Zones.SimulationZone> zones)
        {
            var pending = new List<(FurniturePlacement item, GreatVoyage.Zones.SimulationZone zone, Vector3Int[] cells)>();
            var used = new HashSet<Vector3Int>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(ownerId)) throw new InvalidOperationException("Grid owner_id is required.");
            if (!catalog || !catalog.Validate(out _)) throw new InvalidOperationException("Valid furniture catalog is required.");
            foreach (var zone in zones)
            foreach (var item in zone.GetComponentsInChildren<FurniturePlacement>(true))
            {
                if (!item.Definition || !item.Definition.Prefab)
                    throw new InvalidOperationException("Furniture definition or prefab missing: " + item.name);
                var target = new List<Vector3Int>();
                item.EnsureIdentity();
                if (!ids.Add(item.InstanceId)) throw new InvalidOperationException("Duplicate instance_id: " + item.InstanceId);
                if (!catalog.TryGet(item.TypeId, out var known) || known != item.Definition)
                    throw new InvalidOperationException("Initial furniture not in catalog: " + item.TypeId);
                if (!ValidatePlacement(item.Definition, item.Anchor, item.Turns, zone, target, out var error))
                    throw new InvalidOperationException(error);
                foreach (var cell in target)
                    if (!TryGetRegion(cell, out _) || !used.Add(cell))
                        throw new InvalidOperationException("Invalid or overlapping initial furniture: " + item.name + " at " + cell);
                pending.Add((item, zone, target.ToArray()));
            }
            ClearFurniture();
            foreach (var entry in pending)
            {
                var item = entry.item;
                item.SetState(this, item.Definition, item.Anchor, item.Turns, entry.zone, entry.cells);
                ApplyFurniturePose(item, entry.zone);
                foreach (var child in item.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = GreatVoyage.Movement.PlanarActor.EquipmentLayer;
                foreach (var cell in entry.cells) occupancy.Add(cell, item);
                furniture.Add(item);
                byInstance.Add(item.InstanceId, item);
            }
            FurnitureReady = true;
            Physics.SyncTransforms();
        }
        private void ApplyFurniturePose(FurniturePlacement item, GreatVoyage.Zones.SimulationZone zone)
        {
            var rotation = Quaternion.Euler(0, item.Turns * 90, 0);
            var shipPosition = CellLocalCenter(item.Anchor) - rotation * item.Definition.Pivot * cellSize;
            item.transform.SetParent(zone.transform, false);
            item.transform.localPosition = shipPosition - zone.LocalOrigin;
            item.transform.localRotation = rotation;
            item.transform.localScale = Vector3.one * cellSize;
        }
        public void RemoveFurniture(FurniturePlacement item) => RemoveFurniture(item, true);
        private void RemoveFurniture(FurniturePlacement item, bool notify)
        {
            if (!item) return;
            foreach (var cell in item.Cells)
                if (occupancy.TryGetValue(cell, out var owner) && owner == item) occupancy.Remove(cell);
            bool removed = furniture.Remove(item);
            if (item.InstanceId != null && byInstance.TryGetValue(item.InstanceId, out var known) && known == item)
                byInstance.Remove(item.InstanceId);
            if (removed && notify) FurnitureRemoved?.Invoke(item);
        }
        public Vector3 LocalOrigin => localOrigin;
        public float CellSize => cellSize;
        public IReadOnlyList<Cell> Cells => cells.AsReadOnly();
        private void OnValidate() { cellSize=Mathf.Max(.01f,cellSize); regions=null; }
        public bool TryGetRegion(Vector3Int index,out string region)
        {
            if(regions==null)
            {
                regions=new Dictionary<Vector3Int,string>(cells.Count);
                foreach(var cell in cells) regions.Add(cell.index,cell.region);
            }
            return regions.TryGetValue(index,out region);
        }
        public Vector3 CellLocalCenter(Vector3Int index) => localOrigin+((Vector3)index+Vector3.one*.5f)*cellSize;
        public Vector3 CellWorldCenter(Vector3Int index) => transform.TransformPoint(CellLocalCenter(index));
        public Vector3Int WorldToCell(Vector3 world) => Vector3Int.FloorToInt((transform.InverseTransformPoint(world)-localOrigin)/cellSize);

        public void LoadPlatforms(System.Collections.Generic.IEnumerable<GreatVoyage.Zones.SimulationZone> platforms)
        {
            var combined = new Dictionary<Vector3Int, string>();
            var owners = new Dictionary<Vector3Int, GreatVoyage.Zones.SimulationZone>();
            loadedZones.Clear();
            foreach (var platform in platforms)
            {
                if (string.IsNullOrWhiteSpace(platform.Id) || !loadedZones.TryAdd(platform.Id, platform))
                    throw new InvalidOperationException("Missing or duplicate zone_id.");
                var definitions = platform.GetComponentsInChildren<PlatformGridDefinition>(true);
                Vector3 offset = (platform.LocalOrigin - localOrigin) / cellSize;
                var integerOffset = Vector3Int.RoundToInt(offset);
                if ((offset - (Vector3)integerOffset).sqrMagnitude > .000001f)
                    throw new InvalidOperationException("Platform origin must align with ship cells.");
                foreach (var definition in definitions)
                foreach (var cell in definition.BakedCells)
                {
                    var index = integerOffset + cell.index;
                    if (!combined.TryAdd(index, cell.region))
                        throw new InvalidOperationException("Overlapping platform cells: " + index);
                    owners.Add(index, platform);
                }
            }
            cells.Clear();
            foreach (var pair in combined) cells.Add(new Cell(pair.Key, pair.Value));
            regions = combined;
            cellZones = owners;
        }
#if UNITY_EDITOR
        // Authoring only. Invalid cells impose no movement restriction.
        public bool EditBox(Vector3Int min,Vector3Int size,string region,bool remove,out string error)
        {
            error=null;
            if(Application.isPlaying) { error="Grid editing is disabled in Play Mode."; return false; }
            if(size.x<=0 || size.y<=0 || size.z<=0 || (double)size.x*size.y*size.z>100000)
            { error="Use positive dimensions, at most 100000 cells per edit."; return false; }
            if((long)min.x+size.x>int.MaxValue || (long)min.y+size.y>int.MaxValue || (long)min.z+size.z>int.MaxValue)
            { error="Cell range exceeds integer coordinates."; return false; }
            if(!remove && string.IsNullOrWhiteSpace(region)) { error="Region ID is required."; return false; }
            for(int x=0;x<size.x;x++) for(int y=0;y<size.y;y++) for(int z=0;z<size.z;z++)
            {
                var p=min+new Vector3Int(x,y,z);
                if(!remove && TryGetRegion(p,out var existing) && existing!=region)
                { error=$"Cell {p} belongs to region '{existing}'. Remove it explicitly before reassignment."; return false; }
            }
            var map=new Dictionary<Vector3Int,string>();
            foreach(var cell in cells) map.Add(cell.index,cell.region);
            for(int x=0;x<size.x;x++) for(int y=0;y<size.y;y++) for(int z=0;z<size.z;z++)
            {
                var p=min+new Vector3Int(x,y,z);
                if(remove) map.Remove(p); else map[p]=region;
            }
            cells.Clear();
            foreach(var pair in map) cells.Add(new Cell(pair.Key,pair.Value));
            cells.Sort((a,b)=> { int c=a.index.y.CompareTo(b.index.y); if(c!=0)return c; c=a.index.z.CompareTo(b.index.z); return c!=0?c:a.index.x.CompareTo(b.index.x); });
            regions=null;
            return true;
        }
#endif
    }
}



