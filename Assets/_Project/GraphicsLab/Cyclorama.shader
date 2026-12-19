Shader "SurvivalLife/Lab/Cyclorama"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
            };
            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.clipPos = TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = (i.clipPos.xy - _ScaledScreenParams.xy * .5) / _ScaledScreenParams.y;
                half glow = exp2(-dot(p,p)*4.5);
                half3 studio = lerp(half3(.009,.011,.015), half3(.063,.077,.094), glow);
                float2 ground = i.world.xz * float2(1.1,1.7);
                half contact = exp2(-dot(ground,ground)*1.9);
                half shade = GetMainLight(TransformWorldToShadowCoord(i.world)).shadowAttenuation;
                return half4(studio * (1 - .48 * contact) * lerp(.59,1,shade),1);
            }
            ENDHLSL
        }
    }
}
