using GreatVoyage.Items;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Grid
{
    [CreateAssetMenu(menuName = "Great Voyage/Furniture/Cooking")]
    public sealed class CookingDefinition : FurnitureDefinition
    {
        [SerializeField, Min(1)] private int foodSlots = 12;
        [SerializeField, Min(1)] private int supplyBatchCount = 3;
        [SerializeField, Min(1)] private float expertiseRate = 1.25f;
        internal float ExpertiseRate => expertiseRate;
        public int FoodSlots => foodSlots;
        public int SupplyBatchCount => supplyBatchCount;

        internal const string FoodKey = "food";
        internal override string PrimaryKey => "ingredient";
        internal override (Inventory storage, Inventory food) CreateStorage(FurnitureCatalog catalog)
        {
            return (new Inventory(catalog.Items, StorageSlots) { DepositFilter = catalog.Recipes.Accepts },
                new Inventory(catalog.Items, FoodSlots, item => item.FoodStorage));
        }

        protected internal override FurnitureStateMachine CreateMachine(FurniturePlacement item)
            => new CookingStateMachine(item);

        internal override bool ValidateWork(FurnitureFootprint footprint, ItemCatalog catalog, out string error)
        {
            if (!base.ValidateWork(footprint, catalog, out error))
                return false;
            int seats = 0;
            foreach (var slot in footprint.Slots)
                if (slot.state == WorkingType.Cooking)
                    seats++;
            foreach (var work in WorkingRequirements)
                if (work.Type == WorkingType.Cooking && seats == work.MaxUsers && StorageSlots > 0 &&
                    foodSlots > 0 && supplyBatchCount > 0)
                    return true;
            error = "Cooking requires one position per worker, two inventories and a positive supply batch.";
            return false;
        }
    }
}
