// Кислота в воздухе из частиц: _Kind 0 — капли и сгустки (мокрый шарик с неровным краем и бликом), 1 — столб гейзера (низ на земле, верх рвётся на пряди).
// Потоки те же, что у FlameTongue: Position, Color, UV, StableRandom.x. Прозрачность частицы — не растворение, а «сила»: чем меньше, тем сильнее съедена.
Shader "SurvivalLife/AcidLiquid"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R turbulence, G strands, B lumps, A grain)", 2D) = "gray" {}
        _Kind ("0 drop, 1 jet", Float) = 0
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
                half _Kind;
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
                float r = input.uv.z, t = _Time.y + r * 37.0;
                float2 at = float2(r * 7.3, r * 3.1);
                if (_Kind < 0.5)
                    o.noise = float4(input.uv.xy * 0.30 + at + frac(t * 0.3), input.uv.xy * 0.55 + at.yx);
                else
                    o.noise = float4(input.uv.xy * float2(0.55, 0.42) + at - float2(0, frac(t * 0.95)), input.uv.xy * float2(1.10, 0.70) + at.yx - float2(0, frac(t * 1.6)));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.noise.xy), b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.noise.zw);
                half u = i.uv.x * 2 - 1, v = i.uv.y, worn = 1 - i.color.a;
                const half3 dark = half3(0.075, 0.170, 0.012), body = half3(0.300, 0.560, 0.030), light = half3(0.640, 0.860, 0.130), spark = half3(0.960, 1.000, 0.720);
                half f, bump, shine;
                if (_Kind < 0.5)
                {
                    half w = v * 2 - 1, d = length(half2(u, w));
                    f = 0.86 - d + (a.r - 0.5) * 0.44 - worn * 0.75;
                    bump = saturate(f * 1.7);
                    shine = smoothstep(0.30, 0.12, length(half2(u + 0.26, w - 0.30) * half2(1, 1.25))) * step(0.12, f);
                    bump = saturate(bump * 0.8 + (w * 0.22 - u * 0.10));
                }
                else
                {
                    half strands = a.g * 0.55 + b.g * 0.45, sway = (a.r - 0.5) * 0.45 * v;
                    half width = lerp(0.50, 0.92, smoothstep(0.35, 1.0, v)) - 0.16 * smoothstep(0.10, 0.45, v) * smoothstep(0.75, 0.45, v);
                    f = (width - abs(u + sway)) * 1.05 + (strands - 0.62) * (0.35 + 1.55 * v * v) - worn * 1.0 - smoothstep(0.86, 1.0, v) * 0.7 - smoothstep(0.86, 1.0, abs(u)) * 0.6;
                    bump = saturate(f * 1.25 + (strands - 0.5) * 0.95 - u * 0.12);
                    shine = smoothstep(0.74, 0.90, strands) * smoothstep(0.10, 0.30, f);
                    f *= smoothstep(-0.02, 0.05, v);
                }
                half alpha = smoothstep(0.0, 0.09, f);
                half3 c = lerp(dark, body, smoothstep(0.05, 0.38, bump));
                c = lerp(c, light, smoothstep(0.42, 0.95, bump) * 0.85);
                c = lerp(c, spark, shine * 0.85);
                c *= i.color.rgb;
                half4 o = half4(c * alpha, alpha * 0.97);
                o.rgb = MixFogColor(o.rgb, unity_FogColor.rgb * o.a, i.fog);
                return o;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
