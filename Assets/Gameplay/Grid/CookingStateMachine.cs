using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Grid
{
    internal enum CookingPhase { Idle, Cooking, Completed }

    internal sealed partial class CookingStateMachine : FurnitureStateMachine
    {
        internal sealed class CookingSlot
        {
            internal Transform Anchor { get; }
            internal RecipeDefinition Manual, Current;
            internal int Waiting;
            internal CookingPhase Phase;
            internal bool Player;
            internal ItemDefinition[] Selection;
            internal float Duration => Current ? Current.CookingDuration : facility.Recipes.FailedCookingDuration;
            internal float Progress => Phase == CookingPhase.Completed ? 1 : Mathf.Clamp01(Seconds / Duration);

            internal void Clear()
            {
                Current = null;
                Player = IsManual = false;
                Selection = null;
                Phase = CookingPhase.Idle;
                facility.ResetProgress(WorkingType.Cooking, Anchor);
                facility.Orders.Invalidate();
            }
            internal bool IsManual, ManualNext, Edited;
            internal int CheckedRevision = -1;
            private readonly CookingStateMachine facility;
            internal float Seconds => facility.WorkSeconds(WorkingType.Cooking, Anchor);
            internal (string humanId, bool locked) Designation => facility.Designation(Anchor);

            internal CookingSlot(CookingStateMachine facility, Transform anchor)
            {
                this.facility = facility;
                Anchor = anchor;
            }
        }

        private readonly List<CookingSlot> seats = new();
        internal IReadOnlyList<CookingSlot> Seats => seats;
        internal CookingOrders Orders { get; }
        internal RecipeTable Recipes => Item.Owner.Catalog.Recipes;

        internal CookingStateMachine(FurniturePlacement item) : base(item)
        {
            foreach (var slot in item.Footprint.Slots)
                if (slot.state == WorkingType.Cooking)
                    seats.Add(new CookingSlot(this, slot.anchor));
            Orders = new CookingOrders(this);
        }

        protected override bool AllowsPlayerWork(WorkingType type)
            => type != WorkingType.Transport && base.AllowsPlayerWork(type);

        internal override bool OffersPlayerWork(PlanarActor player, WorkingType type)
        {
            // A full stove still exposes its management panel.
            return type == WorkingType.Cooking
                ? AllowsPlayerWork(type) && Required(type) > 0
                : base.OffersPlayerWork(player, type);
        }

        internal bool PendingDelivery { get; private set; }
        private bool delivering;
        private int requested = -1;
        private int lastOutput = -1;

        protected override bool Permitted(Transform anchor, PlanarActor actor)
        {
            if (!base.Permitted(anchor, actor))
                return false;
            for (int i = 0; i < seats.Count; i++)
            {
                var slot = seats[i];
                if (slot.Anchor != anchor)
                    continue;
                if (slot.Phase == CookingPhase.Completed)
                    return false;
                if (actor.IsPlayer)
                    return slot.Player && (requested < 0 || requested == i) || requested == i && !slot.Current &&
                        string.IsNullOrEmpty(slot.Designation.humanId);
                return !slot.Player && Orders.CanRun(i);
            }
            return true;
        }

        internal bool Begin(PlanarActor actor, int seat, params ItemDefinition[] ingredients)
        {
            if (!actor || !actor.IsPlayer || (uint)seat >= seats.Count || ingredients == null ||
                ingredients.Length > 3 || !Item.InRange(actor))
                return false;
            var slot = seats[seat];
            var selection = new ItemDefinition[3];
            int count = 0;
            foreach (var item in ingredients)
            {
                if (!item)
                    continue;
                if (!Recipes.Accepts(item) || !Item.Storage.Catalog.TryGetIndex(item.ItemId, out int index) ||
                    Item.Storage.Catalog[index] != item)
                    return false;
                int units = 1;
                for (int j = 0; j < count; j++)
                    if (selection[j] == item)
                        units++;
                if (!slot.Player && AvailableIngredients(index, actor.Inventory) < units)
                    return false;
                selection[count++] = item;
            }
            if (!slot.Player && count == 0)
                return false;
            requested = seat;
            bool assigned = TryAssign(actor, WorkingType.Cooking, out var anchor, null, LocalSlot(slot.Anchor));
            requested = -1;
            if (!assigned)
                return false;
            if (anchor != slot.Anchor)
            {
                Release(actor);
                return false;
            }
            if (!slot.Player)
            {
                slot.Player = true;
                slot.Selection = selection;
            }
            return true;
        }

        protected override float WorkRate(PlanarActor actor, WorkingType work)
        {
            if (work != WorkingType.Cooking || actor.IsPlayer)
                return 1;
            float rate = actor.Human.HasExpertise(work) ? ((CookingDefinition)Item.Definition).ExpertiseRate : 1;
            return Mathf.Max(0, rate * actor.Human.Multiplier(People.ModifierType.CookingSpeed));
        }

        protected override bool AdvanceProduction(PlanarActor actor, WorkingType work, Transform anchor,
            float elapsed, float deltaTime)
        {
            if (work != WorkingType.Cooking)
                return false;
            for (int i = 0; i < seats.Count; i++)
            {
                var slot = seats[i];
                if (slot.Anchor != anchor)
                    continue;
                if (slot.Phase == CookingPhase.Idle)
                {
                    if (!actor.IsPlayer && !Orders.Select(i) || !Consume(slot, actor))
                    {
                        Release(actor);
                        return false;
                    }
                }
                if (slot.Phase != CookingPhase.Cooking || elapsed < slot.Duration)
                    return false;
                slot.Phase = CookingPhase.Completed;
                if (slot.Player)
                {
                    Item.Owner.KnownRecipes.Discover(slot.Current);
                    Release(actor);
                }
                else
                {
                    QueueDelivery();
                    Deliver();
                    if (slot.Phase == CookingPhase.Completed)
                        Release(actor);
                }
                return true;
            }
            return false;
        }

        // Plan all three units before publishing any inventory changes.
        private bool Consume(CookingSlot slot, PlanarActor actor)
        {
            IReadOnlyList<ItemDefinition> inputs = slot.Player ? slot.Selection : slot.Current.Ingredients;
            var changes = new List<(Inventory bag, int at, int remaining)>(3);
            bool Take(Inventory bag, int index)
            {
                for (int i = 0; i < bag.Capacity; i++)
                {
                    if (bag[i].ItemIndex != index || bag[i].IsEmpty)
                        continue;
                    int j = 0;
                    while (j < changes.Count && (changes[j].bag != bag || changes[j].at != i))
                        j++;
                    if (j == changes.Count)
                        changes.Add((bag, i, bag[i].Count));
                    if (changes[j].remaining == 0)
                        continue;
                    changes[j] = (bag, i, changes[j].remaining - 1);
                    return true;
                }
                return false;
            }
            foreach (var item in inputs)
                if (item && (!Item.Storage.Catalog.TryGetIndex(item.ItemId, out int index) ||
                    !(slot.Player && Take(actor.Inventory, index)) && !Take(Item.Storage, index) && !Take(Item.FoodStorage, index)))
                    return false;

            if (slot.Player)
                slot.Current = Recipes.Match(inputs[0], inputs[1], inputs[2]);
            slot.Selection = null;
            slot.Phase = CookingPhase.Cooking;
            foreach (var change in changes)
                change.bag.Write(change.at, new ItemStack(change.bag[change.at].ItemIndex, change.remaining));
            Orders.Invalidate();
            foreach (var change in changes)
                change.bag.Notify(change.at);
            return true;
        }

        private void QueueDelivery()
        {
            lastOutput = -1;
            PendingDelivery = true;
        }

        internal void Deliver()
        {
            if (delivering || lastOutput == Item.FoodStorage.Revision || Required(WorkingType.Cooking) == 0)
                return;
            PendingDelivery = false;
            foreach (var slot in seats)
                if (!slot.Player && slot.Phase == CookingPhase.Completed && !Deposit(slot, Item.FoodStorage))
                    PendingDelivery = true;
            lastOutput = Item.FoodStorage.Revision;
        }

        internal bool Collect(PlanarActor actor, int seat)
        {
            return actor && actor.IsPlayer && Required(WorkingType.Cooking) > 0 && Item.InRange(actor) &&
                (uint)seat < seats.Count &&
                seats[seat].Player && Deposit(seats[seat], actor.Inventory);
        }

        private bool Deposit(CookingSlot slot, Inventory bag)
        {
            if (delivering || slot.Phase != CookingPhase.Completed)
                return false;
            var item = slot.Current ? slot.Current.Result : Recipes.Waste;
            int count = slot.Current ? slot.Current.ResultCount : 1;
            if (!bag.Catalog.TryGetIndex(item.ItemId, out int index) || bag.SpaceFor(index) < count)
                return false;
            delivering = true;
            try
            {
                return InventoryTransfer.Produce(bag, index, count, slot.Clear).Moved == count;
            }
            finally { delivering = false; }
        }

        protected override void OnDestroyed()
        {
            if (Orders == null)
                return;
            foreach (var slot in seats)
                slot.Clear();
            PendingDelivery = false;
        }

        protected override void OnReleased(PlanarActor actor, WorkingType type, Transform anchor)
        {
            if (type != WorkingType.Cooking)
                return;
            for (int i = 0; i < seats.Count; i++)
                if (seats[i].Anchor == anchor && seats[i].Phase == CookingPhase.Idle)
                {
                    Orders.Withdraw(i);
                    seats[i].Clear();
                    break;
                }
        }

        internal long LocalIngredients(int index) => Item.Storage.CountOf(index) + Item.FoodStorage.CountOf(index);

        internal long AvailableIngredients(int index, Inventory playerBag = null)
        {
            if (!Recipes.Accepts(Item.Storage.Catalog[index]))
                return 0;
            long count = LocalIngredients(index);
            if (playerBag != null)
                return count + playerBag.CountOf(index);
            foreach (var bag in Item.Owner.Stock.Sources(index))
            {
                var source = Item.Owner.Stock.Find(bag).Owner;
                if (source.Machine is StorageStateMachine box && box.CanTransfer(index, false) ||
                    source.Machine is FishingStateMachine fishing && fishing.Required(WorkingType.Transport) > 0)
                    count += bag.CountOf(index);
            }
            return count;
        }

        internal bool CanSupply(RecipeDefinition recipe, Inventory playerBag = null)
        {
            if (!recipe || Recipes.Find(recipe.RecipeId) != recipe)
                return false;
            for (int i = 0; i < recipe.Ingredients.Count; i++)
            {
                var input = recipe.Ingredients[i];
                if (i > 0 && input == recipe.Ingredients[0] || i == 2 && input == recipe.Ingredients[1])
                    continue;
                int required = 0;
                foreach (var other in recipe.Ingredients)
                    if (input == other)
                        required++;
                if (!Item.Storage.Catalog.TryGetIndex(input.ItemId, out int index) ||
                    AvailableIngredients(index, playerBag) < required)
                    return false;
            }
            return true;
        }
    }
}
