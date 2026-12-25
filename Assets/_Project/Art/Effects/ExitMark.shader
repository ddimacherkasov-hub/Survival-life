// Метка выхода на земле: потёртая краска, край — ровно по радиусу зоны, стрелки к середине, заливка по кругу, пока герой ждёт.
Shader "SurvivalLife/ExitMark"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R waves, G ripples, B blotches)", 2D) = "gray" {}
        _BaseColor ("Paint", Color) = (0.36, 0.88, 0.45, 1)
        _Progress ("Waiting 0..1", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+4" }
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
                half _Progress;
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
                float r = length(i.disc.xy), big = i.disc.z;
                float inside = (1 - r) * big; // метры от края внутрь
                clip(inside);
                float aa = max(fwidth(inside), 0.002) * 1.2;
                half3 rough = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.positionWS.xz / 3.1).rgb;
                half worn = smoothstep(0.34, 0.52, rough.g * 0.55 + rough.b * 0.45); // стёртая краска
                float turn = atan2(i.disc.y, i.disc.x) / 6.2831853 + 0.5;

                float band = min(inside - 0.05, 0.36 - inside);               // широкая полоса у края
                float dash = min(inside - 0.50, 0.60 - inside);               // пунктир внутри
                dash = min(dash, (0.30 - abs(frac(turn * 20) - 0.5)) * 0.9);
                // Четыре стрелки к середине
                float quarter = frac(turn * 4) - 0.5;
                float2 at = r * big * float2(sin(quarter * 1.5707963), cos(quarter * 1.5707963));
                float slide = frac(_Time.y * 0.45);
                float tip = abs(at.y - abs(at.x) * 0.85 - (big * 0.56 - slide * 0.35));
                float arrow = min(0.12 - tip * 0.76, 0.42 - abs(at.x));

                half paint = max(smoothstep(0, aa, band), smoothstep(0, aa, dash) * 0.85) * lerp(0.38, 0.94, worn);
                half moving = smoothstep(0, aa, arrow) * sin(slide * 3.1415927) * 0.9;
                paint = max(paint, moving);
                half ink = max(smoothstep(-0.05 - aa, -0.05, band), smoothstep(-0.035 - aa, -0.035, dash) * 0.8) * 0.5; // тёмная кромка
                half done = step(turn, _Progress) * step(0.001, _Progress);
                half fill = lerp(0.10, 0.22, smoothstep(0.2, 1.0, r)) + done * 0.34;

                half3 lit = GroundLight(_BaseColor.rgb, i.positionWS, i.positionCS, i.fog);
                lit = max(lit, _BaseColor.rgb * 0.60); // и ночью видно
                half cover = max(paint, max(ink, fill));
                half3 c = lerp(lit * lerp(0.12, 1, saturate(fill * 6 - ink * 8)), lit * (1 + done * 0.35), paint);
                return half4(c, cover);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
