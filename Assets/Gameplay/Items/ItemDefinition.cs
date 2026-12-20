using UnityEngine;

namespace GreatVoyage.Items
{
    [CreateAssetMenu(menuName = "Great Voyage/Items/Definition")]
    public class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string itemId;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite fieldSprite;
        [SerializeField, Min(1)] private int maxStack = 1;
        [SerializeField] private bool isTradeable;
        [SerializeField] private bool isLootable;

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public Sprite FieldSprite => fieldSprite;
        public int MaxStack => maxStack;
        public bool IsTradeable => isTradeable;
        public bool IsFood => this is FoodDefinition;
        public bool IsLootable => isLootable;
    }
}
