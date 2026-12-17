using System.Collections.Generic;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Grid
{
    [System.Serializable]
    public struct WorkSlot
    {
        public ActorStateType state;
        public Transform anchor;
    }

    public sealed class FurnitureFootprint : MonoBehaviour
    {
        [SerializeField] private Vector3Int centerCell;
        [SerializeField] private Vector3Int[] occupiedCells = { Vector3Int.zero };
        public Vector3Int CenterCell => centerCell;
        [SerializeField] private WorkSlot[] slots = System.Array.Empty<WorkSlot>();
        public IReadOnlyList<WorkSlot> Slots => slots;

        internal bool ValidateSlots(WorkRequirement[] requirements, out string error)
        {
            error = null;
            Collider area = null;
            var solids = new List<BoxCollider>();
            foreach (var shape in GetComponentsInChildren<Collider>(true))
            {
                if (!shape.isTrigger)
                {
                    if (shape.enabled && shape is BoxCollider solid)
                    {
                        solids.Add(solid);
                    }
                    continue;
                }

                if (area || !shape.enabled || !ValidArea(shape))
                {
                    error = "Expected at most one enabled Box or Sphere trigger.";
                    return false;
                }
                area = shape;
            }

            var positions = new HashSet<Vector3>();
            var counts = new Dictionary<ActorStateType, int>();
            foreach (var slot in slots)
            {
                if (!slot.anchor || !slot.anchor.IsChildOf(transform) || !positions.Add(slot.anchor.position) ||
                    area && !Contains(area, slot.anchor.position) || solids.Exists(box => Contains(box, slot.anchor.position)))
                {
                    error = "Invalid, duplicate, blocked or out-of-area slot: " + slot.state;
                    return false;
                }

                counts.TryGetValue(slot.state, out int count);
                counts[slot.state] = count + 1;
            }

            foreach (var work in requirements)
            {
                if (counts.Remove(work.state, out int count) && count < work.maxWorkers)
                {
                    error = "Insufficient slots: " + work.state;
                    return false;
                }
            }

            if (counts.Count > 0)
            {
                error = "Slot without matching work requirement.";
            }
            return error == null;
        }

        private static bool ValidArea(Collider shape)
        {
            if (shape is BoxCollider box)
                return box.size.x > 0 && box.size.y > 0 && box.size.z > 0;
            return shape is SphereCollider sphere && sphere.radius > 0;
        }

        private static bool Contains(Collider shape, Vector3 point)
        {
            var local = shape.transform.InverseTransformPoint(point);
            if (shape is BoxCollider box)
                return new Bounds(box.center, box.size).Contains(local);

            var sphere = (SphereCollider)shape;
            return (local - sphere.center).sqrMagnitude <= sphere.radius * sphere.radius;
        }

        public bool Validate(out string error)
        {
            error = null;
            if (occupiedCells == null || occupiedCells.Length == 0)
            {
                error = "Empty footprint.";
            }
            else
            {
                var unique = new HashSet<Vector3Int>();
                foreach (var cell in occupiedCells)
                {
                    if (!unique.Add(cell))
                    {
                        error = "Duplicate footprint cell: " + cell;
                        break;
                    }
                }

                if (error == null && !unique.Contains(centerCell))
                {
                    error = "Center Cell must belong to the footprint.";
                }
            }
            return error == null;
        }

        public void GetCells(Vector3Int anchor, int turns, List<Vector3Int> result)
        {
            result.Clear();
            foreach (var cell in occupiedCells)
            {
                Vector3Int offset = cell - centerCell;
                for (int i = 0; i < (turns & 3); i++)
                {
                    offset = new Vector3Int(offset.z, offset.y, -offset.x);
                }

                var index = anchor + offset;
                if (!result.Contains(index))
                {
                    result.Add(index);
                }
            }
        }
    }
}
