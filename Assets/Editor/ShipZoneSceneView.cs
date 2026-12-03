using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GreatVoyage.Zones;

namespace GreatVoyage.Editor
{
    public static class ShipZoneSceneView
    {
        [MenuItem("Great Voyage/Ship/Open ship zones in Scene View")]
        public static void Open()
        {
            var loader = Object.FindAnyObjectByType<ZoneSceneLoader>();
            if (!loader || Application.isPlaying) return;
            var settings = new SerializedObject(loader);
            var carrier = (Transform)settings.FindProperty("carrier").objectReferenceValue;
            var paths = settings.FindProperty("scenePaths");
            for (int i = 0; i < paths.arraySize; i++)
            {
                string path = paths.GetArrayElementAtIndex(i).stringValue;
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                foreach (var root in scene.GetRootGameObjects())
                {
                    var zone = root.GetComponent<SimulationZone>();
                    if (!zone) continue;
                    var offset = new SerializedObject(zone).FindProperty("localOrigin").vector3Value;
                    root.transform.SetPositionAndRotation(carrier.TransformPoint(offset), carrier.rotation);
                }
            }
            if (SceneView.lastActiveSceneView)
                SceneView.lastActiveSceneView.Frame(new Bounds(carrier.position, Vector3.one * 14), false);
        }
    }
}
