using System;
using System.IO;
using System.Linq;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class ZoneStageSetup
    {
        public const string Host="Assets/Scenes/ZoneStage.unity";
        private static readonly string[] Paths={"Assets/Scenes/ZonePort.unity","Assets/Scenes/ZoneStarboard.unity"};
        public static string UpgradePhysics()
        {
            for(int i=0;i<SceneManager.sceneCount;i++) if(SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Save current scene changes first.");
            int roots=0, compoundColliders=0;
            foreach(string path in Paths)
            {
                var scene=SceneManager.GetSceneByPath(path);
                bool borrowed=scene.isLoaded;
                if(!borrowed) scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                foreach(var root in scene.GetRootGameObjects())
                foreach(var zone in root.GetComponentsInChildren<SimulationZone>(true))
                {
                    var body=zone.GetComponent<Rigidbody>();
                    if(!body) body=zone.gameObject.AddComponent<Rigidbody>();
                    body.isKinematic=true;
                    body.useGravity=false;
                    body.interpolation=RigidbodyInterpolation.None;
                    roots++;
                    foreach(var collider in zone.GetComponentsInChildren<Collider>(true))
                        if(collider.attachedRigidbody==body) compoundColliders++;
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if(!borrowed) EditorSceneManager.CloseScene(scene,true);
            }
            return $"Kinematic Zone roots={roots}; attached floor/wall colliders={compoundColliders}";
        }
        public static string Inspect()
        {
            int missing=0, zoneCount=0, colliderCount=0, kinematicRoots=0, compoundColliders=0;
            foreach(string path in Paths)
            {
                var scene=SceneManager.GetSceneByPath(path);
                bool borrowed=scene.isLoaded;
                if(!borrowed) scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                foreach(var root in scene.GetRootGameObjects())
                {
                    zoneCount+=root.GetComponentsInChildren<SimulationZone>(true).Length;
                    colliderCount+=root.GetComponentsInChildren<Collider>(true).Length;
                    foreach(var zone in root.GetComponentsInChildren<SimulationZone>(true))
                    {
                        var body=zone.GetComponent<Rigidbody>();
                        if(body && body.isKinematic && !body.useGravity && body.interpolation==RigidbodyInterpolation.None) kinematicRoots++;
                        foreach(var collider in zone.GetComponentsInChildren<Collider>(true))
                            if(body && collider.attachedRigidbody==body) compoundColliders++;
                    }
                    foreach(var t in root.GetComponentsInChildren<Transform>(true))
                        missing+=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                }
                if(!borrowed) EditorSceneManager.CloseScene(scene,true);
            }
            return $"Zones={zoneCount}, colliders={colliderCount}, kinematic roots={kinematicRoots}, compound floor/wall colliders={compoundColliders}, missing scripts={missing}";
        }
        public static string Create()
        {
            if(File.Exists(Host) || Paths.Any(File.Exists)) throw new InvalidOperationException("Existing Zone assets will not be overwritten.");
            for(int i=0;i<SceneManager.sceneCount;i++) if(SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Save current scene changes first.");
            if(!AssetDatabase.CopyAsset(OceanMovementSetup.Path,Host)) throw new InvalidOperationException("Host copy failed.");
            var host=EditorSceneManager.OpenScene(Host,OpenSceneMode.Single);
            var platform=host.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<OceanMovingPlatform>(true)).Single();
            var player=platform.GetComponentInChildren<PlanarActor>();
            // Replace only this copied scene's authored geometry with additive Zone geometry.
            foreach(var child in platform.transform.Cast<Transform>().ToArray())
                if(child.gameObject!=player.gameObject) UnityEngine.Object.DestroyImmediate(child.gameObject);
            player.transform.localPosition=new Vector3(-3,0,0);
            var floor=AssetDatabase.LoadAssetAtPath<Material>("Assets/Gameplay/Movement/Floor.mat");
            var wall=AssetDatabase.LoadAssetAtPath<Material>("Assets/Gameplay/Movement/Wall.mat");
            var black=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            black.SetColor("_BaseColor",Color.black);
            AssetDatabase.CreateAsset(black,"Assets/Gameplay/Zones/BlackMask.mat");
            for(int i=0;i<2;i++)
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                var root=new GameObject(i==0?"Port Zone":"Starboard Zone");
                var zone=root.AddComponent<SimulationZone>();
                var zoneBody=root.GetComponent<Rigidbody>();
                zoneBody.isKinematic=true; zoneBody.useGravity=false;
                zoneBody.interpolation=RigidbodyInterpolation.None;
                Box("Floor",root.transform,new Vector3(0,-.25f,0),new Vector3(6,.5f,12),floor);
                Box("Outer Wall",root.transform,new Vector3(i==0?-2.8f:2.8f,1,0),new Vector3(.3f,2,7),wall);
                var marker=Box("Persistent Physics Marker",root.transform,new Vector3(0,.5f,3),Vector3.one*.5f,wall);
                var body=marker.AddComponent<Rigidbody>(); body.isKinematic=true; body.useGravity=false;
                marker.AddComponent<ZoneSimulationMarker>();
                var contents=root.GetComponentsInChildren<Renderer>();
                var mask=Box("Hidden Zone Black Footprint",root.transform,new Vector3(0,-.05f,0),new Vector3(6,.1f,12),black);
                UnityEngine.Object.DestroyImmediate(mask.GetComponent<Collider>());
                mask.GetComponent<Renderer>().enabled=false;
                zone.Configure(i==0?"port":"starboard",new Vector3(i==0?-3:3,0,0),
                    new Bounds(new Vector3(0,1,0),new Vector3(6,4,12)),contents,new[]{mask.GetComponent<Renderer>()});
                EditorSceneManager.SaveScene(scene,Paths[i]);
                EditorSceneManager.CloseScene(scene,true);
            }
            SceneManager.SetActiveScene(host);
            var loader=new GameObject("Persistent Zone Scenes").AddComponent<ZoneSceneLoader>();
            loader.Configure(platform.transform,player.transform,player.GetComponent<PlayerCameraMovement>(),Paths,"port");
            EditorSceneManager.SaveScene(host);
            // Runtime additive loading requires these authored scenes in the build list.
            var scenes=EditorBuildSettings.scenes.ToList();
            foreach(string path in new[]{Host}.Concat(Paths))
                if(!scenes.Any(s=>s.path==path)) scenes.Add(new EditorBuildSettingsScene(path,true));
            EditorBuildSettings.scenes=scenes.ToArray();
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Host);
            AssetDatabase.SaveAssets();
            return "ZoneStage created; two Zone scenes load additively at runtime. Original scenes preserved.";
        }
        private static GameObject Box(string name,Transform parent,Vector3 position,Vector3 scale,Material material)
        {
            var item=GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name=name; item.layer=30; item.transform.SetParent(parent,false);
            item.transform.localPosition=position; item.transform.localScale=scale;
            item.GetComponent<Renderer>().sharedMaterial=material;
            return item;
        }
    }
}
