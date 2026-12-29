using UnityEngine;

namespace GreatVoyage.Grid
{
    [CreateAssetMenu(menuName = "Great Voyage/Furniture/Storage")]
    public sealed class StorageDefinition : FurnitureDefinition
    {
        protected internal override FurnitureStateMachine CreateMachine(FurniturePlacement item)
            => new StorageStateMachine(item);
    }
}
