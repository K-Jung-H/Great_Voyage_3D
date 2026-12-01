using UnityEngine;
using UnityEngine.Rendering;

namespace GreatVoyage.Ocean
{
    // One cache per field, updated once per frame, shared across cameras.
    [ExecuteAlways,DisallowMultipleComponent,RequireComponent(typeof(DwtWaveField))]
    public sealed class DwtSurfaceMapCache : MonoBehaviour
    {
        [SerializeField] private ComputeShader generator;
        [SerializeField,Min(32)] private int resolution=256;
        [SerializeField,Min(1)] private float extent=160;
        [SerializeField] private Transform center;
        private ComputeShader instance;
        private RenderTexture baseMap,interactionMap;
        private int frame=-1;
        private Vector4 rect;
        private MaterialPropertyBlock state;
        public void Configure(ComputeShader shader,Transform target) { generator=shader; center=target; }
        public bool Prepare()
        {
            var field=GetComponent<DwtWaveField>(); var m=field.WaveMaterial;
            if(!generator || !m || !SystemInfo.supportsComputeShaders) return false;
            if(!instance) instance=Instantiate(generator);
            int size=Mathf.Max(32,resolution);
            if(!baseMap || baseMap.width!=size)
            {
                ReleaseTextures();
                baseMap=Create(size,false); interactionMap=Create(size,true);
            }
            if(Application.isPlaying && frame==Time.frameCount) return true;
            frame=Time.frameCount;
            float step=extent/size;
            Vector3 origin=center ? center.position : transform.position;
            rect=new Vector4(Mathf.Floor((origin.x+field.OceanOffset.x)/step)*step-extent*.5f,
                Mathf.Floor((origin.z+field.OceanOffset.y)/step)*step-extent*.5f,extent,extent);
            state ??= new MaterialPropertyBlock();
            field.WriteRenderProperties(state);
            foreach(string name in new[]{"_HeightScale","_WaveHeightScale","_Speed","_WakeWaveStrength","_WakeSeaStateResponse"}) instance.SetFloat(name,m.GetFloat(name));
            instance.SetFloat("_OceanTime",(float)field.ElapsedSeconds);
            for(int i=0;i<5;i++) instance.SetVector("_Wave"+i,m.GetVector("_Wave"+i));
            var exemplar=m.GetTexture("_Exemplar");
            instance.SetVector("_Exemplar_TexelSize",new Vector4(1f/exemplar.width,1f/exemplar.height,exemplar.width,exemplar.height));
            instance.SetVector("_MapRect",rect); instance.SetInt("_MapResolution",size);
            instance.SetInt("_InteractionCount",state.GetInt("_InteractionCount"));
            instance.SetInt("_TrailCount",state.GetInt("_TrailCount"));
            foreach(string name in new[]{"_InteractionSources","_InteractionDirections","_TrailSegments","_TrailShape","_TrailPressure"})
            { var values=state.GetVectorArray(name); if(values!=null && values.Length>0) instance.SetVectorArray(name,values); }
            instance.SetTexture(0,"_Exemplar",exemplar); instance.SetTexture(0,"_Profile",m.GetTexture("_Profile"));
            instance.SetTexture(0,"_BaseOutput",baseMap);
            instance.SetTexture(1,"_WakeImpulse",m.GetTexture("_WakeImpulse"));
            instance.SetTexture(1,"_InteractionOutput",interactionMap);
            instance.Dispatch(0,(size+7)/8,(size+7)/8,1);
            instance.Dispatch(1,(size+7)/8,(size+7)/8,1);
            return true;
        }
        private RenderTexture Create(int size,bool array)
        {
            var rt=new RenderTexture(size,size,0,RenderTextureFormat.ARGBFloat) { name=array?"DWT interaction cache":"DWT base cache",enableRandomWrite=true,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave };
            if(array) { rt.dimension=TextureDimension.Tex2DArray; rt.volumeDepth=2; }
            rt.Create(); return rt;
        }
        public void Bind(MaterialPropertyBlock block)
        {
            block.SetFloat("_DwtMapsEnabled",1); block.SetVector("_DwtMapRect",rect);
            block.SetFloat("_DwtMapSpacing",extent/baseMap.width);
            block.SetTexture("_DwtBaseMap",baseMap); block.SetTexture("_DwtInteractionMap",interactionMap);
        }
        public void BindQuery(ComputeShader query,int kernel)
        {
            query.SetFloat("_DwtMapsEnabled",1); query.SetVector("_DwtMapRect",rect);
            query.SetTexture(kernel,"_DwtBaseMap",baseMap);
        }
        private void ReleaseTextures()
        {
            foreach(var rt in new[]{baseMap,interactionMap}) if(rt) { rt.Release(); DestroyImmediate(rt); }
            baseMap=interactionMap=null;
        }
        private void OnDisable() { ReleaseTextures(); if(instance) DestroyImmediate(instance); instance=null; frame=-1; }
    }
}
