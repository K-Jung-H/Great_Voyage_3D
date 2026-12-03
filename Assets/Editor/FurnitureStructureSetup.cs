using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public sealed class FurnitureStructureSetup : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        public int callbackOrder => 0;
        private readonly HashSet<string> instanceIds = new(StringComparer.Ordinal);
        private readonly HashSet<string> ownerIds = new(StringComparer.Ordinal);

        [MenuItem("Great Voyage/Furniture/Validate Catalogs")]
        public static void ValidateCatalogs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:FurnitureCatalog"))
            {
                var catalog = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (!catalog.Validate(out var error)) throw new BuildFailedException(catalog.name + ": " + error);
            }
        }
        public void OnPreprocessBuild(BuildReport report)
        { instanceIds.Clear(); ownerIds.Clear(); ValidateCatalogs(); }
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var grid in root.GetComponentsInChildren<ShipCellGrid>(true))
                {
                    if (string.IsNullOrWhiteSpace(grid.OwnerId) || !ownerIds.Add(grid.OwnerId))
                        throw new BuildFailedException("Missing/duplicate grid owner_id in " + scene.path);
                    if (!grid.Catalog || !grid.Catalog.Validate(out _))
                        throw new BuildFailedException("Invalid furniture catalog in " + scene.path);
                }
                foreach (var item in root.GetComponentsInChildren<FurniturePlacement>(true))
                    if (string.IsNullOrWhiteSpace(item.InstanceId) || !instanceIds.Add(item.InstanceId))
                        throw new BuildFailedException("Missing/duplicate furniture instance_id in " + scene.path + ": " + item.name);
            }
        }

        // Explicit migration of the current test stage; never runs on import or at runtime.
        public static string Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            const string path = "Assets/Gameplay/Grid/FurnitureCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>(path);
            if (!catalog)
            {
                catalog = ScriptableObject.CreateInstance<FurnitureCatalog>();
                var data = new SerializedObject(catalog);
                var entries = data.FindProperty("definitions");
                string[] definitions = { "Assets/Gameplay/Grid/CrateFurniture.asset", "Assets/Gameplay/Grid/LFurniture.asset" };
                entries.arraySize = definitions.Length;
                for (int i = 0; i < definitions.Length; i++)
                    entries.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<FurnitureDefinition>(definitions[i]);
                data.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(catalog, path);
            }
            if (!catalog.Validate(out var error)) throw new InvalidOperationException(error);
            int assigned = 0;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (string scenePath in new[] { "Assets/Scenes/DeckTransitionStage.unity", "Assets/Scenes/TransitionDeck.unity", "Assets/Scenes/TransitionInterior.unity" })
            {
                var scene = SceneManager.GetSceneByPath(scenePath);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                try
                {
                    foreach (var root in scene.GetRootGameObjects())
                    {
                        foreach (var grid in root.GetComponentsInChildren<ShipCellGrid>(true))
                        {
                            var data = new SerializedObject(grid);
                            data.FindProperty("catalog").objectReferenceValue = catalog;
                            if (string.IsNullOrWhiteSpace(grid.OwnerId)) data.FindProperty("ownerId").stringValue = Guid.NewGuid().ToString("N");
                            data.ApplyModifiedProperties();
                            var mode = grid.GetComponent<ShipPlacementMode>();
                            if (mode)
                            {
                                var selection = grid.GetComponent<FurnitureSelection>();
                                if (!selection) selection = Undo.AddComponent<FurnitureSelection>(grid.gameObject);
                                var modeData = new SerializedObject(mode);
                                modeData.FindProperty("selection").objectReferenceValue = selection;
                                modeData.ApplyModifiedProperties();
                            }
                        }
                        foreach (var item in root.GetComponentsInChildren<FurniturePlacement>(true))
                        {
                            if (string.IsNullOrWhiteSpace(item.InstanceId))
                            {
                                var data = new SerializedObject(item);
                                data.FindProperty("instanceId").stringValue = Guid.NewGuid().ToString("N");
                                data.ApplyModifiedProperties();
                                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
                                assigned++;
                            }
                            if (!ids.Add(item.InstanceId)) throw new InvalidOperationException("Duplicate authored instance_id: " + item.InstanceId);
                        }
                    }
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            }
            AssetDatabase.SaveAssets();
            return "Catalog/selection connected; authored IDs assigned: " + assigned;
        }
    }
}
