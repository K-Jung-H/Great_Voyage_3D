using UnityEngine;

namespace GreatVoyage.People
{
    [CreateAssetMenu(menuName = "Great Voyage/People/Trait")]
    public sealed class TraitDefinition : ScriptableObject
    {
        [SerializeField] private string id;
        public string Id => id;
    }
}
