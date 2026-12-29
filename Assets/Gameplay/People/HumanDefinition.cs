using System;
using UnityEngine;

namespace GreatVoyage.People
{
    [CreateAssetMenu(menuName = "Great Voyage/People/Human Definition")]
    public sealed class HumanDefinition : ScriptableObject
    {
        [SerializeField] private HumanPresetTable presets;
        [SerializeField] private HumanGenerationTable generation;
        [SerializeField] private Vector2Int age = new(18, 55);
        [SerializeField] private Vector2Int ability = new(30, 70);
        [SerializeField] private int maxHealth = 100;
        [SerializeField, Range(0, 1)] private float expertiseChance = .7f;
        [SerializeField, Range(0, 1)] private float traitChance = .5f;

        public HumanPresetTable Presets => presets;
        public HumanGenerationTable Generation => generation;
        public Vector2Int Age => age;
        public float ExpertiseChance => expertiseChance;
        public float TraitChance => traitChance;
        public int MaxExpertises => 1;
        [SerializeField, Min(1)] private int defaultCarryAmount = 10;
        internal int DefaultCarryAmount => defaultCarryAmount;
        public int MaxTraits => 2;

        internal void Validate(Items.ItemCatalog items)
        {
            if (!generation || !presets || age.x < 1 || age.y < age.x || age.y == int.MaxValue ||
                ability.x < 1 || ability.y > 100 || ability.y < ability.x || maxHealth <= 0 ||
                !(expertiseChance >= 0 && expertiseChance <= 1 && traitChance >= 0 && traitChance <= 1))
                throw new InvalidOperationException("Invalid human creation rules.");
            generation.Validate(items, this);
            presets.Validate(generation);
        }

        internal Abilities RollAbilities(System.Random random, Vector3Int bonus)
        {
            int Roll(int offset) => random == null ? 50 :
                (int)Math.Clamp((long)random.Next(ability.x, ability.y + 1) + offset, 1, 100);
            return new Abilities
            {
                MaxHealth = maxHealth, Strength = Roll(bonus.x),
                Dexterity = Roll(bonus.y), Intelligence = Roll(bonus.z)
            };
        }
    }
}
