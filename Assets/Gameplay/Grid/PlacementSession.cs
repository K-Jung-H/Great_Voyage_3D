using System;
using GreatVoyage.Navigation;
using UnityEngine;

namespace GreatVoyage.Grid
{
    // Owns the editing pause and the safe boundary for geometry-dependent work.
    [DisallowMultipleComponent]
    public sealed class PlacementSession : MonoBehaviour
    {
        [SerializeField] private ShipCellGrid grid;
        [SerializeField] private SpaceNavigation navigation;
        private IDisposable pause;
        private bool changesPending;
        private bool waitingForNavigation;
        public bool IsEditing { get; private set; }
        public string LastError { get; private set; }
        internal bool CanRetry => isActiveAndEnabled && !IsEditing && changesPending && LastError != null;

        private void OnEnable()
        {
            LastError = null;
            changesPending = true;
            if (grid)
            {
                grid.FurnitureReset += OnReset;
                grid.GeometryChanged += OnChanged;
            }
        }

        private void OnChanged(FurnitureChangeKind kind, string zoneId)
        {
            // Hold the pause from commit until all affected spaces have been refreshed.
            changesPending = true;
            LastError = null;
            pause ??= GameTime.Pause(PauseType.ShipEditor);
        }

        private void OnReset()
        {
            if (!grid.FurnitureReady)
            {
                IsEditing = false;
                changesPending = false;
                LastError = null;
                ReleasePause();
            }
        }

        public bool TryBegin(out string error)
        {
            error = null;
            if (!isActiveAndEnabled || IsEditing || !grid || !grid.FurnitureReady)
            {
                error = "Furniture editing is not ready.";
                return false;
            }
            pause ??= GameTime.Pause(PauseType.ShipEditor);
            IsEditing = true;
            LastError = null;
            return true;
        }

        public bool TryEnd(out string error) => Finish(false, out error);

        public void DetachEditor() => Finish(true, out _);

        private bool Finish(bool detached, out string error)
        {
            bool success = TryApplyChanges(out error);
            if (success || detached)
                IsEditing = false;
            if (success)
                ReleasePause();
            return success;
        }

        private bool TryApplyChanges(out string error)
        {
            error = null;
            waitingForNavigation = false;
            if (changesPending && grid && grid.FurnitureReady)
            {
                if (!navigation || !navigation.Ready)
                {
                    waitingForNavigation = true;
                    LastError = error = "Space navigation is not ready.";
                    return false;
                }
                if (!navigation.RefreshPending(out error))
                {
                    LastError = error;
                    return false;
                }
            }
            changesPending = false;
            LastError = null;
            return true;
        }

        public bool RetryPendingChanges(out string error) =>
            IsEditing ? TryApplyChanges(out error) : Finish(true, out error);

        private void LateUpdate()
        {
            if (!changesPending || IsEditing || !grid || !grid.FurnitureReady)
                return;
            // A failed rebuild needs an edit or explicit retry. Readiness can recover without input.
            if (LastError != null && !(waitingForNavigation && navigation && navigation.Ready))
                return;
            RetryPendingChanges(out _);
        }

        private void ReleasePause()
        {
            pause?.Dispose();
            pause = null;
        }

        private void OnDisable()
        {
            if (grid)
            {
                grid.FurnitureReset -= OnReset;
                grid.GeometryChanged -= OnChanged;
            }
            IsEditing = false;
            ReleasePause();
        }
    }
}
