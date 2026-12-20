using System;
using System.Collections.Generic;
using GreatVoyage.Movement;
using UnityEngine;
using UnityEngine.Serialization;

namespace GreatVoyage.Grid
{
    [Serializable]
    public struct WorkRequirement
    {
        public ActorStateType state;
        public int maxWorkers;
    }

    [CreateAssetMenu(menuName = "Great Voyage/Furniture/Definition")]
    public class FurnitureDefinition : ScriptableObject
    {
        [FormerlySerializedAs("furnitureId"), SerializeField] private string typeId = "crate";
        [SerializeField] private GameObject prefab;
        [SerializeField] private int maxHp;
        [SerializeField, Min(0)] private int storageSlots;
        [SerializeField, Range(0, 100)] private int repairPercent = 60;
        [SerializeField, Min(1)] private int repairHpPerSecond = 5;
        [SerializeField] private bool playerInteractable;
        [SerializeField] private bool crewInteractable;
        [SerializeField] private WorkRequirement[] requirements = Array.Empty<WorkRequirement>();

        public GameObject Prefab => prefab;
        public Vector3 Pivot => prefab && prefab.TryGetComponent<FurnitureFootprint>(out var footprint) ? (Vector3)footprint.CenterCell : Vector3.zero;
        public string TypeId => typeId;
        public int MaxHp => maxHp;
        public int StorageSlots => storageSlots;
        public int RepairPercent => repairPercent;
        public int RepairHpPerSecond => repairHpPerSecond;
        public bool IsDecorative => maxHp == 0;
        public bool PlayerInteractable => playerInteractable;
        public bool CrewInteractable => crewInteractable;
        public IReadOnlyList<WorkRequirement> Requirements => requirements;

        protected internal virtual FurnitureStateMachine CreateMachine(FurniturePlacement item)
        {
            return new FurnitureStateMachine(item);
        }

        internal bool ValidateWork(FurnitureFootprint footprint, out string error)
        {
            error = null;
            if (maxHp < 0 || repairPercent < 0 || repairPercent > 100 ||
                requirements == null || IsDecorative && (playerInteractable || crewInteractable || requirements.Length > 0) ||
                (requirements.Length > 0) != (playerInteractable || crewInteractable))
            {
                error = "Invalid HP, permissions or work configuration.";
                return false;
            }

            var types = new HashSet<ActorStateType>();
            foreach (var work in requirements)
            {
                if (work.state is ActorStateType.None or ActorStateType.Idle or ActorStateType.Move ||
                    !Enum.IsDefined(typeof(ActorStateType), work.state) || !types.Add(work.state) || work.maxWorkers < 1 ||
                    work.state == ActorStateType.Repair && repairHpPerSecond < 1)
                {
                    error = "Invalid work requirement: " + work.state;
                    return false;
                }
            }

            if (storageSlots < 0 || types.Contains(ActorStateType.Storage) != (storageSlots > 0))
            {
                error = "Storage work requires a positive storage capacity and vice versa.";
                return false;
            }
            return footprint.ValidateSlots(requirements, out error);
        }

        public void GetOccupiedCells(Vector3Int anchor, int turns, List<Vector3Int> result)
        {
            result.Clear();
            if (prefab && prefab.TryGetComponent<FurnitureFootprint>(out var footprint))
            {
                footprint.GetCells(anchor, turns, result);
            }
        }
    }
}
