using System;
using System.Collections.Generic;
using GreatVoyage.Movement;
using UnityEngine;
using UnityEngine.Serialization;

namespace GreatVoyage.Grid
{
    [Serializable]
    public struct WorkingRequirement
    {
        [FormerlySerializedAs("state")] public WorkingType Type;
        [FormerlySerializedAs("maxWorkers")] public int MaxUsers;
    }

    [Serializable]
    public struct LivingRequirement
    {
        public LivingType Type;
        public int MaxUsers;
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
        [FormerlySerializedAs("requirements"), SerializeField]
        private WorkingRequirement[] workingRequirements = Array.Empty<WorkingRequirement>();
        [SerializeField] private LivingRequirement[] livingRequirements = Array.Empty<LivingRequirement>();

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
        public IReadOnlyList<WorkingRequirement> WorkingRequirements => workingRequirements;
        public IReadOnlyList<LivingRequirement> LivingRequirements => livingRequirements;

        internal virtual string PrimaryKey => "main";
        internal virtual (Items.Inventory storage, Items.Inventory food) CreateStorage(FurnitureCatalog catalog)
        {
            return (new Items.Inventory(catalog.Items, StorageSlots), null);
        }

        protected internal virtual FurnitureStateMachine CreateMachine(FurniturePlacement item)
        {
            return new FurnitureStateMachine(item);
        }

        internal virtual bool ValidateWork(FurnitureFootprint footprint, Items.ItemCatalog catalog, out string error)
        {
            error = null;
            if (maxHp < 0 || repairPercent < 0 || repairPercent > 100 ||
                workingRequirements == null || livingRequirements == null ||
                IsDecorative && (playerInteractable || crewInteractable) ||
                (workingRequirements.Length > 0 || livingRequirements.Length > 0) != (playerInteractable || crewInteractable))
            {
                error = "Invalid HP, permissions or work configuration.";
                return false;
            }

            var types = new HashSet<WorkingType>();
            foreach (var work in workingRequirements)
            {
                if (work.Type == WorkingType.None ||
                    !Enum.IsDefined(typeof(WorkingType), work.Type) || !types.Add(work.Type) || work.MaxUsers < 1 ||
                    work.Type == WorkingType.Repair && repairHpPerSecond < 1)
                {
                    error = "Invalid work requirement: " + work.Type;
                    return false;
                }
            }

            if (storageSlots < 0 || types.Contains(WorkingType.Transport) != (storageSlots > 0))
            {
                error = "Transport work requires a positive storage capacity and vice versa.";
                return false;
            }
            var livingTypes = new HashSet<LivingType>();
            foreach (var living in livingRequirements)
            {
                if (living.Type == LivingType.None || !Enum.IsDefined(typeof(LivingType), living.Type) ||
                    !livingTypes.Add(living.Type) || living.MaxUsers < 1)
                {
                    error = "Invalid living requirement: " + living.Type;
                    return false;
                }
            }

            return footprint.ValidateSlots(workingRequirements, out error);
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
