using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.Grid
{
    internal sealed class FurnitureState
    {
        internal sealed class Entry
        {
            public string InstanceId { get; }

            public string TypeId { get; }

            public string ZoneId { get; }

            public Vector3Int Anchor { get; }

            public int Turns { get; }

            public IReadOnlyList<Vector3Int> Cells { get; }

            public Entry(string id, string type, string zone, Vector3Int anchor, int turns,
                IEnumerable<Vector3Int> cells)
            {
                InstanceId = id;
                TypeId = type;
                ZoneId = zone;
                Anchor = anchor;
                Turns = turns;
                Cells = new List<Vector3Int>(cells).AsReadOnly();
            }
        }

        private readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
        private readonly Dictionary<Vector3Int, string> occupancy = new();
        public IEnumerable<Entry> Entries => entries.Values;

        public bool TryGet(string id, out Entry entry)
        {
            entry = null;
            return id != null && entries.TryGetValue(id, out entry);
        }

        public bool CanOccupy(Vector3Int cell, string self) =>
            !occupancy.TryGetValue(cell, out var owner) || owner == self;

        public HashSet<string> FindChangedZones(FurnitureState replacement)
        {
            var zones = new HashSet<string>(StringComparer.Ordinal);
            foreach (var current in Entries)
            {
                if (!replacement.TryGet(current.InstanceId, out var next))
                {
                    zones.Add(current.ZoneId);
                    continue;
                }

                if (current.TypeId != next.TypeId || current.ZoneId != next.ZoneId ||
                    current.Anchor != next.Anchor || current.Turns != next.Turns)
                {
                    zones.Add(current.ZoneId);
                    zones.Add(next.ZoneId);
                }
            }

            foreach (var next in replacement.Entries)
            {
                if (!entries.ContainsKey(next.InstanceId))
                {
                    zones.Add(next.ZoneId);
                }
            }

            return zones;
        }

        public void Remove(string id)
        {
            if (!TryGet(id, out var previous))
                return;
            foreach (var cell in previous.Cells)
            {
                occupancy.Remove(cell);
            }

            entries.Remove(id);
        }

        // Rollback touches only the affected footprint, never the whole layout.
        public void Commit(Entry next)
        {
            if (string.IsNullOrWhiteSpace(next.InstanceId))
            {
                throw new InvalidOperationException("Furniture instance_id is required.");
            }

            foreach (var cell in next.Cells)
            {
                if (!CanOccupy(cell, next.InstanceId))
                {
                    throw new InvalidOperationException("Cell occupied: " + cell);
                }
            }

            TryGet(next.InstanceId, out var previous);
            Remove(next.InstanceId);
            try
            {
                entries.Add(next.InstanceId, next);
                foreach (var cell in next.Cells)
                {
                    occupancy.Add(cell, next.InstanceId);
                }
            }
            catch
            {
                foreach (var cell in next.Cells)
                {
                    if (occupancy.TryGetValue(cell, out var owner) && owner == next.InstanceId)
                    {
                        occupancy.Remove(cell);
                    }
                }

                entries.Remove(next.InstanceId);
                if (previous != null)
                {
                    entries.Add(previous.InstanceId, previous);
                    foreach (var cell in previous.Cells)
                    {
                        occupancy.Add(cell, previous.InstanceId);
                    }
                }
                throw;
            }
        }
    }
}
