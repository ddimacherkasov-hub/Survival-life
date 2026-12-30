// Карта высот для дождя (Raid/RainTop): вид сверху, в каждой точке — высота самой верхней поверхности. Рисуется редко, на экран не попадает.
Shader "SurvivalLife/RainTop"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            BlendOp Max
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _RainTopArea; // xy — угол (X, Z), z — 1 / сторона

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float high : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                float2 at = (world.xz - _RainTopArea.xy) * _RainTopArea.z * 2 - 1;
                #if UNITY_UV_STARTS_AT_TOP
                at.y = -at.y;
                #endif
                o.positionCS = float4(at, 0.5, 1);
                o.high = world.y;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                return float4(i.high, 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
