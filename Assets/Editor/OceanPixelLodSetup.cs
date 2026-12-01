using System;
using System.Linq;
using GreatVoyage.Ocean;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class OceanPixelLodSetup
    {
        [MenuItem("Great Voyage/Ocean/Apply pixel LOD to current stage")]
        public static void ApplyMenu() => Debug.Log(Apply());

        public static string Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.isDirty || scene.path != "Assets/Scenes/DeckTransitionStage.unity")
                throw new InvalidOperationException("Open the saved DeckTransitionStage in Edit Mode first.");
            var regions = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DwtOceanRegion>(true)).ToArray();
            if (regions.Length == 0 || (!regions[0].WaveField && !regions[0].WaveSource))
                throw new InvalidOperationException("Expected configured Ocean regions.");
            var field=regions[0].WaveField;
            if(regions.Any(region=>region.WaveField!=field))
                throw new InvalidOperationException("Apply pixel LOD to one shared field at a time.");
            var source = field ? field.WaveMaterial : regions[0].WaveSource.WaveMaterial;
            var fallback = Template(source.shader, source);
            var tessellated = Template(
                Shader.Find("GreatVoyage/DynamicWaveTrainsTessellated"), source);
            foreach(var region in regions)
            {
                Undo.RecordObject(region, "Configure Ocean pixel LOD");
                region.ConfigurePixelLod(fallback, tessellated);
                EditorUtility.SetDirty(region);
            }
            if(field && field.QualityProfile)
            {
                Undo.RecordObject(field.QualityProfile,"Enable shared pixel LOD");
                field.QualityProfile.UsePixelLod=true;
                EditorUtility.SetDirty(field.QualityProfile);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            return "Pixel LOD connected with high/medium/far shader supersets. Referenced instancing templates retain both shaders' instancing variants for builds; no global stripping settings changed.";
        }

        internal static Material Template(Shader shader, Material source)
        {
            if (!shader || !AssetDatabase.Contains(source)) throw new InvalidOperationException("Expected a saved Ocean material and shader.");
            string path=AssetDatabase.GetAssetPath(source);
            string name=shader==source.shader ? "Internal Ocean instancing" : "Internal Ocean tessellation";
            var material=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().FirstOrDefault(m=>m!=source && m.name==name);
            if(!material)
            {
                material=new Material(shader) { name=name, enableInstancing=true, hideFlags=HideFlags.HideInHierarchy | HideFlags.NotEditable };
                AssetDatabase.AddObjectToAsset(material,source);
            }
            material.enableInstancing=true;
            material.hideFlags=HideFlags.HideInHierarchy | HideFlags.NotEditable;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}