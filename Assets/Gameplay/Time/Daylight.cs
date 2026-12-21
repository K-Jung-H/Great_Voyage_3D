using UnityEngine;

namespace GreatVoyage
{
    [RequireComponent(typeof(WorldClock))]
    public sealed class Daylight : MonoBehaviour
    {
        [SerializeField, Range(0, 1)] private float nightBrightness = .16f;
        [SerializeField, Range(0, 90)] private float peakElevation = 65;
        private WorldClock world;
        private Light sun;
        private Quaternion rotation;
        private float intensity;
        private Color sky;
        private Color equator;
        private Color ground;
        private Material original;
        private Material runtimeSky;
        private float exposure;
        private long lastSecond;

        private void OnEnable()
        {
            world = GetComponent<WorldClock>();
            sun = RenderSettings.sun;
            if (!sun)
            {
                Debug.LogError("Daylight requires a scene sun.", this);
                enabled = false;
                return;
            }
            lastSecond = -1;
            rotation = sun.transform.rotation;
            intensity = sun.intensity;
            sky = RenderSettings.ambientSkyColor;
            equator = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            original = RenderSettings.skybox;
            if (original && original.HasProperty("_Exposure"))
            {
                runtimeSky = new Material(original);
                exposure = original.GetFloat("_Exposure");
                RenderSettings.skybox = runtimeSky;
            }
        }

        private void LateUpdate()
        {
            if (!sun || world.Clock == null || lastSecond == world.Clock.Now.TotalSeconds)
                return;
            lastSecond = world.Clock.Now.TotalSeconds;
            float turns = lastSecond % 86400 / 86400f;
            float altitude = -Mathf.Cos(turns * 2 * Mathf.PI);
            float brightness = Mathf.SmoothStep(nightBrightness, 1, Mathf.InverseLerp(-.45f, .65f, altitude));
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(8, peakElevation, Mathf.Max(0, altitude)),
                rotation.eulerAngles.y + turns * 360 - 180, 0);
            sun.intensity = intensity * brightness;
            RenderSettings.ambientSkyColor = sky * brightness;
            RenderSettings.ambientEquatorColor = equator * brightness;
            RenderSettings.ambientGroundColor = ground * brightness;
            if (runtimeSky)
                runtimeSky.SetFloat("_Exposure", exposure * brightness);
        }

        private void OnDisable()
        {
            if (runtimeSky)
            {
                if (RenderSettings.skybox == runtimeSky)
                    RenderSettings.skybox = original;
                Destroy(runtimeSky);
            }
            if (!sun)
                return;
            sun.transform.rotation = rotation;
            sun.intensity = intensity;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
        }
    }
}
