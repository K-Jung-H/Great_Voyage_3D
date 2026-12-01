using System;
using System.Linq;
using GreatVoyage.Movement;
using GreatVoyage.Ocean;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class OceanPlacementSetup
    {
        [MenuItem("Great Voyage/Ocean/Apply display placement to current stage")]
        public static void ApplyMenu() => Debug.Log(Apply());

        public static string Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying || scene.isDirty || scene.path!="Assets/Scenes/DeckTransitionStage.unity")
                throw new InvalidOperationException("Open the saved DeckTransitionStage in Edit Mode first.");
            var roots=scene.GetRootGameObjects();
            var platforms=roots.SelectMany(root=>root.GetComponentsInChildren<OceanMovingPlatform>(true)).ToArray();
            var owners=roots.SelectMany(root=>root.GetComponentsInChildren<DwtWaterInteractions>(true))
                .Where(adapter=>adapter.ContactShader && adapter.SharedField).ToArray();
            if(platforms.Length!=1 || owners.Length!=1)
                throw new InvalidOperationException("Expected one current-stage platform and legacy Ocean owner.");
            var cameras=roots.SelectMany(root=>root.GetComponentsInChildren<PlayerCameraMovement>(true))
                .Select(player=>player.ViewCamera).Where(camera=>camera).Distinct().ToArray();
            if(cameras.Length!=1) throw new InvalidOperationException("Expected the actual view camera.");
            var owner=owners[0];
            var placement=owner.GetComponent<DwtOceanPlacement>();
            if(!placement)
            {
                placement=Undo.AddComponent<DwtOceanPlacement>(owner.gameObject);
                placement.ConfigureFollow(owner.SharedField,cameras[0].transform,4);
                EditorUtility.SetDirty(placement);
            }
            // Existing placement settings are user-owned and are not reset.
            Undo.RecordObject(platforms[0],"Transfer Ocean window placement");
            Undo.RecordObject(platforms[0].GetComponent<WaterInteractor>(),"Retain shared water contact");
            platforms[0].ConfigureWaveField(owner.SharedField);
            EditorUtility.SetDirty(platforms[0]);
            EditorUtility.SetDirty(platforms[0].GetComponent<WaterInteractor>());
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene);
            return "Ocean display following is owned by DwtOceanPlacement. Current 4m snap behavior retained; fixed mode no longer gets overridden by the ship controller.";
        }
    }
}
