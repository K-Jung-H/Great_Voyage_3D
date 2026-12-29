using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.Items
{
    [CreateAssetMenu(menuName = "Great Voyage/Cooking/Recipe")]
    public sealed class RecipeDefinition : ScriptableObject
    {
        [SerializeField] private string recipeId;
        [SerializeField] private ItemDefinition[] ingredients;
        [SerializeField] private FoodDefinition result;
        [SerializeField, Min(1)] private int resultCount = 1;
        [SerializeField, Min(.01f)] private float cookingDuration = 5;
        [SerializeField, Min(0)] private int minimumStock;
        [SerializeField, Min(0)] private int targetStock;

        public string RecipeId => recipeId;
        public IReadOnlyList<ItemDefinition> Ingredients => ingredients;
        public FoodDefinition Result => result;
        public int ResultCount => resultCount;
        public float CookingDuration => cookingDuration;
        public int MinimumStock => minimumStock;
        public int TargetStock => targetStock;
    }
}
