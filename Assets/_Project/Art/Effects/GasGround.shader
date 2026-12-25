// Газ у земли (аммиак на Мясокомбинате): клубится и стелется, край опасного круга светлее и ровно по радиусу урона.
// Один прозрачный диск HazardZone, три выборки маленькой текстуры — годится для слабых телефонов. Клубы выше — частицы AmmoniaTank.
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
                half3 slow = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 7.3 + float2(0.024, 0.017) * _Time.y).rgb;
                float2 at = p / 4.1 + (slow.rb - 0.5) * 0.55 - float2(0.031, 0.022) * _Time.y; // клубы закручены крупной волной
                half puff = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, at).b;
                half behind = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, at + float2(0.045, 0.045)).b;  // тот же клуб чуть дальше от солнца: разница даёт объём
                half thick = puff * 0.65 + slow.b * 0.35;
                half billow = smoothstep(0.32, 0.68, thick);

                half ragged = smoothstep(0.0, 0.55, inside - (0.62 - thick) * 1.5);            // край рваный, языками
                half line1 = saturate(1 - abs(inside - 0.07) / 0.05) * smoothstep(0.40, 0.56, slow.r * 0.5 + puff * 0.5); // граница опасного круга: тонкая, местами рвётся
                half alpha = max(ragged * (0.16 + 0.62 * billow) * (_Mist * 1.6), line1 * 0.50);

                half light = saturate(0.45 + (puff - behind) * 3.2 + billow * 0.25);
                half3 c = lerp(_BaseColor.rgb * half3(0.42, 0.50, 0.26), _BaseColor.rgb * half3(0.96, 0.97, 1.05), light);
                half3 lit = GroundLight(c, i.positionWS, i.positionCS, i.fog);
                return half4(max(lit, c * 0.45), saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
