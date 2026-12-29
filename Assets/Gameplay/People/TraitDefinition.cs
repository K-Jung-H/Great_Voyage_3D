using System;
using UnityEngine;

namespace GreatVoyage.People
{
    public enum ModifierType
    {
        RepairSpeed = 1,
        CookingSpeed = 2
    }

    [Serializable]
    public struct Modifier
    {
        public ModifierType Type;
        public float Multiplier;
    }

    [CreateAssetMenu(menuName = "Great Voyage/People/Trait")]
    public sealed class TraitDefinition : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
        [SerializeField] private TraitDefinition[] exclusions = Array.Empty<TraitDefinition>();
        [SerializeField] private Modifier[] modifiers = Array.Empty<Modifier>();

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;

        internal bool Excludes(TraitDefinition other) => Array.IndexOf(exclusions, other) >= 0;

        internal bool Valid(HumanGenerationTable table)
        {
            for (int i = 0; i < exclusions.Length; i++)
            {
                var other = exclusions[i];
                if (other == this || !table.Contains(other) || Array.IndexOf(exclusions, other) != i)
                    return false;
            }
            for (int i = 0; i < modifiers.Length; i++)
            {
                var entry = modifiers[i];
                if (!Enum.IsDefined(typeof(ModifierType), entry.Type) || !float.IsFinite(entry.Multiplier))
                    return false;
                for (int j = 0; j < i; j++)
                {
                    if (modifiers[j].Type == entry.Type)
                        return false;
                }
            }
            return true;
        }

        internal float Multiplier(ModifierType type)
        {
            foreach (var modifier in modifiers)
            {
                if (modifier.Type == type)
                    return modifier.Multiplier;
            }
            return 1f;
        }
    }
}
