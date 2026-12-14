using UnityEngine;

namespace GreatVoyage.Zones
{
    public sealed class ZoneEnvironmentVisibility : MonoBehaviour
    {
        [SerializeField] private ZoneSceneLoader loader;
        [SerializeField] private Renderer[] exteriorRenderers;
        private bool[] previous;
        [SerializeField] private Camera viewCamera;
        private bool cameraCaptured;
        private CameraClearFlags previousClearFlags;
        private Color previousBackground;
        public void Configure(ZoneSceneLoader owner, Renderer[] renderers, Camera camera = null)
        {
            loader = owner; exteriorRenderers = renderers;
            if (camera) viewCamera = camera;
        }
        private void OnEnable()
        {
            cameraCaptured = false;
            previous = null;
            if (!loader || exteriorRenderers == null) return;
            if (!viewCamera) { Debug.LogError("Environment visibility requires an explicit Camera.", this); return; }
            previous = new bool[exteriorRenderers.Length];
            if (viewCamera)
            {
                previousClearFlags = viewCamera.clearFlags;
                previousBackground = viewCamera.backgroundColor;
                cameraCaptured = true;
            }
            for (int i = 0; i < previous.Length; i++) if (exteriorRenderers[i]) previous[i] = exteriorRenderers[i].forceRenderingOff;
            loader.CurrentZoneChanged += Apply;
            loader.EnvironmentReleased += Restore;
            if (loader.CurrentZone) Apply(loader.CurrentZone);
        }
        private void Apply(SimulationZone zone)
        {
            if (viewCamera)
            {
                viewCamera.clearFlags = zone.Interior ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
                viewCamera.backgroundColor = Color.black;
            }
            for (int i = 0; i < exteriorRenderers.Length; i++)
                if (exteriorRenderers[i]) exteriorRenderers[i].forceRenderingOff = zone.Interior || previous[i];
        }
        private void OnDisable()
        {
            if (loader) loader.CurrentZoneChanged -= Apply;
            if (loader) loader.EnvironmentReleased -= Restore;
            Restore();
        }
        private void Restore()
        {
            if (cameraCaptured && viewCamera)
            {
                viewCamera.clearFlags = previousClearFlags;
                viewCamera.backgroundColor = previousBackground;
            }
            if (previous == null) return;
            for (int i = 0; i < previous.Length; i++) if (exteriorRenderers[i]) exteriorRenderers[i].forceRenderingOff = previous[i];
        }
    }
}
