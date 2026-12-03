using UnityEngine;
namespace GreatVoyage.Grid
{
    public sealed class FurnitureInstance : MonoBehaviour
    {
        [SerializeField] private FurnitureDefinition definition;
        public FurnitureDefinition Definition => definition;
    }
}
