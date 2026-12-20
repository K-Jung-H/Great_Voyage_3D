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
        public int hp;
        public bool disabled;
        public bool repairRequested;
        public double repairFraction;
        public List<WorkRecord> work = new();

        internal bool ValidState(FurnitureDefinition definition, HashSet<string> workers)
        {
            if (hp < 0 || hp > definition.MaxHp || work == null ||
                !(repairFraction >= 0 && repairFraction < 1))
                return false;

            var progress = new HashSet<(ActorStateType, Vector3)>();
            foreach (var entry in work)
            {
                if (entry == null || !(entry.seconds >= 0 && entry.seconds < float.PositiveInfinity))
                    return false;
                if (string.IsNullOrEmpty(entry.actorId))
                {
                    if (!progress.Add((entry.state, entry.hasSlot ? entry.localSlot : default)))
                        return false;
                }
                else if (!workers.Add(entry.actorId))
                {
                    return false;
                }
            }
            return true;
        }
    }

    [Serializable]
    public sealed class WorkRecord
    {
        public ActorStateType state;
        public bool hasSlot;
        public Vector3 localSlot;
        public string actorId;
        public bool working;
        public float seconds;
    }

}
