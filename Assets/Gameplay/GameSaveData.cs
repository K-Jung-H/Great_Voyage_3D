using System;
using System.Collections.Generic;
using GreatVoyage.Grid;
using GreatVoyage.Items;
using GreatVoyage.People;
using UnityEngine;

namespace GreatVoyage
{
    public enum SaveState { Idle, Saving, Loading, Restoring }
    public enum SaveEvent { Exit, Embark, Disembark, DayPassed, SleepCompleted }

    [Serializable]
    internal sealed class GameSaveData
    {
        public const int CurrentVersion = 1;
        public int version;
        public SaveEvent reason;
        public TimeSnapshot time;
        public PopulationData population;
        public ShipSnapshot[] ships;
    }

    [Serializable]
    internal sealed class ShipSnapshot
    {
        public string instanceId;
        public string definitionId;
        public Vector3 position;
        public float heading;
        public bool simulationActive;
        public FurnitureLayout layout;
        public InventoryData inventory;
        public CrewSnapshot crew;
    }

    [Serializable]
    internal sealed class CrewSnapshot
    {
        public int count;
        public List<ActorRecord> aboard = new();
    }
}
