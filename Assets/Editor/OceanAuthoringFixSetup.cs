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
    public static class OceanAuthoringFixSetup
    {
        public static string Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying || scene.path!="Assets/Scenes/DeckTransitionStage.unity")
                throw new InvalidOperationException("Use the current stage in Edit Mode.");
            var roots=scene.GetRootGameObjects();
            var fields=roots.SelectMany(root=>root.GetComponentsInChildren<DwtWaveField>(true)).ToArray();
            var regions=roots.SelectMany(root=>root.GetComponentsInChildren<DwtOceanRegion>(true)).ToArray();
            var platforms=roots.SelectMany(root=>root.GetComponentsInChildren<OceanMovingPlatform>(true)).ToArray();
            var players=roots.SelectMany(root=>root.GetComponentsInChildren<PlayerCameraMovement>(true)).ToArray();
            if(fields.Length!=1 || regions.Length!=1 || players.Length!=1 || !players[0].ViewCamera)
                throw new InvalidOperationException("Expected the current field, region and view camera.");
            var field=fields[0]; var source=field.WaveMaterial;
            var placement=regions[0].GetComponent<DwtOceanPlacement>();
            if(placement)
            {
                var data=new SerializedObject(placement);
                data.FindProperty("waveField").objectReferenceValue=field;
                if(!placement.FollowTarget || platforms.Any(platform=>placement.FollowTarget==platform.transform))
                    data.FindProperty("followTarget").objectReferenceValue=players[0].ViewCamera.transform;
                data.ApplyModifiedProperties();
            }
            foreach(var platform in platforms)
            {
                Undo.RecordObject(platform,"Make vessel a consumer of the independent Ocean");
                Undo.RecordObject(platform.GetComponent<WaterInteractor>(),"Retain water contact field");
                platform.ConfigureWaveField(field);
                EditorUtility.SetDirty(platform);
            }
            AssetDatabase.SaveAssetIfDirty(source);
            Undo.FlushUndoRecordObjects(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            SceneView.RepaintAll(); EditorApplication.QueuePlayerLoopUpdate();
            return $"Ocean grouped independently; display target={placement?.FollowTarget?.name}; source={source.name}; Max Height={field.MaxHeight}.";
        }
    }
}
