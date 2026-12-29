using System;
using System.Collections.Generic;

namespace GreatVoyage.Items
{
    public enum TransferFailure
    {
        None, InvalidRequest, StaleSlot, RejectedItem, NoSpace
    }

    public readonly struct TransferResult
    {
        public int Moved { get; }
        public int Remaining { get; }
        public TransferFailure Failure { get; }

        internal TransferResult(int requested, int moved = 0, TransferFailure failure = TransferFailure.None)
        {
            Moved = moved;
            Remaining = Math.Max(0, requested) - moved;
            Failure = failure;
        }
    }

    public static class InventoryTransfer
    {
        private static bool Matches(ItemStack actual, ItemStack expected)
        {
            return actual.ItemIndex == expected.ItemIndex && actual.Count == expected.Count;
        }

        public static TransferResult Move(Inventory source, int from, ItemStack expectedSource,
            Inventory target, int to, ItemStack expectedTarget, int count, bool allowPartial = false)
        {
            if (source == null || target == null || source.Catalog != target.Catalog ||
                from < 0 || from >= source.Capacity || to < 0 || to >= target.Capacity ||
                source == target && from == to || count <= 0 || count > expectedSource.Count)
                return new TransferResult(count, failure: TransferFailure.InvalidRequest);

            var stack = source[from];
            var other = target[to];
            if (!Matches(stack, expectedSource) || !Matches(other, expectedTarget))
                return new TransferResult(count, failure: TransferFailure.StaleSlot);
            if (source != target && !target.CanReceive(stack.ItemIndex))
                return new TransferResult(count, failure: TransferFailure.RejectedItem);

            int moved = count;
            if (!other.IsEmpty && other.ItemIndex != stack.ItemIndex)
            {
                if (count != stack.Count || source != target && !source.CanReceive(other.ItemIndex))
                    return new TransferResult(count, failure: TransferFailure.RejectedItem);
                source.Write(from, other);
                target.Write(to, stack);
            }
            else
            {
                moved = Math.Min(count, target.Catalog[stack.ItemIndex].MaxStack - other.Count);
                if (moved <= 0 || !allowPartial && moved != count)
                    return new TransferResult(count, failure: TransferFailure.NoSpace);
                source.Write(from, new ItemStack(stack.ItemIndex, stack.Count - moved));
                target.Write(to, new ItemStack(stack.ItemIndex, other.Count + moved));
            }
            source.Notify(from);
            target.Notify(to);
            return new TransferResult(count, moved);
        }

        public static TransferResult Add(Inventory target, int index, int count, bool allowPartial = false)
        {
            return Deposit(null, -1, target, index, count, allowPartial);
        }

        public static TransferResult MoveToFreeSpace(Inventory source, int from, ItemStack expected,
            Inventory target, int count, bool allowPartial = false)
        {
            if (source == null || target == null || source == target || source.Catalog != target.Catalog ||
                from < 0 || from >= source.Capacity || count > expected.Count)
                return new TransferResult(count, failure: TransferFailure.InvalidRequest);
            if (!Matches(source[from], expected))
                return new TransferResult(count, failure: TransferFailure.StaleSlot);
            return Deposit(source, from, target, expected.ItemIndex, count, allowPartial);
        }

        internal static TransferResult Produce(Inventory target, int index, int count, Action committed) =>
            Deposit(null, -1, target, index, count, false, committed);

        internal static TransferResult MoveBatch(Inventory source, Inventory target, int index, int count,
            int slot, Action committed)
        {
            if (source == target || source.Catalog != target.Catalog || source.CountOf(index) < count ||
                slot >= 0 && (source[slot].ItemIndex != index || source[slot].Count < count))
                return new TransferResult(count, failure: TransferFailure.StaleSlot);
            return Deposit(source, slot, target, index, count, false, committed);
        }

        private static TransferResult Deposit(Inventory source, int from, Inventory target,
            int index, int count, bool allowPartial, Action committed = null)
        {
            if (target == null || count <= 0)
                return new TransferResult(count, failure: TransferFailure.InvalidRequest);
            if (!target.CanReceive(index))
                return new TransferResult(count, failure: TransferFailure.RejectedItem);

            int limit = target.Catalog[index].MaxStack;
            int remaining = count;
            var changes = new List<(int slot, int count)>();
            // Fill existing stacks before empty slots. Publish only after both owners are updated.
            for (int pass = 0; pass < 2 && remaining > 0; pass++)
            {
                for (int i = 0; i < target.Capacity && remaining > 0; i++)
                {
                    var stack = target[i];
                    if (pass == 0 ? stack.IsEmpty || stack.ItemIndex != index : !stack.IsEmpty)
                        continue;
                    int amount = Math.Min(remaining, limit - stack.Count);
                    if (amount > 0)
                    {
                        changes.Add((i, stack.Count + amount));
                        remaining -= amount;
                    }
                }
            }
            if (remaining == count || remaining > 0 && !allowPartial)
                return new TransferResult(count, failure: TransferFailure.NoSpace);

            int moved = count - remaining;
            List<int> withdrawn = null;
            if (source != null && from < 0)
            {
                withdrawn = new();
                int left = moved;
                for (int i = 0; i < source.Capacity && left > 0; i++)
                {
                    if (source[i].IsEmpty || source[i].ItemIndex != index)
                        continue;
                    int take = Math.Min(left, source[i].Count);
                    source.Write(i, new ItemStack(index, source[i].Count - take));
                    left -= take;
                    withdrawn.Add(i);
                }
            }
            else if (source != null)
                source.Write(from, new ItemStack(index, source[from].Count - moved));
            foreach (var change in changes)
            {
                target.Write(change.slot, new ItemStack(index, change.count));
            }
            committed?.Invoke();
            if (withdrawn == null)
                source?.Notify(from);
            else
                foreach (int indexChanged in withdrawn)
                    source.Notify(indexChanged);
            foreach (var change in changes)
            {
                target.Notify(change.slot);
            }
            return new TransferResult(count, moved);
        }
    }
}
