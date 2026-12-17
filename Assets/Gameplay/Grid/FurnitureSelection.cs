using System;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage.Grid
{
    // Shared picking and selection state. Input and mode-specific commands remain with their caller.
    [DisallowMultipleComponent]
    public sealed class FurnitureSelection : MonoBehaviour
    {
        private RaycastHit[] hits = new RaycastHit[32];
        public FurniturePlacement Selected { get; private set; }

        public event Action<FurniturePlacement> Changed;
        private ShipCellGrid owner;

        public void Bind(ShipCellGrid grid)
        {
            if (owner == grid)
                return;
            if (owner)
            {
                owner.FurnitureRemoved -= OnRemoved;
                owner.FurnitureReset -= ResetSelection;
            }
            Select(null);
            owner = grid;
            if (owner)
            {
                owner.FurnitureRemoved += OnRemoved;
                owner.FurnitureReset += ResetSelection;
            }
        }

        private void OnRemoved(FurniturePlacement item)
        {
            if (Selected == item)
            {
                Select(null);
            }
        }

        private void ResetSelection() => Select(null);

        private void OnDestroy() => Bind(null);

        public void Select(FurniturePlacement item)
        {
            if (item && (item.Owner != owner || !owner ||
                !owner.TryGetFurniture(item.InstanceId, out var registered) || registered != item))
                return;
            if (ReferenceEquals(Selected, item))
                return;
            Selected = item;
            Changed?.Invoke(item);
        }

        public FurniturePlacement Pick(Ray ray, float distance, SimulationZone visibleZone, ShipCellGrid owner)
        {
            int count;
            // Grow only on saturation; never silently lose the closest hit.
            while ((count = Physics.RaycastNonAlloc(ray, hits, distance,
                (1 << 30) | ActorMovementProfile.EquipmentMask, QueryTriggerInteraction.Ignore)) == hits.Length)
            {
                Array.Resize(ref hits, hits.Length * 2);
            }

            float nearest = distance;
            FurniturePlacement result = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                var zone = hit.collider.GetComponentInParent<SimulationZone>();
                if (zone && zone != visibleZone)
                {
                    continue;
                }

                if (hit.distance >= nearest)
                {
                    continue;
                }

                nearest = hit.distance;
                var item = hit.collider.GetComponentInParent<FurniturePlacement>();
                result = item && item.Owner == owner && item.Zone == visibleZone &&
                    owner.TryGetFurniture(item.InstanceId, out var registered) && registered == item ? item : null;
            }
            // Walkable furniture has no solid raycast target. Never pick its work trigger.
            if (owner)
            {
                foreach (var item in owner.Furniture)
                {
                    if (!item || item.Zone != visibleZone || item.PickSurfaces == null)
                        continue;

                    foreach (var surface in item.PickSurfaces)
                    {
                        if (!surface || !surface.enabled || !surface.gameObject.activeInHierarchy)
                            continue;

                        var local = surface.transform;
                        var localRay = new Ray(local.InverseTransformPoint(ray.origin), local.InverseTransformVector(ray.direction));
                        if (!surface.localBounds.IntersectRay(localRay, out float depth))
                            continue;

                        float range = Vector3.Distance(ray.origin, local.TransformPoint(localRay.GetPoint(depth)));
                        if (range < nearest)
                        {
                            nearest = range;
                            result = item;
                        }
                    }
                }
            }
            return result;
        }
    }
}
