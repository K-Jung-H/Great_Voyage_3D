using System;
using GreatVoyage.Ships;
using UnityEngine;

namespace GreatVoyage.Grid
{
    // Owns the editing pause and the safe boundary for geometry-dependent work.
    [DisallowMultipleComponent]
    public sealed class PlacementSession : MonoBehaviour
    {
        [SerializeField] private ShipCellGrid grid;
        [SerializeField] private ShipInstance ship;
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
        private void OnChanged(FurnitureChange change)
        {
            LastError = null;
            changesPending = change.Kind != FurnitureChangeKind.Release;
            // Acquire during the commit notification, before another simulation Update can run.
            // Do not depend on the order of Navigation's dirty-state subscription.
            if (change.Kind != FurnitureChangeKind.Release && grid && grid.FurnitureReady)
                pause ??= GameTime.Pause();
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
            { error = "Furniture editing is not ready."; return false; }
            pause ??= GameTime.Pause();
            IsEditing = true;
            LastError = null;
            return true;
        }
        public bool TryEnd(out string error)
        {
            if (!TryApplyChanges(out error)) return false;
            IsEditing = false;
            ReleasePause();
            return true;
        }
        private bool TryApplyChanges(out string error)
        {
            error = null;
            if (!grid || !grid.FurnitureReady) return true;
            if (!ship || !ship.Ready)
            { LastError = error = "Ship navigation is not ready."; return false; }
            if (!ship.TryRefreshNavigation(out error))
            { LastError = error; return false; }
            changesPending = false;
            LastError = null;
            return true;
        }
        public void DetachEditor()
        {
            IsEditing = false;
            if (TryApplyChanges(out _)) ReleasePause();
        }
        // Explicit retry is also usable by future non-edit geometry producers.
        public bool RetryPendingChanges(out string error)
        {
            bool success = TryApplyChanges(out error);
            if (success && !IsEditing) ReleasePause();
            return success;
        }
        private void LateUpdate()
        {
            if (!changesPending || IsEditing || LastError != null || !grid || !grid.FurnitureReady || !ship || !ship.Ready) return;
            if (TryApplyChanges(out _)) ReleasePause();
        }
        private void ReleasePause() { pause?.Dispose(); pause = null; }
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
