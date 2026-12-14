using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Ships;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public sealed class FurnitureBuildValidation : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        public int callbackOrder => 0;
        private readonly HashSet<string> ownerIds = new(StringComparer.Ordinal);
        public static void ValidateCatalogs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:FurnitureCatalog"))
            {
                var catalog = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (!catalog.Validate(out var error)) throw new BuildFailedException(catalog.name + ": " + error);
            }
        }
        public void OnPreprocessBuild(BuildReport report) { ownerIds.Clear(); ValidateCatalogs(); }
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var grid in root.GetComponentsInChildren<ShipCellGrid>(true))
                {
                    if (!ownerIds.Add(grid.OwnerId ?? "") || string.IsNullOrWhiteSpace(grid.OwnerId))
                        throw new BuildFailedException("Missing/duplicate grid owner_id: " + scene.path);
                }
                foreach (var ship in root.GetComponentsInChildren<ShipInstance>(true)) ValidateShip(ship);
            }
        }
        public static void ValidateShip(ShipInstance ship)
        {
            var motion = ship.Carrier ? ship.Carrier.GetComponent<GreatVoyage.Movement.OceanMovingPlatform>() : null;
            if (motion && !EditorUtility.IsPersistent(ship) && !motion.ValidateConfiguration(out var motionError))
                throw new BuildFailedException(motionError);
            var data = new SerializedObject(ship);
            var grid = data.FindProperty("grid").objectReferenceValue as ShipCellGrid;
            if (!grid || !grid.Catalog || !grid.Catalog.Validate(out var error))
                throw new BuildFailedException("Ship furniture Grid/Catalog is invalid: " + ship.name);
            if (!ship.Definition) throw new BuildFailedException("Ship definition missing: " + ship.name);
            var errors = new List<string>();
            ship.Definition.Validate(errors);
            foreach (var space in ship.Definition.Spaces)
                if (space.prefab && !PrefabUtility.IsPartOfPrefabAsset(space.prefab))
                    errors.Add(space.type + ": assign a prefab asset, not a Scene object.");
            if (errors.Count != 0) throw new BuildFailedException(string.Join("\n", errors));
            var valid = new Dictionary<Vector3Int, string>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var used = new HashSet<Vector3Int>();
            var zoneIds = new HashSet<string>(StringComparer.Ordinal);
            var target = new List<Vector3Int>();
            foreach (var space in ship.Definition.Spaces)
            {
                var zone = space.prefab.Zone;
                if (!zoneIds.Add(zone.Id)) throw new BuildFailedException("Duplicate zone_id: " + zone.Id);
                var offset = (zone.LocalOrigin - grid.LocalOrigin) / grid.CellSize;
                var integer = Vector3Int.RoundToInt(offset);
                if ((offset - (Vector3)integer).sqrMagnitude > .000001f)
                    throw new BuildFailedException("Misaligned Grid: " + zone.Id);
                foreach (var definition in zone.GetComponentsInChildren<PlatformGridDefinition>(true))
                    foreach (var cell in definition.BakedCells)
                        if (!valid.TryAdd(integer + cell.index, zone.Id))
                            throw new BuildFailedException("Overlapping Grid Cell: " + cell.index);
            }
            foreach (var space in ship.Definition.Spaces)
                foreach (var item in space.prefab.GetComponentsInChildren<FurniturePlacement>(true))
                {
                    if (!string.IsNullOrWhiteSpace(item.InstanceId) && !ids.Add(item.InstanceId))
                        throw new BuildFailedException("Duplicate authored furniture ID: " + item.InstanceId);
                    if (!item.Definition || !grid.Catalog.TryGet(item.TypeId, out var definition) || definition != item.Definition)
                        throw new BuildFailedException("Initial furniture not in Catalog: " + item.name);
                    if (item.Turns < 0 || item.Turns > 3) throw new BuildFailedException("Invalid furniture rotation.");
                    definition.GetOccupiedCells(item.Anchor, item.Turns, target);
                    if (target.Count == 0) throw new BuildFailedException("Empty furniture footprint.");
                    foreach (var cell in target)
                        if (!valid.TryGetValue(cell, out var zoneId) || zoneId != space.prefab.Zone.Id || !used.Add(cell))
                            throw new BuildFailedException("Invalid/overlapping initial furniture Cell: " + cell);
                }
        }
    }
}
