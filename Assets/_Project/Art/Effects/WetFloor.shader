// Мокрый пол у щитков в зале Седьмого: тёмная вода с бликом, по ней ползут жилки тока. _Live: 0 — щиток пуст, 0.3 — заряжен,
// мигает около 0.6 — босс стоит в воде, 1 — ток пошёл. Один прозрачный диск, три выборки маленькой текстуры.
Shader "SurvivalLife/WetFloor"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R waves, G ripples, B blotches)", 2D) = "gray" {}
        _Live ("Current", Range(0, 1)) = 0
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
                half _Live;
            CBUFFER_END
            #include "../Models/Props/JunkGround/GroundLight.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 disc : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = input.normalOS.y > 0.5 ? TransformWorldToHClip(o.positionWS) : float4(0, 0, 0, 0);
                float size = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                o.disc = float3(input.positionOS.xz * 2, size * 0.5);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                half3 big = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 9.0).rgb;
                float inside = (1 - length(i.disc.xy)) * i.disc.z - big.b * 1.1 + 0.25; // берег неровный, но не дальше круга
                clip(min(inside, 1 - length(i.disc.xy)));
                half shore = smoothstep(0.0, 0.16, inside);
                half2 wave = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 3.4 + float2(0.018, 0.011) * _Time.y).rg;
                half3 water = lerp(half3(0.040, 0.055, 0.064), half3(0.075, 0.105, 0.118), smoothstep(0.30, 0.75, wave.r));
                half gleam = smoothstep(0.62, 0.86, wave.g * 0.6 + big.r * 0.4);
                half3 c = GroundLight(water + gleam * half3(0.22, 0.27, 0.29), i.positionWS, i.positionCS, i.fog);
                // Жилки: тонкие изолинии двух бегущих шумов
                half a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 5.2 + float2(0.05, -0.03) * _Time.y).r, b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 3.1 - float2(0.04, 0.06) * _Time.y).b;
                half line1 = 1 - saturate(abs(a + b - 1.0) / lerp(0.012, 0.055, _Live));
                half beat = 0.6 + 0.4 * sin(_Time.y * 23 + a * 30);
                half3 spark = lerp(half3(0.10, 0.45, 1.0), half3(0.75, 0.95, 1.0), line1 * _Live);
                c += spark * line1 * beat * _Live * 1.5;
                half rim = saturate(1 - abs(inside - 0.10) / 0.09);
                c += half3(0.10, 0.45, 0.95) * (rim * 0.9 + 0.10) * _Live;
                return half4(c, shore * saturate(0.72 + gleam * 0.2 + line1 * _Live));
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
