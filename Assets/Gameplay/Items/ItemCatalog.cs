using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.Items
{
    [CreateAssetMenu(menuName = "Great Voyage/Items/Catalog")]
    public sealed class ItemCatalog : ScriptableObject
    {
        [SerializeField] private ItemDefinition[] definitions = Array.Empty<ItemDefinition>();
        [SerializeField, Min(1)] private int playerSlots = 12;
        [SerializeField, Min(1)] private int crewSlots = 4;
        private Dictionary<string, int> indices;

        public int Count => definitions.Length;
        public ItemDefinition this[int index] => definitions[index];
        public int PlayerSlots => playerSlots;
        public int CrewSlots => crewSlots;

        public bool Validate(out string error)
        {
            indices = null;
            if (definitions == null || definitions.Length == 0 || playerSlots < 1 || crewSlots < 1)
            {
                error = "Missing items or invalid personal inventory capacity.";
                return false;
            }

            var next = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < definitions.Length; i++)
            {
                var item = definitions[i];
                if (!item || string.IsNullOrWhiteSpace(item.ItemId) || item.MaxStack < 1 ||
                    !next.TryAdd(item.ItemId, i))
                {
                    error = $"Invalid or duplicate item at index {i}.";
                    return false;
                }
            }
            indices = next;
            error = null;
            return true;
        }

        public bool TryGetIndex(string id, out int index)
        {
            index = -1;
            if (id == null || indices == null && !Validate(out _))
                return false;
            if (!indices.TryGetValue(id, out int found))
                return false;
            index = found;
            return true;
        }

        private void OnValidate()
        {
            indices = null;
        }
    }
}
