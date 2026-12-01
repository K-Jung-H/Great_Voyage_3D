using GreatVoyage.Ocean;
using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    // Mesh geometry may change without replacing its asset reference.
    [InitializeOnLoad]
    internal static class OceanGeometryBoundsWatcher
    {
        static OceanGeometryBoundsWatcher()
        {
            EditorApplication.projectChanged+=Invalidate;
        }

        private static void Invalidate()
        {
            foreach(var region in Object.FindObjectsByType<DwtOceanRegion>())
                region.InvalidateGeometryBounds();
        }
    }
}
