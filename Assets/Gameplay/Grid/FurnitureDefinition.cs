using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace GreatVoyage.Grid
{
    [CreateAssetMenu(menuName = "Great Voyage/Furniture/Box Definition")]
    public sealed class FurnitureDefinition : ScriptableObject
    {
        [FormerlySerializedAs("furnitureId"), SerializeField] private string typeId = "crate";
        [SerializeField] private Vector3Int size = new(2, 1, 1);
        [SerializeField] private Vector3Int[] customCells = System.Array.Empty<Vector3Int>();
        [SerializeField] private GameObject prefab;
        public GameObject Prefab => prefab;
        public Vector3 Pivot => prefab && prefab.TryGetComponent<FurnitureFootprint>(out var footprint) ? (Vector3)footprint.CenterCell : Vector3.zero;
        public string FurnitureId => typeId;
        public string TypeId => typeId;
        public Vector3Int Size => size;

        public void GetOccupiedCells(Vector3Int anchor, int turns, List<Vector3Int> result)
        {
            result.Clear(); if (prefab && prefab.TryGetComponent<FurnitureFootprint>(out var footprint)) { footprint.GetCells(anchor, turns, result); return; }
            var source = new HashSet<Vector3Int>();
            if (customCells.Length > 0)
                foreach (var cell in customCells) source.Add(cell);
            else
                for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                for (int z = 0; z < size.z; z++)
                    source.Add(new Vector3Int(x, y, z));
            foreach (var cell in source)
            {
                var offset = cell;
                for (int i = 0; i < (turns & 3); i++)
                    offset = new Vector3Int(offset.z, offset.y, -offset.x);
                result.Add(anchor + offset);
            }
        }

        private void OnValidate()
        {
            size = Vector3Int.Max(Vector3Int.one, Vector3Int.Min(size, Vector3Int.one * 32));
        }
    }
}
