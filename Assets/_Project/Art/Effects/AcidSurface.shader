// Кислота: густая едкая жижа со струями, пеной, живыми пузырями, бликом солнца и отражением неба; вокруг — разъеденная земля и капли.
// _Shape: 0 — бассейн (uv — метры от середины, uv2 — половина размера; отрицательная ширина — круглый бассейн), 1 — лужа с рваным краем (диск HazardZone),
// 2 — готовое пятно любой формы (ToxicPuddle): uv — куда глубже, uv2.x — сколько метров до края.
// Радиус лужи берётся из размера диска, поэтому растекание и высыхание видны сами собой. Своё слабое свечение — чтобы кислоту было видно в тени.
// Пять выборок маленьких текстур, пузыри считаются без текстур — годится для слабых телефонов.
Shader "SurvivalLife/AcidSurface"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Acid (R swirls, G froth, B islands of froth, A ripples)", 2D) = "gray" {}
        [NoScaleOffset] _Shapes ("Puddles (R outline, GB its slope, A clouds)", 2D) = "gray" {}
        _BaseColor ("Colour of the zone (not used)", Color) = (0.45, 0.95, 0.15, 1)
        _Deep ("Deep", Color) = (0.055, 0.125, 0.020, 1)
        _Body ("Body", Color) = (0.215, 0.420, 0.030, 1)
        _Bright ("Bright streams", Color) = (0.480, 0.700, 0.070, 1)
        _Froth ("Froth", Color) = (0.800, 0.860, 0.420, 1)
        _Glow ("Own light", Range(0, 1)) = 0.34
        _Foam ("Amount of froth", Range(0, 1)) = 0.5
        _Shape ("0 basin, 1 puddle, 2 baked shape", Float) = 1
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
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Deep, _Body, _Bright, _Froth;
                half _Glow, _Foam, _Shape;
            CBUFFER_END
            #include "../Models/Props/JunkGround/GroundLight.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            TEXTURE2D(_Shapes); SAMPLER(sampler_Shapes);
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 place : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float size = length(TransformObjectToWorldDir(float3(1, 0, 0), false)) * 0.5;
                o.place = _Shape < 0.5 || _Shape > 1.5 ? float4(input.uv, input.uv2) : float4(o.positionWS.xz - centre.xz, size, 0);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Пузыри: в каждой клетке свой — растёт, лопается, по воде идёт кольцо. xy — наклон, z — насколько это пузырь, w — кольцо
            float4 Bubbles(float2 p, float size, float speed, float often)
            {
                float2 cell = floor(p / size), at = p / size - cell;
                float phase = frac(sin(dot(cell, float2(41.7, 289.3))) * 9157.3), clock = _Time.y * speed * (0.7 + 0.6 * phase) + phase * 7.0, t = frac(clock);
                float3 h = frac(sin(float3(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)), dot(cell, float2(419.2, 371.9))) + floor(clock) * 1.7) * 43758.5);
                float2 off = at - (0.32 + 0.36 * h.xy);
                float d = length(off), r = (0.10 + 0.17 * h.z) * smoothstep(0.0, 0.55, t) * step(h.z, often);
                float alive = step(t, 0.80), k = d / max(r, 0.001);
                float body = alive * smoothstep(1.0, 0.86, k) * step(0.01, r);
                float ring = (1 - alive) * step(h.z, often) * saturate(1 - abs(d - 0.30 * (t - 0.80) / 0.20 - 0.08) / 0.035) * (1 - t) * 5;
                return float4(off / max(r, 0.001) * body, body, ring);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float time = _Time.y;
                half4 outline = SAMPLE_TEXTURE2D(_Shapes, sampler_Shapes, p / 8.3 + float2(0.19, 0.63));
                half wide = _Shape < 0.5 ? 0.62 : 1; // в бассейне струи крупнее и спокойнее, чем в луже
                half4 a = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * wide / 10.7 + float2(0.0051, 0.0032) * time);
                half4 b = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p.yx * wide / 4.6 + (a.rb - 0.5) * 0.16 - float2(0.0090, 0.0061) * time);

                float rim, soakWidth = 0.42; float2 uphill;
                if (_Shape < 0.5)
                {
                    if (i.place.z < 0) { float r = max(length(i.place.xy), 0.001); rim = -i.place.z - r; uphill = -i.place.xy / r; }
                    else { float2 far = i.place.zw - abs(i.place.xy); rim = min(far.x, far.y); uphill = far.x < far.y ? float2(-sign(i.place.x), 0) : float2(0, -sign(i.place.y)); }
                    rim += 0.04 + (b.a - 0.5) * 0.10;
                }
                else if (_Shape > 1.5)
                {
                    rim = i.place.z + (outline.r - 0.5) * 0.70 + (a.a - 0.5) * 0.10;
                    uphill = i.place.xy + (outline.gb - 0.5) * 2.0;
                }
                else
                {
                    float size = max(i.place.z, 0.05), r = max(length(i.place.xy), 0.001); float2 inward = -i.place.xy / r;
                    float ragged = min(size, 3.2);
                    rim = size * 0.80 - r + (outline.r - 0.5) * ragged * 0.62 + (a.a - 0.5) * 0.10;
                    uphill = inward + (outline.gb - 0.5) * (30.0 / 8.3) * ragged * 0.62;
                    float2 cell = floor(p / 0.58), at = p / 0.58 - cell; // капли вокруг: по одной на клетку, не дальше края опасного круга
                    float3 h = frac(sin(float3(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)), dot(cell, float2(419.2, 371.9)))) * 43758.5);
                    at -= 0.3 + 0.4 * h.xy;
                    float drop = (0.06 + 0.16 * h.z * h.z - length(at)) * 0.58;
                    if (h.z > 0.30 && rim > -0.9 && drop > rim) { rim = drop; uphill = -at / max(length(at), 0.001) * 1.6; }
                    float cap = (size * 0.955 - r) * 2;
                    if (cap < rim) { rim = cap; uphill = inward; }
                    soakWidth = 0.32;
                }

                // Толща: тёмная глубина, светлые струи, у берега мельче и желтее
                half swirl = a.r * 0.55 + b.r * 0.45;
                half3 c = lerp(_Deep.rgb, _Body.rgb, smoothstep(0.22, 0.58, swirl));
                c = lerp(c, _Bright.rgb, smoothstep(0.56, 0.86, swirl) * 0.72);
                half thin = saturate(1 - rim / 0.55);
                c = lerp(c, _Bright.rgb * half3(1.05, 0.95, 0.9), thin * thin * 0.75);

                // Пузыри двух размеров
                float4 big = Bubbles(p + (a.rb - 0.5) * 0.4, 0.92, 0.32, 0.55), small = Bubbles(p.yx + 3.7, 0.37, 0.52, 0.62);
                half shore = smoothstep(0.02, 0.16, rim);
                big *= shore; small *= shore * (1 - big.z);

                // Пена: островами и каймой у берега
                half where = b.b * 0.55 + a.b * 0.45 + saturate(1 - rim / 0.42) * 0.26 + (_Foam - 0.5);
                half froth = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 1.55 + float2(0.004, 0.003) * time + (a.rg - 0.5) * 0.05).g;
                half foam = smoothstep(0.62, 0.86, where + (froth - 0.45) * 0.34) * shore;
                c = lerp(c, _Froth.rgb * (0.34 + 0.86 * froth), foam * 0.86);

                // Мокрая поверхность: рябь, выпуклый край, купола пузырей
                half2 tilt = (half2(a.a, b.a) - 0.5) * 0.26 - clamp(uphill, -1.5, 1.5) * saturate(1 - rim / 0.17) * 0.42 + big.xy * 0.75 + small.yx * 0.7;
                half3 n = normalize(half3(tilt.x, 1, tilt.y));
                half3 view = normalize(UNITY_MATRIX_V[2].xyz), back = reflect(-view, n);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                half open = smoothstep(0.35, 0.65, sun.shadowAttenuation);
                half fresnel = 0.06 + 0.94 * pow(1 - saturate(dot(n, view)), 4);
                float2 above = p + back.xz / max(back.y, 0.3) * 2.0;
                half cloud = smoothstep(0.46, 0.68, SAMPLE_TEXTURE2D(_Shapes, sampler_Shapes, above / 19 + float2(0.003, 0.0017) * time).a);
                half bubble = saturate(big.z + small.z);
                half edge = saturate(dot(big.xy, big.xy) + dot(small.xy, small.xy));
                c = lerp(c, lerp(_Body.rgb, _Bright.rgb, 0.55), bubble * 0.55);
                c = lerp(c, _Froth.rgb, smoothstep(0.55, 0.95, edge) * bubble * 0.75 + saturate(big.w + small.w) * 0.35 * shore);

                half3 lit = GroundLight(c, i.positionWS, i.positionCS, i.fog);
                lit = max(lit, 0) + c * _Glow * (1 - 0.6 * open);
                half wet = 1 - foam * 0.75;
                lit += half3(0.80, 0.92, 0.72) * (0.25 + (_Shape < 0.5 ? 0.45 : 0.95) * cloud) * fresnel * wet * lerp(0.45, 1, open) * smoothstep(-0.15, 0.1, back.y);
                half shine = saturate(dot(back, sun.direction));
                lit += sun.color * open * (pow(shine, 60) * 1.1 + pow(shine, 10) * 0.05) * wet;

                half body = smoothstep(0.0, 0.03, rim);
                half soak = smoothstep(-soakWidth, 0.0, rim); // разъеденная земля вокруг: тёмная кайма, дальше желтоватый налёт
                half3 eaten = GroundLight(lerp(half3(0.16, 0.17, 0.055), half3(0.030, 0.038, 0.012), smoothstep(0.35, 0.9, soak)), i.positionWS, i.positionCS, i.fog);
                half fade = _Shape < 0.5 || _Shape > 1.5 ? 1 : saturate(i.place.z * 1.5);
                return half4(lerp(eaten, lit, body), lerp(soak * (0.45 + 0.35 * froth), 0.985, body) * fade);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
