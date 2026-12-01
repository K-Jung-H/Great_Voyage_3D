using System;
using System.Linq;
using GreatVoyage.Ocean;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class OceanTileSetup
    {
        private const string TilePath = "Assets/Ocean/DWT/OceanTile16.asset";

        [MenuItem("Great Voyage/Ocean/Apply instanced tiles to current stage")]
        public static void ApplyMenu() => Debug.Log(Apply());

        public static string Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.isDirty || scene.path != "Assets/Scenes/DeckTransitionStage.unity")
                throw new InvalidOperationException("Open the saved DeckTransitionStage in Edit Mode first.");
            var waters = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DwtWaterInteractions>(true)).ToArray();
            if (waters.Length != 1) throw new InvalidOperationException("Expected one existing DWT owner.");
            if (waters[0].transform.lossyScale != Vector3.one ||
                Quaternion.Angle(waters[0].transform.rotation, Quaternion.identity) > .01f)
                throw new InvalidOperationException("This increment supports unscaled horizontal Ocean regions.");

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(TilePath);
            if (!mesh)
            {
                const int side = 33;
                var vertices = new Vector3[side * side];
                var spacing = new Vector2[vertices.Length];
                var triangles = new int[32 * 32 * 6];
                for (int z = 0; z < side; z++)
                for (int x = 0; x < side; x++)
                {
                    int v = z * side + x;
                    vertices[v] = new Vector3(x * .5f - 8, 0, z * .5f - 8);
                    spacing[v] = new Vector2(.5f, .5f);
                    if (x == 32 || z == 32) continue;
                    int t = (z * 32 + x) * 6;
                    triangles[t] = v; triangles[t + 1] = v + side; triangles[t + 2] = v + 1;
                    triangles[t + 3] = v + 1; triangles[t + 4] = v + side; triangles[t + 5] = v + side + 1;
                }
                mesh = new Mesh { name = "Ocean Tile 16m (0.5m grid)", vertices = vertices, uv2 = spacing, triangles = triangles };
                mesh.bounds = new Bounds(Vector3.zero, new Vector3(16, 32, 16));
                AssetDatabase.CreateAsset(mesh, TilePath);
            }
            var water = waters[0];
            var region = water.GetComponent<DwtOceanRegion>();
            if (!region) region = Undo.AddComponent<DwtOceanRegion>(water.gameObject);
            Undo.RecordObject(region, "Configure instanced Ocean region");
            region.Configure(water, mesh);
            // Serialize the adapter in its managed state, rather than waiting
            // for the first SceneView render to dirty the freshly saved scene.
            water.GetComponent<MeshRenderer>().enabled = false;
            EditorUtility.SetDirty(region);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            return "Applied 8x8 instanced Ocean tiles; 128m extent, 16m shared tile, .5m grid. Existing renderer retained as fallback and Zone/data adapter.";
        }
    }
}
