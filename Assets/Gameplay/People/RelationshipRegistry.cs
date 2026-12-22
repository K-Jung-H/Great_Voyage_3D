using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.People
{
    public sealed class RelationshipRegistry
    {
        private readonly HumanRegistry population;
        private readonly Dictionary<(string source, string target), float> affinities = new();
        private readonly Dictionary<string, float> trustInCaptain = new();

        internal RelationshipRegistry(HumanRegistry population)
        {
            this.population = population;
        }

        internal void Capture(List<RelationRecord> records)
        {
            foreach (var pair in affinities)
                records.Add(new RelationRecord { source = pair.Key.source, target = pair.Key.target, value = pair.Value });
            foreach (var pair in trustInCaptain)
                records.Add(new RelationRecord { source = pair.Key, target = population.Player.Id,
                    value = pair.Value, trust = true });
        }

        internal void Read(RelationRecord row, Dictionary<string, Human> people, string captain)
        {
            if (row == null || !people.ContainsKey(row.source) || !people.ContainsKey(row.target) ||
                row.source == captain || row.source == row.target || !float.IsFinite(row.value) ||
                row.value > 100 || (row.trust ? row.target != captain || row.value < 0 ||
                !trustInCaptain.TryAdd(row.source, row.value) : row.value < -100 ||
                !affinities.TryAdd((row.source, row.target), row.value)))
                throw new System.ArgumentException("Invalid or duplicate relationship.");
        }

        private bool IsMember(Human human) => human != null && population.Find(human.Id) == human;

        public bool TryGetAffinity(Human source, Human target, out float value)
        {
            value = 0;
            if (source == target || source == population.Player || !IsMember(source) || !IsMember(target))
                return false;
            affinities.TryGetValue((source.Id, target.Id), out value);
            return true;
        }

        public bool TrySetAffinity(Human source, Human target, float value)
        {
            if (!float.IsFinite(value) || !TryGetAffinity(source, target, out float current))
                return false;
            value = Mathf.Clamp(value, -100, 100);
            if (value != current)
                affinities[(source.Id, target.Id)] = value;
            return true;
        }

        public bool TryGetTrust(Human source, Human target, out float value)
        {
            value = 0;
            if (target != population.Player || source == target || !IsMember(source))
                return false;
            if (!trustInCaptain.TryGetValue(source.Id, out value))
                value = 50;
            return true;
        }

        public bool TrySetTrust(Human source, Human target, float value)
        {
            if (!float.IsFinite(value) || !TryGetTrust(source, target, out float current))
                return false;
            value = Mathf.Clamp(value, 0, 100);
            if (value != current)
                trustInCaptain[source.Id] = value;
            return true;
        }
    }
}
