using UnityEngine;

namespace GreatVoyage.People
{
    [CreateAssetMenu(menuName = "Great Voyage/People/Personality")]
    public sealed class PersonalityDefinition : ScriptableObject
    {
        [SerializeField] private string id;
        public string Id => id;
    }
}
