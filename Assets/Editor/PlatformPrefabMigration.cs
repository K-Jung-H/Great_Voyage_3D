using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GreatVoyage.Grid;
using GreatVoyage.Zones;

namespace GreatVoyage.Editor
{
    public static class PlatformPrefabMigration
    {

        [MenuItem("Great Voyage/Ship/Create platform prefabs")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/Grid/DeckPlatform.prefab")) return;
            string[] names = { "Deck", "Interior" };
            foreach (string name in names)
            {
                string path = "Assets/Scenes/Transition" + name + ".unity";
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (!root.GetComponent<SimulationZone>()) continue;
                    var definition = root.GetComponent<PlatformGridDefinition>();
                    if (!definition) definition = root.AddComponent<PlatformGridDefinition>();
                    var serialized = new SerializedObject(definition);
                    var regions = serialized.FindProperty("regions");
                    // Preserve the existing authored footprint on migration.
                    regions.arraySize = 1;
                    var region = regions.GetArrayElementAtIndex(0);
                    region.FindPropertyRelative("id").stringValue = name.ToLowerInvariant();
                    region.FindPropertyRelative("minimum").vector3IntValue = new Vector3Int(-10, 0, -10);
                    region.FindPropertyRelative("size").vector3IntValue = new Vector3Int(20, 1, 20);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAssetAndConnect(root,
                        "Assets/Gameplay/Grid/" + name + "Platform.prefab", InteractionMode.AutomatedAction);
                }
                EditorSceneManager.SaveScene(scene);
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
        }
    }
}

