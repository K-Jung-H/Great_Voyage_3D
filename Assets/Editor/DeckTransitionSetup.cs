using System;
using System.Linq;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace GreatVoyage.Editor
{
 public static class DeckTransitionSetup
 {
  public static string Create()
  {
   const string hostPath="Assets/Scenes/DeckTransitionStage.unity";
   string[] paths={"Assets/Scenes/TransitionDeck.unity","Assets/Scenes/TransitionInterior.unity"};
   if(System.IO.File.Exists(hostPath))
   {
    if(paths.All(System.IO.File.Exists)) return "Existing transition scene preserved.";
    throw new Exception("Partial transition assets exist. Restore missing Zone scenes before rebuilding; existing assets will not be overwritten.");
   }
   if(paths.Any(System.IO.File.Exists)) throw new Exception("Orphan transition Zone assets exist; resolve them before creating a Host.");
   for(int i=0;i<SceneManager.sceneCount;i++) if(SceneManager.GetSceneAt(i).isDirty) throw new Exception("Save scene changes first.");
   if(!AssetDatabase.CopyAsset("Assets/Scenes/ZoneStage.unity",hostPath)) throw new Exception("Host copy failed.");
   var host=EditorSceneManager.OpenScene(hostPath,OpenSceneMode.Single);
   var loader=UnityEngine.Object.FindFirstObjectByType<ZoneSceneLoader>();
   var platform=UnityEngine.Object.FindFirstObjectByType<OceanMovingPlatform>();
   var player=UnityEngine.Object.FindFirstObjectByType<PlanarActor>();
   var input=player.GetComponent<PlayerCameraMovement>();
   player.TerrainMask=1<<30;
   var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Gameplay/Movement/Floor.mat");
   var objects=AssetDatabase.LoadAssetAtPath<Material>("Assets/Gameplay/Movement/Wall.mat");
   for(int i=0;i<2;i++)
   {
    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
    SceneManager.SetActiveScene(scene);
    var root=new GameObject(i==0?"Deck":"Interior");
    var zone=root.AddComponent<SimulationZone>();
    var body=root.GetComponent<Rigidbody>(); body.isKinematic=true; body.useGravity=false;
    Box("Floor",root.transform,new Vector3(0,-.25f,0),new Vector3(12,.5f,12),material);
    Box("Wall",root.transform,new Vector3(0,1,5.8f),new Vector3(12,2,.3f),objects);
    Box("Crate A",root.transform,new Vector3(-3,.5f,2),Vector3.one,objects);
    Box("Crate B",root.transform,new Vector3(3,.75f,3),new Vector3(2,1.5f,1),objects);
    var portalObject=Box(i==0?"Stairs - Interact":"Stairs - Trigger",root.transform,new Vector3(0,.1f,0),new Vector3(1.5f,.2f,1.5f),objects);
    UnityEngine.Object.DestroyImmediate(portalObject.GetComponent<Collider>());
    var portal=portalObject.AddComponent<ZonePortal>();
    portal.Configure(i==0?ZonePortal.Activation.Interact:ZonePortal.Activation.Trigger,i==0?"interior":"deck",new Vector3(0,0,-2.5f),Vector3.back);
    zone.Configure(i==0?"deck":"interior",new Vector3(0,i==0?0:-5,0),new Bounds(new Vector3(0,1,0),new Vector3(12,3,12)),root.GetComponentsInChildren<Renderer>(),new Renderer[0]);
    zone.SetInterior(i==1);
    EditorSceneManager.SaveScene(scene,paths[i]); EditorSceneManager.CloseScene(scene,true);
   }
   SceneManager.SetActiveScene(host);
   player.transform.localPosition=new Vector3(0,0,-2.5f);
   loader.Configure(platform.transform,player.transform,input,paths,"deck");
   var outside=host.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)).Where(r=>!r.transform.IsChildOf(player.transform)).ToArray();
   input.ViewCamera.clearFlags=CameraClearFlags.Skybox;
   loader.gameObject.AddComponent<ZoneEnvironmentVisibility>().Configure(loader,outside,input.ViewCamera);
   EditorSceneManager.MarkSceneDirty(host); EditorSceneManager.SaveScene(host);
   var build=EditorBuildSettings.scenes.ToList();
   foreach(var path in paths.Concat(new[]{hostPath})) if(!build.Any(s=>s.path==path)) build.Add(new EditorBuildSettingsScene(path,true));
   EditorBuildSettings.scenes=build.ToArray();
   EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(hostPath);
   FrameworkCleanup.Run();
   return "DeckTransitionStage created. Deck interaction uses Player/Interact; interior return uses trigger volume. Play not started.";
  }
  static GameObject Box(string name,Transform parent,Vector3 position,Vector3 scale,Material material)
  {
   var obj=GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name=name; obj.layer=30;
   obj.transform.SetParent(parent,false);obj.transform.localPosition=position;obj.transform.localScale=scale;
   obj.GetComponent<Renderer>().sharedMaterial=material; return obj;
  }
 }
}
