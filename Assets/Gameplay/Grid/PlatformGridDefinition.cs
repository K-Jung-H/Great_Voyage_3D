using System;
using System.Collections.Generic;
using GreatVoyage.Zones;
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

        public IEnumerable<ShipCellGrid.Cell> GetPlaceableCells(SimulationZone zone, float cellSize)
        {
            var reserved = new List<Bounds>();
            foreach (var portal in zone.GetComponentsInChildren<ZonePortal>(true))
            {
                var toZone = zone.transform.worldToLocalMatrix * portal.transform.localToWorldMatrix;
                var trigger = portal.TriggerBounds;
                var area = new Bounds(toZone.MultiplyPoint3x4(trigger.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                {
                    var sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    area.Encapsulate(toZone.MultiplyPoint3x4(trigger.center + Vector3.Scale(trigger.extents, sign)));
                }

                reserved.Add(area);
            }

            // Ignore shared faces and transform roundoff along the grid boundary.
            var size = Vector3.one * (cellSize * .9999f);
            foreach (var cell in bakedCells)
            {
                var center = ((Vector3)cell.index + Vector3.one * .5f) * cellSize;
                if (!Overlaps(new Bounds(center, size), reserved))
                {
                    yield return cell;
                }
            }
        }

        private static bool Overlaps(Bounds cell, List<Bounds> reserved)
        {
            foreach (var area in reserved)
            {
                if (area.Intersects(cell))
                    return true;
            }

            return false;
        }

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
                {
                    for (int y = 0; y < region.size.y; y++)
                    {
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
                }
            }
            bakedCells.Clear();
            foreach (var pair in result)
            {
                bakedCells.Add(new ShipCellGrid.Cell(pair.Key, pair.Value));
            }
        }

#endif
    }
}
