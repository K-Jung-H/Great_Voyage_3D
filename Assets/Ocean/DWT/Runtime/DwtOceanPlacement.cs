using UnityEngine;

namespace GreatVoyage.Ocean
{
    // Moves only the display window. The Wave Field remains in world space.
    [DefaultExecutionOrder(100), DisallowMultipleComponent]
    public sealed class DwtOceanPlacement : MonoBehaviour
    {
        public enum PlacementMode
        {
            [InspectorName("고정")] Fixed,
            [InspectorName("대상 추종")] FollowTarget
        }

        [SerializeField] private PlacementMode mode;
        [SerializeField] private DwtWaveField waveField;
        [SerializeField] private Transform followTarget;
        [SerializeField] private Vector2 centerOffset;
        [SerializeField, Min(.01f)] private float snapStep = 4;
        [SerializeField] private Vector2 gridOrigin;

        public PlacementMode Mode => mode;
        public Transform FollowTarget => followTarget;
        public bool IsFollowing => isActiveAndEnabled && mode == PlacementMode.FollowTarget;
        public float SnapStep => snapStep;

        public void ConfigureFollow(DwtWaveField field, Transform target, float step = 4)
        {
            waveField = field;
            followTarget = target;
            mode = PlacementMode.FollowTarget;
            snapStep = Mathf.Max(.01f, step);
            gridOrigin = new Vector2(transform.position.x, transform.position.z);
            centerOffset = Vector2.zero;
        }

        public bool ValidateConfiguration(out string reason)
        {
            if (mode == PlacementMode.Fixed)
            {
                reason = null;
                return true;
            }
            if (!waveField)
            {
                reason = "추종에 사용할 공통 Wave Field를 지정하세요.";
                return false;
            }
            if (!followTarget)
            {
                reason = "추종 대상이 지정되지 않았습니다.";
                return false;
            }
            if (followTarget == transform || followTarget.IsChildOf(transform))
            {
                reason = "Ocean 자신이나 하위 오브젝트를 추종 대상으로 지정할 수 없습니다.";
                return false;
            }
            if (snapStep <= 0 || float.IsNaN(snapStep) || float.IsInfinity(snapStep))
            {
                reason = "이동 간격에는 양의 유한한 값을 지정하세요.";
                return false;
            }
            reason = null;
            return true;
        }

        public bool TryGetFollowPosition(out Vector3 position)
        {
            position = transform.position;
            if (mode != PlacementMode.FollowTarget || !ValidateConfiguration(out _))
                return false;
            Vector3 target = followTarget.position;
            if (!float.IsFinite(target.x) || !float.IsFinite(target.z))
                return false;
            position = new Vector3(
                gridOrigin.x + Mathf.Round((target.x + centerOffset.x - gridOrigin.x) / snapStep) * snapStep,
                waveField.SeaLevel,
                gridOrigin.y + Mathf.Round((target.z + centerOffset.y - gridOrigin.y) / snapStep) * snapStep);
            return true;
        }

        public void SnapToTarget()
        {
            if (TryGetFollowPosition(out var position) && transform.position != position)
            {
                transform.position = position;
            }
        }

        private void LateUpdate() => SnapToTarget();
    }
}
