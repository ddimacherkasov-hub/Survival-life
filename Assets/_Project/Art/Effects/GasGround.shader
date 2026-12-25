// Газ у земли (аммиак на Мясокомбинате): клубится и стелется, край опасного круга светлее и ровно по радиусу урона.
// Один прозрачный диск HazardZone, две выборки маленькой текстуры — годится для слабых телефонов. Клубы выше — частицы AmmoniaTank.
Shader "SurvivalLife/GasGround"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R waves, G ripples, B blotches)", 2D) = "gray" {}
        _BaseColor ("Colour of the zone", Color) = (0.80, 0.85, 0.45, 1)
        _Mist ("Thickness", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+6" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Mist;
            CBUFFER_END
            #include "../Models/Props/JunkGround/GroundLight.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 disc : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = input.normalOS.y > 0.5 ? TransformWorldToHClip(o.positionWS) : float4(0, 0, 0, 0); // только верх диска
                float size = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                o.disc = float3(input.positionOS.xz * 2, size * 0.5);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float inside = (1 - length(i.disc.xy)) * i.disc.z; // метры от края внутрь
                clip(inside);
                half3 slow = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 6.1 + float2(0.030, 0.021) * _Time.y).rgb;
                half3 fast = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p.yx / 3.7 - float2(0.052, 0.034) * _Time.y).rgb;
                half swirl = slow.r * 0.6 + fast.b * 0.4;
                half wisps = smoothstep(0.40, 0.66, swirl);
                half rim = 1 - smoothstep(0.12, 0.45 + 0.9 * swirl, inside);
                half alpha = smoothstep(0.0, 0.07, inside) * max(rim * (0.42 + 0.40 * wisps), (0.35 + 0.65 * wisps) * _Mist);
                half3 c = _BaseColor.rgb * lerp(0.42, 0.95, saturate(rim + wisps * 0.45)) * half3(0.92, 1.0, 0.55);
                half3 lit = GroundLight(c, i.positionWS, i.positionCS, i.fog);
                return half4(max(lit, c * 0.45), alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
