using System;
using GreatVoyage.Grid;
using GreatVoyage.Movement;
using GreatVoyage.Navigation;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace GreatVoyage.Editor
{
    public static class LocalNavigationValidation
    {
        public static string Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit Mode required.");
            var root = new GameObject("Temporary navigation validation") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var grid = root.AddComponent<ShipCellGrid>();
                var data = new SerializedObject(grid);
                data.FindProperty("ownerId").stringValue = "navigation-validation";
                data.FindProperty("catalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>("Assets/Gameplay/Grid/FurnitureCatalog.asset");
                data.ApplyModifiedPropertiesWithoutUndo();
                var actorObject = new GameObject("Actor"); actorObject.transform.SetParent(root.transform);
                var actor = actorObject.AddComponent<PlanarActor>(); actor.TerrainMask = 1 << 30;
                var zoneObject = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/Grid/DeckPlatform.prefab"), root.transform);
                var zone = zoneObject.GetComponent<SimulationZone>();
                grid.LoadPlatforms(new[] { zone }); grid.RegisterInitialFurniture(new[] { zone });
                var nav = root.AddComponent<LocalNavigation>(); nav.Configure(grid, actor, zone.Id);
                void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
                Require(nav.TryRefresh(out var error), "Build: " + error);
                var path = new NavMeshPath();
                Require(nav.CalculatePath(new Vector3(-4,0,-3),new Vector3(4,0,-3),path,out error) && path.status==NavMeshPathStatus.PathComplete, "Open floor: " + error);
                int version = nav.Version;
                zone.transform.SetPositionAndRotation(new Vector3(57,13,-34),Quaternion.Euler(17,42,-11));
                Require(nav.CalculatePath(new Vector3(-4,0,-3),new Vector3(4,0,-3),path,out error) && path.status==NavMeshPathStatus.PathComplete && nav.Version==version,"Local path changed with ship pose.");
                // A rebuild from tilted world Colliders must recover the same local geometry.
                nav.Invalidate();
                Require(nav.TryRefresh(out error), "Tilted rebuild: " + error);
                Require(nav.CalculatePath(new Vector3(-4,0,-3),new Vector3(4,0,-3),path,out error) && path.status==NavMeshPathStatus.PathComplete,"Tilted source conversion failed.");
                Require(!nav.CalculatePath(new Vector3(20,0,20),Vector3.zero,path,out _),"Outside point accepted.");
                // Wall footprint is much larger than any authored placement Cell.
                var wall = new GameObject("Test dividing wall",typeof(BoxCollider)); wall.layer=29;
                wall.transform.SetParent(zone.transform,false); wall.transform.localPosition=new Vector3(0,1,0);
                wall.GetComponent<BoxCollider>().size=new Vector3(.4f,2,12);
                nav.Invalidate(); Require(nav.TryRefresh(out error),error);
                bool found=nav.CalculatePath(new Vector3(-4,0,-3),new Vector3(4,0,-3),path,out error);
                Require(!found || path.status!=NavMeshPathStatus.PathComplete,"Collider wall ignored.");
                UnityEngine.Object.DestroyImmediate(wall);
                GameObject Box(string name, Vector3 center, Vector3 size)
                {
                    var go = new GameObject(name, typeof(BoxCollider)); go.layer = 29;
                    go.transform.SetParent(zone.transform, false); go.transform.localPosition = center;
                    go.GetComponent<BoxCollider>().size = size; return go;
                }
                var back = Box("U closed end", new Vector3(0,1,1), new Vector3(4.4f,2,.4f));
                var left = Box("U left", new Vector3(-2,1,-1), new Vector3(.4f,2,4));
                var right = Box("U right", new Vector3(2,1,-1), new Vector3(.4f,2,4));
                nav.Invalidate(); Require(nav.TryRefresh(out error),error);
                Require(nav.CalculatePath(Vector3.zero,new Vector3(0,0,3),path,out error) && path.status==NavMeshPathStatus.PathComplete,"U detour missing.");
                bool exitsU=false; foreach(var corner in path.corners) exitsU |= corner.z < -3;
                Require(exitsU && path.corners.Length>=4,"U path did not use the opening.");
                UnityEngine.Object.DestroyImmediate(back); UnityEngine.Object.DestroyImmediate(left); UnityEngine.Object.DestroyImmediate(right);
                var upper=Box("Upper wall", new Vector3(0,1,3.1f), new Vector3(.4f,2,5.8f));
                var lower=Box("Lower wall", new Vector3(0,1,-3.1f), new Vector3(.4f,2,5.8f));
                nav.Invalidate(); Require(nav.TryRefresh(out error),error);
                found=nav.CalculatePath(new Vector3(-4,0,0),new Vector3(4,0,0),path,out error);
                Require(!found || path.status!=NavMeshPathStatus.PathComplete,"Gap narrower than body accepted.");
                upper.transform.localPosition=new Vector3(0,1,3.4f); lower.transform.localPosition=new Vector3(0,1,-3.4f);
                nav.Invalidate(); Require(nav.TryRefresh(out error),error);
                Require(nav.CalculatePath(new Vector3(-4,0,0),new Vector3(4,0,0),path,out error) && path.status==NavMeshPathStatus.PathComplete,"Opened gap still blocked.");
                UnityEngine.Object.DestroyImmediate(upper); UnityEngine.Object.DestroyImmediate(lower);
                foreach(var item in grid.Furniture)
                    foreach(var box in item.GetComponentsInChildren<BoxCollider>()) box.size=Vector3.one*.1f;
                nav.Invalidate(); Require(nav.TryRefresh(out error),error);
                Require(nav.CalculatePath(new Vector3(-4.9f,0,-4.9f),new Vector3(-3,0,-3),path,out error) && path.status==NavMeshPathStatus.PathComplete,"Occupied Cell incorrectly blocks space outside the small Collider.");
                FurniturePlacement first=null; foreach(var item in grid.Furniture) { first=item; break; }
                Require(grid.TryPlace(first,first.Definition,first.Anchor,first.Turns,zone) && !nav.Dirty,"No-op placement dirtied navigation.");
                Require(grid.TryPlace(first,first.Definition,new Vector3Int(0,0,-8),0,zone) && nav.Dirty,"Placement event missing.");
                Require(nav.TryRefresh(out error) && !nav.Dirty,"Placement rebuild failed.");
                version=nav.Version;
                Require(nav.TryRefresh(out error) && nav.Version==version,"Unchanged layout unnecessarily rebuilt.");
                var colliders=zone.GetComponentsInChildren<Collider>(); foreach(var c in colliders)c.enabled=false;
                nav.Invalidate(); Require(!nav.TryRefresh(out error) && nav.Version==version && nav.Ready,"Failed build replaced valid navigation.");
                foreach(var c in colliders)c.enabled=true;
                Require(nav.TryRefresh(out error),"Retry after correcting sources failed.");
                return "PASS: local coordinates/tilted rebuild, U detour, narrow/open passage, Collider vs Cell, placement event, no-op skip, failed rebuild preserves previous data, retry, source cleanup.";
            }
            finally
            {
                var nav = root.GetComponent<LocalNavigation>();
                if (nav) nav.Release();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
