Shader "GreatVoyage/DynamicWaveTrainsTessellated"
{
    Properties
    {
        [NoScaleOffset] _Exemplar("DWT complex Gaussian exemplar",2D)="black"{}
        [NoScaleOffset] _Profile("DWT trochoidal profile (linear signed EXR)",2D)="black"{}
        _Wave0("Swell: wavelength m / angle deg / profile",Vector)=(18,20,.38,0)
        _Wave1("Wave 2: wavelength m / angle deg / profile",Vector)=(9,38,.30,0)
        _Wave2("Wave 3: wavelength m / angle deg / profile",Vector)=(4.2,5,.24,0)
        _Wave3("Wave 4: wavelength m / angle deg / profile",Vector)=(1.8,55,.18,0)
        _Wave4("Ripples: wavelength m / angle deg / profile",Vector)=(.65,-15,.12,0)
        [NoScaleOffset] _WaveDetailNormal("Wave Detail Normal (linear RGB)",2D)="bump"{}
        _WaveDetailStrength("Wave Detail Strength",Range(0,1))=.18
        _WaveDetailSize("Wave Detail Repeat (metres)",Float)=3
        _WaveDetailSpeed("Wave Detail Drift",Float)=.08
        _WaveDetailFade("Wave Detail Fade Distance",Float)=45
        _WaveHeightScale("Wave Height Scale",Float)=1
        [HideInInspector] _ProfilePeak("Profile absolute bound",Float)=1
        [HideInInspector] _WakePeak("Wake absolute bound",Float)=1
        [HideInInspector] _HeightScale("Legacy synthesis gain",Float)=1
        _Speed("Time scale",Range(0,2))=1
        _MeshSpacing("Mesh footprint (metres)",Float)=.5
        _FootprintScale("Pixel footprint filter",Range(1,2))=1.2
        _WaterColor("Water body (linear lighting)",Color)=(.10,.32,.38,1)
        _Roughness("Base perceptual roughness",Range(.03,.6))=.23
        _ReflectionStrength("Environment reflection",Range(0,2))=1
        _OceanOrigin("Logical ocean offset XZ",Vector)=(0,0,0,0)
        [HideInInspector] _OceanTime("Runtime ocean time",Float)=0
        [NoScaleOffset] _FoamMap("Foam texture",2D)="white"{}
        [NoScaleOffset] _WakeImpulse("Deep water impulse response",2D)="black"{}
        _WakeWaveStrength("Dispersive wake strength",Range(0,8))=5.4
        _WakeSeaStateResponse("Wake response to higher seas",Range(0,2))=1
        [NoScaleOffset] _SprayExemplar("Periodic spray exemplar",3D)=""{}
        _FoamSlopeAmount("Foam Crest Density",Range(0,1))=.3
        _FoamCrestWidth("Foam Crest Spread",Range(.05,1))=.45
        _FoamStrength("Foam coverage",Range(0,1))=.85
        _SprayStrength("Spray coverage",Range(0,1))=.75
        _BreakingGain("Breaking energy response",Range(0,32))=15
        [Enum(Shaded,0,Height,1,Normals,2,Foam,3,Spray,4,Spray Mask,5,Spray Texture,6)] _DebugView("View",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "DwtSynthesis.hlsl"
        #include "DwtTessellation.hlsl"
        ENDHLSL
        Pass
        {
            Name "DWT Forward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 4.6
            #pragma require tessellation tesshw
            #pragma vertex DwtControlVertex
            #pragma hull DwtHull
            #pragma domain DwtDomain
            #pragma fragment DwtFragment
            #pragma multi_compile_local _ _DWT_FLAT_TEST
            #pragma multi_compile_local_fragment _ _DWT_PIXEL_MEDIUM _DWT_PIXEL_FAR
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Diagnostic material: retain identical geometry/Depth passes.
            #if defined(_DWT_FLAT_TEST)
            half4 DwtFragment(DwtVaryings input) : SV_Target { return half4(_WaterColor.rgb,1); }
            #else
            #include "DwtShading.hlsl"
            #endif
            ENDHLSL
        }
        Pass
        {
            Name "DWT Depth"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma target 4.6
            #pragma require tessellation tesshw
            #pragma vertex DwtControlVertex
            #pragma hull DwtHull
            #pragma domain DwtDomain
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            half DepthFragment(DwtVaryings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }
    }
    FallBack Off
}
