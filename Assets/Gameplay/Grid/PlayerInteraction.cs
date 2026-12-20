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
        private readonly List<ActorStateType> choices = new();
        private PlanarActor player;
        private const float BlockedTimeout = 2f;
        private WorkApproach approach;
        private int choice;
        private CrewWork crewCommand;
        private FurniturePlacement crewTarget;

        internal bool ChooseForCrew(CrewWork command, FurniturePlacement item)
        {
            if (!item || !item.Definition.CrewInteractable || item.Machine == null || choices.Count != 0)
                return false;

            foreach (var work in item.Definition.Requirements)
            {
                if (item.Machine.Required(work.state) > 0)
                {
                    choices.Add(work.state);
                }
            }

            if (choices.Count == 0)
                return false;
            if (choices.Count == 1)
            {
                var state = choices[0];
                choices.Clear();
                return command.Request(item, state);
            }

            choice = 0;
            crewCommand = command;
            crewTarget = item;
            zones.PlayerInput.ChoosingWork = true;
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
            Clear();
        }

        private void Clear()
        {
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
            if (approach == null || GameTime.IsPaused || !zones.Ready || !grid.FurnitureReady ||
                !zones.PlayerInput.isActiveAndEnabled || zones.PlayerInput.TransitionLocked || zones.AtPortal() || CancelRequested)
                return;

            approach.Advance(GameTime.DeltaTime);
        }

        private void LateUpdate()
        {
            var restored = player.Assignment;
            if (restored != null && approach?.Item != restored.Item)
            {
                Clear();
                approach = new WorkApproach(player, restored, restored.GetAnchor(player));
            }
            if (!zones.Ready || !grid.FurnitureReady || !player.MovementReady || !zones.PlayerInput.isActiveAndEnabled ||
                zones.PlayerInput.TransitionInProgress || zones.AtPortal())
            {
                Clear();
                return;
            }

            if (GameTime.IsPaused)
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
                    if (!use)
                    {
                        view.Show(zones.PlayerInput.ViewCamera, crewTarget, choices, choice, null, ActorStateType.None, true);
                        return;
                    }
                    crewCommand.Request(crewTarget, choices[choice]);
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
                    foreach (var work in Target.Definition.Requirements)
                    {
                        if (Target.Machine.Available(work.state) > 0)
                        {
                            choices.Add(work.state);
                        }
                    }
                }

                if (!opening || choices.Count == 1)
                {
                    var machine = Target.Machine;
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
            view.Show(zones.PlayerInput.ViewCamera, Target, choices, choice, null, ActorStateType.None);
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
                if (Target.Machine.Available(state) == 0)
                    return false;
            }
            return true;
        }

        private void UpdateWork()
        {
            if (!approach.TryContinue() || !approach.Working && approach.StalledSeconds >= BlockedTimeout)
            {
                Clear();
                return;
            }

            int seconds = approach.Working ? Mathf.FloorToInt(Target.Machine.WorkSeconds(player)) : 0;
            view.Show(zones.PlayerInput.ViewCamera, Target, choices, 0, approach.Working ? null : approach.Anchor,
                player.AssignedState, second: seconds);
        }

        private FurniturePlacement FindTarget()
        {
            FurniturePlacement best = null;
            float bestScore = float.PositiveInfinity;
            bool area = false;
            foreach (var item in grid.Furniture)
            {
                if (!item || !item.isActiveAndEnabled || item.Zone != zones.CurrentZone || !item.Definition.PlayerInteractable ||
                    item.Machine == null || area && !item.InteractionArea || !HasWork(item) || !item.TryScore(player, out float score))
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

        private static bool HasWork(FurniturePlacement item)
        {
            var requirements = item.Definition.Requirements;
            for (int i = 0; i < requirements.Count; i++)
            {
                if (item.Machine.Available(requirements[i].state) > 0)
                    return true;
            }
            return false;
        }
    }
}
