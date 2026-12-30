using System;
using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Movement;

namespace GreatVoyage.Grid
{
    internal sealed class StorageStateMachine : FurnitureStateMachine
    {
        internal static readonly StorageType[] Types = Array.FindAll(
            (StorageType[])Enum.GetValues(typeof(StorageType)), value => value != StorageType.None && value != StorageType.Food);
        private readonly HashSet<int> misplaced = new();
        private StorageType excluded;
        private Inventory contents;
        internal int Number { get; private set; }
        internal string Name { get; private set; } = "상자";
        internal bool Locked { get; private set; }
        internal bool Filtered => excluded != 0;
        internal bool Usable => Required(WorkingType.Transport) > 0;
        internal string Label => $"#{Number:000} {Name}";
        internal bool Allows(StorageType type) =>
            (type & StorageType.Food) == 0 && (excluded == 0 || (type & ~excluded) != 0);
        internal bool Mismatch(int slot) => misplaced.Contains(slot);

        internal StorageStateMachine(FurniturePlacement item) : base(item) { }

        internal void Initialize(HashSet<int> taken, FurnitureRecord saved)
        {
            if (saved != null)
            {
                Number = saved.storageNumber;
                Rename(saved.storageName);
                Locked = saved.locked;
                excluded = (StorageType)saved.excludedTypes & ~StorageType.Food;
            }
            if (Number <= 0 || !taken.Add(Number))
            {
                Number = 1;
                while (!taken.Add(Number))
                    Number++;
            }
        }

        internal void AttachStorage()
        {
            contents = Item.Storage;
            contents.DepositFilter = AcceptsDeposit;
            contents.SlotChanged += Check;
            Review();
        }

        private bool AcceptsDeposit(ItemDefinition item) => Allows(item.StorageTypes);

        internal override void Close()
        {
            if (contents != null)
            {
                contents.SlotChanged -= Check;
                if (contents.DepositFilter == AcceptsDeposit)
                    contents.DepositFilter = null;
            }
            base.Close();
        }

        internal void Rename(string value)
        {
            value = value?.Trim();
            Name = string.IsNullOrEmpty(value) ? "상자" : value.Substring(0, Math.Min(16, value.Length));
        }

        internal void ToggleLock()
        {
            Locked = !Locked;
            Item.Owner.Stock.Manager?.Changed(Item);
        }

        internal void Toggle(StorageType type)
        {
            excluded ^= type;
            Item.Owner.Stock.Manager?.Changed(Item);
            Review();
        }

        private void Review()
        {
            for (int i = 0; i < contents.Capacity; i++)
                Check(i);
        }

        private void Check(int slot)
        {
            var stack = contents[slot];
            if (!stack.IsEmpty && !Allows(contents.Catalog[stack.ItemIndex].StorageTypes))
                misplaced.Add(slot);
            else
                misplaced.Remove(slot);
        }

        internal bool CanTransfer(int index, bool deposit)
        {
            return Usable && !Locked && (!deposit || Allows(contents.Catalog[index].StorageTypes));
        }

        internal StorageStateMachine Destination(int slot)
        {
            if (!Usable || Locked || !misplaced.Contains(slot))
                return null;
            int index = contents[slot].ItemIndex;
            StorageStateMachine best = null;
            foreach (var candidate in Item.Owner.Furniture)
            {
                if (candidate.Machine is not StorageStateMachine other || other == this ||
                    !other.CanTransfer(index, true) || other.contents.SpaceFor(index) == 0)
                    continue;
                if (best == null || best.excluded == 0 && other.excluded != 0 ||
                    (best.excluded == 0) == (other.excluded == 0) && other.Number < best.Number)
                    best = other;
            }
            return best;
        }

        internal override void Capture(FurnitureRecord record)
        {
            base.Capture(record);
            record.storageNumber = Number;
            record.storageName = Name;
            record.locked = Locked;
            record.excludedTypes = (int)excluded;
        }
    }
}
