using System;
using System.IO;
using System.Collections.Generic;
using GreatVoyage.Ocean;
using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    public static class OceanBoundsValidation
    {
        public static string Run(bool syntheticContact=false)
        {
            if(!EditorApplication.isPlaying) throw new InvalidOperationException("Validate live history in Play Mode after profiling.");
            var region=UnityEngine.Object.FindAnyObjectByType<DwtOceanRegion>();
            var field=region.WaveField; var material=field.WaveMaterial;
            if(!field.TryGetDisplacementBound(out float baseBound)) throw new InvalidOperationException("Invalid Max Height.");
            var compute=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Editor/OceanBoundsProbe.compute"));
            var query=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Ocean/DWT/Shaders/DwtContact.compute"));
            try
            {
                int kernel=compute.FindKernel("CheckBounds");
                var block=new MaterialPropertyBlock(); field.WriteRenderProperties(block);
                foreach(string name in new[]{"_Profile","_Exemplar","_WakeImpulse"}) compute.SetTexture(kernel,name,material.GetTexture(name));
                for(int i=0;i<5;i++) compute.SetVector("_Wave"+i,material.GetVector("_Wave"+i));
                foreach(string name in new[]{"_HeightScale","_WaveHeightScale","_Speed","_WakeWaveStrength","_WakeSeaStateResponse"}) compute.SetFloat(name,material.GetFloat(name));
                var exemplar=material.GetTexture("_Exemplar");
                compute.SetVector("_Exemplar_TexelSize",new Vector4(1f/exemplar.width,1f/exemplar.height,exemplar.width,exemplar.height));
                compute.SetVector("_OceanOrigin",block.GetVector("_OceanOrigin"));
                compute.SetInt("_InteractionCount",block.GetInt("_InteractionCount")); compute.SetInt("_TrailCount",block.GetInt("_TrailCount"));
                foreach(string name in new[]{"_InteractionSources","_InteractionDirections","_TrailSegments","_TrailShape","_TrailPressure"})
                {
                    var array=block.GetVectorArray(name);
                    if(array!=null && array.Length>0) compute.SetVectorArray(name,array);
                }
                if(syntheticContact)
                {
                    var origin=region.transform.position;
                    var offset=block.GetVector("_OceanOrigin");
                    compute.SetInt("_InteractionCount",1);
                    compute.SetVectorArray("_InteractionSources",new[]{new Vector4(origin.x+offset.x,origin.z+offset.z,.5f,100)});
                    compute.SetVectorArray("_InteractionDirections",new[]{Vector4.zero});
                }
                int queryKernel=query.FindKernel("SampleSurface");
                foreach(string name in new[]{"_Exemplar","_Profile"}) query.SetTexture(queryKernel,name,material.GetTexture(name));
                for(int i=0;i<5;i++) query.SetVector("_Wave"+i,material.GetVector("_Wave"+i));
                foreach(string name in new[]{"_HeightScale","_WaveHeightScale","_Speed"}) query.SetFloat(name,material.GetFloat(name));
                query.SetVector("_Exemplar_TexelSize",new Vector4(1f/exemplar.width,1f/exemplar.height,exemplar.width,exemplar.height));
                const int side=257,count=side*side;
                var positions=new Vector2[count]; var heights=new float[count];
                var center=region.transform.position;
                for(int z=0;z<side;z++) for(int x=0;x<side;x++) positions[z*side+x]=new Vector2(center.x-64+x*.5f,center.z-64+z*.5f);
                using(var input=new ComputeBuffer(count,8)) using(var output=new ComputeBuffer(count,4))
                {
                    input.SetData(positions); compute.SetBuffer(kernel,"_CheckPositions",input); compute.SetBuffer(kernel,"_CheckHeights",output); compute.SetInt("_CheckCount",count);
                    int failures=0,checks=0,queryChecks=0,queryFailures=0;
                    float minimumHeight=float.MaxValue,maximumHeight=float.MinValue;
                    float maximum=0,min16=float.MaxValue,max16=0,min8=float.MaxValue,max8=0;
                    var bound16=new float[64]; var bound8=new float[256];
                    float margin=0;
                    query.SetBuffer(queryKernel,"_ContactPositions",input); query.SetBuffer(queryKernel,"_ContactHeights",output); query.SetInt("_ContactCount",count);
                    for(int z=0;z<8;z++) for(int x=0;x<8;x++)
                    { float b=baseBound+margin; bound16[z*8+x]=b; min16=Mathf.Min(min16,b); max16=Mathf.Max(max16,b); }
                    for(int z=0;z<16;z++) for(int x=0;x<16;x++)
                    { float b=baseBound+margin; bound8[z*16+x]=b; min8=Mathf.Min(min8,b); max8=Mathf.Max(max8,b); }
                    foreach(float time in new[]{0f,3f,19f}) foreach(float spacing in new[]{.5f,2f})
                    {
                        compute.SetFloat("_OceanTime",time); compute.SetFloat("_CheckSpacing",spacing); compute.Dispatch(kernel,(count+63)/64,1,1); output.GetData(heights);
                        for(int z=0;z<side;z++) for(int x=0;x<side;x++)
                        {
                            float height=Mathf.Abs(heights[z*side+x]); maximum=Mathf.Max(maximum,height);
                            minimumHeight=Mathf.Min(minimumHeight,heights[z*side+x]); maximumHeight=Mathf.Max(maximumHeight,heights[z*side+x]);
                            float b=Mathf.Min(bound16[Mathf.Min(z/32,7)*8+Mathf.Min(x/32,7)],bound8[Mathf.Min(z/16,15)*16+Mathf.Min(x/16,15)]);
                            if(float.IsNaN(height) || height>b+.001f) failures++;
                            checks++;
                        }
                        query.SetFloat("_OceanTime",time); query.SetFloat("_MeshSpacing",spacing); query.Dispatch(queryKernel,(count+31)/32,1,1); output.GetData(heights);
                        foreach(float value in heights)
                        { if(float.IsNaN(value) || float.IsInfinity(value) || Mathf.Abs(value)>baseBound+.001f) queryFailures++; queryChecks++; }
                    }
                    string json=JsonUtility.ToJson(new Result {checks=checks,violations=failures,maximumSampledAbsoluteHeight=maximum,
                        minimumFullHeight16=min16*2,maximumFullHeight16=max16*2,minimumFullHeight8=min8*2,maximumFullHeight8=max8*2,
                        contacts=field.ActiveWaves,trails=field.ActiveTrailSegments,maxHeight=baseBound,syntheticContact=syntheticContact,
                        queryChecks=queryChecks,queryViolations=queryFailures,minimumSampledHeight=minimumHeight,maximumSampledHeight=maximumHeight},true);
                    Directory.CreateDirectory("Temp/OceanTileBenchmarkMaxHeight"); File.WriteAllText("Temp/OceanTileBenchmarkMaxHeight/bounds-validation.json",json);
                    return json;
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(compute); UnityEngine.Object.DestroyImmediate(query); }
        }
        public static string RunLimits()
        {
            var material=UnityEngine.Object.FindAnyObjectByType<DwtOceanRegion>().WaveField.WaveMaterial;
            float original=material.GetFloat("_WaveHeightScale"); var suite=new Suite();
            try
            {
                foreach(float limit in new[]{0f,.25f,2f,6f})
                foreach(bool stress in new[]{false,true})
                {
                    material.SetFloat("_WaveHeightScale",limit);
                    var result=JsonUtility.FromJson<Result>(Run(stress)); suite.cases.Add(result);
                    suite.failures+=result.violations+result.queryViolations;
                    if(result.minimumFullHeight16!=limit*2 || result.maximumFullHeight16!=limit*2 ||
                        result.minimumFullHeight8!=limit*2 || result.maximumFullHeight8!=limit*2) suite.failures++;
                }
                string json=JsonUtility.ToJson(suite,true); File.WriteAllText("Temp/OceanTileBenchmarkMaxHeight/limit-validation.json",json);
                if(suite.failures>0) throw new InvalidOperationException("Max Height validation failed: "+suite.failures);
                return json;
            }
            finally {material.SetFloat("_WaveHeightScale",original);}
        }
        [Serializable] private sealed class Suite { public int failures; public List<Result> cases=new(); }
        [Serializable] private sealed class Result
        {
            public int checks,violations,contacts,trails,queryChecks,queryViolations;
            public bool syntheticContact;
            public float maxHeight,minimumSampledHeight,maximumSampledHeight;
            public float maximumSampledAbsoluteHeight,minimumFullHeight16,maximumFullHeight16,minimumFullHeight8,maximumFullHeight8;
        }
    }
}
