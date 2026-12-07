using UnityEngine;

namespace GreatVoyage.Ocean
{
    // Intentionally not ExecuteAlways: edit-mode water is a static t=0 surface.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Renderer))]
    public sealed class DwtOceanClock : MonoBehaviour
    {
        private static readonly int OceanTimeId = Shader.PropertyToID("_OceanTime");
        private Renderer surface;
        private MaterialPropertyBlock properties;
        private double elapsed;
        private DwtWaterInteractions adapter;

        public double ElapsedSeconds => adapter && adapter.SharedField ? adapter.SharedField.ElapsedSeconds : elapsed;

        // Render consumers share this clock instead of creating a clock per tile.
        public void WriteRenderProperties(MaterialPropertyBlock target)
        {
            target.SetFloat(OceanTimeId, (float)ElapsedSeconds);
        }

        private void OnEnable()
        {
            surface = GetComponent<Renderer>();
            adapter = GetComponent<DwtWaterInteractions>();
            properties ??= new MaterialPropertyBlock();
            elapsed = 0;
            ApplyTime(0);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (!adapter || !adapter.SharedField) elapsed += GameTime.DeltaTime;
            // The adapter uploads time with the rest of the field snapshot
            // only when the legacy Renderer is actually used.
            if(adapter && adapter.SharedField) return;
            ApplyTime((float)ElapsedSeconds);
        }

        private void OnDisable()
        {
            // Exiting Play Mode must not leave the renderer's last runtime time.
            elapsed = 0;
            ApplyTime(0);
        }

        private void ApplyTime(float value)
        {
            if (!surface || properties == null) return;
            surface.GetPropertyBlock(properties);
            properties.SetFloat(OceanTimeId, value);
            surface.SetPropertyBlock(properties);
        }
    }
}
