// Нефть и масло: чёрная гладь с медленно плывущим отражением неба, по краю тонкая радужная плёнка.
// _Shape: 0 — плитка пруда или масло в лотке (берег — по uv: метры от центра пруда), 1 — круглая лужа с рваным краем,
// 2 — диск в пруду: видно, только пока горит. Диски HazardZone приносят цвет в _BaseColor: яркий — вместо масла тлеющая земля или кислота.
// Диски дрожат вместе с зоной, поэтому у луж известного радиуса (_Radius) край считается в метрах и стоит на месте.
// Три выборки маленькой текстуры — годится для слабых телефонов.
Shader "SurvivalLife/OilSurface"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R waves, G ripples, B blotches)", 2D) = "gray" {}
        _BaseColor ("Colour of the zone", Color) = (0.10, 0.09, 0.07, 1)
        _Deep ("Oil", Color) = (0.022, 0.019, 0.017, 1)
        _Sky ("Reflected sky", Color) = (0.40, 0.45, 0.52, 1)
        _Shape ("0 tile, 1 round pool, 2 only while burning", Float) = 1
        _Radius ("Radius, m (0 = take from the disc)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+3" }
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Deep, _Sky;
                half _Shape, _Radius;
            CBUFFER_END
            #include "../JunkGround/GroundLight.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 disc : TEXCOORD1; float2 metres : TEXCOORD2; half fog : TEXCOORD3; };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.disc = input.positionOS.xz * 2;
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                o.metres = _Shape < 0.5 ? input.uv : o.positionWS.xz - centre.xz;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                half3 slow = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 11 + float2(0.006, 0.004) * _Time.y).rgb;
                half3 fast = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p.yx / 5.3 - float2(0.011, 0.007) * _Time.y).rgb;
                half3 still = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 9.7 + float2(0.37, 0.11)).rgb;
                half hot = smoothstep(0.30, 0.60, max(_BaseColor.r, _BaseColor.g)); // огонь или кислота
                half core = step(0.6, _BaseColor.r) * step(0.6, _BaseColor.g);      // их внутренний диск
                half spare = step(0.15, _BaseColor.r) * step(_BaseColor.r, 0.30);   // внутренний диск масла не нужен
                half rag = still.b - 0.5;
                float disc = length(i.disc);

                half rim;
                if (_Shape < 0.5)
                    rim = min(8.0 - abs(i.metres.x), 6.0 - abs(i.metres.y)) * 0.5 + rag * 1.2;
                else
                    rim = 0.76 - (_Radius > 0 && core < 0.5 ? length(i.metres) / _Radius : disc) + rag * 0.34 + (fast.b - 0.5) * 0.05;
                half alpha = smoothstep(0.0, 0.045, rim);
                if (core > 0.5)
                    alpha = smoothstep(0.0, 0.55, 0.95 - disc + rag * 0.5) * 0.8;
                if (_Shape > 1.5)
                    alpha *= hot;
                alpha *= 1 - spare;

                half wave = slow.r * 0.6 + fast.r * 0.4 + (still.g - 0.45) * 0.10;
                half3 c = _Deep.rgb * (0.7 + 1.1 * still.g);
                c = lerp(c, _Sky.rgb * 0.34, smoothstep(0.62, 0.84, wave) * 0.66); // отражение неба
                half glint = wave + (fast.g - 0.45) * 0.20;
                c += _Sky.rgb * smoothstep(0.70, 0.79, glint) * (1 - smoothstep(0.80, 0.92, glint)) * smoothstep(0.30, 0.62, slow.g) * 0.26;
                half3 film = 0.5 + 0.5 * cos(6.2832 * (slow.r * 1.5 + fast.g * 0.5 + rim * 2.4 + half3(0, 0.33, 0.67)));
                film = lerp(dot(film, 0.3333), film, 0.42);
                c = lerp(c, film * 0.26, saturate(1 - abs(rim - 0.09) / 0.065) * 0.45 + smoothstep(0.60, 0.74, slow.g) * 0.22);

                half vein = fast.r * 0.55 + still.g * 0.45; // раскалённые прожилки в корке
                half glow = saturate(saturate(1 - abs(vein - 0.53) / 0.055) * 0.95 + smoothstep(0.56, 0.74, vein) * 0.45);
                half3 crust = _BaseColor.r > _BaseColor.g ? half3(0.10, 0.045, 0.03) : half3(0.05, 0.10, 0.03);
                half3 ember = lerp(crust, _BaseColor.rgb, glow);
                c = lerp(c, ember, hot);
                half3 lit = GroundLight(c, i.positionWS, i.positionCS, i.fog);
                return half4(lerp(lit, max(lit, ember), hot), alpha * lerp(0.97, 0.80, hot));
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
