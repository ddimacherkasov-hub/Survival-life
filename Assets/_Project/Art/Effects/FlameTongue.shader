// Живое пламя, клуб огня и дым из частиц: форму рисует не картинка, а бегущий шум, поэтому языки колышутся и рвутся сами.
// _Kind: 0 — язык пламени (низ на земле, рвётся кверху), 1 — клуб огня (струя огнемёта, выброс из топки, хвост угля), 2 — дым.
// Частица даёт цвет и случайное число (потоки Position, Color, UV, StableRandom.x). Прозрачность частицы — не растворение, а «сила»:
// чем она меньше, тем сильнее язык съеден по краям. Две выборки маленькой текстуры, без освещения — годится для слабых телефонов.
Shader "SurvivalLife/FlameTongue"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R turbulence, G strands, B lumps, A grain)", 2D) = "gray" {}
        _Kind ("0 tongue, 1 fireball, 2 smoke", Float) = 0
        _Speed ("Speed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Kind, _Speed;
            CBUFFER_END
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float3 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float4 noise : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                o.uv = input.uv.xy;
                float r = input.uv.z, t = _Time.y * _Speed + r * 37.0;
                float2 at = float2(r * 7.3, r * 3.1), uv = input.uv.xy;
                if (_Kind < 0.5)
                    o.noise = float4(uv * float2(0.42, 0.34) + at - float2(0, frac(t * 0.62)), uv * float2(0.95, 0.62) + at.yx - float2(0, frac(t * 1.15)));
                else if (_Kind < 1.5)
                    o.noise = float4(uv * 0.34 + at - float2(0, frac(t * 0.45)), uv * 0.60 + at.yx + float2(frac(t * 0.5), 0));
                else
                    o.noise = float4(uv * 0.34 + at - float2(0, frac(t * 0.10)), uv * 0.70 + at.yx + float2(frac(t * 0.07), 0));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half3 Heat(half h)
            {
                half3 c = lerp(half3(0.71, 0.015, 0.002), half3(1.0, 0.095, 0.003), smoothstep(0.02, 0.16, h));
                c = lerp(c, half3(1.0, 0.34, 0.007), smoothstep(0.20, 0.40, h));
                return lerp(c, half3(1.0, 0.85, 0.23), smoothstep(0.48, 0.74, h));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.noise.xy), b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.noise.zw);
                half u = i.uv.x - 0.5, v = i.uv.y, worn = 1 - i.color.a;
                half2 side = saturate((0.5 - abs(half2(u, v - 0.5))) * 6);
                half3 c; half alpha, halo = 0;
                if (_Kind < 0.5)
                {
                    half sway = ((a.r - 0.5) * 0.95 + (b.r - 0.5) * 0.45) * saturate(v * 1.3);
                    half n = a.g * 0.55 + b.g * 0.45;
                    half width = (0.62 + 0.30 * smoothstep(0, 0.22, v)) * pow(saturate(1 - v), 0.9) * 0.84;
                    half f = (width - abs(u * 2 + sway)) * 1.35 + (n - 0.60) * (0.30 + 1.15 * v) - worn * 0.8
                        - smoothstep(0.80, 1.0, v) * 0.5 - smoothstep(0.78, 1.0, abs(u) * 2) * 0.5;
                    c = Heat(f * 1.15 + (0.36 - v) * 0.46 - smoothstep(0.16, 0, v) * 0.22);
                    alpha = smoothstep(0, 0.13, f) * smoothstep(0, 0.20, v + n * 0.10 - 0.04) * lerp(1.0, 0.80, v);
                    halo = smoothstep(-0.34, 0.06, f) * 0.20 * saturate(v * 8);
                }
                else
                {
                    half d = length(half2(u, v - 0.5)) * 2;
                    if (_Kind < 1.5)
                    {
                        half n = a.r * 0.6 + b.g * 0.4;
                        half f = (0.80 - d) * 0.9 + (n - 0.5) * 0.85 - worn * 0.85 - smoothstep(0.80, 1.0, d) * 0.5;
                        c = Heat(f * 1.15 - worn * 0.18);
                        alpha = smoothstep(0, 0.24, f);
                        halo = smoothstep(-0.36, 0.06, f) * 0.22;
                    }
                    else
                    {
                        half n = a.r * 0.6 + b.a * 0.4;
                        half f = (0.92 - d) * 0.8 + (n - 0.5) * 0.8 - worn * 0.35;
                        alpha = smoothstep(0, 0.85, f) * smoothstep(1.0, 0.7, d) * i.color.a;
                        c = 0.72 + 0.75 * (n - 0.35) + (v - 0.5) * 0.35; // сверху светлее
                    }
                }
                c *= i.color.rgb;
                halo *= (1 - alpha) * side.x * side.y;
                half4 o = half4(c * alpha + half3(1.0, 0.11, 0.004) * i.color.rgb * halo, alpha);
                o.rgb = MixFogColor(o.rgb, unity_FogColor.rgb * o.a, i.fog);
                return o;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
