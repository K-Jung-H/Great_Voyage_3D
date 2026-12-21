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
        public float Hunger { get; internal set; }
        public float Fatigue { get; internal set; }
        public float Bladder { get; internal set; }
        public float Hygiene { get; internal set; }
        public float Recreation { get; internal set; }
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
        public Abilities Abilities;
        public PersonalityDefinition Personality;
        public TraitDefinition Trait;
        public WorkingType Expertise;
        public ItemDefinition[] Likes = Array.Empty<ItemDefinition>();
        public ItemDefinition[] Dislikes = Array.Empty<ItemDefinition>();
    }

    public sealed class Human
    {
        private float health;
        public string Id { get; } = Guid.NewGuid().ToString("N");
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
        public float Happiness { get; internal set; } = 50;
        public PersonalityDefinition Personality { get; }
        public IReadOnlyList<TraitDefinition> Traits { get; }
        public IReadOnlyList<WorkingType> Expertises { get; }
        public IngredientPreferences IngredientPreferences { get; }
        public Inventory Inventory { get; }

        internal Human(HumanSeed seed, ItemCatalog items, bool player)
        {
            Name = seed.Name;
            Gender = seed.Gender;
            Age = seed.Age;
            OriginPortId = seed.OriginPortId;
            Abilities = seed.Abilities;
            Health = Abilities.MaxHealth;
            Needs = player ? null : new Needs();
            Personality = seed.Personality;
            Traits = Array.AsReadOnly(seed.Trait ? new[] { seed.Trait } : Array.Empty<TraitDefinition>());
            Expertises = Array.AsReadOnly(seed.Expertise == WorkingType.None ?
                Array.Empty<WorkingType>() : new[] { seed.Expertise });
            IngredientPreferences = new IngredientPreferences(seed);
            Inventory = new Inventory(items, player ? items.PlayerSlots : items.CrewSlots);
        }
    }
}
