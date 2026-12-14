using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Ships;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GreatVoyage.Editor
{
    // Script-free, derived preview per vessel; Prefabs remain the only content source.
    [InitializeOnLoad]
    public static class ShipZoneSceneView
    {
        private static readonly List<GameObject> previews = new();
        private static string signature;
        private static bool queued;
        static ShipZoneSceneView()
        {
            RequestRefresh();
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.hierarchyChanged += RequestRefresh;
            ObjectChangeEvents.changesPublished += OnObjectsChanged;
            EditorApplication.projectChanged += () => { signature = null; RequestRefresh(); };
            Undo.undoRedoPerformed += () => { signature = null; RequestRefresh(); };
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Clear();
                if (state == PlayModeStateChange.EnteredEditMode) { signature = null; RequestRefresh(); }
            };
            EditorSceneManager.sceneOpened += (_, _) => { signature = null; RequestRefresh(); };
            PrefabStage.prefabStageClosing += _ => { signature = null; RequestRefresh(); };
            PrefabStage.prefabStageOpened += _ => { signature = null; RequestRefresh(); };
        }
        private static void OnObjectsChanged(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeGameObjectOrComponentProperties) continue;
                stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var change);
                var value = EditorUtility.EntityIdToObject(change.entityId);
                if (value is ShipDefinition || value is ShipInstance) { RequestRefresh(); return; }
            }
        }
        private static void RequestRefresh()
        {
            if (queued) return;
            queued = true;
            EditorApplication.delayCall += () => { queued = false; Refresh(); };
        }
        public static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { Clear(); signature = null; return; }
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            var ships = stage != null
                ? stage.prefabContentsRoot.GetComponentsInChildren<ShipInstance>(true)
                : Object.FindObjectsByType<ShipInstance>(FindObjectsInactive.Include);
            System.Array.Sort(ships, (a, b) => string.CompareOrdinal(a.GetEntityId().ToString(), b.GetEntityId().ToString()));
            var stamp = new System.Text.StringBuilder();
            foreach (var ship in ships)
                if (ship.Definition && ship.Carrier)
                    stamp.Append(ship.GetEntityId().ToString()).Append(':').Append(ship.Carrier.GetEntityId().ToString())
                        .Append(':').Append(EditorJsonUtility.ToJson(ship.Definition));
            string next = stamp.ToString();
            if (signature == next) return;
            Clear();
            signature = next;
            foreach (var ship in ships)
            {
                if (!ship.Definition || !ship.Carrier) continue;
                var preview = new GameObject("Space Preview (Editor only - edit source Prefabs)");
                preview.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild | HideFlags.NotEditable;
                preview.transform.SetParent(ship.Carrier, false);
                previews.Add(preview);
                foreach (var entry in ship.Definition.Spaces)
                {
                    if (!entry.prefab) continue;
                    var space = new GameObject(entry.type + " - " + entry.prefab.name);
                    space.transform.SetParent(preview.transform, false);
                    space.transform.localPosition = entry.prefab.Zone.LocalOrigin;
                    var masks = new SerializedObject(entry.prefab.Zone).FindProperty("blackMasks");
                    var excluded = new HashSet<Renderer>();
                    for (int i = 0; i < masks.arraySize; i++)
                        if (masks.GetArrayElementAtIndex(i).objectReferenceValue is Renderer renderer) excluded.Add(renderer);
                    CopyGeometry(entry.prefab.transform, space.transform, excluded);
                }
                foreach (var node in preview.GetComponentsInChildren<Transform>(true)) node.gameObject.hideFlags = preview.hideFlags;
            }
            SceneView.RepaintAll();
        }
        private static void CopyGeometry(Transform source, Transform target, HashSet<Renderer> excluded)
        {
            if (source.TryGetComponent<MeshFilter>(out var filter) && source.TryGetComponent<MeshRenderer>(out var renderer) && !excluded.Contains(renderer))
            {
                target.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = target.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.enabled = renderer.enabled;
            }
            foreach (Transform child in source)
            {
                var go = new GameObject(child.name);
                go.transform.SetParent(target, false);
                go.transform.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                go.transform.localScale = child.localScale;
                CopyGeometry(child, go.transform, excluded);
                go.SetActive(child.gameObject.activeSelf);
            }
        }
        [DrawGizmo(GizmoType.Selected)]
        private static void DrawGrid(ShipInstance ship, GizmoType type)
        {
            if (!ship.Definition || !ship.Carrier) return;
            var grid = new SerializedObject(ship).FindProperty("grid").objectReferenceValue as ShipCellGrid;
            if (!grid) return;
            Gizmos.matrix = ship.Carrier.localToWorldMatrix;
            Gizmos.color = Color.cyan;
            foreach (var space in ship.Definition.Spaces)
                if (space.prefab)
                    foreach (var definition in space.prefab.GetComponentsInChildren<PlatformGridDefinition>(true))
                        foreach (var cell in definition.BakedCells)
                            Gizmos.DrawWireCube(space.prefab.Zone.LocalOrigin + ((Vector3)cell.index + Vector3.one * .5f) * grid.CellSize,
                                Vector3.one * grid.CellSize);
        }
        private static void Clear()
        {
            foreach (var preview in previews) if (preview) Object.DestroyImmediate(preview);
            previews.Clear();
        }
    }
}
