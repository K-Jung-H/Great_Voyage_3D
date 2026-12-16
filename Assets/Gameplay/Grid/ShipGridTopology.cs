using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.Grid
{
    // Immutable placement topology; ship movement never rebuilds these indices.
    internal sealed class ShipGridTopology
    {
        private readonly Dictionary<Vector3Int, string> regions = new();
        private readonly Dictionary<Vector3Int, string> zones = new();
        private readonly IReadOnlyList<ShipCellGrid.Cell> cells;

        public IReadOnlyList<ShipCellGrid.Cell> Cells => cells;

        public ShipGridTopology(IEnumerable<ShipCellGrid.Cell> source,
            IReadOnlyDictionary<Vector3Int, string> zoneIds)
        {
            var snapshot = new List<ShipCellGrid.Cell>();
            foreach (var cell in source)
            {
                if (!regions.TryAdd(cell.index, cell.region))
                {
                    throw new InvalidOperationException("Overlapping platform cells: " + cell.index);
                }

                if (zoneIds != null && zoneIds.TryGetValue(cell.index, out var zoneId))
                {
                    zones.Add(cell.index, zoneId);
                }

                snapshot.Add(cell);
            }
            cells = snapshot.AsReadOnly();
        }

        public bool TryGetRegion(Vector3Int cell, out string region) => regions.TryGetValue(cell, out region);

        public bool ContainsInZone(Vector3Int cell, string zoneId) =>
            zoneId != null && zones.TryGetValue(cell, out var owner) && owner == zoneId;
    }
}
