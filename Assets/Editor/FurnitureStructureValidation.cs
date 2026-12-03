using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    public static class FurnitureStructureValidation
    {
        [MenuItem("Great Voyage/Furniture/Validate Placement Data")]
        public static void RunMenu() { Debug.Log(Run()); }
        public static string Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Run outside Play Mode.");
            var root = new GameObject("Furniture validation") { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false);
            try
            {
                var owner = new GameObject("Owner"); owner.transform.SetParent(root.transform);
                var grid = owner.AddComponent<ShipCellGrid>();
                var data = new SerializedObject(grid);
                data.FindProperty("ownerId").stringValue = "validation-owner";
                data.FindProperty("catalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>("Assets/Gameplay/Grid/FurnitureCatalog.asset");
                data.ApplyModifiedPropertiesWithoutUndo();
                var zones = new List<SimulationZone>();
                foreach (string name in new[] { "DeckPlatform", "InteriorPlatform" })
                {
                    string[] matches = AssetDatabase.FindAssets(name + " t:Prefab");
                    if (matches.Length != 1) throw new InvalidOperationException("Expected one platform prefab: " + name);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(matches[0]));
                    zones.Add(UnityEngine.Object.Instantiate(prefab, root.transform).GetComponent<SimulationZone>());
                }
                grid.LoadPlatforms(zones);
                grid.RegisterInitialFurniture(zones);
                var layout = grid.CaptureLayout();
                void Require(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); }
                Require(layout.furniture.Count >= 2, "Expected initial furniture in both Zones.");
                Require(grid.ValidateLayout(layout, out var error), "Valid layout: " + error);
                string json = JsonUtility.ToJson(layout);
                FurnitureLayout Copy() => JsonUtility.FromJson<FurnitureLayout>(json);
                Require(grid.ValidateLayout(Copy(), out error), "JSON round trip: " + error);
                var invalid = Copy(); invalid.furniture[0].type_id = "unknown-type";
                Require(!grid.ValidateLayout(invalid, out _), "Unknown type accepted.");
                invalid = Copy(); invalid.furniture[1].instance_id = invalid.furniture[0].instance_id;
                Require(!grid.ValidateLayout(invalid, out _), "Duplicate ID accepted.");
                invalid = Copy(); invalid.furniture[0].anchor = new Vector3Int(99999, 99999, 99999);
                Require(!grid.ValidateLayout(invalid, out _), "Invalid Cell accepted.");
                invalid = Copy(); invalid.furniture[0].zone_id = "unknown-zone";
                Require(!grid.ValidateLayout(invalid, out _), "Unknown Zone accepted.");
                invalid = Copy(); invalid.owner_id = "wrong-owner";
                Require(!grid.ValidateLayout(invalid, out _), "Wrong owner accepted.");
                invalid = Copy(); invalid.version++;
                Require(!grid.ValidateLayout(invalid, out _), "Unknown version accepted.");
                invalid = Copy(); var duplicate = JsonUtility.FromJson<FurnitureRecord>(JsonUtility.ToJson(invalid.furniture[0]));
                duplicate.instance_id = "another-instance"; invalid.furniture.Add(duplicate);
                Require(!grid.ValidateLayout(invalid, out _), "Cell overlap accepted.");
                Require(JsonUtility.ToJson(grid.CaptureLayout()) == json, "Validation mutated existing furniture.");
                foreach (var item in grid.Furniture)
                {
                    string id = item.InstanceId;
                    Require(grid.TryPlace(item, item.Definition, item.Anchor, item.Turns, item.Zone), "Self occupancy rejected.");
                    Require(item.InstanceId == id, "Placement changed instance_id.");
                    break;
                }
                grid.transform.SetPositionAndRotation(new Vector3(40, 15, -60), Quaternion.Euler(15, 30, -12));
                Require(JsonUtility.ToJson(grid.CaptureLayout()) == json, "World Transform changed saved local cells.");
                return "PASS: catalog, initial registration, JSON round trip, invalid type/ID/Cell/Zone/owner/version/overlap rejection, unchanged state, stable instance_id and local coordinates.";
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
