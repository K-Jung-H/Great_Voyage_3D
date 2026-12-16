using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace GreatVoyage.Grid
{
    [CreateAssetMenu(menuName = "Great Voyage/Furniture/Box Definition")]
    public sealed class FurnitureDefinition : ScriptableObject
    {
        [FormerlySerializedAs("furnitureId"), SerializeField] private string typeId = "crate";
        [SerializeField] private GameObject prefab;
        public GameObject Prefab => prefab;
        public Vector3 Pivot => prefab && prefab.TryGetComponent<FurnitureFootprint>(out var footprint) ? (Vector3)footprint.CenterCell : Vector3.zero;
        public string TypeId => typeId;

        public void GetOccupiedCells(Vector3Int anchor, int turns, List<Vector3Int> result)
        {
            result.Clear();
            if (prefab && prefab.TryGetComponent<FurnitureFootprint>(out var footprint))
            {
                footprint.GetCells(anchor, turns, result);
            }
        }
    }
}
