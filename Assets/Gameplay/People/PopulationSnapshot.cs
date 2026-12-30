using System;
using System.Collections.Generic;
using System.Linq;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using UnityEngine;

namespace GreatVoyage.People
{
    [Serializable]
    public sealed class PopulationSnapshot : PopulationData
    {
        public int aboardCount;
        public List<ActorRecord> aboard = new();
        public InventorySnapshot inventory;
    }

    [Serializable]
    public class PopulationData
    {
        public int version;
        public string playerId;
        public int personCount, presetCount, relationCount, voyageCount, participationCount;
        public List<HumanSnapshot> people = new();
        public List<PresetRecord> presets = new();
        public List<RelationRecord> relations = new();
        public List<VoyageRecord> voyages = new();
        public List<ParticipationRecord> history = new();
    }

    [Serializable]
    public sealed class HumanSnapshot
    {
        public string id, name, origin, personality, ship, rank;
        public int age, prior, privatePrior;
        public Gender gender;
        public Abilities abilities;
        public float health, happiness;
        public float[] needs;
        public WorkingType mainWork;
        public WorkingType[] expertises;
        public string[] traits, likes, dislikes;

        internal static HumanSnapshot Capture(Human person, CrewAffiliation role)
        {
            var needs = person.Needs;
            return new HumanSnapshot
            {
                id = person.Id, name = person.Name, origin = person.OriginPortId, gender = person.Gender,
                age = person.Age, abilities = person.Abilities, health = person.Health, happiness = person.Happiness,
                // Keep the v1 save keys independent of enum names and ordinal values.
                personality = person.Personality switch
                {
                    PersonalityType.None => "",
                    PersonalityType.Diligent => "diligent",
                    PersonalityType.FreeSpirited => "free_spirited",
                    _ => throw new ArgumentException("Unknown personality type.")
                },
                needs = needs == null ? Array.Empty<float>() :
                    new[] { needs.Hunger, needs.Fatigue, needs.Bladder, needs.Hygiene, needs.Recreation },
                traits = person.Traits.Select(t => t.Id).ToArray(), expertises = person.Expertises.ToArray(),
                likes = person.IngredientPreferences.Likes.Select(i => i.ItemId).ToArray(),
                dislikes = person.IngredientPreferences.Dislikes.Select(i => i.ItemId).ToArray(),
                prior = person.Career.PriorVoyages, privatePrior = person.Career.PrivatePriorVoyages,
                ship = role?.Ship.Grid.OwnerId, rank = role?.RankId, mainWork = role?.MainWork ?? WorkingType.None
            };
        }

        internal Human Read(bool player, HumanDefinition rules, ItemCatalog items)
        {
            ItemDefinition Resolve(string key) => items.TryGetIndex(key, out int index) ? items[index] :
                throw new ArgumentException("Unknown ingredient.");
            if (!Guid.TryParseExact(id, "N", out var guid) || guid == Guid.Empty || guid.ToString("N") != id ||
                !(health >= 0 && health <= abilities.MaxHealth && happiness >= 0 && happiness <= 100) ||
                needs == null || needs.Length != (player ? 0 : 5) || needs.Any(v => !(v >= 0 && v <= 100)) ||
                traits == null || expertises == null || likes == null || dislikes == null ||
                !Enum.IsDefined(typeof(WorkingType), mainWork) ||
                (string.IsNullOrEmpty(ship) && (!string.IsNullOrEmpty(rank) || mainWork != WorkingType.None)))
                throw new ArgumentException("Invalid human identity, state or affiliation.");

            var seed = new HumanSeed
            {
                Name = name, OriginPortId = origin, Age = age, Gender = gender, Abilities = abilities,
                PriorVoyages = prior, PrivatePriorVoyages = privatePrior,
                Personality = personality switch
                {
                    null or "" when player => PersonalityType.None,
                    "diligent" => PersonalityType.Diligent,
                    "free_spirited" => PersonalityType.FreeSpirited,
                    _ => throw new ArgumentException("Invalid personality key.")
                },
                Likes = likes.Select(Resolve).ToArray(), Dislikes = dislikes.Select(Resolve).ToArray()
            };
            if (!rules.Generation.Accepts(seed, player) || player && (
                !string.IsNullOrEmpty(ship) || abilities.Strength != 50 || abilities.Dexterity != 50 ||
                abilities.Intelligence != 50 || likes.Length + dislikes.Length > 0))
                throw new ArgumentException("Invalid character data.");

            var person = new Human(seed, items, player, rules, id) { Health = health, Happiness = happiness };
            foreach (var type in expertises)
            {
                if (!person.TryAddExpertise(type))
                    throw new ArgumentException("Invalid expertise.");
            }
            foreach (var key in traits)
            {
                if (!person.TryAddTrait(rules.Generation.Trait(key)))
                    throw new ArgumentException("Invalid trait.");
            }
            if (!player)
            {
                var n = person.Needs;
                n.Hunger = needs[0];
                n.Fatigue = needs[1];
                n.Bladder = needs[2];
                n.Hygiene = needs[3];
                n.Recreation = needs[4];
            }
            return person;
        }
    }

    [Serializable]
    public sealed class PresetRecord
    {
        public string preset, person;
    }

    [Serializable]
    public sealed class RelationRecord
    {
        public string source, target;
        public bool trust;
        public float value;
    }

    [Serializable]
    public sealed class VoyageRecord
    {
        public string id, ship, origin, destination, result;
        public long departure, arrival;
    }

    [Serializable]
    public sealed class ParticipationRecord
    {
        public string person, voyage, rank;
        public bool isPrivate;
    }

    [Serializable]
    public sealed class PendingCommand
    {
        public string kind, target, item;
        public Vector3 point;
        public bool start, deliver, food;
        public WorkingType work;
        public int slot, expected, count;
    }

    [System.Serializable]
    public sealed class ActorRecord
    {
        public string person, zone, destination, furniture;
        public Vector3 position, forward, goal;
        public WorkingType work;
        public bool moving;
        [SerializeField] internal Navigation.CommandType command;
        public string forceSource, interruptedFurniture, stalledFurniture;
        public WorkingType interruptedWork, stalledWork;
        public LivingType interruptedBy;
        public bool hasSlot;
        public Vector3 localSlot;
        public float retryDelay, searchDelay, restTime, wanderRemaining;
        public int wanderStep;
        public PendingCommand pending;
        public string fishingPhase, fish;
        public float fishingTime;
        public long previousCatch;
    }
}
