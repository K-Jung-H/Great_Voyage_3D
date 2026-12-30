using System;
using System.Collections.Generic;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.Grid
{
    [Serializable]
    public sealed class FurnitureLayout
    {
        public int version = 1;
        public string owner_id;
        public int recipeVersion;
        public List<string> recipes;
        public List<FurnitureRecord> furniture = new();
    }

    [Serializable]
    public sealed class FurnitureRecord
    {
        public string instance_id;
        public string type_id;
        public string zone_id;
        public Vector3Int anchor;
        public int turns;
        public int storageNumber;
        public string recipeCursor;
        public List<RecipeStock> stocks;
        public List<CookingRecord> cooking;
        public string storageName;
        public bool locked;
        public int excludedTypes;
        public int hp;
        public bool disabled;
        public bool repairRequested;
        public double repairFraction;
        public List<SeatRecord> seats = new();
        public List<WorkRecord> work = new();

        internal bool ValidState(FurnitureDefinition definition, HashSet<string> workers)
        {
            if (hp < 0 || hp > definition.MaxHp || work == null ||
                !(repairFraction >= 0 && repairFraction < 1))
                return false;

            var footprint = definition.Prefab.GetComponent<FurnitureFootprint>();
            if (seats != null)
            {
                var anchors = new HashSet<Transform>();
                var fixedWorkers = new HashSet<string>();
                foreach (var seat in seats)
                {
                    if (seat == null || seat.type == WorkingType.None || !Enum.IsDefined(typeof(WorkingType), seat.type) ||
                        footprint.FindSlot(seat.type, seat.point) is not Transform anchor || !anchors.Add(anchor) ||
                        seat.locked && !string.IsNullOrEmpty(seat.humanId) && !fixedWorkers.Add(seat.humanId))
                        return false;
                }
            }

            var progress = new HashSet<(WorkingType, Transform)>();
            var occupied = new HashSet<Transform>();
            foreach (var entry in work)
            {
                if (entry == null || entry.state == WorkingType.None || !Enum.IsDefined(typeof(WorkingType), entry.state) ||
                    !(entry.seconds >= 0 && entry.seconds < float.PositiveInfinity))
                    return false;
                var anchor = entry.hasSlot ? footprint.FindSlot(entry.state, entry.localSlot) : null;
                if (entry.hasSlot && !anchor)
                    return false;
                if (string.IsNullOrEmpty(entry.actorId))
                {
                    if (!progress.Add((entry.state, anchor)))
                        return false;
                }
                else if (!workers.Add(entry.actorId) || anchor && !occupied.Add(anchor))
                {
                    return false;
                }
            }
            return true;
        }
    }

    [Serializable]
    public sealed class SeatRecord
    {
        public WorkingType type;
        public Vector3 point;
        public string humanId;
        public bool locked;
    }

    [Serializable]
    public sealed class WorkRecord
    {
        // 배치 v2의 JSON 키와 작업 번호를 유지한다.
        public WorkingType state;
        public bool hasSlot;
        public Vector3 localSlot;
        public string actorId;
        public bool working;
        public float seconds;
    }

}
