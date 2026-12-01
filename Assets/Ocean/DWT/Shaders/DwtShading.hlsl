#ifndef GREAT_VOYAGE_DWT_SHADING
#define GREAT_VOYAGE_DWT_SHADING
#include "DwtPixelLod.hlsl"
            float SampleFoamTile(float2 uv, float2 dx, float2 dy, float2 tile, float time)
            {
                float2 seed=DwtHash(tile);
                float2 drift=(seed-.5)*.065*time;
                float2 churn=sin(TWO_PI*seed+time*float2(1.7,2.3))*.15;
                float sampleValue=SAMPLE_TEXTURE2D_GRAD(_FoamMap,sampler_FoamMap,
                    uv+seed+drift+churn,dx,dy).r;
                // The same tile keeps its phase on both sides of every triangle edge.
                float pulse=sin(time*(2.2+seed.y)+TWO_PI*DwtHash(tile+17).x);
                return smoothstep(.09,.56,sampleValue+.13*pulse);
            }

            float SampleFoamPattern(float2 ocean, float2 oceanDx, float2 oceanDy, float time)
            {
                float2 a,b,c;
                float3 weights;
                DwtTriangle(ocean*.22,a,b,c,weights);
                weights /= dot(weights,float3(1,1,1));
                float2 uv=ocean*.27;
                float2 dx=oceanDx*.27, dy=oceanDy*.27;
                float3 samples=float3(SampleFoamTile(uv,dx,dy,a,time),
                    SampleFoamTile(uv,dx,dy,b,time),SampleFoamTile(uv,dx,dy,c,time));
                return dot(samples,weights);
            }

            float SampleSprayVolume(float2 p, float time, float footprint)
            {
                // Fixed metres per tile and texture repeat. No wave-frequency transform.
                float2 a,b,c;
                float3 weights;
                DwtTriangle(p*.5,a,b,c,weights);
                weights/=dot(weights,float3(1,1,1));
                float3 uv=float3(p*.56,time*1.65);
                float lod=max(0,log2(max(footprint*.56*256,1e-5)));
                float3 offsetA=float3(DwtHash(a),DwtHash(a+29).x);
                float3 offsetB=float3(DwtHash(b),DwtHash(b+29).x);
                float3 offsetC=float3(DwtHash(c),DwtHash(c+29).x);
                float3 values=float3(
                    SAMPLE_TEXTURE3D_LOD(_SprayExemplar,sampler_SprayExemplar,uv+offsetA,lod).r,
                    SAMPLE_TEXTURE3D_LOD(_SprayExemplar,sampler_SprayExemplar,uv+offsetB,lod).r,
                    SAMPLE_TEXTURE3D_LOD(_SprayExemplar,sampler_SprayExemplar,uv+offsetC,lod).r);
                return dot(values,weights);
            }

            float SampleSprayBubbles(float2 ocean, float time, float footprint)
            {
                float2 p=DwtRotate(ocean,radians(_Wave0.y));
                p.x-=sqrt(9.8*max(_Wave0.x,.01)/TWO_PI)*DwtTime();
                // Independent cross-flow and life-cycle phase keep the spray
                // changing even when tracked together with the advancing crest.
                p.y-=.22*time;
                return SampleSprayVolume(p,time*1.35,footprint);
            }

            float2 WakeWhitewater(float2 ocean, float2 dx, float2 dy, float3 trailFlow,
                float wakeHeight, float2 wakeSlope, float2 lodWeights)
            {
                float time=_OceanTime;
                float foamMask=saturate(trailFlow.z*_FoamStrength*sqrt(WakeSeaStateGain()))*lodWeights.y;
                float sprayMask=smoothstep(.012,.10,wakeHeight)
                    *smoothstep(.015,.14,length(wakeSlope))*_SprayStrength*lodWeights.x;
                float2 coverage=0;
                [branch] if (foamMask>0)
                {
                    float2 flow=trailFlow.xy;
                    float2 along=flow*rsqrt(max(dot(flow,flow),1e-6));
                    float2 patternPosition=ocean+flow+along*(.23*sin(2.1*time));
                    float pattern=SampleFoamPattern(patternPosition,dx,dy,time*1.4);
                    coverage.x=saturate(foamMask*pattern*1.65);
                }
#if DWT_PIXEL_WAVE_COUNT == 5
                [branch] if (sprayMask>0)
                {
                    // Gravity-wave propagation provides the crest mask. A short,
                    // bounded drift breaks up bubbles independently of its shape.
                    float2 p=ocean+trailFlow.xy*.65+float2(.11,-.17)*time;
                    float bubbles=SampleSprayVolume(p,time*1.18,max(length(dx),length(dy)));
                    coverage.y=sprayMask*smoothstep(.02,.42,bubbles)*.78;
                }
#endif
                return coverage;
            }

            float DwtBreakingEnergy(float2 field)
            {
                float radius=length(field);
                float decay=exp(-2*radius);
                return saturate((radius-(1-decay)/(1+decay))*_BreakingGain);
            }

            float2 DwtWhitewater(float2 ocean, float2 swell, float2 dx, float2 dy, float vesselFoam, float2 lodWeights, float surfaceHeight)
            {
                float energy=DwtBreakingEnergy(swell);
                float phase=atan2(swell.x,swell.y+1e-8);
                // The source profile peaks at phase pi/2. Phase decreases as time advances.
                float age=frac(.25-phase/TWO_PI+.5)-.5;
                float time=_OceanTime;
                float edge=clamp(fwidth(age),.006,.05);
                // Density peaks exactly at the crest and falls on both sides.
                // Do not use slope as density: the crest itself has zero slope.
                float crestWidth=max(edge,min(.49,_FoamCrestWidth*.5));
                float crestMask=1-smoothstep(0,crestWidth,abs(age));
                float foam=energy*crestMask;
                float sprayWidth=.18*energy;
                // Round both ends over a fraction of the band, not only one pixel.
                float feather=max(edge,.40*sprayWidth);
                float spray=smoothstep(-sprayWidth-feather,-sprayWidth+feather,age)
                    *(1-smoothstep(-feather,feather,age))*smoothstep(0,.22,energy);
                float surfaceBreaking=crestMask*smoothstep(0,.35,surfaceHeight)*_FoamSlopeAmount;
                foam=max(foam,surfaceBreaking);
                foam*=_FoamStrength;
                foam*=lodWeights.y;
                vesselFoam*=lodWeights.y;
                spray*=_SprayStrength*lodWeights.x;
                float foamCoverage=0, sprayCoverage=0;
                float pattern=0;
                [branch] if (max(max(foam,vesselFoam),spray)>0)
                {
                    // Resident foam follows the wave more slowly than spray.
                    float2 direction=DwtRotate(float2(1,0),-radians(_Wave0.y));
                    float phaseSpeed=sqrt(9.8*max(_Wave0.x,.01)/TWO_PI);
                    float2 foamPosition=ocean-direction*(.27*phaseSpeed*time);
                    pattern=SampleFoamPattern(foamPosition,dx,dy,time);
                    foamCoverage=max(foam,vesselFoam)*pattern;
                    foamCoverage=saturate(foamCoverage*1.65);
                }
#if DWT_PIXEL_WAVE_COUNT == 5
                [branch] if (spray>0)
                {
                    // Rotation preserves length. Derivatives are evaluated by the caller
                    // before this divergent branch and are valid at the mask boundary.
                    float footprint=max(length(dx),length(dy));
                    float bubbles=SampleSprayBubbles(ocean,time,footprint);
                    float softClumps=smoothstep(.035,.29,bubbles);
                    float breakup=lerp(.25,1,smoothstep(.12,.58,pattern));
                    sprayCoverage=spray*lerp(bubbles,softClumps,.35)*breakup*.72;
                }
                if (_DebugView>4.5 && _DebugView<5.5) sprayCoverage=spray;
                if (_DebugView>5.5 && _DebugView<6.5) sprayCoverage=SampleSprayBubbles(ocean,time,max(length(dx),length(dy)));
#endif
                return saturate(float2(foamCoverage,sprayCoverage));
            }

            half4 DwtFragment(DwtVaryings input) : SV_Target
            {
                float2 dx=ddx(input.ocean), dy=ddy(input.ocean);
                float2 lodWeights=DwtPixelWeights(input);
                float variance;
                float2 swell;
                float height;
                float wakeHeight=0;
                float3 trailFlow=0;
                float2 interaction=0;
                if(DwtMapContains(input.ocean))
                {
                    float4 baseData=DwtReadBase(input.ocean);
                    float4 localData=DwtReadInteraction(input.ocean,0);
                    float4 flowData=DwtReadInteraction(input.ocean,1);
                    height=baseData.x+localData.x;
                    variance=baseData.y; swell=baseData.zw;
                    wakeHeight=localData.y; interaction=float2(localData.x,localData.z);
                    trailFlow=float3(flowData.xy,localData.w);
                }
                else
                {
                    height=DwtPixelHeight(input.ocean,dx*_FootprintScale,dy*_FootprintScale,lodWeights,variance,swell);
#if DWT_PIXEL_WAVE_COUNT > 2
                    interaction=InteractionWaves(input.ocean,wakeHeight,trailFlow);
                    interaction.x*=lodWeights.y; wakeHeight*=lodWeights.y;
#endif
                    height=DwtScaleHeight(height+interaction.x);
                }                // Screen derivatives -> ocean coordinates (Eq. 22).
                float det=dx.x*dy.y-dx.y*dy.x;
                float invDet=abs(det)>1e-10 ? rcp(det) : 0;
                float3 N=normalize(input.surfaceNormal);
                float detailFade=1-smoothstep(_WaveDetailFade*.5,max(.01,_WaveDetailFade),distance(input.positionWS,_DwtLodCamera.xyz));
                if(_WaveDetailStrength>0 && detailFade>0)
                {
                    float size=max(.05,_WaveDetailSize);
                    float2 uv=input.ocean/size;
                    float time=_OceanTime*_WaveDetailSpeed;
                    const float c=.6, s=.8;
                    float2 rotated=float2(c*uv.x-s*uv.y,s*uv.x+c*uv.y)*1.37;
                    float4 sampleA=SAMPLE_TEXTURE2D_GRAD(_WaveDetailNormal,sampler_WaveDetailNormal,uv+float2(time,.31*time),dx/size,dy/size);
                    float3 a=sampleA.xyz*2-1;
                    float2 rdx=float2(c*dx.x-s*dx.y,s*dx.x+c*dx.y)*1.37/size;
                    float2 rdy=float2(c*dy.x-s*dy.y,s*dy.x+c*dy.y)*1.37/size;
                    float4 sampleB=SAMPLE_TEXTURE2D_GRAD(_WaveDetailNormal,sampler_WaveDetailNormal,rotated+float2(-.43*time,.67*time),rdx,rdy);
                    float3 b=sampleB.xyz*2-1;
                    // Rotate the sampled perturbation back into world XZ.
                    float2 perturbation=lerp(a.xy,float2(c*b.x+s*b.y,-s*b.x+c*b.y),.25+.5*saturate((sampleA.a+sampleB.a)*.5))*_WaveDetailStrength*detailFade;
                    float3 tangent=normalize(float3(1,0,0)-N*N.x);
                    float3 bitangent=normalize(cross(tangent,N));
                    N=normalize(N+tangent*perturbation.x+bitangent*perturbation.y);
                }                if(_DebugView>1.5 && _DebugView<2.5) return half4(N*.5+.5,1);
                if(_DebugView>.5 && _DebugView<1.5) return half4((.5+height*.15).xxx,1);
                float wakeDx=ddx(wakeHeight), wakeDy=ddy(wakeHeight);
                float2 wakeSlope=float2(wakeDx*dy.y-wakeDy*dx.y,wakeDy*dx.x-wakeDx*dy.x)*invDet;
                if(_DebugView>7.5)
                {
#if DWT_PIXEL_WAVE_COUNT > 2
                    float2 trail=WakeWhitewater(input.ocean,dx,dy,trailFlow,wakeHeight,wakeSlope,lodWeights);
                    float coverage=_DebugView>8.5 ? trail.y : trail.x;
                    return half4(sqrt(coverage).xxx,1);
#else
                    return half4(0,0,0,1);
#endif
                }
                float2 whitewater=0;
#if DWT_PIXEL_WAVE_COUNT > 2
                whitewater=DwtWhitewater(input.ocean,swell,dx,dy,
                    _DebugView>2.5 ? 0 : interaction.y,lodWeights,height);
#endif
                if(_DebugView>3.5) return half4(sqrt(whitewater.yyy),1);
                if(_DebugView>2.5) return half4(whitewater.xxx,1);
#if DWT_PIXEL_WAVE_COUNT > 2
                whitewater=max(whitewater,WakeWhitewater(input.ocean,dx,dy,trailFlow,wakeHeight,wakeSlope,lodWeights));
#endif
                float3 V=GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun=GetMainLight();
                float3 L=sun.direction;
                float3 H=SafeNormalize(L+V);
                float nv=max(saturate(dot(N,V)),.001);
                float nl=saturate(dot(N,L));
                float nh=saturate(dot(N,H));
                float vh=saturate(dot(V,H));
                float rough=clamp(_Roughness+variance*_HeightScale*_HeightScale*_WaveHeightScale*_WaveHeightScale,.035,.8);
                // Expose the actual dispersive wave slopes in the reflection.
                rough=lerp(rough,min(rough,.28),smoothstep(.012,.10,length(wakeSlope)));
                float alpha=rough*rough;
                float a2=alpha*alpha;
                float denom=nh*nh*(a2-1)+1;
                float D=a2/max(PI*denom*denom,1e-7);
                float gv=nl*sqrt(nv*nv*(1-a2)+a2);
                float gl=nv*sqrt(nl*nl*(1-a2)+a2);
                float visibility=.5/max(gv+gl,1e-5);
                float fresnelSun=.02037+.97963*pow(1-vh,5);
                float fresnelView=.02037+.97963*pow(1-nv,5);
                half3 reflection=0;
                [branch] if (_ReflectionStrength>0)
                    reflection=GlossyEnvironmentReflection(reflect(-V,N),input.positionWS,rough,1);
                half3 ambient=max(SampleSH(float3(0,1,0)),half3(.08,.10,.12));
                half3 body=_WaterColor.rgb*(ambient+sun.color*nl*.25);
                half3 color=body*(1-fresnelView)+reflection*fresnelView*_ReflectionStrength;
                color+=sun.color*(D*visibility*fresnelSun*nl);
                half3 foamLight=half3(.88,.94,.96)*(ambient+sun.color*(.12+nl*.42));
                color=lerp(color,foamLight,whitewater.x);
                color=lerp(color,foamLight*1.12,whitewater.y);
                return half4(MixFog(color,input.fog),1);
            }
#endif
