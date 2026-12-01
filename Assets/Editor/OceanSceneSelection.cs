using GreatVoyage.Ocean;
using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    internal static class OceanSceneSelection
    {
        // One pickable authoring footprint for the instanced region. No tile
        // GameObjects, colliders or extra runtime geometry are required.
        [DrawGizmo(GizmoType.Pickable | GizmoType.Selected | GizmoType.NonSelected)]
        private static void Draw(DwtOceanRegion region,GizmoType type)
        {
            var bounds=region.DisplayBounds;
            Gizmos.color=new Color(0,.65f,1,.12f);
            Gizmos.DrawCube(new Vector3(bounds.center.x,region.transform.position.y,bounds.center.z),
                new Vector3(bounds.size.x,.02f,bounds.size.z));
            if((type&GizmoType.Selected)!=0)
            {
                Gizmos.color=Color.cyan;
                Gizmos.DrawWireCube(bounds.center,bounds.size);
            }
        }
    }
}
