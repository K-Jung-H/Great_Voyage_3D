using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.Grid
{
    [CreateAssetMenu(menuName = "Great Voyage/Furniture/Catalog")]
    public sealed class FurnitureCatalog : ScriptableObject
    {
        [SerializeField] private FurnitureDefinition[] definitions = Array.Empty<FurnitureDefinition>();
        [SerializeField] private Items.ItemCatalog items;
        [SerializeField] private GameRule rules;
        internal Items.RecipeTable Recipes => rules.Recipes;
        public Items.ItemCatalog Items => items;
        private Dictionary<string, FurnitureDefinition> byId;
        public int Count => definitions.Length;
        public FurnitureDefinition this[int index] => definitions[index];

        public bool TryGet(string typeId, out FurnitureDefinition definition)
        {
            definition = null;
            if (byId == null && !Validate(out _))
                return false;
            return typeId != null && byId.TryGetValue(typeId, out definition);
        }

        public bool Validate(out string error)
        {
            error = null;
            if (!items || !items.Validate(out error))
            {
                error ??= "Item catalog is missing.";
                byId = null;
                return false;
            }
            if (!rules || !rules.Recipes || !rules.Recipes.Build(items, out error))
            {
                error ??= "Missing recipe rules.";
                byId = null;
                return false;
            }
            var validated = new Dictionary<string, FurnitureDefinition>(StringComparer.Ordinal);
            if (definitions == null || definitions.Length == 0)
            {
                error = "Furniture catalog is empty.";
            }
            else
            {
                foreach (var definition in definitions)
                {
                    if (!definition || string.IsNullOrWhiteSpace(definition.TypeId))
                    {
                        error = "Missing furniture definition or type_id.";
                        break;
                    }
                    if (!validated.TryAdd(definition.TypeId, definition))
                    {
                        error = "Duplicate type_id: " + definition.TypeId;
                        break;
                    }
                    if (!definition.Prefab || !definition.Prefab.TryGetComponent<FurnitureFootprint>(out var footprint))
                    {
                        error = "Missing prefab/footprint: " + definition.TypeId;
                        break;
                    }
                    if (!footprint.Validate(out error) || !definition.ValidateWork(footprint, items, out error))
                    {
                        error = definition.TypeId + ": " + error;
                        break;
                    }
                }
            }

            byId = error == null ? validated : null;
            return error == null;
        }

        private void OnValidate()
        {
            byId = null;
        }
    }
}
