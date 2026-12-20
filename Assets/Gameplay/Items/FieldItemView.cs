using UnityEngine;

namespace GreatVoyage.Items
{
    [DefaultExecutionOrder(150)]
    internal sealed class FieldItemView : MonoBehaviour
    {
        private SpriteRenderer icon;
        private TextMesh caption;
        private Camera cameraView;
        private int quantity;
        private float fullUntil;
        private bool focused;

        internal void Build(Camera camera, Sprite sprite, int count)
        {
            cameraView = camera;
            var visual = new GameObject("Item Sprite");
            visual.transform.SetParent(transform, false);
            visual.transform.localPosition = Vector3.up * .32f;
            icon = visual.AddComponent<SpriteRenderer>();
            icon.sprite = sprite;
            icon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var label = new GameObject("Count");
            label.transform.SetParent(visual.transform, false);
            label.transform.localPosition = new Vector3(0, .34f, -.02f);
            caption = label.AddComponent<TextMesh>();
            caption.anchor = TextAnchor.MiddleCenter;
            caption.fontSize = 48;
            caption.characterSize = .05f;
            caption.fontStyle = FontStyle.Bold;
            ShowCount(count, false);
        }

        internal void SetVisible(bool visible)
        {
            icon.gameObject.SetActive(visible);
            enabled = visible;
        }

        internal void ShowCount(int count, bool full)
        {
            quantity = count;
            fullUntil = full ? Time.unscaledTime + 1.25f : 0;
            Refresh();
        }

        private void Refresh()
        {
            caption.text = fullUntil > 0 ? "FULL" : focused ? $"[R] x{quantity}" : $"x{quantity}";
            caption.color = fullUntil > 0 ? new Color(1, .4f, .3f) :
                focused ? new Color(1, .85f, .4f) : Color.white;
        }

        internal bool HitSprite(Ray ray, out float distance)
        {
            var frame = icon.transform;
            var plane = new Plane(frame.forward, frame.position);
            if (!plane.Raycast(ray, out distance))
                return false;
            var local = frame.InverseTransformPoint(ray.GetPoint(distance));
            local.z = 0;
            return icon.sprite.bounds.Contains(local);
        }

        internal void Focus(bool value)
        {
            if (focused == value)
                return;
            focused = value;
            Refresh();
        }

        private void LateUpdate()
        {
            if (cameraView)
            {
                icon.transform.rotation = cameraView.transform.rotation;
            }
            if (fullUntil > 0 && Time.unscaledTime >= fullUntil)
            {
                fullUntil = 0;
                Refresh();
            }
        }
    }
}
