using UnityEngine;

namespace GreatVoyage.Ocean
{
    // Compatibility adapter. Simulation belongs to a shared field, not tiles.
    [RequireComponent(typeof(Renderer), typeof(DwtOceanClock))]
    public sealed class DwtWaterInteractions : MonoBehaviour
    {
        [SerializeField] private ComputeShader contactShader;
        [SerializeField] private DwtWaveField waveField;
        private DwtWaveField ownedLegacyField;
        private Renderer surface;
        private MaterialPropertyBlock block;

        public DwtWaveField SharedField => waveField ? waveField : ownedLegacyField;
        public ComputeShader ContactShader => contactShader;
        public Material WaveMaterial => SharedField ? SharedField.WaveMaterial : Surface.sharedMaterial;
        public int ActiveTrailSegments => SharedField ? SharedField.ActiveTrailSegments : 0;
        public Vector2 LastWakeWidths => SharedField ? SharedField.LastWakeWidths : Vector2.zero;
        public int ImpactEmissions => SharedField ? SharedField.ImpactEmissions : 0;
        public int MotionEmissions => SharedField ? SharedField.MotionEmissions : 0;
        public int ActiveWaves => SharedField ? SharedField.ActiveWaves : 0;
        private Renderer Surface => surface ? surface : surface=GetComponent<Renderer>();

        public void ConfigureWaveField(DwtWaveField field)
        {
            if (Application.isPlaying)
                throw new System.InvalidOperationException("Bind the compatibility field in Edit Mode.");
            waveField=field;
        }

        public bool TryGetWaterLevel(WaterInteractor interactor,out float waterY) =>
            TryGetSurfacePose(interactor,out waterY,out _);

        public bool TryGetSurfacePose(WaterInteractor interactor,out float waterY,out Vector3 normal)
        {
            if (SharedField) return SharedField.TryGetSurfacePose(interactor,out waterY,out normal);
            waterY=0; normal=Vector3.up; return false;
        }

        private Vector2 ReadLegacyOffset()
        {
            block ??= new MaterialPropertyBlock();
            Surface.GetPropertyBlock(block);
            Vector4 value=block.HasProperty("_OceanOrigin") ? block.GetVector("_OceanOrigin") :
                Surface.sharedMaterial ? Surface.sharedMaterial.GetVector("_OceanOrigin") : Vector4.zero;
            return new Vector2(value.x,value.z);
        }

        private void OnEnable()
        {
            surface=GetComponent<Renderer>();
            if (!Application.isPlaying || waveField) return;
            var owner=new GameObject("Legacy Ocean Wave Field") { hideFlags=HideFlags.DontSave };
            owner.SetActive(false);
            owner.transform.SetParent(transform,false);
            ownedLegacyField=owner.AddComponent<DwtWaveField>();
            ownedLegacyField.Configure(surface.sharedMaterial,contactShader,transform.position.y,ReadLegacyOffset());
            owner.SetActive(true);
        }

        private void Update()
        {
            // All Update calls finish before the field's LateUpdate probe.
            if(ownedLegacyField) ownedLegacyField.UpdateLegacyReference(transform.position.y,ReadLegacyOffset());
        }

        private void LateUpdate()
        {
            if (!SharedField || !Surface.enabled || Surface.forceRenderingOff) return;
            block ??= new MaterialPropertyBlock();
            Surface.GetPropertyBlock(block);
            SharedField.WriteRenderProperties(block);
            Surface.SetPropertyBlock(block);
        }

        public void WriteRenderProperties(MaterialPropertyBlock target)
        {
            if (target==null) throw new System.ArgumentNullException(nameof(target));
            if (SharedField) { SharedField.WriteRenderProperties(target); return; }
            Vector2 offset=ReadLegacyOffset();
            target.SetVector("_OceanOrigin",new Vector4(offset.x,0,offset.y,0));
            var clock=GetComponent<DwtOceanClock>();
            if (clock) clock.WriteRenderProperties(target);
            target.SetInt("_InteractionCount",0);
            target.SetInt("_TrailCount",0);
        }

        private void OnDisable()
        {
            block ??= new MaterialPropertyBlock();
            Surface.GetPropertyBlock(block);
            block.SetInt("_InteractionCount",0);
            block.SetInt("_TrailCount",0);
            Surface.SetPropertyBlock(block);
            if (!ownedLegacyField) return;
            ownedLegacyField.gameObject.SetActive(false);
            if(Application.isPlaying) Destroy(ownedLegacyField.gameObject);
            else DestroyImmediate(ownedLegacyField.gameObject);
            ownedLegacyField=null;
        }
    }
}
