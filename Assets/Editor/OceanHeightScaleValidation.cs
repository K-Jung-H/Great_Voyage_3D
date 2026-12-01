using System;
using UnityEditor;
using UnityEngine;
using GreatVoyage.Ocean;

namespace GreatVoyage.Editor
{
    public static class OceanHeightScaleValidation
    {
        // Exercise the shared GPU surface function and the actual buoyancy kernel.
        public static string Run()
        {
            var material=UnityEngine.Object.FindAnyObjectByType<DwtWaveField>().WaveMaterial;
            var surface=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Editor/OceanBoundsProbe.compute"));
            var contact=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Ocean/DWT/Shaders/DwtContact.compute"));
            try
            {
                const int count=1024;
                var positions=new Vector2[count];
                for(int i=0;i<count;i++) positions[i]=new Vector2((i%32)*2,(i/32)*2);
                var baseline=new float[count]; var heights=new float[count];
                float worstRatioError=0, worstQueryError=0, peak=0;
                using(var input=new ComputeBuffer(count,8)) using(var output=new ComputeBuffer(count,4))
                {
                    input.SetData(positions);
                    foreach(var shader in new[]{surface,contact})
                    {
                        foreach(string name in new[]{"_Exemplar","_Profile","_WakeImpulse"})
                            shader.SetTexture(0,name,material.GetTexture(name));
                        var texture=material.GetTexture("_Exemplar");
                        shader.SetVector("_Exemplar_TexelSize",new Vector4(1f/texture.width,1f/texture.height,texture.width,texture.height));
                        for(int band=0;band<5;band++) shader.SetVector("_Wave"+band,material.GetVector("_Wave"+band));
                        foreach(string name in new[]{"_HeightScale","_Speed","_WakeWaveStrength","_WakeSeaStateResponse"}) shader.SetFloat(name,material.GetFloat(name));
                        shader.SetFloat("_OceanTime",3); shader.SetFloat("_MeshSpacing",.5f); shader.SetFloat("_CheckSpacing",.5f);
                        shader.SetVector("_OceanOrigin",Vector4.zero); shader.SetInt("_InteractionCount",0); shader.SetInt("_TrailCount",0);
                        bool isSurface=shader==surface;
                        shader.SetInt(isSurface ? "_CheckCount" : "_ContactCount",count);
                        shader.SetBuffer(0,isSurface ? "_CheckPositions" : "_ContactPositions",input);
                        shader.SetBuffer(0,isSurface ? "_CheckHeights" : "_ContactHeights",output);
                    }
                    foreach(float max in new[]{1f,0f,2f,6f,15.6f})
                    {
                        surface.SetFloat("_WaveHeightScale",max); surface.Dispatch(0,count/64,1,1); output.GetData(heights);
                        if(max==1) Array.Copy(heights,baseline,count);
                        var rendered=(float[])heights.Clone();
                        for(int i=0;i<count;i++)
                        {
                            if(float.IsNaN(heights[i]) || float.IsInfinity(heights[i])) throw new Exception("Height bound violation");
                            peak=Mathf.Max(peak,Mathf.Abs(baseline[i]));
                            worstRatioError=Mathf.Max(worstRatioError,Mathf.Abs(heights[i]-baseline[i]*max));
                        }
                        contact.SetFloat("_WaveHeightScale",max); contact.Dispatch(0,count/32,1,1); output.GetData(heights);
                        for(int i=0;i<count;i++) worstQueryError=Mathf.Max(worstQueryError,Mathf.Abs(heights[i]-rendered[i]));
                    }
                }
                if(peak<.01f || worstRatioError>.0001f || worstQueryError>.0001f) throw new Exception($"Scaling validation failed: peak={peak}, scale={worstRatioError}, query={worstQueryError}");
                return $"PASS: 1024 positions x 5 heights x surface/contact. unit peak={peak}; proportional error={worstRatioError}; query difference={worstQueryError}. Source material unchanged.";
            }
            finally { UnityEngine.Object.DestroyImmediate(surface); UnityEngine.Object.DestroyImmediate(contact); }
        }
    }
}
