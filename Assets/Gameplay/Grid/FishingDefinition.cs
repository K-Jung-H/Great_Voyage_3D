using GreatVoyage.Items;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Grid
{
    [CreateAssetMenu(menuName = "Great Voyage/Furniture/Fishing")]
    public sealed class FishingDefinition : FurnitureDefinition
    {
        [SerializeField, Min(.01f)] private float prepareDuration = 1;
        [SerializeField, Min(.01f)] private float biteInterval = 2;
        [SerializeField, Range(0, 100)] private float bitePercent = 60;
        [SerializeField, Min(.01f)] private float storeDuration = .6f;
        [SerializeField] private CatchTable catchTable;

        internal float Preparation => prepareDuration;
        internal float Interval => biteInterval;
        internal float Stowing => storeDuration;
        internal CatchTable Table => catchTable;
        internal bool Bite() => bitePercent >= 100 || Random.value * 100 < bitePercent;

        protected internal override FurnitureStateMachine CreateMachine(FurniturePlacement item)
            => new FishingStateMachine(item, this);

        internal override bool ValidateWork(FurnitureFootprint footprint, ItemCatalog catalog, out string error)
        {
            if (!base.ValidateWork(footprint, catalog, out error))
                return false;
            int fishing = 0, storage = 0;
            foreach (var slot in footprint.Slots)
            {
                if (slot.state == WorkingType.Fishing) fishing++;
                if (slot.state == WorkingType.Transport) storage++;
            }
            if (fishing > 0 && storage > 0 && prepareDuration > 0 && storeDuration > 0 && biteInterval > 0 &&
                float.IsFinite(prepareDuration + storeDuration + biteInterval) && bitePercent >= 0 && bitePercent <= 100 &&
                catchTable && catchTable.Valid(catalog))
                return true;

            error = "Invalid fishing positions, timing or catch table.";
            return false;
        }
    }
}
