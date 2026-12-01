using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace GreatVoyage.Editor
{
 public static class FrameworkCleanup
 {
  public static string Run()
  {
   var scene=SceneManager.GetActiveScene();
   if(scene.path!="Assets/Scenes/DeckTransitionStage.unity" || scene.isDirty || EditorApplication.isPlaying)
    throw new System.InvalidOperationException("Open the saved DeckTransitionStage in Edit Mode first.");
   string[] names={"Angled Drop Demo","Elliptical Hull","Main Camera","NearbyObjects"};
   var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
   int removed=0;
   foreach(var t in all) if(t && names.Contains(t.name)) { Object.DestroyImmediate(t.gameObject); removed++; }
   var visibility=Object.FindFirstObjectByType<GreatVoyage.Zones.ZoneEnvironmentVisibility>();
   var loader=Object.FindFirstObjectByType<GreatVoyage.Zones.ZoneSceneLoader>();
   var player=Object.FindFirstObjectByType<GreatVoyage.Movement.PlanarActor>();
   visibility.Configure(loader,scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)).Where(r=>!r.transform.IsChildOf(player.transform)).ToArray(),player.GetComponent<GreatVoyage.Movement.PlayerCameraMovement>().ViewCamera);
   EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
   AssetDatabase.SaveAssets();
   return "Removed review leftovers from current host: "+removed;
  }
 }
}
