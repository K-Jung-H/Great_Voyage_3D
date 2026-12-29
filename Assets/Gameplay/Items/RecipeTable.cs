using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.Items
{
    [CreateAssetMenu(menuName = "Great Voyage/Cooking/Recipe Table")]
    public sealed class RecipeTable : ScriptableObject
    {
        [SerializeField] private RecipeDefinition[] recipes;
        [SerializeField] private ItemDefinition waste;
        [SerializeField] private float failedCookingDuration = 4;
        private readonly Dictionary<string, RecipeDefinition> byId = new();
        private readonly Dictionary<(int, int, int), RecipeDefinition> combinations = new();
        private ItemCatalog items;

        public ItemDefinition Waste => waste;
        public float FailedCookingDuration => failedCookingDuration;
        public IReadOnlyList<RecipeDefinition> Recipes => recipes;

        private int Index(ItemDefinition item)
        {
            return item && items.TryGetIndex(item.ItemId, out int index) && items[index] == item ? index : -1;
        }

        private static (int, int, int) Key(int a, int b, int c)
        {
            if (a > b)
                (a, b) = (b, a);
            if (b > c)
                (b, c) = (c, b);
            if (a > b)
                (a, b) = (b, a);
            return (a, b, c);
        }

        internal bool Build(ItemCatalog catalog, out string error)
        {
            items = catalog;
            byId.Clear();
            combinations.Clear();
            error = "Invalid recipe table or waste.";
            if (recipes == null || recipes.Length == 0 || Index(waste) < 0 || waste.IsFood ||
                !float.IsFinite(failedCookingDuration) || failedCookingDuration <= 0)
                return false;
            var results = new HashSet<FoodDefinition>();
            foreach (var recipe in recipes)
            {
                error = $"Invalid or duplicate recipe: {recipe}";
                if (!recipe || string.IsNullOrWhiteSpace(recipe.RecipeId) || recipe.Ingredients == null ||
                    recipe.Ingredients.Count is < 1 or > 3 || recipe.ResultCount < 1 ||
                    !float.IsFinite(recipe.CookingDuration) || recipe.CookingDuration <= 0 ||
                    recipe.MinimumStock < 0 || recipe.TargetStock < recipe.MinimumStock ||
                    Index(recipe.Result) < 0 || !recipe.Result.FoodStorage || !results.Add(recipe.Result) || !byId.TryAdd(recipe.RecipeId, recipe))
                    return false;
                var inputs = recipe.Ingredients;
                foreach (var input in inputs)
                {
                    if (Index(input) < 0 || !Accepts(input) || input == waste || input == recipe.Result)
                        return false;
                }
                var key = Key(Index(inputs[0]), inputs.Count > 1 ? Index(inputs[1]) : -1,
                    inputs.Count > 2 ? Index(inputs[2]) : -1);
                if (!combinations.TryAdd(key, recipe))
                    return false;
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] is not FoodDefinition food)
                    continue;
                error = $"Invalid preference ingredients: {food.ItemId}";
                var seen = new HashSet<ItemDefinition>();
                if (food.PreferenceIngredients == null)
                    return false;
                foreach (var item in food.PreferenceIngredients)
                    if (Index(item) < 0 || item == waste || !seen.Add(item))
                        return false;
            }
            error = null;
            return true;
        }

        public RecipeDefinition Find(string id) => id != null && byId.TryGetValue(id, out var recipe) ? recipe : null;

        public RecipeDefinition Match(ItemDefinition first, ItemDefinition second = null, ItemDefinition third = null)
        {
            int a = Index(first), b = Index(second), c = Index(third);
            if (first && a < 0 || second && b < 0 || third && c < 0)
                return null;
            return combinations.TryGetValue(Key(a, b, c), out var recipe) ? recipe : null;
        }

        internal bool Accepts(ItemDefinition item) => (item.StorageTypes & StorageType.Ingredient) != 0;
    }
}
