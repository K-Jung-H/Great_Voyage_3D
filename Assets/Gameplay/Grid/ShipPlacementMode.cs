using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GreatVoyage.Grid
{
    public sealed class ShipPlacementMode : MonoBehaviour
    {
        [SerializeField] private ShipCellGrid grid;
        [SerializeField] private FurnitureDefinition furniture;
        [SerializeField] private FurnitureSelection selection;
        [SerializeField] private PlacementSession session;
        [SerializeField] private ZoneSceneLoader zones;
        [SerializeField] private Material overlayMaterial;
        [SerializeField] private Button toggle;
        [SerializeField] private Text status;
        private PlacementPreviewView view;
        private string movingId;
        private int turns, slice;
        private bool editing;
        private string operationError;
        public FurnitureSelection Selection => selection;
        public bool IsEditing => editing;

        private void OnEnable()
        {
            if (!grid || !zones || !selection || !session || !overlayMaterial || !toggle || !status)
            {
                Debug.LogError("Placement references are incomplete.", this);
                enabled = false;
                return;
            }
            view ??= new PlacementPreviewView(grid, overlayMaterial);
            selection.Bind(grid);
            toggle.onClick.AddListener(Toggle);
            zones.EnvironmentReleased += ResetInteraction;
            zones.CurrentZoneChanged += ZoneChanged;
            grid.FurnitureReset += ResetInteraction;
            grid.FurnitureRemoved += OnFurnitureRemoved;
        }

        private void ResetInteraction()
        {
            movingId = null;
            view?.HideCandidate();
            selection.Select(null);
            if (!grid.FurnitureReady)
            {
                Close();
            }
        }

        private void OnFurnitureRemoved(FurniturePlacement item)
        {
            if (movingId != null && !grid.TryGetFurniture(movingId, out _))
            {
                movingId = null;
                view?.HideCandidate();
            }
        }

        private void ZoneChanged(SimulationZone zone)
        {
            Close();
            selection.Select(null);
        }

        public void Toggle()
        {
            if (editing)
            {
                Exit();
            }
            else
            {
                Enter();
            }
        }

        private void Enter()
        {
            if (editing || !furniture || !furniture.Prefab || !zones.Ready || zones.PlayerInput.TransitionInProgress)
                return;
            if (!session.TryBegin(out operationError))
                return;
            try
            {
                zones.CurrentZone.Follow(grid.transform);
                Physics.SyncTransforms();
                editing = true;
                movingId = null;
                turns = 0;
                slice = grid.WorldToCell(zones.Player.position + grid.transform.up * .05f).y;
                view.ShowGrid(zones.CurrentZone, slice);
            }
            catch
            {
                Close();
                throw;
            }
        }

        public void Exit()
        {
            if (editing && !session.TryEnd(out operationError))
                return;
            editing = false;
            movingId = null;
            view?.Hide();
        }

        private void Close()
        {
            if (session && session.isActiveAndEnabled && editing && session.IsEditing)
            {
                session.DetachEditor();
            }

            editing = false;
            movingId = null;
            operationError = null;
            view?.Hide();
        }

        private static bool OverUI => EventSystem.current && EventSystem.current.IsPointerOverGameObject();

        private void Update()
        {
            if (editing && !session.IsEditing)
            {
                Close();
            }

            toggle.interactable = zones.Ready;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.tabKey.wasPressedThisFrame)
                {
                    Toggle();
                }

                if (editing && keyboard.escapeKey.wasPressedThisFrame)
                {
                    Exit();
                }

                if (editing && keyboard.qKey.wasPressedThisFrame)
                {
                    CycleFurniture(-1);
                }

                if (editing && keyboard.eKey.wasPressedThisFrame)
                {
                    CycleFurniture(1);
                }
            }
            status.text = operationError ?? session.LastError ?? (editing
                ? $"Q/E: furniture [{furniture.TypeId}]   Click: place / pick up   R: rotate   Delete: remove   Esc: exit"
                : "Tab or button: enter ship edit");
            var mouse = Mouse.current;
            if (!zones.Ready || mouse == null || OverUI)
            {
                view.HideCandidate();
                return;
            }
            var ray = zones.PlayerInput.ViewCamera.ScreenPointToRay(mouse.position.ReadValue());
            if (!editing)
            {
                if (!zones.PlayerInput.TransitionLocked && mouse.leftButton.wasPressedThisFrame)
                {
                    selection.Select(selection.Pick(ray, zones.PlayerInput.ViewCamera.farClipPlane, zones.CurrentZone, grid));
                }

                return;
            }
            view.HideCandidate();
            if (movingId != null && !grid.TryGetFurniture(movingId, out _))
            {
                movingId = null;
            }

            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                turns = (turns + 1) % 4;
            }

            var picked = selection.Pick(ray, zones.PlayerInput.ViewCamera.farClipPlane, zones.CurrentZone, grid);
            if (picked && movingId == null)
            {
                if (keyboard != null && keyboard.deleteKey.wasPressedThisFrame)
                {
                    if (!grid.TryRemove(picked.InstanceId, out var failure))
                    {
                        operationError = failure.Message;
                    }

                    return;
                }
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    selection.Select(picked);
                    movingId = picked.InstanceId;
                    turns = picked.Turns;
                    furniture = picked.Definition;
                    operationError = null;
                }
                return;
            }
            var plane = new Plane(grid.transform.up, grid.transform.TransformPoint(grid.LocalOrigin +
                Vector3.up * (slice * grid.CellSize + .025f)));
            if (!plane.Raycast(ray, out float distance))
                return;
            var cell = grid.WorldToCell(ray.GetPoint(distance));
            cell.y = slice;
            bool valid = grid.CheckPlacement(furniture, cell, turns, zones.CurrentZone, movingId, out var reason);
            view.ShowCandidate(furniture, cell, turns, valid);
            if (!valid)
            {
                status.text = reason.Message;
            }

            if (!valid || !mouse.leftButton.wasPressedThisFrame)
                return;
            FurniturePlacement placed;
            PlacementFailure failureResult;
            bool success;
            if (movingId == null)
            {
                success = grid.TryCreate(furniture, cell, turns, zones.CurrentZone, out placed, out failureResult);
            }
            else
            {
                success = grid.TryMove(movingId, cell, turns, zones.CurrentZone, out failureResult);
                grid.TryGetFurniture(movingId, out placed);
            }
            if (!success)
            {
                operationError = failureResult.Message;
                return;
            }
            selection.Select(placed);
            movingId = null;
            operationError = null;
        }

        private void CycleFurniture(int direction)
        {
            var catalog = grid.Catalog;
            if (!catalog || catalog.Count == 0)
                return;
            int current = -1;
            for (int i = 0; i < catalog.Count; i++)
            {
                if (catalog[i] == furniture)
                {
                    current = i;
                    break;
                }
            }

            int index = ((current + direction) % catalog.Count + catalog.Count) % catalog.Count;
            furniture = catalog[index];
            movingId = null;
            turns = 0;
            operationError = null;
        }

        private void OnDisable()
        {
            Close();
            if (grid)
            {
                grid.FurnitureReset -= ResetInteraction;
                grid.FurnitureRemoved -= OnFurnitureRemoved;
            }
            if (toggle)
            {
                toggle.onClick.RemoveListener(Toggle);
            }

            if (zones)
            {
                zones.EnvironmentReleased -= ResetInteraction;
                zones.CurrentZoneChanged -= ZoneChanged;
            }
        }

        private void OnDestroy() => view?.Dispose();
    }
}
