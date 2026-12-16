using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Ships;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GreatVoyage.Editor
{
    public static class FurnitureStructureValidation
    {
        private const string ShipPath = "Assets/Gameplay/Ships/SailingShip.prefab";

        [MenuItem("Great Voyage/Furniture/Validate Placement Data")]
        public static void RunMenu() => Debug.Log(Run());

        public static string Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Run outside Play Mode.");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ShipPath);
            Require(source && source.GetComponent<ShipInstance>(), "Missing ship at " + ShipPath);
            FurnitureBuildValidation.ValidateShip(source.GetComponent<ShipInstance>());

            // Load a disposable preview scene so registration never binds original furniture.
            var root = PrefabUtility.LoadPrefabContents(ShipPath);
            try
            {
                root.SetActive(false);
                var ship = root.GetComponent<ShipInstance>();
                var grid = ship.Carrier.GetComponent<ShipCellGrid>();
                using (var data = new SerializedObject(grid))
                {
                    // The scene assigns the owner ID on each vessel instance.
                    data.FindProperty("ownerId").stringValue = "validation-owner";
                    data.ApplyModifiedPropertiesWithoutUndo();
                }

                var zones = new List<SimulationZone>();
                foreach (var space in ship.Definition.Spaces)
                {
                    zones.Add(Object.Instantiate(space.prefab, root.transform).Zone);
                }

                grid.LoadPlatforms(zones);
                try
                {
                    grid.RegisterInitialFurniture(zones);
                    ValidateLayout(grid);
                }
                finally
                {
                    grid.ReleaseSpaces();
                }

                return $"PASS: {zones.Count} spaces, initial furniture, JSON, rejection cases, occupancy, IDs and local coordinates.";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ValidateLayout(ShipCellGrid grid)
        {
            var layout = grid.CaptureLayout();
            var occupiedZones = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in layout.furniture)
            {
                occupiedZones.Add(record.zone_id);
            }

            Require(occupiedZones.Count >= 2, "Expected initial furniture in two ship spaces.");
            Require(grid.ValidateLayout(layout, out var error), "Initial layout: " + error);
            string json = JsonUtility.ToJson(layout);
            var roundTrip = JsonUtility.FromJson<FurnitureLayout>(json);
            Require(grid.ValidateLayout(roundTrip, out error), "JSON round trip: " + error);
            Require(JsonUtility.ToJson(roundTrip) == json, "JSON changed placement data.");
            ValidateRejections(grid, json);
            Require(JsonUtility.ToJson(grid.CaptureLayout()) == json, "Validation mutated existing furniture.");

            foreach (var item in grid.Furniture)
            {
                string id = item.InstanceId;
                Require(grid.TryMove(id, item.Anchor, item.Turns, item.Zone, out var failure), failure.Message);
                Require(item.InstanceId == id, "Placement changed instance_id: " + id);
            }

            grid.transform.SetPositionAndRotation(new Vector3(40, 15, -60), Quaternion.Euler(15, 30, -12));
            Require(JsonUtility.ToJson(grid.CaptureLayout()) == json, "World pose changed saved local cells.");
        }

        private static void ValidateRejections(ShipCellGrid grid, string json)
        {
            void Reject(string reason, Action<FurnitureLayout> mutate)
            {
                var invalid = JsonUtility.FromJson<FurnitureLayout>(json);
                mutate(invalid);
                Require(!grid.ValidateLayout(invalid, out var error) && !string.IsNullOrEmpty(error),
                    "Expected rejection: " + reason);
            }

            Reject("unknown type", data => data.furniture[0].type_id = "unknown-type");
            Reject("empty ID", data => data.furniture[0].instance_id = "");
            Reject("duplicate ID", data => data.furniture[1].instance_id = data.furniture[0].instance_id);
            Reject("invalid cell", data => data.furniture[0].anchor = Vector3Int.one * 99999);
            Reject("invalid rotation", data => data.furniture[0].turns = 4);
            Reject("unknown zone", data => data.furniture[0].zone_id = "unknown-zone");
            Reject("wrong owner", data => data.owner_id += "-other");
            Reject("unknown version", data => data.version++);
            Reject("overlapping cells", data =>
            {
                var copy = JsonUtility.FromJson<FurnitureRecord>(JsonUtility.ToJson(data.furniture[0]));
                copy.instance_id += "-copy";
                data.furniture.Add(copy);
            });
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
