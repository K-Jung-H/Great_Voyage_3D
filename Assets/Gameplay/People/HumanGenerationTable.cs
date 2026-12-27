using System;
using System.Collections.Generic;
using System.Linq;
using GreatVoyage.Items;
using GreatVoyage.Movement;
using UnityEngine;
using Random = System.Random;

namespace GreatVoyage.People
{
    [Serializable]
    public class Candidate<T>
    {
        public T Value;
        [Min(0)] public int Weight;
    }

    [Serializable]
    public sealed class NameCandidate : Candidate<string>
    {
        public Gender Gender;
    }

    [Serializable]
    public sealed class WorkCandidate : Candidate<WorkingType>
    {
        public bool Allowed;
        public Vector3Int AbilityBonus;
    }

    [CreateAssetMenu(menuName = "Great Voyage/People/Generation Table")]
    public sealed class HumanGenerationTable : ScriptableObject
    {
        [SerializeField] private NameCandidate[] names = Array.Empty<NameCandidate>();
        [SerializeField] private WorkCandidate[] work = Array.Empty<WorkCandidate>();
        [SerializeField] private Candidate<PersonalityType>[] personalities = Array.Empty<Candidate<PersonalityType>>();
        [SerializeField] private Candidate<TraitDefinition>[] traits = Array.Empty<Candidate<TraitDefinition>>();
        [SerializeField] private Candidate<ItemDefinition>[] ingredients = Array.Empty<Candidate<ItemDefinition>>();

#if UNITY_EDITOR
        [ContextMenu("Sync Candidates")]
        public void SyncCandidates()
        {
            UnityEditor.Undo.RecordObject(this, "Sync generation candidates");
            T[] Assets<T>() where T : UnityEngine.Object =>
                UnityEditor.AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets" })
                    .Select(id => UnityEditor.AssetDatabase.LoadAssetAtPath<T>(
                        UnityEditor.AssetDatabase.GUIDToAssetPath(id))).Where(asset => asset).ToArray();

            Candidate<T>[] Merge<T>(Candidate<T>[] old, IEnumerable<T> values) where T : UnityEngine.Object =>
                values.Select(value => Array.Find(old, row => row != null && row.Value == value) ??
                    new Candidate<T> { Value = value }).ToArray();

            var catalog = Assets<ItemCatalog>().Single();
            ingredients = Merge(ingredients, Enumerable.Range(0, catalog.Count).Select(i => catalog[i]));
            traits = Merge(traits, Assets<TraitDefinition>());
            personalities = Enum.GetValues(typeof(PersonalityType)).Cast<PersonalityType>()
                .Where(type => type != PersonalityType.None)
                .Select(type => Array.Find(personalities, row => row != null && row.Value == type) ??
                    new Candidate<PersonalityType> { Value = type }).ToArray();
            work = Enum.GetValues(typeof(WorkingType)).Cast<WorkingType>().Where(type => type != WorkingType.None)
                .Select(type => Array.Find(work, row => row != null && row.Value == type) ??
                    new WorkCandidate { Value = type }).ToArray();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        internal bool Contains(TraitDefinition trait) =>
            trait && Array.Exists(traits, row => row.Value == trait);

        public bool Allows(WorkingType type) => Array.Exists(work, row => row.Value == type && row.Allowed);

        private static void Check<T>(Candidate<T>[] rows, Func<T, string> key, bool required)
        {
            var ids = new HashSet<string>();
            bool available = false;
            foreach (var row in rows)
            {
                string id = row == null ? null : key(row.Value);
                if (string.IsNullOrWhiteSpace(id) || !ids.Add(id) || row.Weight < 0)
                    throw new InvalidOperationException($"Invalid or duplicate {typeof(T).Name} candidate: {id}");
                available |= row.Weight > 0;
            }
            if (required && !available)
                throw new InvalidOperationException($"Missing positive weight for {typeof(T).Name}.");
        }

        internal void Validate(ItemCatalog items, HumanDefinition rules)
        {
#if UNITY_EDITOR
            if (UnityEditor.AssetDatabase.FindAssets("t:TraitDefinition", new[] { "Assets" }).Length != traits.Length)
                throw new InvalidOperationException("Incomplete generation table. Run Sync Candidates.");
#endif
            Check<string>(names, value => value, true);
            Check<WorkingType>(work, value => value.ToString(), rules.ExpertiseChance > 0);
            Check(personalities, value => value.ToString(), true);
            if (personalities.Length != Enum.GetValues(typeof(PersonalityType)).Length - 1 ||
                personalities.Any(row => row.Value == PersonalityType.None ||
                    !Enum.IsDefined(typeof(PersonalityType), row.Value)))
                throw new InvalidOperationException("Invalid personality candidates. Run Sync Candidates.");
            Check(traits, value => value ? value.Id : null, rules.TraitChance > 0);
            foreach (var row in traits)
            {
                if (!row.Value.Valid(this))
                    throw new InvalidOperationException($"Invalid trait: {row.Value.Id}");
            }
            Check(ingredients, value => value ? value.ItemId : null, false);
            if (names.Any(row => !Enum.IsDefined(typeof(Gender), row.Gender)) ||
                work.Length != Enum.GetValues(typeof(WorkingType)).Length - 1 ||
                work.Any(row => row.Value == WorkingType.None || !Enum.IsDefined(typeof(WorkingType), row.Value) ||
                    (!row.Allowed && row.Weight != 0)) || ingredients.Length != items.Count ||
                ingredients.Any(row => !items.TryGetIndex(row.Value.ItemId, out int index) || items[index] != row.Value))
                throw new InvalidOperationException("Invalid name, work or ingredient coverage.");
        }

        internal TraitDefinition Trait(string id) => Array.Find(traits, row => row.Value.Id == id)?.Value;

        internal bool Accepts(HumanSeed seed, bool player = false)
        {
            if (seed == null || string.IsNullOrWhiteSpace(seed.Name) || string.IsNullOrWhiteSpace(seed.OriginPortId) ||
                seed.PriorVoyages < 0 || seed.PrivatePriorVoyages < 0 ||
                seed.Age < 1 || !Enum.IsDefined(typeof(Gender), seed.Gender) || !seed.Abilities.Valid ||
                (player ? seed.Personality != PersonalityType.None : !personalities.Any(row => row.Value == seed.Personality)) ||
                (seed.Trait && !Contains(seed.Trait)) ||
                (seed.Expertise != WorkingType.None && !Allows(seed.Expertise)) ||
                seed.Likes == null || seed.Dislikes == null || seed.Likes.Length > 2 || seed.Dislikes.Length > 2)
                return false;

            var seen = new HashSet<ItemDefinition>();
            return seed.Likes.Concat(seed.Dislikes).All(item => item && seen.Add(item) &&
                ingredients.Any(row => row.Value == item));
        }

        private static T Pick<T>(IEnumerable<Candidate<T>> rows, Random random)
        {
            long total = rows.Sum(row => (long)row.Weight);
            double roll = random.NextDouble() * total;
            foreach (var row in rows)
            {
                roll -= row.Weight;
                if (roll < 0)
                    return row.Value;
            }
            throw new InvalidOperationException("No weighted candidate.");
        }

        internal HumanSeed Draw(Random random, HumanDefinition rules, string origin)
        {
            string name = Pick<string>(names, random);
            var type = random.NextDouble() < rules.ExpertiseChance ? Pick<WorkingType>(work, random) : WorkingType.None;
            var bonus = Array.Find(work, row => row.Value == type)?.AbilityBonus ?? Vector3Int.zero;
            var pool = ingredients.Where(row => row.Weight > 0).ToList();
            ItemDefinition[] Preferences()
            {
                var result = new ItemDefinition[random.Next(Math.Min(2, pool.Count) + 1)];
                for (int i = 0; i < result.Length; i++)
                {
                    result[i] = Pick(pool, random);
                    pool.RemoveAll(row => row.Value == result[i]);
                }
                return result;
            }

            return new HumanSeed
            {
                Name = name, Gender = Array.Find(names, row => row.Value == name).Gender,
                OriginPortId = origin, Age = random.Next(rules.Age.x, rules.Age.y + 1),
                Abilities = rules.RollAbilities(random, bonus), Expertise = type,
                Personality = Pick(personalities, random),
                Trait = random.NextDouble() < rules.TraitChance ? Pick(traits, random) : null,
                Likes = Preferences(), Dislikes = Preferences()
            };
        }
    }
}
