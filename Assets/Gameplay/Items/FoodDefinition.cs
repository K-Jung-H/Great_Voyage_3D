using UnityEngine;

namespace GreatVoyage.Items
{
    [CreateAssetMenu(menuName = "Great Voyage/Items/Food")]
    public sealed class FoodDefinition : ItemDefinition
    {
        [SerializeField, Min(0)] private int nutrition;
        [SerializeField] private float happiness;

        [SerializeField] private ItemDefinition[] preferenceIngredients = System.Array.Empty<ItemDefinition>();
        public System.Collections.Generic.IReadOnlyList<ItemDefinition> PreferenceIngredients => preferenceIngredients;
        public int Nutrition => nutrition;
        public float Happiness => happiness;
    }
}
