using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.Grid
{
    public sealed class PlatformGridDefinition : MonoBehaviour
    {
        [Serializable]
        public struct Region
        {
            public string id;
            public Vector3Int minimum;
            public Vector3Int size;
        }

        [SerializeField] private Region[] regions = Array.Empty<Region>();
        [SerializeField, HideInInspector] private List<ShipCellGrid.Cell> bakedCells = new();
        public IReadOnlyList<ShipCellGrid.Cell> BakedCells => bakedCells;

#if UNITY_EDITOR
        private void OnValidate()
        {
            var result = new Dictionary<Vector3Int, string>();
            foreach (var region in regions)
            {
                if (string.IsNullOrWhiteSpace(region.id) || region.size.x < 1 ||
                    region.size.y < 1 || region.size.z < 1 ||
                    (double)region.size.x * region.size.y * region.size.z > 100000)
                {
                    Debug.LogError("Invalid platform Grid region.", this);
                    bakedCells.Clear();
                    return;
                }
                for (int x = 0; x < region.size.x; x++)
                for (int y = 0; y < region.size.y; y++)
                for (int z = 0; z < region.size.z; z++)
                {
                    var cell = region.minimum + new Vector3Int(x, y, z);
                    if (result.TryGetValue(cell, out var owner) && owner != region.id)
                    {
                        Debug.LogError("Grid regions overlap: " + cell, this);
                        bakedCells.Clear();
                        return;
                    }
                    result[cell] = region.id;
                }
            }
            bakedCells.Clear();
            foreach (var pair in result) bakedCells.Add(new ShipCellGrid.Cell(pair.Key, pair.Value));
        }

        private void OnDrawGizmosSelected()
        {
            var grid = UnityEngine.Object.FindAnyObjectByType<ShipCellGrid>();
            float size = grid ? grid.CellSize : .5f;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.cyan;
            foreach (var cell in bakedCells)
                Gizmos.DrawWireCube(((Vector3)cell.index + Vector3.one * .5f) * size, Vector3.one * size);
        }
#endif
    }
}
