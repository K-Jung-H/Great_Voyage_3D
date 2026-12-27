using UnityEngine;

namespace GreatVoyage.People
{
    public enum PersonalityType
    {
        None = 0,
        Diligent = 1,
        FreeSpirited = 2
    }

    [System.Serializable]
    public struct FreeSpiritedSettings
    {
        [Range(0, 100)] public float InterruptThreshold;
        [Range(0, 100)] public float ResumeThreshold;
    }

    [CreateAssetMenu(menuName = "Great Voyage/Rules/Personality")]
    public sealed class PersonalityDefinition : ScriptableObject
    {
        [SerializeField] private FreeSpiritedSettings freeSpirited = new()
        {
            InterruptThreshold = 80,
            ResumeThreshold = 20
        };

        public FreeSpiritedSettings FreeSpirited => freeSpirited;

        internal void Validate()
        {
            if (!(freeSpirited.ResumeThreshold >= 0 &&
                freeSpirited.ResumeThreshold < freeSpirited.InterruptThreshold &&
                freeSpirited.InterruptThreshold <= 100))
                throw new System.InvalidOperationException("Expected 0 <= resume < interrupt <= 100.");
        }
    }
}
