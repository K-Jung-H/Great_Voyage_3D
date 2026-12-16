using GreatVoyage.Ocean;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GreatVoyage.Editor
{
    [CustomEditor(typeof(DwtOceanRegion))]
    public sealed class DwtOceanRegionEditor : UnityEditor.Editor
    {
        public bool HasFrameBounds() => true;

        public Bounds OnGetFrameBounds() => ((DwtOceanRegion)target).DisplayBounds;

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            InspectorElement.FillDefaultInspector(root, serializedObject, this);
            var warning = new HelpBox("", HelpBoxMessageType.Warning);
            root.Add(warning);

            void Refresh()
            {
                var region = target as DwtOceanRegion;
                if (!region)
                    return;
                bool valid = region.ValidateConfiguration(out var error);
                warning.text = valid ? "" : error;
                warning.style.display = valid ? DisplayStyle.None : DisplayStyle.Flex;
            }

            root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
            root.schedule.Execute(Refresh).Every(500);
            Refresh();
            return root;
        }

        // Role: Draw and pick one footprint for the instanced ocean without runtime geometry.
        [DrawGizmo(GizmoType.Pickable | GizmoType.Selected | GizmoType.NonSelected)]
        private static void Draw(DwtOceanRegion region, GizmoType type)
        {
            var previousColor = Gizmos.color;
            var bounds = region.DisplayBounds;
            Gizmos.color = new Color(0, .65f, 1, .12f);
            Gizmos.DrawCube(new Vector3(bounds.center.x, region.transform.position.y, bounds.center.z),
                new Vector3(bounds.size.x, .02f, bounds.size.z));
            if ((type & GizmoType.Selected) != 0)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireCube(bounds.center, bounds.size);
            }
            Gizmos.color = previousColor;
        }
    }
}
