using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Movement;
using GreatVoyage.Navigation;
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
        private readonly HashSet<string> ownerIds = new(StringComparer.Ordinal);

        public int callbackOrder => 0;

        public static void ValidateCatalogs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:FurnitureCatalog"))
            {
                var catalog = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (!catalog)
                {
                    throw new BuildFailedException("Cannot load FurnitureCatalog: " + guid);
                }

                if (!catalog.Validate(out var error))
                {
                    throw new BuildFailedException(catalog.name + ": " + error);
                }
            }
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            ownerIds.Clear();
            ValidateCatalogs();
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null)
                return;
            ValidateScene(scene);
        }

        internal void ValidateScene(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var grid in root.GetComponentsInChildren<ShipCellGrid>(true))
                {
                    if (string.IsNullOrWhiteSpace(grid.OwnerId) || !ownerIds.Add(grid.OwnerId))
                    {
                        throw new BuildFailedException("Missing/duplicate grid owner_id: " + scene.path);
                    }
                }

                foreach (var ship in root.GetComponentsInChildren<ShipInstance>(true))
                {
                    ValidateShip(ship);
                }
            }
        }

        public static void ValidateShip(ShipInstance ship)
        {
            if (!ship || !ship.Carrier || (ship.Carrier.lossyScale - Vector3.one).sqrMagnitude > .000001f)
            {
                throw new BuildFailedException("Ship needs a unit-scale carrier.");
            }

            var motion = ship.Carrier.GetComponent<OceanMovingPlatform>();
            if (motion && !EditorUtility.IsPersistent(ship) && !motion.ValidateConfiguration(out var motionError))
            {
                throw new BuildFailedException(ship.name + ": " + motionError);
            }

            using var data = new SerializedObject(ship);
            var grid = data.FindProperty("grid").objectReferenceValue as ShipCellGrid;
            if (!grid || grid.transform != ship.Carrier || !float.IsFinite(grid.CellSize) || grid.CellSize <= 0)
            {
                throw new BuildFailedException("Invalid ship grid or carrier: " + ship.name);
            }

            if (!grid.Catalog || !grid.Catalog.Validate(out _))
            {
                throw new BuildFailedException("Ship furniture catalog is invalid: " + ship.name);
            }

            var profile = data.FindProperty("movementProfile").objectReferenceValue as ActorMovementProfile;
            if (!profile || !profile.Validate(out _))
            {
                throw new BuildFailedException("Invalid movement profile: " + ship.name);
            }

            ValidateNavigation(ship, grid);
            ValidateSpaces(ship, grid);
        }

        private static void ValidateNavigation(ShipInstance ship, ShipCellGrid grid)
        {
            if (!ship.TryGetComponent<SpaceNavigation>(out var navigation))
            {
                throw new BuildFailedException("Missing SpaceNavigation: " + ship.name);
            }

            if (!ship.TryGetComponent<PlacementSession>(out var session))
                return;

            using var data = new SerializedObject(session);
            if (data.FindProperty("grid").objectReferenceValue != grid ||
                data.FindProperty("navigation").objectReferenceValue != navigation)
            {
                throw new BuildFailedException("PlacementSession must use its own grid and navigation: " + ship.name);
            }
        }

        private static void ValidateSpaces(ShipInstance ship, ShipCellGrid grid)
        {
            if (!ship.Definition)
            {
                throw new BuildFailedException("Ship definition missing: " + ship.name);
            }

            var errors = new List<string>();
            ship.Definition.Validate(errors);
            foreach (var space in ship.Definition.Spaces)
            {
                if (space.prefab && !PrefabUtility.IsPartOfPrefabAsset(space.prefab))
                {
                    errors.Add(space.type + ": assign a prefab asset, not a Scene object.");
                }
            }

            if (errors.Count != 0)
            {
                throw new BuildFailedException(string.Join("\n", errors));
            }

            var spaces = ship.Definition.Spaces;
            var valid = CollectCells(spaces, grid);
            ValidateInitialFurniture(spaces, grid.Catalog, valid);
        }

        private static Dictionary<Vector3Int, string> CollectCells(IReadOnlyList<ShipDefinition.Space> spaces, ShipCellGrid grid)
        {
            var valid = new Dictionary<Vector3Int, string>();
            var zoneIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var space in spaces)
            {
                var zone = space.prefab.Zone;
                if (string.IsNullOrWhiteSpace(zone.Id) || !zoneIds.Add(zone.Id))
                {
                    throw new BuildFailedException("Missing or duplicate zone_id: " + zone.Id);
                }

                var offset = (zone.LocalOrigin - grid.LocalOrigin) / grid.CellSize;
                var integer = Vector3Int.RoundToInt(offset);
                if (!float.IsFinite(offset.sqrMagnitude) || (offset - (Vector3)integer).sqrMagnitude > .000001f)
                {
                    throw new BuildFailedException("Misaligned Grid: " + zone.Id);
                }

                foreach (var definition in zone.GetComponentsInChildren<PlatformGridDefinition>(true))
                {
                    foreach (var cell in definition.GetPlaceableCells(zone, grid.CellSize))
                    {
                        if (!valid.TryAdd(integer + cell.index, zone.Id))
                        {
                            throw new BuildFailedException("Overlapping Grid Cell: " + cell.index);
                        }
                    }
                }
            }

            return valid;
        }

        private static void ValidateInitialFurniture(IReadOnlyList<ShipDefinition.Space> spaces,
            FurnitureCatalog catalog, Dictionary<Vector3Int, string> valid)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var used = new HashSet<Vector3Int>();
            var target = new List<Vector3Int>();
            foreach (var space in spaces)
            {
                foreach (var item in space.prefab.GetComponentsInChildren<FurniturePlacement>(true))
                {
                    if (!string.IsNullOrWhiteSpace(item.InstanceId) && !ids.Add(item.InstanceId))
                    {
                        throw new BuildFailedException("Duplicate authored furniture ID: " + item.InstanceId);
                    }

                    if (!item.Definition || !catalog.TryGet(item.TypeId, out var definition) || definition != item.Definition)
                    {
                        throw new BuildFailedException("Initial furniture not in Catalog: " + item.name);
                    }

                    if (item.Turns < 0 || item.Turns > 3)
                    {
                        throw new BuildFailedException("Invalid furniture rotation.");
                    }

                    definition.GetOccupiedCells(item.Anchor, item.Turns, target);
                    if (target.Count == 0)
                    {
                        throw new BuildFailedException("Empty furniture footprint.");
                    }

                    foreach (var cell in target)
                    {
                        if (!valid.TryGetValue(cell, out var zoneId) || zoneId != space.prefab.Zone.Id || !used.Add(cell))
                        {
                            throw new BuildFailedException("Invalid/overlapping initial furniture Cell: " + cell);
                        }
                    }
                }
            }
        }
    }
}
