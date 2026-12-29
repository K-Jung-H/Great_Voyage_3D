using System;
using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Movement;

namespace GreatVoyage.Grid
{
    internal sealed class CookingOrders
    {
        internal sealed class Order
        {
            internal readonly RecipeDefinition Recipe;
            internal readonly int Product;
            internal readonly int[] Inputs;
            internal int Minimum, Target, Waiting;
            internal bool Replenishing;

            internal Order(RecipeDefinition recipe, ItemCatalog items)
            {
                Recipe = recipe;
                Minimum = recipe.MinimumStock;
                Target = recipe.TargetStock;
                items.TryGetIndex(recipe.Result.ItemId, out Product);
                Inputs = new int[recipe.Ingredients.Count];
                for (int i = 0; i < Inputs.Length; i++)
                    items.TryGetIndex(recipe.Ingredients[i].ItemId, out Inputs[i]);
            }
        }

        private readonly CookingStateMachine facility;
        private readonly List<Order> orders = new();
        private readonly Dictionary<RecipeDefinition, int> indices = new();
        private readonly int[] forecastAuto, forecastManual;
        private readonly bool[] forecastTurn;
        private readonly long[] required, reserved, incoming;
        private int next;
        internal string Cursor => orders.Count > 0 ? orders[next].Recipe.RecipeId : null;
        internal IReadOnlyList<Order> Settings { get { Refresh(); return orders; } }

        internal void Resume(string cursor, List<RecipeStock> settings)
        {
            foreach (var saved in settings)
            {
                var order = orders[indices[facility.Recipes.Find(saved.id)]];
                order.Minimum = saved.minimum;
                order.Target = saved.target;
                order.Replenishing = saved.replenishing;
            }
            if (!string.IsNullOrEmpty(cursor))
                next = indices[facility.Recipes.Find(cursor)];
            Invalidate();
        }

        internal void Invalidate()
        {
            inputRevision = outputRevision = -1;
            revision++;
            facility.Item.Owner.Stock.Manager?.Changed(facility.Item);
        }

        internal bool CanRun(int seat)
        {
            Refresh();
            var slot = Seats[seat];
            return slot.Current || slot.CheckedRevision != revision && Pick(seat, next, false, out _) >= 0;
        }
        private int knownRevision = -1, inputRevision = -1, outputRevision = -1;
        private int revision;
        private Inventory Input => facility.Item.Storage;
        private Inventory Output => facility.Item.FoodStorage;
        private KnownRecipes Known => facility.Item.Owner.KnownRecipes;
        private IReadOnlyList<CookingStateMachine.CookingSlot> Seats => facility.Seats;

        internal CookingOrders(CookingStateMachine facility)
        {
            this.facility = facility;
            foreach (var recipe in facility.Recipes.Recipes)
            {
                indices.Add(recipe, orders.Count);
                orders.Add(new Order(recipe, Input.Catalog));
            }
            forecastAuto = new int[orders.Count];
            forecastManual = new int[Seats.Count];
            forecastTurn = new bool[Seats.Count];
            reserved = new long[Input.Catalog.Count];
            incoming = new long[reserved.Length];
            required = new long[reserved.Length];
        }

        internal Order Get(RecipeDefinition recipe)
        {
            Refresh();
            return recipe && indices.TryGetValue(recipe, out int i) && Known.Contains(recipe) ? orders[i] : null;
        }

        internal bool Configure(RecipeDefinition recipe, int minimum, int target)
        {
            var order = Get(recipe);
            if (order == null || minimum < 0 || target < minimum)
                return false;
            order.Minimum = minimum;
            order.Target = target;
            Update(order);
            revision++;
            facility.Item.Owner.Stock.Manager?.Changed(facility.Item);
            return true;
        }

        internal bool SetManual(int seat, RecipeDefinition recipe, int count)
        {
            if ((uint)seat >= Seats.Count || count < 0 || count > 0 && Get(recipe) == null)
                return false;
            var slot = Seats[seat];
            var assignment = slot.Designation;
            if (count > 0 && string.IsNullOrEmpty(assignment.humanId) && !facility.HasCrew(slot.Anchor))
                return false;
            slot.Manual = count == 0 ? null : recipe;
            slot.Waiting = count;
            slot.Edited = slot.Current != null;
            revision++;
            facility.Item.Owner.Stock.Manager?.Changed(facility.Item);
            return true;
        }

        private void Update(Order order)
        {
            long stock = Output.CountOf(order.Product);
            if (order.Minimum == 0 || stock >= order.Target || !Known.Contains(order.Recipe))
                order.Replenishing = false;
            else if (stock < order.Minimum)
                order.Replenishing = true;

            long needed = order.Replenishing ? order.Target - stock : 0;
            int batch = order.Recipe.ResultCount;
            foreach (var slot in Seats)
                if (!slot.Player && !slot.IsManual && slot.Current == order.Recipe)
                    needed -= batch;
            order.Waiting = needed <= 0 ? 0 : (int)((needed + batch - 1) / batch);
        }

        private void Refresh()
        {
            if (knownRevision == Known.Revision && outputRevision == Output.Revision && inputRevision == Input.Revision)
                return;
            if (inputRevision != Input.Revision || outputRevision != Output.Revision)
            {
                // Recheck only unconsumed claims when a player moves stock.
                Array.Clear(reserved, 0, reserved.Length);
                Array.Clear(incoming, 0, incoming.Length);
                for (int i = 0; i < Seats.Count; i++)
                {
                    var slot = Seats[i];
                    if (!slot.Current || slot.Player)
                        continue;
                    var order = orders[indices[slot.Current]];
                    if (slot.Phase != CookingPhase.Idle)
                        incoming[order.Product] += order.Recipe.ResultCount;
                    else if (Fits(order))
                        Reserve(order, 1);
                    else
                        ReturnOrder(slot, order);
                }
            }
            if (knownRevision != Known.Revision || outputRevision != Output.Revision)
                foreach (var order in orders)
                    Update(order);
            knownRevision = Known.Revision;
            outputRevision = Output.Revision;
            inputRevision = Input.Revision;
            revision++;
            facility.Item.Owner.Stock.Manager?.Changed(facility.Item);
        }

        // Different products cannot both claim the same empty output slot.
        private bool Fits(Order candidate)
        {
            for (int i = 0; i < candidate.Inputs.Length; i++)
            {
                int index = candidate.Inputs[i];
                long need = reserved[index] + 1;
                for (int j = 0; j < i; j++)
                    if (candidate.Inputs[j] == index)
                        need++;
                if (facility.LocalIngredients(index) < need)
                    return false;
            }

            long empty = Output.Capacity - Output.Occupied;
            long available = empty;
            available -= SlotsNeeded(candidate, incoming[candidate.Product] + candidate.Recipe.ResultCount, empty);
            for (int i = 0; i < Seats.Count; i++)
            {
                var current = Seats[i].Current;
                if (!current || current == candidate.Recipe)
                    continue;
                bool counted = false;
                for (int j = 0; j < i; j++)
                    if (Seats[j].Current == current)
                        counted = true;
                if (!counted)
                {
                    var order = orders[indices[current]];
                    available -= SlotsNeeded(order, incoming[order.Product], empty);
                }
            }
            return available >= 0;
        }

        private long SlotsNeeded(Order order, long units, long empty)
        {
            int stack = order.Recipe.Result.MaxStack;
            long partial = Output.SpaceFor(order.Product) - empty * stack;
            return units <= partial ? 0 : (units - partial + stack - 1) / stack;
        }

        private int Pick(int seat, int cursor, bool forecast, out bool manual)
        {
            var slot = Seats[seat];
            bool preferManual = forecast ? forecastTurn[seat] : slot.ManualNext;
            for (int pass = 0; pass < 2; pass++)
            {
                manual = pass == 0 ? preferManual : !preferManual;
                if (manual)
                {
                    if ((forecast ? forecastManual[seat] : slot.Waiting) > 0)
                    {
                        int index = indices[slot.Manual];
                        if (forecast || Fits(orders[index]))
                            return index;
                    }
                    continue;
                }
                for (int j = 0; j < orders.Count; j++)
                {
                    int index = (cursor + j) % orders.Count;
                    var order = orders[index];
                    if ((forecast ? forecastAuto[index] : order.Waiting) > 0 && (forecast || Fits(order)))
                        return index;
                }
            }
            manual = false;
            return -1;
        }

        internal bool Select(int seat)
        {
            Refresh();
            var slot = Seats[seat];
            var assignment = slot.Designation;
            if (facility.Required(WorkingType.Cooking) == 0 || assignment.locked && string.IsNullOrEmpty(assignment.humanId))
                return false;
            if (slot.Current)
                return true;
            if (slot.CheckedRevision == revision)
                return false;
            slot.CheckedRevision = revision;
            int index = Pick(seat, next, false, out bool manual);
            if (index < 0)
                return false;
            var order = orders[index];
            slot.Current = order.Recipe;
            slot.IsManual = manual;
            slot.ManualNext = !manual;
            slot.Edited = false;
            if (manual)
                slot.Waiting--;
            else
            {
                order.Waiting--;
                next = (index + 1) % orders.Count;
            }
            Reserve(order, 1);
            revision++;
            facility.Item.Owner.Stock.Manager?.Changed(facility.Item);
            return true;
        }

        private void Reserve(Order order, int direction)
        {
            foreach (int input in order.Inputs)
                reserved[input] += direction;
            incoming[order.Product] += direction * order.Recipe.ResultCount;
        }

        // Until consumption the selection is reversible and owns no physical items.
        internal void Withdraw(int seat)
        {
            var slot = Seats[seat];
            if (!slot.Current || slot.Phase != CookingPhase.Idle)
                return;
            var order = orders[indices[slot.Current]];
            Reserve(order, -1);
            ReturnOrder(slot, order);
        }

        private void ReturnOrder(CookingStateMachine.CookingSlot slot, Order order)
        {
            if (slot.IsManual && !slot.Edited)
                slot.Waiting++;
            slot.Current = null;
            Update(order);
            revision++;
            facility.Item.Owner.Stock.Manager?.Changed(facility.Item);
        }

        internal IReadOnlyList<long> Supply()
        {
            Refresh();
            Array.Copy(reserved, required, reserved.Length);
            int limit = Math.Max(((CookingDefinition)facility.Item.Definition).SupplyBatchCount, Seats.Count);
            for (int i = 0; i < orders.Count; i++)
                forecastAuto[i] = orders[i].Waiting;
            for (int i = 0; i < Seats.Count; i++)
            {
                var slot = Seats[i];
                forecastManual[i] = slot.Waiting;
                forecastTurn[i] = slot.ManualNext;
                if (slot.Current || slot.Player)
                    limit--;
            }

            int cursor = next;
            bool progress = true;
            while (limit > 0 && progress && facility.Required(WorkingType.Cooking) > 0)
            {
                progress = false;
                for (int i = 0; i < Seats.Count && limit > 0; i++)
                {
                    var assignment = Seats[i].Designation;
                    if (assignment.locked && string.IsNullOrEmpty(assignment.humanId))
                        continue;
                    int index = Pick(i, cursor, true, out bool manual);
                    if (index < 0)
                        continue;
                    if (manual)
                        forecastManual[i]--;
                    else
                    {
                        forecastAuto[index]--;
                        cursor = (index + 1) % orders.Count;
                    }
                    foreach (int input in orders[index].Inputs)
                        required[input]++;
                    forecastTurn[i] = !manual;
                    limit--;
                    progress = true;
                }
            }
            for (int i = 0; i < required.Length; i++)
                if (required[i] > 0)
                    required[i] = Math.Max(0, required[i] - facility.LocalIngredients(i));
            return required;
        }
    }
}
