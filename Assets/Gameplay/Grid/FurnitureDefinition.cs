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

        public void GetBoxes(List<BoundsInt> result)
        {
            var cells = new List<Vector3Int>();
            GetOccupiedCells(Vector3Int.zero, 0, cells);
            cells.Sort((a,b) => { int c=a.y.CompareTo(b.y); if(c!=0) return c; c=a.z.CompareTo(b.z); return c!=0?c:a.x.CompareTo(b.x); });
            var remaining = new HashSet<Vector3Int>(cells);
            result.Clear();
            foreach (var start in cells)
            {
                if (!remaining.Contains(start)) continue;
                var extent = Vector3Int.one;
                for (int axis = 0; axis < 3; axis++)
                {
                    bool expand = true;
                    while (expand)
                    {
                        var next = extent;
                        next[axis]++;
                        for (int x=0; x<next.x && expand; x++)
                        for (int y=0; y<next.y && expand; y++)
                        for (int z=0; z<next.z; z++)
                            if (!remaining.Contains(start+new Vector3Int(x,y,z))) { expand=false; break; }
                        if (expand) extent=next;
                    }
                }
                for(int x=0;x<extent.x;x++)
                for(int y=0;y<extent.y;y++)
                for(int z=0;z<extent.z;z++) remaining.Remove(start+new Vector3Int(x,y,z));
                result.Add(new BoundsInt(start,extent));
            }
        }
        private void OnValidate()
        {
            size = Vector3Int.Max(Vector3Int.one, Vector3Int.Min(size, Vector3Int.one * 32));
        }
    }
}



