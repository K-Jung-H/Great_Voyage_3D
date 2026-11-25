using System;
using System.IO;
using System.Linq;
using GreatVoyage.Movement;
using GreatVoyage.Ocean;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class OceanMovementSetup
    {
        public const string Path = "Assets/Scenes/OceanMovementStage.unity";
        public static string Create()
        {
            if (File.Exists(Path)) return "Existing ocean movement scene preserved.";
            for (int i=0;i<SceneManager.sceneCount;i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save current scene changes first.");
            if (!AssetDatabase.CopyAsset("Assets/Scenes/OceanOnly.unity", Path))
                throw new InvalidOperationException("Ocean scene copy failed.");
            var ocean = EditorSceneManager.OpenScene(Path, OpenSceneMode.Single);
            var water = ocean.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<DwtWaterInteractions>(true)).Single();
            // Only the copy's old review controller/camera are excluded.
            foreach (var hull in ocean.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WakeTestHullController>(true)))
                hull.gameObject.SetActive(false);
            foreach (var camera in ocean.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>(true)))
                camera.gameObject.SetActive(false);
            var stage = EditorSceneManager.OpenScene(MovementStageSetup.ScenePath, OpenSceneMode.Additive);
            var platform = new GameObject("Wave Driven Platform");
            SceneManager.MoveGameObjectToScene(platform,ocean);
            platform.transform.position = Vector3.up * .65f;
            var interactor = platform.AddComponent<WaterInteractor>();
            var serialized = new SerializedObject(interactor);
            serialized.FindProperty("mode").enumValueIndex = (int)WaterInteractor.InteractionMode.Wake;
            serialized.FindProperty("wakeWidth").floatValue = 12;
            serialized.FindProperty("wakeRearOffset").floatValue = 5;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            platform.AddComponent<OceanMovingPlatform>().Configure(water);
            foreach (var root in stage.GetRootGameObjects())
            {
                if (root.GetComponent<Light>()) continue;
                SceneManager.MoveGameObjectToScene(root,ocean);
                if (root.GetComponent<Camera>())
                {
                    root.GetComponent<Camera>().cullingMask = ~0;
                    continue;
                }
                root.transform.SetParent(platform.transform,false);
            }
            EditorSceneManager.CloseScene(stage,true);
            SceneManager.SetActiveScene(ocean);
            EditorSceneManager.SaveScene(ocean);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Path);
            return "Created OceanMovementStage: original OceanOnly and MovementStage preserved.";
        }
    }
}
