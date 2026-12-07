using GreatVoyage.Ships;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GreatVoyage.Editor
{
    // Derived, non-persistent geometry. The space prefab assets remain the authoring source.
    [InitializeOnLoad]
    public static class ShipZoneSceneView
    {
        private static GameObject preview;
        static ShipZoneSceneView()
        {
            EditorApplication.delayCall += Refresh;
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Clear();
                if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Refresh;
            };
            EditorSceneManager.sceneOpened += (_, _) => EditorApplication.delayCall += Refresh;
            PrefabStage.prefabStageClosing += _ => EditorApplication.delayCall += Refresh;
        }

        [MenuItem("Great Voyage/Ship/Refresh space preview")]
        public static void Refresh()
        {
            Clear();
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            var loader = Object.FindAnyObjectByType<ZoneSceneLoader>();
            if (!loader) return;
            var definition = loader.Definition;
            var carrier = loader.Carrier;
            if (!definition || !carrier) return;
            preview = new GameObject("Space Preview (Editor only - edit source Prefabs)");
            preview.transform.SetParent(carrier, false);
            preview.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild | HideFlags.NotEditable;
            foreach (var entry in definition.Spaces)
            {
                if (!entry.prefab) continue;
                var space = Object.Instantiate(entry.prefab, preview.transform);
                space.name = entry.type + " - " + entry.prefab.name;
                space.transform.localPosition = space.Zone.LocalOrigin;
                space.transform.localRotation = Quaternion.identity;
                foreach (var item in space.GetComponentsInChildren<Transform>(true)) item.gameObject.hideFlags = preview.hideFlags;
                var zone = new SerializedObject(space.Zone);
                var masks = zone.FindProperty("blackMasks");
                for (int i = 0; i < masks.arraySize; i++)
                    if (masks.GetArrayElementAtIndex(i).objectReferenceValue is Renderer mask) mask.enabled = false;
            }
            SceneView.RepaintAll();
        }

        private static void Clear()
        {
            if (preview) Object.DestroyImmediate(preview);
            preview = null;
        }
    }
}
