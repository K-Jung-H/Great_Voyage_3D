using System;
using System.Linq;
using GreatVoyage.Ocean;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class OceanTessellationSetup
    {
        [MenuItem("Great Voyage/Ocean/Apply geometry tessellation to current stage")]
        public static void ApplyMenu() => Debug.Log(Apply());

        public static string Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.isDirty || scene.path != "Assets/Scenes/DeckTransitionStage.unity")
                throw new InvalidOperationException("Open the saved DeckTransitionStage in Edit Mode first.");
            var regions = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DwtOceanRegion>(true)).ToArray();
            if (regions.Length == 0) throw new InvalidOperationException("Expected configured Ocean regions.");
            var shader = Shader.Find("GreatVoyage/DynamicWaveTrainsTessellated");
            if (!shader) throw new InvalidOperationException("Import the tessellation shader first.");
            const string path = "Assets/Ocean/DWT/OceanTilePatches16.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                const int side = 5;
                var vertices = new Vector3[side * side];
                var spacing = new Vector2[vertices.Length];
                var triangles = new int[4 * 4 * 6];
                for (int z = 0; z < side; z++)
                for (int x = 0; x < side; x++)
                {
                    int v = z * side + x;
                    vertices[v] = new Vector3(x * 4 - 8, 0, z * 4 - 8);
                    spacing[v] = new Vector2(4, 4);
                    if (x == 4 || z == 4) continue;
                    int t = (z * 4 + x) * 6;
                    triangles[t] = v; triangles[t + 1] = v + side; triangles[t + 2] = v + 1;
                    triangles[t + 3] = v + 1; triangles[t + 4] = v + side; triangles[t + 5] = v + side + 1;
                }
                mesh = new Mesh { name = "Ocean Tile Patches 16m (4m base)", vertices = vertices, uv2 = spacing, triangles = triangles };
                mesh.bounds = new Bounds(Vector3.zero, new Vector3(16, 32, 16));
                AssetDatabase.CreateAsset(mesh, path);
            }
            foreach(var region in regions)
            {
                Undo.RecordObject(region, "Configure Ocean geometry tessellation");
                region.ConfigureTessellation(shader, mesh);
                EditorUtility.SetDirty(region);
                if(region.WaveField && region.WaveField.QualityProfile)
                {
                    Undo.RecordObject(region.WaveField.QualityProfile,"Enable shared tessellation");
                    region.WaveField.QualityProfile.UseTessellation=true;
                    EditorUtility.SetDirty(region.WaveField.QualityProfile);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            return "Geometry tessellation configured with 4m base patches. Fine tile mesh retained for non-tessellated fallback. Distance settings are provisional tuning, not gameplay rules.";
        }
    }
}
