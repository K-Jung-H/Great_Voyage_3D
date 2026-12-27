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
        private FurniturePlacement box;
        private Navigation.CrewStateMachine command;
        private InventoryView.Cell selected;
        private ItemStack expected;
        private int amount;
        private bool dragging;
        private bool dirty;
        private string hint;

        internal bool IsOpen => pause != null;
        internal bool IsStorage => storage != null && command == null;

        internal void Open(PlanarActor player, FurniturePlacement target = null, Navigation.CrewStateMachine crew = null)
        {
            view ??= new InventoryView(player.transform);
            command = crew;
            personal = crew == null ? player.Inventory : crew.Bag;
            box = target;
            storage = box ? box.Storage : null;
            view.Show(personal, storage, crew != null);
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
            personal.SlotChanged -= Changed;
            if (storage != null)
            {
                storage.SlotChanged -= Changed;
            }
            ResetSelection();
            view.Hide();
            box = null;
            command = null;
            personal = storage = null;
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
            hint = command == null ? "물품을 선택하세요" : "왼쪽 물품 선택  →  상자에 넣기     /     오른쪽 물품 선택  →  꺼내기";
        }

        private void Refresh()
        {
            view.Refresh(personal, storage);
            dirty = false;
        }

        internal bool Continue(PlanarActor player, Camera camera)
        {
            if (storage != null && (!box || !box.isActiveAndEnabled || storage != box.Storage ||
                (command == null ? !box.CanAccessStorage(player) : command.Bag != personal ||
                box.Zone != player.CurrentSpace || box.Machine.Required(WorkingType.Storage) == 0)))
                return false;

            var keys = Keyboard.current;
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
                    int count = right ? stack.Count - stack.Count / 2 : stack.Count;
                    if (!stack.IsEmpty && command.RequestTransfer(box, hover.inventory == personal,
                        hover.slot, stack, count))
                        return false;
                    hint = stack.IsEmpty ? "물품이 있는 칸을 선택하세요" : "수량과 대상의 빈 공간을 확인하세요";
                }
                else if (left && keys != null && keys.shiftKey.isPressed && storage != null)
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
                else if (selected == hover)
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
                if (hover != null && hover != selected)
                {
                    Place(hover, false);
                }
            }
            if (dirty)
            {
                Refresh();
            }
            string held = selected == null ? "" : $"{selected.name.text} × {amount}";
            view.Draw(point, hover, selected, held, selected == null ? hint : $"{held}    ·    {hint}");
            return true;
        }

        private void QuickMove(InventoryView.Cell cell)
        {
            ResetSelection();
            if (cell.displayed.IsEmpty)
                return;
            var other = cell.inventory == personal ? storage : personal;
            var result = InventoryTransfer.MoveToFreeSpace(cell.inventory, cell.slot, cell.displayed,
                other, cell.displayed.Count, true);
            hint = result.Moved == 0 ? "옮길 공간이 없습니다" : $"{result.Moved}개 이동";
        }

        private void Place(InventoryView.Cell target, bool single)
        {
            dragging = false;
            var result = InventoryTransfer.Move(selected.inventory, selected.slot, expected,
                target.inventory, target.slot, target.displayed, single ? 1 : amount);
            if (result.Moved == 0)
            {
                hint = "이 슬롯에 옮길 수 없습니다";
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
