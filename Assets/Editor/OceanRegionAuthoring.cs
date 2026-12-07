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
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Use Edit Mode.");
            var selected = Selection.activeGameObject;
            var source = selected ? selected.GetComponent<DwtOceanRegion>() : null;
            if (!source || !source.WaveField || !source.WaveField.QualityProfile)
                throw new InvalidOperationException("Select an Ocean region with a shared Wave Field/profile.");
            var scene = source.gameObject.scene;
            Vector3 desired = source.transform.position + Vector3.right * source.Width;
            foreach (var existing in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DwtOceanRegion>(true)))
            {
                if (existing.WaveField != source.WaveField)
                    continue;
                Vector3 difference = existing.transform.position - desired;
                if (Mathf.Abs(difference.x) < (existing.Width + source.Width) * .5f - .001f && Mathf.Abs(difference.z) < (existing.Depth + source.Depth) * .5f - .001f)
                    throw new InvalidOperationException("The adjacent area already contains an Ocean region.");
            }

            var owner = new GameObject("Linked Ocean Region");
            Undo.RegisterCreatedObjectUndo(owner, "Create linked Ocean region");
            SceneManager.MoveGameObjectToScene(owner, scene);
            owner.layer = source.gameObject.layer;
            owner.transform.SetParent(source.transform, false);
            owner.transform.localPosition = new Vector3(source.Width, 0, 0);
            owner.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = source.WaveField.WaveMaterial;
            var region = owner.AddComponent<DwtOceanRegion>();
            EditorUtility.CopySerialized(source, region);
            var data = new SerializedObject(region);
            data.FindProperty("waveSource").objectReferenceValue = null;
            data.ApplyModifiedPropertiesWithoutUndo();
            region.ConfigureWaveField(source.WaveField);
            // Proxy-only binding for the reversible MeshRenderer fallback.
            // With an explicit field it owns no clock, history or GPU buffers.
            var binding = owner.AddComponent<DwtWaterInteractions>();
            binding.ConfigureWaveField(source.WaveField);
            renderer.enabled = false;
            if (!source.ValidateConnection(region, out var reason))
            {
                Undo.DestroyObjectImmediate(owner);
                throw new InvalidOperationException(reason);
            }

            // Join the existing Zone renderer gates so indoors hides all regions.
            foreach (var gate in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ZoneEnvironmentVisibility>(true)))
            {
                var serialized = new SerializedObject(gate);
                var list = serialized.FindProperty("exteriorRenderers");
                int next = list.arraySize;
                list.arraySize++;
                list.GetArrayElementAtIndex(next).objectReferenceValue = renderer;
                serialized.ApplyModifiedProperties();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = owner;
            Debug.Log("Linked region created: " + reason + " Save the scene to retain it.");
        }
    }
}
