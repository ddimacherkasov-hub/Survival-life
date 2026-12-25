// Туман в рейде (Raid/RaidWeatherView): один прямоугольник на весь экран поверх мира. Густота — от расстояния до героя
// по земле, поэтому рядом с героем чисто, а дальше контуры тонут в молоке. Глубина сцены не нужна — дёшево для телефона.
Shader "SurvivalLife/RaidFog"
{
    Properties { [NoScaleOffset] _Noise ("Noise", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+600" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);
            half4 _RaidFogColor;   // a — самая большая густота
            float4 _RaidFogRange;  // x — чисто до, y — густо с, м; z — высота земли
            float4 _RaidFogHero;   // xy — герой (X, Z)

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 ground : TEXCOORD0;
            };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.positionCS = float4(position.xy * 2, UNITY_NEAR_CLIP_VALUE, 1);
                // Точка земли под этим местом экрана; камера ортографическая — между углами всё линейно
                float3 look = -UNITY_MATRIX_V[2].xyz;
                float3 world = _WorldSpaceCameraPos + UNITY_MATRIX_V[0].xyz * (position.x * 2 * unity_OrthoParams.x)
                    + UNITY_MATRIX_V[1].xyz * (position.y * 2 * unity_OrthoParams.y);
                o.ground = world.xz + look.xz * ((_RaidFogRange.z - world.y) / min(look.y, -0.05));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.ground * 0.045 + _Time.y * float2(0.011, 0.006)).r;
                half b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.ground * 0.11 - _Time.y * float2(0.014, 0.019)).r;
                half puff = a * 0.65 + b * 0.35 - 0.5;
                float away = distance(i.ground, _RaidFogHero.xy) + puff * 5;
                half thick = smoothstep(_RaidFogRange.x, _RaidFogRange.y, away);
                return half4(_RaidFogColor.rgb * (1 + puff * 0.22), _RaidFogColor.a * thick);
            }
            ENDHLSL
        }
    }
}
