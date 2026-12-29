using UnityEngine;

namespace GreatVoyage.Items
{
    [System.Flags]
    public enum StorageType
    {
        None = 0,
        Fish = 1,
        Ingredient = 2,
        Food = 4,
        TradeGoods = 8,
        Equipment = 16,
        Tool = 32
    }

    [CreateAssetMenu(menuName = "Great Voyage/Items/Definition")]
    public class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string itemId;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite fieldSprite;
        [SerializeField, Min(1)] private int maxStack = 1;
        [SerializeField] private bool isTradeable;
        [SerializeField] private bool isLootable;

        [SerializeField] private StorageType storageTypes;
        public StorageType StorageTypes => storageTypes;
        public string ItemId => itemId;
        public string DisplayName => displayName;
        public Sprite FieldSprite => fieldSprite;
        public int MaxStack => maxStack;
        public bool IsTradeable => isTradeable;
        public bool FoodStorage => (storageTypes & StorageType.Food) != 0;
        public bool IsFood => this is FoodDefinition;
        public bool IsLootable => isLootable;
    }
}
