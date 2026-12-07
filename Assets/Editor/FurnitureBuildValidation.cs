using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public sealed class FurnitureBuildValidation : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        public int callbackOrder => 0;
        private readonly HashSet<string> instanceIds = new(StringComparer.Ordinal);
        private readonly HashSet<string> ownerIds = new(StringComparer.Ordinal);

        public static void ValidateCatalogs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:FurnitureCatalog"))
            {
                var catalog = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (!catalog.Validate(out var error)) throw new BuildFailedException(catalog.name + ": " + error);
            }
        }
        public void OnPreprocessBuild(BuildReport report)
        {
            instanceIds.Clear();
            ownerIds.Clear();
            ValidateCatalogs();
        }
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

    }
}
