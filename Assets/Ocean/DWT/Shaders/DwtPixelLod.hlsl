#ifndef GREAT_VOYAGE_DWT_PIXEL_LOD
#define GREAT_VOYAGE_DWT_PIXEL_LOD

// CPU selects a conservative superset for the whole tile. All operations that
// feed ddx/ddy execute for every lane in this shader variant; no per-pixel
// branch wraps the height evaluation or implicit profile texture gradients.
#if defined(_DWT_PIXEL_FAR)
    #define DWT_PIXEL_WAVE_COUNT 2
#elif defined(_DWT_PIXEL_MEDIUM)
    #define DWT_PIXEL_WAVE_COUNT 3
#else
    #define DWT_PIXEL_WAVE_COUNT 5
#endif

float2 DwtPixelWeights(DwtVaryings input)
{
    // Safe even for legacy materials whose policy uniforms default to zero.
    // Avoid early control flow before the downstream screen derivatives.
    float3 basePosition=float3(input.positionWS.x,input.baseHeight,input.positionWS.z);
    float d=distance(basePosition,_DwtLodCamera.xyz);
    float2 end=max(_DwtPixelLodRanges.xz+.001,_DwtPixelLodRanges.yw);
    float2 fade=1-smoothstep(_DwtPixelLodRanges.xz,end,d.xx);
    float enabled=(_DwtPixelLodEnabled>=.5 && _DebugView<.5) ? 1 : 0;
    return lerp(float2(1,1),fade,enabled);
}

float DwtPixelHeight(float2 ocean,float2 dx,float2 dy,float2 weights,
    out float variance,out float2 swell)
{
    float footprint=max(length(dx),length(dy));
    float2 mean=SAMPLE_TEXTURE2D_LOD(_Exemplar,sampler_Exemplar,float2(.5,.5),16).rg;
    float height=0;
    variance=0;
    swell=0;
    // Cheap slope-energy compensation remains for omitted bands. Texture and
    // stochastic synthesis work is compiled out beyond the variant's count.
    [unroll] for(int i=0;i<5;i++)
    {
        float4 wave=DwtWave(i);
        float weight=(i>=3) ? weights.x : ((i==2) ? weights.y : 1);
        float resolvedVariance=.125*saturate(footprint/max(wave.x,.01))*saturate(wave.z);
        variance+=lerp(.125*saturate(wave.z),resolvedVariance,weight);
    }
    [unroll] for(int band=0;band<DWT_PIXEL_WAVE_COUNT;band++)
    {
        float4 wave=DwtWave(band);
        float weight=(band>=3) ? weights.x : ((band==2) ? weights.y : 1);
        float2 field=DwtGaussian(ocean,footprint,mean,wave);
        if(band==0) swell=field;
        float2 bounded=DwtBound(field);
        float profile=SAMPLE_TEXTURE2D(_Profile,sampler_Profile,bounded*.5+.5).r;
        height+=profile*max(wave.x,.01)/TWO_PI*weight;
    }
    return height*_HeightScale;
}

#endif
