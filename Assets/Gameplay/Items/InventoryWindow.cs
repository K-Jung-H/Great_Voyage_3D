using System;
using GreatVoyage.Grid;
using GreatVoyage.Movement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GreatVoyage.Items
{
    internal sealed class InventoryWindow
    {
        private InventoryView view;
        private IDisposable pause;
        private Inventory personal;
        private Inventory storage;
        private Inventory food;
        private FurniturePlacement box;
        private Navigation.CrewStateMachine command;
        private InventoryView.Cell selected;
        private bool remote;
        private ItemStack expected;
        private int amount;
        private bool dragging;
        private bool dirty;
        private string hint;

        internal bool IsOpen => pause != null;
        internal bool IsStorage => storage != null && command == null;

        internal void Open(PlanarActor player, FurniturePlacement target = null, Navigation.CrewStateMachine crew = null, bool remotely = false)
        {
            remote = remotely;
            view ??= new InventoryView(player.transform);
            command = crew;
            personal = remote ? null : crew == null ? player.Inventory : crew.Bag;
            box = target;
            storage = box ? box.Storage : null;
            food = box ? box.FoodStorage : null;
            view.Show(personal, storage, crew != null, box ? box.Machine as StorageStateMachine : null, food);
            if (food != null)
                food.SlotChanged += Changed;
            if (personal != null)
                personal.SlotChanged += Changed;
            if (storage != null)
            {
                storage.SlotChanged += Changed;
            }
            pause = GameTime.Pause(PauseType.ManagementUI);
            ResetSelection();
            Refresh();
        }

        internal void Close()
        {
            if (!IsOpen)
                return;
            if (personal != null)
                personal.SlotChanged -= Changed;
            if (storage != null)
            {
                storage.SlotChanged -= Changed;
            }
            ResetSelection();
            view.Hide();
            box = null;
            command = null;
            if (food != null)
                food.SlotChanged -= Changed;
            personal = storage = food = null;
            pause.Dispose();
            pause = null;
        }

        internal void Destroy()
        {
            Close();
            view?.Destroy();
        }

        private void Changed(int slot)
        {
            dirty = true;
        }

        private void ResetSelection()
        {
            selected = null;
            dragging = false;
            amount = 0;
            hint = command == null ? "물품을 선택하세요" : "소지품 선택  →  상자에 넣기     /     보관함 선택  →  꺼내기";
        }

        private void Refresh()
        {
            view.Refresh(personal, storage);
            dirty = false;
        }

        internal bool Continue(PlanarActor player, Camera camera, CookingStateMachine kitchen = null)
        {
            if (storage != null && (!box || !box.isActiveAndEnabled || storage != box.Storage || food != box.FoodStorage ||
                (kitchen != null ? kitchen != box.Machine || !box.InRange(player) ||
                    box.Zone != player.CurrentSpace || kitchen.Required(WorkingType.Transport) == 0 :
                remote ? box.Machine is not StorageStateMachine { Usable: true } :
                command == null ? !box.CanAccessStorage(player) : command.Bag != personal ||
                box.Zone != player.CurrentSpace || box.Machine.Required(WorkingType.Transport) == 0)))
                return false;

            var keys = Keyboard.current;
            if (view.Naming)
                return true;
            if (keys != null && (keys.iKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame ||
                keys.eKey.wasPressedThisFrame))
                return false;


            if (dirty)
            {
                ResetSelection();
                Refresh();
                view.Draw(Vector2.zero, null, null, "", hint);
                return true;
            }
            var mouse = Mouse.current;
            if (selected != null && keys != null && keys.xKey.wasPressedThisFrame)
            {
                if (selected.inventory != personal)
                {
                    hint = "소지품으로 옮긴 뒤 버리세요";
                }
                else if (FieldItem.TryDrop(player, camera, selected.slot, expected, amount, out var item))
                {
                    ResetSelection();
                    hint = $"{item.Stack.Count}개 내려놓음    ·    가까이에서 R로 줍기";
                    Refresh();
                }
                else
                {
                    hint = "내려놓을 공간이 없습니다";
                }
            }
            if (mouse == null)
                return true;
            var point = mouse.position.ReadValue();
            float wheel = mouse.scroll.ReadValue().y;
            if (view.HandleHeader(point, mouse.leftButton.wasPressedThisFrame, wheel))
            {
                if (mouse.leftButton.wasPressedThisFrame)
                    ResetSelection();
                view.Draw(point, null, selected, "", hint);
                return true;
            }
            var sourceInventory = selected?.inventory;
            int sourceIndex = selected?.slot ?? -1;
            if (view.Scroll(point, wheel) && selected != null)
            {
                selected = new InventoryView.Cell
                {
                    inventory = sourceInventory, slot = sourceIndex
                };
            }
            var hover = view.Hit(point);
            bool left = mouse.leftButton.wasPressedThisFrame;
            bool right = mouse.rightButton.wasPressedThisFrame;
            if (left && view.AtClose(point))
                return false;

            if (left || right)
            {
                if (hover == null)
                {
                    ResetSelection();
                }
                else if (command != null)
                {
                    var stack = hover.displayed;
                    int count = Math.Min(command.CarryLimit, right ? stack.Count - stack.Count / 2 : stack.Count);
                    if (food != null && hover.inventory == personal)
                    {
                        ResetSelection();
                        if (!stack.IsEmpty)
                        {
                            selected = hover;
                            expected = stack;
                            amount = count;
                            hint = "입고할 재료함 또는 음식함의 칸을 선택하세요";
                        }
                    }
                    else if (selected != null)
                    {
                        if (command.RequestTransfer(box, true, selected.slot, expected, amount, hover.inventory == food))
                            return false;
                        ResetSelection();
                        hint = "보관 가능한 품목과 빈 공간을 확인하세요";
                    }
                    else if (!stack.IsEmpty && command.RequestTransfer(box, hover.inventory == personal,
                        hover.slot, stack, count, hover.inventory == food))
                        return false;
                    else
                        hint = stack.IsEmpty ? "물품이 있는 칸을 선택하세요" : "수량과 대상의 빈 공간을 확인하세요";
                }
                else if (!remote && left && keys != null && keys.shiftKey.isPressed && storage != null)
                {
                    QuickMove(hover);
                }
                else if (selected == null)
                {
                    if (!hover.displayed.IsEmpty)
                    {
                        selected = hover;
                        expected = hover.displayed;
                        amount = right ? expected.Count - expected.Count / 2 : expected.Count;
                        dragging = left;
                        hint = selected.inventory == personal ? "X  바닥에 놓기" : "옮길 칸을 선택하세요";
                    }
                }
                else if (selected.inventory == hover.inventory && selected.slot == hover.slot)
                {
                    ResetSelection();
                }
                else
                {
                    Place(hover, right);
                }
            }
            if (dragging && mouse.leftButton.wasReleasedThisFrame)
            {
                dragging = false;
                if (hover != null && selected != null && (hover.inventory != selected.inventory || hover.slot != selected.slot))
                {
                    Place(hover, false);
                }
            }
            if (dirty)
            {
                Refresh();
            }
            string held = selected == null ? "" : $"{selected.inventory.Catalog[expected.ItemIndex].DisplayName} × {amount}";
            view.Draw(point, hover, selected, held, selected == null ? hint : $"{held}    ·    {hint}");
            return true;
        }

        private void QuickMove(InventoryView.Cell cell)
        {
            ResetSelection();
            if (cell.displayed.IsEmpty)
                return;
            var other = cell.inventory == personal ? storage : personal;
            if (food != null && cell.inventory == personal && cell.inventory.Catalog[cell.displayed.ItemIndex].FoodStorage &&
                (food.SpaceFor(cell.displayed.ItemIndex) > 0 || !storage.CanReceive(cell.displayed.ItemIndex)))
                other = food;
            var result = InventoryTransfer.MoveToFreeSpace(cell.inventory, cell.slot, cell.displayed,
                other, cell.displayed.Count, true);
            if (result.Failure == TransferFailure.RejectedItem)
            {
                hint = "상자 보관 분류에 맞지 않습니다";
                return;
            }
            hint = result.Moved == 0 ? "옮길 공간이 없습니다" : $"{result.Moved}개 이동";
        }

        private void Place(InventoryView.Cell target, bool single)
        {
            dragging = false;
            var result = InventoryTransfer.Move(selected.inventory, selected.slot, expected,
                target.inventory, target.slot, target.displayed, single ? 1 : amount);
            if (result.Moved == 0)
            {
                hint = result.Failure == TransferFailure.RejectedItem && selected.inventory != target.inventory
                    ? "입고 분류 또는 교환 수량을 확인하세요" : "이 슬롯에 옮길 수 없습니다";
                return;
            }

            amount -= result.Moved;
            if (amount == 0)
            {
                ResetSelection();
                hint = $"{result.Moved}개 이동";
            }
            else
            {
                expected = selected.inventory[selected.slot];
                hint = selected.inventory == personal ? "X  바닥에 놓기" : "옮길 칸을 선택하세요";
            }
        }
    }
}
