using System;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage
{
    [Serializable]
    public struct WorkingRule
    {
        public WorkingType Type;
        public bool RequiresMainWork;
    }

    [CreateAssetMenu(menuName = "Great Voyage/Game Rule")]
    public sealed class GameRule : ScriptableObject
    {
        [SerializeField] private TimeDefinition time;
        [SerializeField] private People.HumanDefinition humans;
        [SerializeField] private People.PersonalityDefinition personality;
        public People.PersonalityDefinition Personality => personality;
        public People.HumanDefinition Humans => humans;
        [SerializeField] private Items.RecipeTable recipes;
        [SerializeField] private Items.RecipeDefinition[] startingRecipes = Array.Empty<Items.RecipeDefinition>();
        internal Items.KnownRecipes CreateKnownRecipes() => new Items.KnownRecipes(startingRecipes);
        public Items.RecipeTable Recipes => recipes;
        public TimeDefinition Time => time;
        [SerializeField, Min(0)] private float transferSeconds = .5f;
        internal float TransferSeconds => transferSeconds;

        [SerializeField] private WorkingRule[] workingRules;
        private bool?[] requirements;

        internal bool RequiresMainWork(WorkingType type)
        {
            if (requirements == null)
            {
                var types = (WorkingType[])Enum.GetValues(typeof(WorkingType));
                int max = 0;
                foreach (var value in types)
                    max = Math.Max(max, (int)value);
                var map = new bool?[max + 1];
                foreach (var rule in workingRules ?? Array.Empty<WorkingRule>())
                {
                    if (rule.Type == WorkingType.None || !Enum.IsDefined(typeof(WorkingType), rule.Type) ||
                        map[(int)rule.Type].HasValue)
                        throw new InvalidOperationException($"Invalid work rule {rule.Type}");
                    map[(int)rule.Type] = rule.RequiresMainWork;
                }
                foreach (var value in types)
                    if (value != WorkingType.None && !map[(int)value].HasValue)
                        throw new InvalidOperationException($"Missing work rule {value}");
                requirements = map;
            }
            return requirements[(int)type] == true;
        }

        private void OnValidate() => requirements = null;

        public GameClock CreateClock()
        {
            if (!time)
                throw new InvalidOperationException("GameRule requires a TimeDefinition.");
            return new GameClock(time.CreateRules());
        }
    }
}
