using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Ships;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GreatVoyage.Editor
{
    // The preview copies geometry only. Prefabs own the content.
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
            EditorApplication.projectChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode)
                {
                    Clear();
                }

                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    Invalidate();
                }
            };
            EditorSceneManager.sceneOpened += (_, _) => Invalidate();
            PrefabStage.prefabStageClosing += _ => Invalidate();
            PrefabStage.prefabStageOpened += _ => Invalidate();
        }

        private static void Invalidate()
        {
            signature = null;
            RequestRefresh();
        }

        private static void OnObjectsChanged(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeGameObjectOrComponentProperties)
                {
                    continue;
                }

                stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var change);
                var value = EditorUtility.EntityIdToObject(change.entityId);
                if (value is ShipDefinition || value is ShipInstance)
                {
                    RequestRefresh();
                    return;
                }
            }
        }

        private static void RequestRefresh()
        {
            if (queued)
                return;
            queued = true;
            EditorApplication.delayCall += RunRefresh;
        }

        private static void RunRefresh()
        {
            queued = false;
            Refresh();
        }

        public static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            {
                Clear();
                return;
            }

            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && !stage.prefabContentsRoot)
            {
                Clear();
                return;
            }

            var ships = stage != null
                ? stage.prefabContentsRoot.GetComponentsInChildren<ShipInstance>(true)
                : Object.FindObjectsByType<ShipInstance>(FindObjectsInactive.Include);
            System.Array.Sort(ships, (a, b) => string.CompareOrdinal(a.GetEntityId().ToString(), b.GetEntityId().ToString()));
            var stamp = new System.Text.StringBuilder();
            foreach (var ship in ships)
            {
                if (ship.Definition && ship.Carrier)
                {
                    stamp.Append(ship.GetEntityId().ToString()).Append(':').Append(ship.Carrier.GetEntityId().ToString())
                        .Append(':').Append(EditorJsonUtility.ToJson(ship.Definition));
                }
            }

            string next = stamp.ToString();
            if (signature == next && previews.TrueForAll(preview => preview))
                return;
            Clear();
            foreach (var ship in ships)
            {
                if (!ship.Definition || !ship.Carrier)
                {
                    continue;
                }

                var preview = new GameObject("Space Preview (Editor only - edit source Prefabs)");
                preview.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild | HideFlags.NotEditable;
                preview.transform.SetParent(ship.Carrier, false);
                previews.Add(preview);
                foreach (var entry in ship.Definition.Spaces)
                {
                    if (!entry.prefab || !entry.prefab.Zone)
                    {
                        continue;
                    }

                    var space = new GameObject(entry.type + " - " + entry.prefab.name);
                    space.transform.SetParent(preview.transform, false);
                    space.transform.localPosition = entry.prefab.Zone.LocalOrigin;
                    using var data = new SerializedObject(entry.prefab.Zone);
                    var masks = data.FindProperty("blackMasks");
                    var excluded = new HashSet<Renderer>();
                    for (int i = 0; i < masks.arraySize; i++)
                    {
                        if (masks.GetArrayElementAtIndex(i).objectReferenceValue is Renderer renderer)
                        {
                            excluded.Add(renderer);
                        }
                    }

                    CopyGeometry(entry.prefab.transform, space.transform, excluded);
                }

                foreach (var node in preview.GetComponentsInChildren<Transform>(true))
                {
                    node.gameObject.hideFlags = preview.hideFlags;
                }
            }
            signature = next;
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
            if (!ship.Definition || !ship.Carrier)
                return;
            using var data = new SerializedObject(ship);
            var grid = data.FindProperty("grid").objectReferenceValue as ShipCellGrid;
            if (!grid)
                return;
            var matrix = Gizmos.matrix;
            var color = Gizmos.color;
            try
            {
                Gizmos.matrix = ship.Carrier.localToWorldMatrix;
                Gizmos.color = Color.cyan;
                foreach (var space in ship.Definition.Spaces)
                {
                    if (!space.prefab || !space.prefab.Zone)
                    {
                        continue;
                    }

                    var origin = space.prefab.Zone.LocalOrigin;
                    foreach (var definition in space.prefab.GetComponentsInChildren<PlatformGridDefinition>(true))
                    {
                        foreach (var cell in definition.GetPlaceableCells(space.prefab.Zone, grid.CellSize))
                        {
                            var center = origin + ((Vector3)cell.index + Vector3.one * .5f) * grid.CellSize;
                            Gizmos.DrawWireCube(center, Vector3.one * grid.CellSize);
                        }
                    }
                }
            }
            finally
            {
                Gizmos.matrix = matrix;
                Gizmos.color = color;
            }
        }

        private static void Clear()
        {
            foreach (var preview in previews)
            {
                if (preview)
                {
                    Object.DestroyImmediate(preview);
                }
            }

            previews.Clear();
            signature = null;
        }
    }
}
