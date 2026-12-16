using UnityEngine;

namespace GreatVoyage.Ocean
{
    [CreateAssetMenu(menuName = "Great Voyage/Ocean Quality Profile")]
    public sealed class DwtOceanQualityProfile : ScriptableObject
    {
        [Header("형상 품질 (거리·간격 단위: m)")]
        public bool UseTessellation = true;
        [Min(0)] public float NearDistance = 16;
        [Min(1)] public float FarDistance = 48;
        [Min(.1f)] public float FineSpacing = .5f;
        [Min(.1f)] public float CoarseSpacing = 2;
        [Range(2, 64)] public float MaxTessellation = 16;
        [Header("픽셀 품질 (전환 거리 단위: m)")]
        public bool UsePixelLod = true;
        [Min(0)] public float DetailFadeStart = 14;
        [Min(1)] public float DetailFadeEnd = 22;
        [Min(1)] public float EffectsFadeStart = 26;
        [Min(1)] public float EffectsFadeEnd = 34;
        [Header("품질 전환 안정화 (m)")]
        [Tooltip("타일 전체가 효과 감쇠 구간을 벗어났는지 판단할 때 더하는 여유 거리입니다.")]
        [Min(1)] public float GuardDistance = 1;
        [Tooltip("품질 하락에만 적용합니다. 가까워질 때는 필요한 품질로 즉시 복귀합니다.")]
        [Min(0)] public float Hysteresis = 2;
    }
}
