Shader "GreatVoyage/FurnitureOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Mask", 2D) = "white" {}
        _WriteMask ("Write mask", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Pixel;
            float _WriteMask;
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Output vert(appdata_base input)
            {
                Output o;
                o.position = UnityObjectToClipPos(input.vertex);
                o.uv = input.texcoord.xy;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                if (_WriteMask > .5)
                    return half4(1,1,1,1);
                float2 uv = i.uv;
                float2 p = _Pixel.xy;
                half outer = 0;
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    [unroll] for (int y = -1; y <= 1; y++)
                    {
                        outer = max(outer, tex2D(_MainTex, uv + p * float2(x,y)).r);
                    }
                }
                return half4(.12,1,.88, saturate(outer - tex2D(_MainTex, uv).r));
            }
            ENDCG
        }
    }
}
