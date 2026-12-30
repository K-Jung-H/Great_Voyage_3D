using System;
using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Grid
{
    [Serializable]
    public sealed class RecipeStock
    {
        public string id;
        public int minimum, target;
        public bool replenishing;
    }

    [Serializable]
    public sealed class CookingRecord
    {
        public Vector3 point;
        public string manual, current;
        public int waiting;
        public bool manualNext, isManual, player;
        public int phase;
        public List<string> selection;

        internal static bool Validate(FurnitureRecord record, FurnitureDefinition definition,
            RecipeTable table, FurnitureLayout layout)
        {
            if (layout.recipeVersion == 0 || definition is not CookingDefinition)
                return string.IsNullOrEmpty(record.recipeCursor);
            if (record.stocks == null || record.cooking == null || !table.Find(record.recipeCursor))
                return false;
            var ids = new HashSet<string>();
            foreach (var stock in record.stocks)
                if (stock == null || !table.Find(stock.id) || !ids.Add(stock.id) ||
                    stock.minimum < 0 || stock.target < stock.minimum)
                    return false;
            var footprint = definition.Prefab.GetComponent<FurnitureFootprint>();
            var points = new HashSet<Transform>();
            foreach (var row in record.cooking)
            {
                if (row == null || footprint.FindSlot(WorkingType.Cooking, row.point) is not Transform anchor ||
                    !points.Add(anchor) || row.phase is < 0 or > 2 || row.waiting < 0 ||
                    row.waiting > 0 && string.IsNullOrEmpty(row.manual) ||
                    !string.IsNullOrEmpty(row.manual) && !layout.recipes.Contains(row.manual) ||
                    !string.IsNullOrEmpty(row.current) && !table.Find(row.current) ||
                    row.phase > 0 && (!row.player && !layout.recipes.Contains(row.current) || record.hp == 0) ||
                    row.phase == 0 && !string.IsNullOrEmpty(row.current) ||
                    row.phase == 0 && row.player && (row.selection == null || row.selection.Count is < 1 or > 3))
                    return false;
            }
            return true;
        }
    }

    internal sealed partial class CookingStateMachine
    {
        internal override void Capture(FurnitureRecord record)
        {
            base.Capture(record);
            record.recipeCursor = Orders.Cursor;
            record.stocks = new();
            foreach (var order in Orders.Settings)
                record.stocks.Add(new RecipeStock
                {
                    id = order.Recipe.RecipeId, minimum = order.Minimum, target = order.Target,
                    replenishing = order.Replenishing
                });
            record.cooking = new();
            foreach (var slot in seats)
            {
                var row = new CookingRecord
                {
                    point = LocalSlot(slot.Anchor), manual = slot.Manual?.RecipeId, waiting = slot.Waiting,
                    manualNext = slot.ManualNext, player = slot.Player, phase = (int)slot.Phase,
                    current = slot.Current?.RecipeId, isManual = slot.IsManual
                };
                if (slot.Selection != null)
                {
                    row.selection = new();
                    foreach (var item in slot.Selection)
                        if (item)
                            row.selection.Add(item.ItemId);
                }
                record.cooking.Add(row);
            }
        }

        internal override void Restore(FurnitureRecord record, Dictionary<string, PlanarActor> actors)
        {
            if (!string.IsNullOrEmpty(record.recipeCursor))
            {
                Orders.Resume(record.recipeCursor, record.stocks);
                if (record.cooking.Count != seats.Count)
                    throw new ArgumentException("Cooking seat count changed.");
                foreach (var slot in seats)
                {
                    var row = record.cooking.Find(r => Item.Footprint.Matches(slot.Anchor, r.point))
                        ?? throw new ArgumentException("Missing cooking seat.");
                    slot.Manual = Recipes.Find(row.manual);
                    slot.Waiting = row.waiting;
                    slot.ManualNext = row.manualNext;
                    slot.IsManual = row.isManual;
                    slot.Player = row.player;
                    slot.Current = Recipes.Find(row.current);
                    slot.Phase = (CookingPhase)row.phase;
                    if (!slot.Player && slot.Phase == CookingPhase.Completed)
                        QueueDelivery();
                    if (slot.Player && slot.Phase == CookingPhase.Idle)
                    {
                        slot.Selection = new ItemDefinition[3];
                        for (int i = 0; i < row.selection.Count; i++)
                        {
                            if (!Item.Storage.Catalog.TryGetIndex(row.selection[i], out int index) ||
                                !Recipes.Accepts(Item.Storage.Catalog[index]))
                                throw new ArgumentException("Invalid cooking ingredient.");
                            slot.Selection[i] = Item.Storage.Catalog[index];
                        }
                    }
                }
            }
            base.Restore(record, actors);
            foreach (var slot in seats)
                if (slot.Phase == CookingPhase.Idle)
                {
                    ResetProgress(WorkingType.Cooking, slot.Anchor);
                    if (slot.Player && !Occupied(slot.Anchor))
                        slot.Clear();
                }
        }
    }
}
