using System;
using System.Collections.Generic;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.People
{
    public enum Gender { Male, Female }

    [Serializable]
    public struct Abilities
    {
        public int MaxHealth, Strength, Dexterity, Intelligence;

        internal bool Valid => MaxHealth > 0 && Strength is >= 1 and <= 100 &&
            Dexterity is >= 1 and <= 100 && Intelligence is >= 1 and <= 100;
    }

    public sealed class Needs
    {
        private float hunger, fatigue, bladder, hygiene, recreation;

        public float Hunger { get => hunger; set => hunger = Limit(value, hunger); }
        public float Fatigue { get => fatigue; set => fatigue = Limit(value, fatigue); }
        public float Bladder { get => bladder; set => bladder = Limit(value, bladder); }
        public float Hygiene { get => hygiene; set => hygiene = Limit(value, hygiene); }
        public float Recreation { get => recreation; set => recreation = Limit(value, recreation); }

        internal float Value(Movement.LivingType type) => type switch
        {
            Movement.LivingType.Eating => Hunger,
            Movement.LivingType.Sleeping => Fatigue,
            Movement.LivingType.Toilet => Bladder,
            Movement.LivingType.Washing => Hygiene,
            Movement.LivingType.Resting => Recreation,
            _ => 0
        };

        internal static float Limit(float value, float current) =>
            float.IsNaN(value) ? current : Mathf.Clamp(value, 0, 100);
    }

    public sealed class IngredientPreferences
    {
        public IReadOnlyList<ItemDefinition> Likes { get; }
        public IReadOnlyList<ItemDefinition> Dislikes { get; }

        internal IngredientPreferences(HumanSeed seed)
        {
            Likes = Array.AsReadOnly((ItemDefinition[])seed.Likes.Clone());
            Dislikes = Array.AsReadOnly((ItemDefinition[])seed.Dislikes.Clone());
        }
    }

    [Serializable]
    public sealed class HumanSeed
    {
        public string Name, OriginPortId;
        public Gender Gender;
        public int Age;
        [Min(0)] public int PriorVoyages, PrivatePriorVoyages;
        public Abilities Abilities;
        public PersonalityType Personality;
        public TraitDefinition Trait;
        public WorkingType Expertise;
        public ItemDefinition[] Likes = Array.Empty<ItemDefinition>();
        public ItemDefinition[] Dislikes = Array.Empty<ItemDefinition>();
    }

    public sealed class Human
    {
        private readonly HumanDefinition rules;
        public int MaxCarryAmount => rules.DefaultCarryAmount;
        private readonly bool isPlayer;
        private readonly List<TraitDefinition> traits = new();
        private readonly List<WorkingType> expertises = new();
        private float health;
        private float happiness = 50;
        public string Id { get; }
        public string Name { get; }
        public Gender Gender { get; }
        public int Age { get; }
        public string OriginPortId { get; }
        public Abilities Abilities { get; }
        public float Health
        {
            get => health;
            set => health = float.IsNaN(value) ? health : Mathf.Clamp(value, 0, Abilities.MaxHealth);
        }
        public Needs Needs { get; }
        public float Happiness { get => happiness; set => happiness = Needs.Limit(value, happiness); }
        public PersonalityType Personality { get; }
        public IReadOnlyList<TraitDefinition> Traits { get; }
        public IReadOnlyList<WorkingType> Expertises { get; }
        public IngredientPreferences IngredientPreferences { get; }
        public Inventory Inventory { get; }
        public Career Career { get; }

        public bool HasExpertise(WorkingType type) => expertises.Contains(type);

        public bool TryAddExpertise(WorkingType type)
        {
            if (isPlayer || expertises.Count >= rules.MaxExpertises || HasExpertise(type) ||
                !rules.Generation.Allows(type))
                return false;
            expertises.Add(type);
            return true;
        }

        public bool RemoveExpertise(WorkingType type) => expertises.Remove(type);

        public bool TryReplaceExpertise(WorkingType current, WorkingType next)
        {
            int index = expertises.IndexOf(current);
            if (index < 0 || HasExpertise(next) || !rules.Generation.Allows(next))
                return false;
            expertises[index] = next;
            return true;
        }

        public bool HasTrait(TraitDefinition trait) => trait && traits.Contains(trait);

        public bool TryAddTrait(TraitDefinition trait)
        {
            if (isPlayer || traits.Count >= rules.MaxTraits || !rules.Generation.Contains(trait) ||
                HasTrait(trait) || !trait.Valid(rules.Generation))
                return false;
            foreach (var held in traits)
            {
                if (held.Excludes(trait) || trait.Excludes(held))
                    return false;
            }
            traits.Add(trait);
            return true;
        }

        public bool RemoveTrait(TraitDefinition trait) => traits.Remove(trait);

        public float Multiplier(ModifierType type)
        {
            float result = 1f;
            foreach (var trait in traits)
                result *= trait.Multiplier(type);
            return result;
        }

        internal Human(HumanSeed seed, ItemCatalog items, bool player, HumanDefinition definition, string id = null)
        {
            Id = id ?? Guid.NewGuid().ToString("N");
            rules = definition;
            isPlayer = player;
            Name = seed.Name;
            Gender = seed.Gender;
            Age = seed.Age;
            OriginPortId = seed.OriginPortId;
            Abilities = seed.Abilities;
            Health = Abilities.MaxHealth;
            Needs = player ? null : new Needs();
            Personality = seed.Personality;
            Traits = traits.AsReadOnly();
            Expertises = expertises.AsReadOnly();
            if ((seed.Trait && !TryAddTrait(seed.Trait)) ||
                (seed.Expertise != WorkingType.None && !TryAddExpertise(seed.Expertise)))
                throw new ArgumentException("Invalid starting trait or expertise.", nameof(seed));
            IngredientPreferences = new IngredientPreferences(seed);
            Career = new Career(seed);
            Inventory = new Inventory(items, player ? items.PlayerSlots : items.CrewSlots);
        }
    }
}
