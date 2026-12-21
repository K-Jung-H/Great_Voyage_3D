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
        public bool IsEditing { get; private set; }
        public string LastError { get; private set; }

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

        public bool TryEnd(out string error)
        {
            if (!TryApplyChanges(out error))
                return false;
            IsEditing = false;
            ReleasePause();
            return true;
        }

        private bool TryApplyChanges(out string error)
        {
            error = null;
            if (!grid || !grid.FurnitureReady)
                return true;

            if (!navigation || !navigation.Ready)
            {
                LastError = error = "Space navigation is not ready.";
                return false;
            }
            if (!navigation.RefreshPending(out error))
            {
                LastError = error;
                return false;
            }
            changesPending = false;
            LastError = null;
            return true;
        }

        public void DetachEditor()
        {
            IsEditing = false;
            RetryPendingChanges(out _);
        }

        public bool RetryPendingChanges(out string error)
        {
            bool success = TryApplyChanges(out error);
            if (success && !IsEditing)
            {
                ReleasePause();
            }

            return success;
        }

        private void LateUpdate()
        {
            if (!changesPending || IsEditing || LastError != null || !grid || !grid.FurnitureReady)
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
