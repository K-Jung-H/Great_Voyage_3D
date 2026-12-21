using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage.People
{
    [CreateAssetMenu(menuName = "Great Voyage/People/Preset Table")]
    public sealed class HumanPresetTable : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string Id;
            public HumanSeed Person;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        internal void Validate(HumanGenerationTable generation)
        {
            var ids = new HashSet<string>();
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id) || !ids.Add(entry.Id) ||
                    !generation.Accepts(entry.Person))
                    throw new InvalidOperationException($"Invalid or duplicate preset: {entry?.Id}");
            }
        }

        internal HumanSeed Find(string id) => Array.Find(entries, entry => entry.Id == id)?.Person;
    }
}
