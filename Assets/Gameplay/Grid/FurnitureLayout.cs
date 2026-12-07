using System;
using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Grid
{
    [Serializable]
    public sealed class FurnitureLayout
    {
        public int version = 1;
        public string owner_id;
        public List<FurnitureRecord> furniture = new();
    }

    [Serializable]
    public sealed class FurnitureRecord
    {
        public string instance_id;
        public string type_id;
        public string zone_id;
        public Vector3Int anchor;
        public int turns;
    }

    public sealed partial class ShipCellGrid
    {
        private struct RestoreEntry
        {
            public FurnitureRecord record;
            public FurnitureDefinition definition;
            public SimulationZone zone;
            public Vector3Int[] cells;
        }
        private bool ValidatePlacement(FurnitureDefinition definition, Vector3Int anchor, int turns,
            SimulationZone zone, List<Vector3Int> target, out string error)
        {
            error = null;
            if (!definition || turns < 0 || turns > 3 || !zone ||
                !loadedZones.TryGetValue(zone.Id, out var loaded) || loaded != zone)
            { error = "Invalid definition, rotation, or Zone."; return false; }
            definition.GetOccupiedCells(anchor, turns, target);
            if (target.Count == 0) { error = "Empty furniture footprint."; return false; }
            foreach (var cell in target)
                if (!TryGetRegion(cell, out _) || !cellZones.TryGetValue(cell, out var cellZone) || cellZone != zone)
                { error = "Cell outside the specified Zone's placement area: " + cell; return false; }
            return true;
        }

        public FurnitureLayout CaptureLayout()
        {
            if (!FurnitureReady) throw new InvalidOperationException("Furniture is not initialized.");
            var result = new FurnitureLayout { owner_id = ownerId };
            foreach (var item in furniture)
                result.furniture.Add(new FurnitureRecord { instance_id = item.InstanceId, type_id = item.TypeId,
                    zone_id = item.Zone.Id, anchor = item.Anchor, turns = item.Turns });
            result.furniture.Sort((a, b) => string.CompareOrdinal(a.instance_id, b.instance_id));
            return result;
        }

        public bool ValidateLayout(FurnitureLayout layout, out string error) => BuildRestorePlan(layout, out _, out error);

        private bool BuildRestorePlan(FurnitureLayout layout, out List<RestoreEntry> pending, out string error)
        {
            pending = new List<RestoreEntry>();
            error = null;
            if (layout == null || layout.version != 1 || layout.furniture == null ||
                string.IsNullOrWhiteSpace(ownerId) || layout.owner_id != ownerId || loadedZones.Count == 0)
            { error = "Unsupported layout, owner mismatch, or Zones not loaded."; return false; }
            if (!catalog) { error = "Furniture catalog missing."; return false; }
            if (!catalog.Validate(out error)) return false;
            var used = new HashSet<Vector3Int>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var target = new List<Vector3Int>();
            foreach (var record in layout.furniture)
            {
                if (record == null || string.IsNullOrWhiteSpace(record.instance_id) || !ids.Add(record.instance_id))
                { error = "Missing or duplicate instance_id."; return false; }
                if (!catalog.TryGet(record.type_id, out var definition))
                { error = "Unknown type_id: " + record.type_id; return false; }
                if (record.zone_id == null || !loadedZones.TryGetValue(record.zone_id, out var zone))
                { error = "Unknown zone_id: " + record.zone_id; return false; }
                if (!ValidatePlacement(definition, record.anchor, record.turns, zone, target, out error)) return false;
                foreach (var cell in target)
                    if (!used.Add(cell)) { error = "Overlapping restored cells: " + cell; return false; }
                pending.Add(new RestoreEntry { record = record, definition = definition, zone = zone, cells = target.ToArray() });
            }
            return true;
        }

        // No disk I/O or save-slot policy here. Call after loading the owner's Zones/Grid.
        public bool TryRestoreLayout(FurnitureLayout layout, out string error)
        {
            if (!Application.isPlaying) { error = "Restore is a runtime operation."; return false; }
            if (!FurnitureReady) { error = "Furniture is not initialized."; return false; }
            if (!BuildRestorePlan(layout, out var pending, out error)) return false;

            // Prepare inactive objects before changing authoritative occupancy or existing furniture.
            var staging = new GameObject("Furniture restore staging");
            staging.SetActive(false);
            var prepared = new List<FurniturePlacement>();
            try
            {
                foreach (var entry in pending)
                {
                    var go = Instantiate(entry.definition.Prefab, staging.transform);
                    go.SetActive(false);
                    var item = go.GetComponent<FurniturePlacement>();
                    if (!item) item = go.AddComponent<FurniturePlacement>();
                    item.RestoreIdentity(entry.record.instance_id);
                    item.SetState(this, entry.definition, entry.record.anchor, entry.record.turns, entry.zone, entry.cells);
                    foreach (var child in go.GetComponentsInChildren<Transform>(true))
                        child.gameObject.layer = GreatVoyage.Movement.PlanarActor.EquipmentLayer;
                    foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
                        renderer.forceRenderingOff = !entry.zone.IsVisible;
                    prepared.Add(item);
                }
            }
            catch (Exception exception)
            {
                Destroy(staging);
                error = "Furniture preparation failed; existing layout retained: " + exception.Message;
                return false;
            }

            var previous = new List<FurniturePlacement>(furniture);
            ClearFurniture();
            foreach (var item in previous) if (item) item.gameObject.SetActive(false);
            foreach (var item in prepared)
            {
                ApplyFurniturePose(item, item.Zone);
                foreach (var cell in item.Cells) occupancy.Add(cell, item);
                furniture.Add(item);
                byInstance.Add(item.InstanceId, item);
            }
            foreach (var item in prepared) item.gameObject.SetActive(true);
            FurnitureReady = true;
            foreach (var item in previous) if (item) Destroy(item.gameObject);
            Destroy(staging);
            Physics.SyncTransforms();
            NotifyGeometryChanged(null);
            return true;
        }
    }
}
