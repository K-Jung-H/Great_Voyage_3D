using System;
using System.Collections.Generic;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Grid
{
    internal sealed class PlacementPreviewView : IDisposable
    {
        private readonly ShipCellGrid grid;
        private readonly MeshFilter overlay;
        private readonly MaterialPropertyBlock tint = new();
        private Mesh mesh;
        private GameObject preview;
        private FurnitureDefinition definition;
        private Renderer[] renderers = Array.Empty<Renderer>();

        public PlacementPreviewView(ShipCellGrid grid, Material overlayMaterial)
        {
            this.grid = grid;
            var go = new GameObject("Placement Grid", typeof(MeshFilter), typeof(MeshRenderer));
            go.SetActive(false);
            go.transform.SetParent(grid.transform, false);
            overlay = go.GetComponent<MeshFilter>();
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = overlayMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Hide();
        }

        public void ShowGrid(SimulationZone zone, int slice)
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            foreach (var cell in grid.Cells)
            {
                if (cell.index.y != slice || !grid.IsCellInZone(cell.index, zone))
                {
                    continue;
                }

                Vector3 min = grid.LocalOrigin + (Vector3)cell.index * grid.CellSize + Vector3.up * .025f;
                int start = vertices.Count;
                float size = grid.CellSize;
                vertices.Add(min);
                vertices.Add(min + Vector3.right * size);
                vertices.Add(min + new Vector3(size, 0, size));
                vertices.Add(min + Vector3.forward * size);
                for (int i = 0; i < 4; i++)
                {
                    indices.Add(start + i);
                    indices.Add(start + (i + 1) % 4);
                }
            }
            if (!mesh)
            {
                mesh = new Mesh { name = "Placement Cell Overlay", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetIndices(indices, MeshTopology.Lines, 0);
            mesh.RecalculateBounds();
            overlay.sharedMesh = mesh;
            overlay.gameObject.SetActive(true);
        }

        private static void CopyGeometry(Transform source, Transform destination)
        {
            if (source.TryGetComponent<MeshFilter>(out var filter) && source.TryGetComponent<MeshRenderer>(out var renderer))
            {
                destination.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var view = destination.gameObject.AddComponent<MeshRenderer>();
                view.sharedMaterials = renderer.sharedMaterials;
                view.enabled = renderer.enabled;
                view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                view.receiveShadows = false;
            }
            foreach (Transform child in source)
            {
                var go = new GameObject(child.name);
                go.transform.SetParent(destination, false);
                go.transform.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                go.transform.localScale = child.localScale;
                CopyGeometry(child, go.transform);
                go.SetActive(child.gameObject.activeSelf);
            }
        }

        public void ShowCandidate(FurnitureDefinition type, Vector3Int cell, int turns, bool valid)
        {
            if (definition != type || !preview)
            {
                if (preview)
                {
                    FurnitureObjects.DestroyOwned(preview);
                }

                preview = new GameObject("Furniture Placement Preview");
                preview.SetActive(false);
                preview.transform.SetParent(grid.transform, false);
                CopyGeometry(type.Prefab.transform, preview.transform);
                renderers = preview.GetComponentsInChildren<Renderer>(true);
                definition = type;
            }
            var rotation = Quaternion.Euler(0, turns * 90, 0);
            preview.transform.SetLocalPositionAndRotation(grid.CellLocalCenter(cell) - rotation * type.Pivot * grid.CellSize, rotation);
            preview.transform.localScale = Vector3.one * grid.CellSize;
            tint.SetColor("_BaseColor", valid ? Color.green : Color.red);
            foreach (var renderer in renderers)
            {
                renderer.SetPropertyBlock(tint);
            }

            preview.SetActive(true);
        }

        public void HideCandidate()
        {
            if (preview)
            {
                preview.SetActive(false);
            }
        }

        public void Hide()
        {
            if (overlay)
            {
                overlay.gameObject.SetActive(false);
            }

            HideCandidate();
        }

        public void Dispose()
        {
            Hide();
            if (overlay)
            {
                FurnitureObjects.DestroyOwned(overlay.gameObject);
            }

            if (preview)
            {
                FurnitureObjects.DestroyOwned(preview);
            }

            if (mesh)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(mesh);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }
            preview = null;
            mesh = null;
        }
    }
}
