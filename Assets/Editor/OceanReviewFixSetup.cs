using System;
using System.Linq;
using GreatVoyage.Movement;
using GreatVoyage.Ocean;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class OceanReviewFixSetup
    {
        [MenuItem("Great Voyage/Ocean/Apply final review fixes to current stage")]
        public static void ApplyMenu() => Debug.Log(Apply());

        public static string Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying || scene.isDirty || scene.path!="Assets/Scenes/DeckTransitionStage.unity")
                throw new InvalidOperationException("Open the saved DeckTransitionStage in Edit Mode first.");
            var roots=scene.GetRootGameObjects();
            var players=roots.SelectMany(root=>root.GetComponentsInChildren<PlayerCameraMovement>(true)).ToArray();
            var fields=roots.SelectMany(root=>root.GetComponentsInChildren<DwtWaveField>(true)).ToArray();
            var regions=roots.SelectMany(root=>root.GetComponentsInChildren<DwtOceanRegion>(true)).ToArray();
            if(players.Length!=1 || !players[0].ViewCamera || fields.Length!=1 || !fields[0].QualityProfile || regions.Length==0)
                throw new InvalidOperationException("Expected current-stage camera, shared field, profile and regions.");
            Undo.RecordObject(players[0].ViewCamera,"Set exterior camera background");
            players[0].ViewCamera.clearFlags=CameraClearFlags.Skybox;
            EditorUtility.SetDirty(players[0].ViewCamera);
            foreach(var gate in roots.SelectMany(root=>root.GetComponentsInChildren<ZoneEnvironmentVisibility>(true)))
            {
                var serialized=new SerializedObject(gate);
                serialized.FindProperty("viewCamera").objectReferenceValue=players[0].ViewCamera;
                serialized.ApplyModifiedProperties();
            }
            foreach(var region in regions)
            {
                region.InvalidateGeometryBounds();
            }
            var profile=fields[0].QualityProfile;
            Undo.RecordObject(profile,"Tune Ocean LOD for the current camera");
            profile.FarDistance=48;
            profile.DetailFadeStart=14; profile.DetailFadeEnd=22;
            profile.EffectsFadeStart=26; profile.EffectsFadeEnd=34;
            profile.GuardDistance=1; profile.Hysteresis=2;
            EditorUtility.SetDirty(profile);
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.FlushUndoRecordObjects();
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene);
            return "Bound actual player camera; Max Height controls displacement/culling; applied provisional LOD tuning. No Play/profiling executed.";
        }

    }
}
