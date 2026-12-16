using UnityEngine;
using UnityEngine.Rendering;

namespace GreatVoyage.Ocean
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(DwtWaveField))]
    public sealed class DwtSurfaceMapCache : MonoBehaviour
    {
        [SerializeField] private ComputeShader generator;
        [SerializeField, Min(32)] private int resolution = 256;
        [SerializeField, Min(1)] private float extent = 160;
        [SerializeField] private Transform center;
        private ComputeShader instance, source;
        private DwtWaveField field;
        private RenderTexture baseMap, interactionMap;
        private int frame = -1;
        private int baseKernel, interactionKernel;
        private Vector4 rect;

        public void Configure(ComputeShader shader, Transform target)
        {
            generator = shader;
            center = target;
            frame = -1;
        }

        internal void Invalidate() => frame = -1;

        private void OnEnable()
        {
            field = GetComponent<DwtWaveField>();
            frame = -1;
        }

        private void OnValidate()
        {
            resolution = Mathf.Max(32, resolution);
            extent = Mathf.Max(1, extent);
            frame = -1;
        }

        // One field cache per frame, shared by all cameras and surface queries.
        public bool Prepare()
        {
            if (!isActiveAndEnabled || !float.IsFinite(extent) || extent < 1 ||
                Mathf.Max(32, resolution) > SystemInfo.maxTextureSize)
                return false;
            if (source != generator)
            {
                Release();
            }

            if (!field)
            {
                field = GetComponent<DwtWaveField>();
            }

            if (!field)
                return false;
            var material = field.WaveMaterial;
            if (!field.isActiveAndEnabled || !generator || !material || !SystemInfo.supportsComputeShaders ||
                !SystemInfo.supports2DArrayTextures || !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBFloat))
                return false;
            var exemplar = material.GetTexture("_Exemplar");
            var profile = material.GetTexture("_Profile");
            var wake = material.GetTexture("_WakeImpulse");
            if (!exemplar || !profile || !wake)
                return false;
            if (!instance)
            {
                if (!generator.HasKernel("BaseWave") || !generator.HasKernel("Interaction"))
                    return false;
                instance = Instantiate(generator);
                instance.hideFlags = HideFlags.HideAndDontSave;
                baseKernel = instance.FindKernel("BaseWave");
                interactionKernel = instance.FindKernel("Interaction");
                source = generator;
            }
            int size = Mathf.Max(32, resolution);
            if (!baseMap || !interactionMap || !baseMap.IsCreated() || !interactionMap.IsCreated() || baseMap.width != size)
            {
                ReleaseTextures();
                try
                {
                    baseMap = Create(size, false);
                    interactionMap = Create(size, true);
                }
                catch
                {
                    ReleaseTextures();
                    throw;
                }
                frame = -1;
            }
            if (Application.isPlaying && frame == Time.frameCount)
                return true;
            float step = extent / size;
            Vector3 origin = center ? center.position : transform.position;
            rect = new Vector4(Mathf.Floor((origin.x + field.OceanOffset.x) / step) * step - extent * .5f,
                Mathf.Floor((origin.z + field.OceanOffset.y) / step) * step - extent * .5f, extent, extent);
            field.WriteSurfaceCacheProperties(instance, exemplar);
            instance.SetVector("_MapRect", rect);
            instance.SetInt("_MapResolution", size);
            instance.SetTexture(baseKernel, "_Exemplar", exemplar);
            instance.SetTexture(baseKernel, "_Profile", profile);
            instance.SetTexture(baseKernel, "_BaseOutput", baseMap);
            instance.SetTexture(interactionKernel, "_WakeImpulse", wake);
            instance.SetTexture(interactionKernel, "_InteractionOutput", interactionMap);
            instance.Dispatch(baseKernel, (size + 7) / 8, (size + 7) / 8, 1);
            instance.Dispatch(interactionKernel, (size + 7) / 8, (size + 7) / 8, 1);
            frame = Time.frameCount;
            return true;
        }

        private static RenderTexture Create(int size, bool array)
        {
            var texture = new RenderTexture(size, size, 0, RenderTextureFormat.ARGBFloat)
            {
                name = array ? "DWT interaction cache" : "DWT base cache",
                enableRandomWrite = true,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            if (array)
            {
                texture.dimension = TextureDimension.Tex2DArray;
                texture.volumeDepth = 2;
            }
            if (!texture.Create())
            {
                DestroyResource(texture);
                throw new System.InvalidOperationException("DWT cache allocation failed.");
            }
            return texture;
        }

        public void Bind(MaterialPropertyBlock block)
        {
            block.SetFloat("_DwtMapsEnabled", 1);
            block.SetVector("_DwtMapRect", rect);
            block.SetFloat("_DwtMapSpacing", extent / baseMap.width);
            block.SetTexture("_DwtBaseMap", baseMap);
            block.SetTexture("_DwtInteractionMap", interactionMap);
        }

        public void BindQuery(ComputeShader query, int kernel)
        {
            query.SetFloat("_DwtMapsEnabled", 1);
            query.SetVector("_DwtMapRect", rect);
            query.SetTexture(kernel, "_DwtBaseMap", baseMap);
        }

        private static void DestroyResource(Object value)
        {
            if (!value)
                return;
            if (Application.isPlaying)
            {
                Destroy(value);
            }
            else
            {
                DestroyImmediate(value);
            }
        }

        private void ReleaseTextures()
        {
            if (baseMap)
            {
                baseMap.Release();
                DestroyResource(baseMap);
            }
            if (interactionMap)
            {
                interactionMap.Release();
                DestroyResource(interactionMap);
            }
            baseMap = interactionMap = null;
            frame = -1;
        }

        private void Release()
        {
            ReleaseTextures();
            DestroyResource(instance);
            instance = source = null;
        }

        private void OnDisable() => Release();
    }
}
