using UnityEngine;

namespace GreatVoyage.Items
{
    [CreateAssetMenu(menuName = "Great Voyage/Items/Food")]
    public sealed class FoodDefinition : ItemDefinition
    {
        [SerializeField, Min(0)] private int nutrition;
        [SerializeField] private float happiness;

        public int Nutrition => nutrition;
        public float Happiness => happiness;
    }
}
