using System.Collections.Generic;
using GreatVoyage.Movement;
using GreatVoyage.Navigation;
using GreatVoyage.Zones;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GreatVoyage.Grid
{
    [DefaultExecutionOrder(100)]
    public sealed class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] private ZoneSceneLoader zones;
        [SerializeField] private ShipCellGrid grid;
        [SerializeField] private PlayerInteractionView view;
        private readonly List<WorkingType> choices = new();
        private PlanarActor player;
        private StorageManagement management;
        private readonly Items.InventoryWindow inventory = new();
        private People.HumanWindow people;
        private CookingWindow kitchen;

        private Items.FieldItem pickup;
        private const float BlockedTimeout = 2f;
        private WorkApproach approach;
        private int choice;
        private CrewStateMachine crewCommand;
        private FurniturePlacement crewTarget;

        internal bool ChooseForCrew(CrewStateMachine command, FurniturePlacement item)
        {
            if (!command.CanDirect || !item || !item.Definition.CrewInteractable || item.Machine == null || choices.Count != 0)
                return false;

            foreach (var work in item.Definition.WorkingRequirements)
            {
                if (item.Machine.Required(work.Type) > 0)
                {
                    choices.Add(work.Type);
                }
            }

            if (choices.Count == 0)
                return false;
            if (choices.Count == 1 && command.WorkRestriction(choices[0]) == null)
            {
                var state = choices[0];
                choices.Clear();
                return IssueCrewWork(command, item, state);
            }

            choice = 0;
            crewCommand = command;
            crewTarget = item;
            zones.PlayerInput.ChoosingWork = true;
            return true;
        }

        private bool IssueCrewWork(CrewStateMachine command, FurniturePlacement item, WorkingType state)
        {
            if (state != WorkingType.Transport)
                return command.RequestWork(item, state);
            if (command.Bag == null || item.Storage == null || inventory.IsOpen)
                return false;
            OpenInventory(item, command);
            return true;
        }

        internal void CloseCrewMenu()
        {
            if (crewCommand == null)
                return;
            choices.Clear();
            crewCommand = null;
            crewTarget = null;
            if (zones && zones.PlayerInput)
            {
                zones.PlayerInput.ChoosingWork = false;
            }
        }
        public FurniturePlacement Target { get; private set; }

        private void Awake()
        {
            player = zones.Player.GetComponent<PlanarActor>();
        }

        private void OnDisable()
        {
            SetPickup(null);
            Clear();
        }

        private void OnDestroy()
        {
            kitchen?.Destroy();
            management?.Destroy();
            inventory.Destroy();
            people?.Destroy();
        }

        private void Clear()
        {
            CloseInventory();
            CloseCrewMenu();
            approach?.Release();
            approach = null;
            Target = null;
            choices.Clear();
            if (zones && zones.PlayerInput)
            {
                zones.PlayerInput.ChoosingWork = false;
            }
            if (view)
            {
                view.Hide();
            }
        }

        private bool CancelRequested => zones.PlayerInput.MoveRequested || zones.PlayerInput.InteractPressed ||
            Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        private void Update()
        {
            if (approach == null || GameTime.IsPaused(PauseTarget.Interaction) || !zones.Ready || !grid.FurnitureReady ||
                !zones.PlayerInput.isActiveAndEnabled || zones.PlayerInput.TransitionLocked || zones.AtPortal() || CancelRequested)
                return;

            approach.Advance(GameTime.DeltaFor(PauseTarget.PlayerMovement));
        }

        private void SetPickup(Items.FieldItem next)
        {
            if (pickup == next)
                return;
            if (pickup)
            {
                pickup.Focus(false);
            }
            pickup = next;
            if (pickup)
            {
                pickup.Focus(true);
            }
        }

        private void LateUpdate()
        {
            if (kitchen != null)
            {
                kitchen.UpdateProgress(player);
                if (kitchen.IsOpen)
                {
                    if (!zones.Ready || !grid.FurnitureReady || !player.MovementReady ||
                        !zones.PlayerInput.isActiveAndEnabled || zones.PlayerInput.TransitionInProgress ||
                        !kitchen.Continue(inventory, zones.PlayerInput.ViewCamera))
                        CloseInventory();
                    return;
                }
            }
            bool canPickUp = zones.Ready && player.MovementReady && player.CurrentSpace &&
                !zones.PlayerInput.TransitionLocked && zones.PlayerInput.isActiveAndEnabled &&
                choices.Count == 0 && crewCommand == null && approach == null && !zones.AtPortal();
            SetPickup(canPickUp ? Items.FieldItem.Nearest(player) : null);
            if (management?.IsOpen == true)
            {
                if (!zones.Ready || !grid.FurnitureReady || !player.MovementReady || !zones.PlayerInput.isActiveAndEnabled)
                {
                    CloseInventory();
                    return;
                }
                if (inventory.IsOpen)
                {
                    management.Aim();
                    if (!inventory.Continue(player, zones.PlayerInput.ViewCamera))
                    {
                        inventory.Close();
                        management.Show();
                    }
                }
                else if (!management.Continue(out var box))
                    CloseInventory();
                else if (box)
                    inventory.Open(player, box, remotely: true);
                return;
            }
            if (people?.IsOpen == true)
            {
                if (!zones.Ready || !grid.FurnitureReady || !player.MovementReady ||
                    !zones.PlayerInput.isActiveAndEnabled || zones.PlayerInput.TransitionInProgress ||
                    !people.Continue())
                    CloseInventory();
                return;
            }
            if (inventory.IsOpen)
            {
                if (!zones.Ready || !grid.FurnitureReady || !player.MovementReady ||
                    !zones.PlayerInput.isActiveAndEnabled || zones.PlayerInput.TransitionInProgress ||
                    !inventory.Continue(player, zones.PlayerInput.ViewCamera))
                {
                    if (inventory.IsStorage)
                    {
                        Clear();
                    }
                    else
                    {
                        CloseInventory();
                    }
                }
                return;
            }
            var restored = player.Assignment;
            if (player.AssignedWork != WorkingType.None && approach?.Item != restored.Item)
            {
                Clear();
                approach = new WorkApproach(player, restored, restored.GetAnchor(player));
            }
            if (!zones.Ready || !grid.FurnitureReady || !player.MovementReady || !zones.PlayerInput.isActiveAndEnabled ||
                zones.PlayerInput.TransitionInProgress)
            {
                Clear();
                return;
            }

            if (!GameTime.IsPaused(PauseTarget.Interaction) && Keyboard.current != null &&
                Keyboard.current.bKey.wasPressedThisFrame && choices.Count == 0 && crewCommand == null && approach == null)
            {
                view.Hide();
                management ??= new StorageManagement(zones, grid, view);
                management.Open();
                grid.FurnitureReset += CloseInventory;
                zones.PlayerInput.InventoryOpen = true;
                return;
            }
            if (!GameTime.IsPaused(PauseTarget.Interaction) && Keyboard.current != null &&
                Keyboard.current.cKey.wasPressedThisFrame && choices.Count == 0 && crewCommand == null)
            {
                people ??= new People.HumanWindow(zones);
                people.Open();
                grid.FurnitureReset += CloseInventory;
                zones.PlayerInput.InventoryOpen = true;
                return;
            }
            if (!GameTime.IsPaused(PauseTarget.Interaction) && Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame &&
                choices.Count == 0 && crewCommand == null)
            {
                OpenInventory(null);
                return;
            }
            if (zones.AtPortal())
            {
                Clear();
                return;
            }

            if (GameTime.IsPaused(PauseTarget.Interaction))
            {
                CloseCrewMenu();
                choices.Clear();
                zones.PlayerInput.ChoosingWork = false;
                Target = null;
                view.Hide();
                return;
            }

            var keys = Keyboard.current;
            bool cancel = keys != null && keys.escapeKey.wasPressedThisFrame;
            bool use = zones.PlayerInput.InteractPressed;
            if (crewCommand != null)
            {
                if (!cancel && crewTarget && crewTarget.Zone == zones.CurrentZone && crewTarget.Machine != null &&
                    crewTarget.Machine.State != FurnitureStateType.Destroyed)
                {
                    ChangeChoice(keys);
                    string restriction = crewCommand.WorkRestriction(choices[choice]);
                    if (!use || restriction != null)
                    {
                        view.Show(zones.PlayerInput.ViewCamera, crewTarget, choices, choice, null, WorkingType.None, true,
                            restriction: restriction);
                        return;
                    }
                    IssueCrewWork(crewCommand, crewTarget, choices[choice]);
                }
                CloseCrewMenu();
                view.Hide();
                return;
            }
            if (approach != null)
            {
                Target = approach.Item;
                if (CancelRequested || !Target || Target.InteractionArea && !Target.InRange(player))
                {
                    Clear();
                    return;
                }
                UpdateWork();
                return;
            }

            var next = FindTarget();
            if (pickup && !use && keys != null && keys.rKey.wasPressedThisFrame)
            {
                pickup.TryCollect(player);
            }
            if (choices.Count > 0 && (cancel || next != Target || !ChoicesValid()))
            {
                Clear();
                return;
            }

            Target = next;
            if (!Target)
            {
                view.Hide();
                return;
            }

            ChangeChoice(keys);

            if (use)
            {
                bool opening = choices.Count == 0;
                if (opening)
                {
                    choice = 0;
                    if (!Target.Machine.PlayerChoices(player, choices))
                    {
                        Clear();
                        return;
                    }
                }

                if (!opening || choices.Count == 1)
                {
                    var machine = Target.Machine;
                    if (choices[choice] == WorkingType.Cooking && machine is CookingStateMachine stove)
                    {
                        choices.Clear();
                        zones.PlayerInput.ChoosingWork = false;
                        view.Hide();
                        SetPickup(null);
                        grid.FurnitureReset += CloseInventory;
                        kitchen ??= new CookingWindow(this, player, zones.Ship.Crew);
                        kitchen.Open(stove);
                        zones.PlayerInput.InventoryOpen = true;
                        return;
                    }
                    if (!machine.TryAssign(player, choices[choice], out var anchor))
                    {
                        Clear();
                        return;
                    }

                    approach = new WorkApproach(player, machine, anchor);
                    choices.Clear();
                    zones.PlayerInput.ChoosingWork = false;
                    UpdateWork();
                    return;
                }
            }

            zones.PlayerInput.ChoosingWork = choices.Count > 0;
            view.Show(zones.PlayerInput.ViewCamera, Target, choices, choice, null, WorkingType.None);
        }

        private void OpenInventory(FurniturePlacement box, CrewStateMachine command = null)
        {
            view.Hide();
            grid.FurnitureReset += CloseInventory;
            inventory.Open(player, box, command);
            zones.PlayerInput.InventoryOpen = true;
        }

        private void CloseInventory()
        {
            if (grid)
            {
                grid.FurnitureReset -= CloseInventory;
            }
            kitchen?.Close();
            management?.Close();
            people?.Close();
            inventory.Close();
            if (zones && zones.PlayerInput)
            {
                zones.PlayerInput.InventoryOpen = false;
            }
        }

        private void ChangeChoice(Keyboard keys)
        {
            if (choices.Count == 0 || keys == null)
                return;
            if (keys.downArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame)
            {
                choice = (choice + 1) % choices.Count;
            }
            else if (keys.upArrowKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame)
            {
                choice = (choice + choices.Count - 1) % choices.Count;
            }
        }

        private bool ChoicesValid()
        {
            if (!Target || Target.Machine == null)
                return false;

            foreach (var state in choices)
            {
                if (!Target.Machine.OffersPlayerWork(player, state))
                    return false;
            }
            return true;
        }

        internal bool StartCooking(FurniturePlacement stove, int seat, params Items.ItemDefinition[] selection)
        {
            if (!stove || stove.Machine is not CookingStateMachine cooking || player.Assignment != null ||
                !cooking.Begin(player, seat, selection))
                return false;
            Target = stove;
            approach = new WorkApproach(player, cooking, cooking.GetAnchor(player));
            choices.Clear();
            zones.PlayerInput.ChoosingWork = false;
            return true;
        }

        private void UpdateWork()
        {
            if (!approach.TryContinue() || !approach.Working && approach.StalledSeconds >= BlockedTimeout)
            {
                Clear();
                return;
            }

            if (approach.Working && Target.CanAccessStorage(player))
            {
                OpenInventory(Target);
                return;
            }
            int seconds = approach.Working ? Mathf.FloorToInt(Target.Machine.WorkSeconds(player)) : 0;
            view.Show(zones.PlayerInput.ViewCamera, Target, choices, 0, approach.Working ? null : approach.Anchor,
                player.AssignedWork, second: seconds);
        }

        private FurniturePlacement FindTarget()
        {
            FurniturePlacement best = null;
            float bestScore = float.PositiveInfinity;
            bool area = false;
            foreach (var item in grid.Furniture)
            {
                if (!item || !item.isActiveAndEnabled || item.Zone != zones.CurrentZone || !item.Definition.PlayerInteractable ||
                    item.Machine == null || area && !item.InteractionArea || !item.Machine.PlayerChoices(player) || !item.TryScore(player, out float score))
                    continue;

                bool inside = item.InteractionArea;
                if (item == Target)
                {
                    score -= .025f;
                }
                if (!best || inside && !area || score < bestScore ||
                    score == bestScore && string.CompareOrdinal(item.InstanceId, best.InstanceId) < 0)
                {
                    best = item;
                    bestScore = score;
                    area = inside;
                }
            }
            return best;
        }
    }
}
