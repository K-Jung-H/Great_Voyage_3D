using UnityEngine;

namespace GreatVoyage.Items
{
    [CreateAssetMenu(menuName = "Great Voyage/Items/Fish")]
    public sealed class FishDefinition : ItemDefinition
    {
        [SerializeField, Min(.01f)] private float minCatchDuration = 1;
        [SerializeField, Min(.01f)] private float maxCatchDuration = 3;

        internal bool ValidRange => minCatchDuration > 0 && maxCatchDuration >= minCatchDuration &&
            float.IsFinite(maxCatchDuration);

        internal float RollDuration() => Random.Range(minCatchDuration, maxCatchDuration);
    }
}
