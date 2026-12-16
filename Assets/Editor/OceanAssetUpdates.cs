using GreatVoyage.Ocean;
using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    [InitializeOnLoad]
    internal static class OceanAssetUpdates
    {
        private static bool queued;
        private static readonly System.Collections.Generic.Dictionary<Texture2D, (Hash128 hash, float peak)> peaks = new();

        static OceanAssetUpdates()
        {
            ObjectChangeEvents.changesPublished += Changed;
            Undo.undoRedoPerformed += Request;
            EditorApplication.projectChanged += ProjectChanged;
        }

        private static void ProjectChanged()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                return;

            peaks.Clear();
            // A mesh can change without replacing its asset reference.
            foreach (var region in Object.FindObjectsByType<DwtOceanRegion>())
            {
                region.InvalidateGeometryBounds();
            }

            Request();
        }

        private static void Changed(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) == ObjectChangeKind.ChangeAssetObjectProperties)
                {
                    stream.GetChangeAssetObjectPropertiesEvent(i, out var change);
                    var material = EditorUtility.EntityIdToObject(change.entityId) as Material;
                    if (material && EditorUtility.IsPersistent(material) && material.shader &&
                       material.shader.name.StartsWith("GreatVoyage/DynamicWaveTrains"))
                    {
                        Request();
                        return;
                    }
                }
                else if (stream.GetEventType(i) == ObjectChangeKind.ChangeGameObjectOrComponentProperties)
                {
                    stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var change);
                    var value = EditorUtility.EntityIdToObject(change.entityId);
                    if (value is DwtWaveField || value is DwtOceanRegion)
                    {
                        Request();
                        return;
                    }
                }
            }
        }

        private static void Request()
        {
            if (queued)
                return;
            queued = true;
            EditorApplication.delayCall += Refresh;
        }

        private static void Refresh()
        {
            queued = false;
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                return;

            foreach (var field in Object.FindObjectsByType<DwtWaveField>())
            {
                var material = field.WaveMaterial;
                if (!material)
                {
                    continue;
                }

                UpdatePeak(material, "_Profile", "_ProfilePeak");
                UpdatePeak(material, "_WakeImpulse", "_WakePeak");
            }

            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        private static void UpdatePeak(Material material, string source, string target)
        {
            if (!material.HasProperty(source) || !material.HasProperty(target))
                return;

            var texture = material.GetTexture(source) as Texture2D;
            if (!texture || !texture.isReadable)
                return;

            var hash = texture.imageContentsHash;
            if (!peaks.TryGetValue(texture, out var cached) || cached.hash != hash)
            {
                float measured = 0;
                foreach (var pixel in texture.GetPixels())
                {
                    measured = Mathf.Max(measured, Mathf.Abs(pixel.r));
                }

                cached = (hash, measured);
                peaks[texture] = cached;
            }

            if (Mathf.Approximately(material.GetFloat(target), cached.peak))
                return;

            material.SetFloat(target, cached.peak);
            EditorUtility.SetDirty(material);
        }
    }
}
