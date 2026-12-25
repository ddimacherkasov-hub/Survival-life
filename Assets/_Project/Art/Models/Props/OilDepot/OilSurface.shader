// Нефть и масло: густая чёрная лужа с выпуклым мокрым краем, бликом солнца и отражением неба; вокруг — пропитанный бетон и капли.
// _Shape: 0 — плитка пруда или масло в лотке (берег — по uv: метры от центра пруда), 1 — круглая лужа с рваным краем,
// 2 — диск в пруду: видно, только пока горит. Диски HazardZone приносят цвет в _BaseColor: яркий — вместо масла обугленная земля
// с жаром в трещинах (огонь) или кислота. Диски дрожат вместе с зоной, поэтому у луж известного радиуса (_Radius) край считается в метрах.
// Три выборки маленькой текстуры — годится для слабых телефонов.
Shader "SurvivalLife/OilSurface"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R waves, G ripples, B blotches)", 2D) = "gray" {}
        [NoScaleOffset] _Shapes ("Puddles (R outline, GB its slope, A clouds)", 2D) = "gray" {}
        _BaseColor ("Colour of the zone", Color) = (0.10, 0.09, 0.07, 1)
        _Deep ("Oil", Color) = (0.022, 0.019, 0.017, 1)
        _Sky ("Reflected sky", Color) = (0.40, 0.45, 0.52, 1)
        _Shape ("0 tile, 1 round pool, 2 only while burning", Float) = 1
        _Radius ("Radius, m (0 = take from the disc, below 0 = HazardZone sets the radius of the zone)", Float) = 0
        _Fill ("How much closer the shore is to the edge of the zone", Range(0, 0.25)) = 0
        _Soak ("Wet ground around (linear)", Vector) = (0.045, 0.034, 0.024, 1)
        _Film ("Coloured film", Range(0, 1)) = 1
        _Clot ("Blood: light thin shore, dark middle, clots (0 = oil)", Range(0, 1)) = 0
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
                half4 _BaseColor, _Deep, _Sky;
                half4 _Soak;
                half _Shape, _Radius, _Fill, _Film, _Clot;
            CBUFFER_END
            #include "../JunkGround/GroundLight.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            TEXTURE2D(_Shapes); SAMPLER(sampler_Shapes);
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

            half4 Acid(Varyings i)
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

            // Обугленная земля под огнём: жар живёт в трещинах и медленно ходит, край рваный и мягкий
            half4 Burning(Varyings i)
            {
                float2 p = i.positionWS.xz;
                half3 slow = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 6 + float2(0.02, 0.013) * _Time.y).rgb;
                half3 still = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 5.1 + float2(0.37, 0.11)).rgb;
                half disc = length(i.disc);
                if (_BaseColor.g > 0.35) // внутренний диск — отсвет пламени на земле
                    return half4(1.0, 0.16, 0.01, smoothstep(1.0, 0.0, disc) * (0.34 + 0.22 * slow.r));
                half rim = 0.90 - disc + (still.b - 0.5) * 0.30;
                half vein = saturate(1 - abs(still.r - 0.5) / 0.055) + saturate(1 - abs(still.g - 0.48) / 0.05) * 0.8;
                half heat = saturate(vein * smoothstep(0.30, 0.62, slow.b) + smoothstep(0.62, 0.80, slow.r) * 0.2) * smoothstep(0.02, 0.30, rim);
                half3 ember = lerp(half3(0.55, 0.02, 0.0), half3(1.0, 0.36, 0.03), smoothstep(0.35, 0.95, heat)) * smoothstep(0.10, 0.5, heat);
                half3 lit = GroundLight(half3(0.030, 0.022, 0.018), i.positionWS, i.positionCS, i.fog);
                return half4(lit + ember * 1.5, smoothstep(0.0, 0.34, rim) * 0.86);
            }

            half4 Oil(Varyings i)
            {
                float2 p = i.positionWS.xz;
                half4 outline = SAMPLE_TEXTURE2D(_Shapes, sampler_Shapes, p / 8.3 + float2(0.37, 0.11));
                half3 slow = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 13 + float2(0.004, 0.003) * _Time.y).rgb;
                half spare = step(0.02, _BaseColor.r); // внутренний диск масла не нужен (цвета приходят линейными)
                float size = _Radius > 0 ? _Radius : 2.0;
                half2 lobes = (outline.gb - 0.5) * (30.0 / 8.3);

                float rim; float2 uphill; // метры до берега (внутри — больше нуля) и куда от берега к середине
                if (_Shape < 0.5)
                {
                    float2 far = float2(8, 6) - abs(i.metres);
                    rim = min(far.x, far.y) - 0.25 + (outline.r - 0.5) * 1.7;
                    uphill = (far.x < far.y ? float2(-sign(i.metres.x), 0) : float2(0, -sign(i.metres.y))) + lobes * 1.7;
                }
                else
                {
                    float r = max(length(i.metres), 0.001); float2 inward = -i.metres / r;
                    float wild = size * 0.95 * (1 - 2 * _Fill);
                    rim = size * (0.66 + _Fill) - r + (outline.r - 0.5) * wild;
                    uphill = inward + lobes * wild;
                    // Капли вокруг: по одной на клетку, не дальше края опасного круга
                    float2 cell = floor(p / 0.62), at = p / 0.62 - cell; float3 h = frac(sin(float3(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)), dot(cell, float2(419.2, 371.9)))) * 43758.5);
                    at -= 0.3 + 0.4 * h.xy;
                    float drop = (0.05 + 0.15 * h.z * h.z - length(at)) * 0.62;
                    if (h.z > 0.35 && rim > -0.8 && drop > rim) { rim = drop; uphill = -at / max(length(at), 0.001) * 2; }
                    float cap = (size * 0.96 - r) * 2;
                    if (cap < rim) { rim = cap; uphill = inward; }
                }

                // Выпуклый край: у берега поверхность наклонена и ловит светлое небо у горизонта, к середине — гладь
                half k = saturate(1 - rim / 0.20);
                half2 slope = clamp(uphill, -1.6, 1.6) * k * 0.36;
                half3 n = normalize(half3(-slope.x, 1, -slope.y));
                half3 view = normalize(UNITY_MATRIX_V[2].xyz), back = reflect(-view, n);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                half open = smoothstep(0.35, 0.65, sun.shadowAttenuation);
                half fresnel = 0.05 + 0.95 * pow(1 - saturate(dot(n, view)), 4);
                // Небо: к горизонту светлее; облака — крупные мягкие пятна, плывут медленно
                float2 above = p + back.xz / max(back.y, 0.3) * 2.0;
                half cloud = smoothstep(0.50, 0.66, SAMPLE_TEXTURE2D(_Shapes, sampler_Shapes, above / 21 + float2(0.003, 0.0017) * _Time.y).a);
                half3 sky = lerp(dot(_Sky.rgb, 0.3333), _Sky.rgb, 0.3) * lerp(3.4, 0.7, saturate(back.y)) * half3(1.05, 1.0, 0.88) * (0.30 + 0.75 * cloud) * smoothstep(-0.15, 0.1, back.y);
                half3 film = 0.5 + 0.5 * cos(6.2832 * (slow.r * 2.2 + outline.r * 0.7 + half3(0, 0.33, 0.67)));
                sky *= lerp(1, 0.5 + film, 0.35 * _Film * smoothstep(0.50, 0.70, slow.g)); // плёнка чуть цветная, только в отражении
                half3 body3 = _Deep.rgb * 1.6;
                if (_Clot > 0) // кровь: у берега тонкая и светлая, к середине густая; сверху сгустки с чётким краем и отблеск неба пятнами
                {
                    half3 curl = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 3.4 + float2(0.23, 0.57)).rgb;
                    half thick = smoothstep(0.02, 0.75, rim + (curl.r - 0.5) * 0.9);
                    body3 = lerp(_Deep.rgb * half3(2.3, 2.6, 2.4), _Deep.rgb * half3(0.95, 0.7, 0.75), thick);
                    half clots = smoothstep(0.53, 0.57, curl.b * 0.6 + outline.r * 0.4) * smoothstep(0.10, 0.22, rim);
                    body3 = lerp(body3, _Deep.rgb * half3(0.48, 0.38, 0.42), clots * 0.65 * _Clot);
                    half gloss = smoothstep(0.55, 0.585, curl.g * 0.55 + slow.r * 0.45) * smoothstep(0.08, 0.16, rim) * (1 - clots);
                    body3 += _Sky.rgb * half3(0.62, 0.34, 0.34) * gloss * 0.38 * _Clot;
                }
                half3 lit = GroundLight(body3, i.positionWS, i.positionCS, i.fog) + sky * fresnel * lerp(0.5, 1, open);
                half shine = saturate(dot(back, sun.direction));
                lit += sun.color * open * (pow(shine, 45) * 1.2 + pow(shine, 9) * 0.07);

                half body = smoothstep(0.0, 0.025, rim);
                half soak = smoothstep(-0.34, 0.0, rim) * 0.55; // пропитанный бетон вокруг
                half3 wet = GroundLight(_Soak.rgb, i.positionWS, i.positionCS, i.fog);
                return half4(lerp(wet, lit, body), lerp(soak, 0.98, body) * (1 - spare));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                bool hot = max(_BaseColor.r, _BaseColor.g) > 0.45;
                if (hot && _BaseColor.g > _BaseColor.r)
                    return Acid(i);
                if (hot)
                    return Burning(i);
                clip(1.5 - _Shape);
                return Oil(i);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
