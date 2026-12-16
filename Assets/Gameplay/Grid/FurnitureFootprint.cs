using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.Grid
{
    public sealed class FurnitureFootprint : MonoBehaviour
    {
        [SerializeField] private Vector3Int centerCell;
        [SerializeField] private Vector3Int[] occupiedCells = { Vector3Int.zero };
        public Vector3Int CenterCell => centerCell;

        public bool Validate(out string error)
        {
            error = null;
            if (occupiedCells == null || occupiedCells.Length == 0)
            {
                error = "Empty footprint.";
            }
            else
            {
                var unique = new HashSet<Vector3Int>();
                foreach (var cell in occupiedCells)
                {
                    if (!unique.Add(cell))
                    {
                        error = "Duplicate footprint cell: " + cell;
                        break;
                    }
                }

                if (error == null && !unique.Contains(centerCell))
                {
                    error = "Center Cell must belong to the footprint.";
                }
            }
            return error == null;
        }

        public void GetCells(Vector3Int anchor, int turns, List<Vector3Int> result)
        {
            result.Clear();
            foreach (var cell in occupiedCells)
            {
                Vector3Int offset = cell - centerCell;
                for (int i = 0; i < (turns & 3); i++)
                {
                    offset = new Vector3Int(offset.z, offset.y, -offset.x);
                }

                var index = anchor + offset;
                if (!result.Contains(index))
                {
                    result.Add(index);
                }
            }
        }
    }
}
