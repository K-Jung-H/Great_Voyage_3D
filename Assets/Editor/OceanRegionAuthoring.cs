using System;
using System.Linq;
using GreatVoyage.Ocean;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class OceanRegionAuthoring
    {
        [MenuItem("Great Voyage/Ocean/Create linked adjacent region")]
        public static void CreateAdjacent()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Use Edit Mode.");
            }

            var selected = Selection.activeGameObject;
            var source = selected ? selected.GetComponent<DwtOceanRegion>() : null;
            if (!source || !source.WaveField || !source.WaveField.QualityProfile)
            {
                throw new InvalidOperationException("Select an Ocean region with a shared Wave Field/profile.");
            }

            var scene = source.gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded || EditorUtility.IsPersistent(source))
            {
                throw new InvalidOperationException("Select a region in a loaded scene.");
            }

            if (!source.ValidateConfiguration(out var error))
            {
                throw new InvalidOperationException(error);
            }

            Vector3 desired = source.transform.position + Vector3.right * source.Width;
            foreach (var existing in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DwtOceanRegion>(true)))
            {
                if (existing.WaveField != source.WaveField)
                {
                    continue;
                }

                Vector3 difference = existing.transform.position - desired;
                if (Mathf.Abs(difference.x) < (existing.Width + source.Width) * .5f - .001f && Mathf.Abs(difference.z) < (existing.Depth + source.Depth) * .5f - .001f)
                {
                    throw new InvalidOperationException("The adjacent area already contains an Ocean region.");
                }
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create linked Ocean region");
            try
            {
                var owner = new GameObject("Linked Ocean Region");
                Undo.RegisterCreatedObjectUndo(owner, "Create linked Ocean region");
                SceneManager.MoveGameObjectToScene(owner, scene);
                var renderer = CreateRegion(owner, source);
                RegisterVisibility(scene, renderer);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                Selection.activeGameObject = owner;
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
            finally
            {
                Undo.IncrementCurrentGroup();
            }
        }

        private static MeshRenderer CreateRegion(GameObject owner, DwtOceanRegion source)
        {
            owner.layer = source.gameObject.layer;
            owner.transform.SetParent(source.transform, false);
            owner.transform.localPosition = new Vector3(source.Width, 0, 0);
            owner.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = source.WaveField.WaveMaterial;
            var region = owner.AddComponent<DwtOceanRegion>();
            EditorUtility.CopySerialized(source, region);
            region.ConfigureWaveField(source.WaveField);
            renderer.enabled = false;
            if (!source.ValidateConnection(region, out var reason))
            {
                throw new InvalidOperationException(reason);
            }

            return renderer;
        }

        private static void RegisterVisibility(Scene scene, MeshRenderer renderer)
        {
            foreach (var gate in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ZoneEnvironmentVisibility>(true)))
            {
                using var serialized = new SerializedObject(gate);
                var list = serialized.FindProperty("exteriorRenderers");
                int next = list.arraySize;
                list.arraySize++;
                list.GetArrayElementAtIndex(next).objectReferenceValue = renderer;
                serialized.ApplyModifiedProperties();
            }
        }
    }
}
