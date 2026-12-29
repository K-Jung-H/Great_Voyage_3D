using System.Collections.Generic;
using GreatVoyage.Items;
using UnityEngine;

namespace GreatVoyage.Grid
{
    [CreateAssetMenu(menuName = "Great Voyage/Furniture/Catch Table")]
    public sealed class CatchTable : ScriptableObject
    {
        [System.Serializable]
        private struct Entry
        {
            public FishDefinition fish;
            [Min(0)] public int weight;
        }

        [SerializeField] private Entry[] entries = System.Array.Empty<Entry>();

        internal bool Valid(ItemCatalog catalog)
        {
            if (entries == null)
                return false;
            var seen = new HashSet<FishDefinition>();
            long total = 0;
            foreach (var entry in entries)
            {
                var fish = entry.fish;
                if (!fish || !fish.ValidRange || !fish.FieldSprite || !seen.Add(fish) || entry.weight < 0 ||
                    !catalog.TryGetIndex(fish.ItemId, out var index) || catalog[index] != fish)
                    return false;
                total += entry.weight;
            }
            return total > 0 && total <= int.MaxValue;
        }

        internal bool HasRoom(Inventory inventory, bool requireAll)
        {
            if (inventory.Occupied < inventory.Capacity)
                return true;
            foreach (var entry in entries)
            {
                if (entry.weight == 0)
                    continue;
                bool fits = inventory.Catalog.TryGetIndex(entry.fish.ItemId, out int index) && inventory.SpaceFor(index) > 0;
                if (fits != requireAll)
                    return fits;
            }
            return requireAll;
        }

        internal FishDefinition Roll()
        {
            int total = 0;
            foreach (var entry in entries)
                total += entry.weight;
            int roll = Random.Range(0, total);
            foreach (var entry in entries)
            {
                roll -= entry.weight;
                if (roll < 0)
                    return entry.fish;
            }
            throw new System.InvalidOperationException("No catch candidates.");
        }
    }
}
