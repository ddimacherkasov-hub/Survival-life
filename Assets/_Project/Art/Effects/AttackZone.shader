// Зоны на земле: предупреждение об атаке (круг и полоса), трещины после топота, метка цели автоприцела.
// Рисунок как в комиксе: тёмная тушь у края, лучи тушью к центру удара, заливка-жар растёт к краю; на полосе — бегущие стрелки.
// Одна прозрачная плоскость и одна текстура — дёшево для телефона. Граница зоны — ровно край фигуры:
// неровность идёт только внутрь, поэтому край совпадает с радиусом урона.
Shader "SurvivalLife/AttackZone"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.9, 0.1, 0.1, 1)
        [NoScaleOffset] _ZoneMap ("R трещины, G шум", 2D) = "black" {}
        // x, y — половина ширины и длины в метрах, z — заполнение 0..1, w — видимость
        _Zone ("Zone", Vector) = (1, 1, 1, 1)
        // 0 — круг, 1 — полоса, 2 — метка цели, 3 — только трещины, 4 — кольцо (середина до _Inner метров безопасна)
        _Kind ("Kind", Float) = 0
        _Cracks ("Cracks", Float) = 0
        _Inner ("Safe middle", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+20" }

        Pass
        {
            Name "Zone"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Zone;
                float _Kind;
                float _Cracks;
                float _Inner;
            CBUFFER_END
            TEXTURE2D(_ZoneMap); SAMPLER(sampler_ZoneMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                // Рисуем только верхнюю грань куба или цилиндра
                o.positionCS = input.normalOS.y > 0.5 ? TransformObjectToHClip(input.positionOS.xyz) : float4(0, 0, 0, 0);
                o.p = input.positionOS.xz * 2;
                return o;
            }

            // Цвета ниже — линейные (проект в Linear), поэтому числа темнее, чем на экране
            // Слой поверх слоя
            half4 Over(half4 under, half3 color, half alpha)
            {
                half a = alpha + under.a * (1 - alpha);
                return half4((color * alpha + under.rgb * under.a * (1 - alpha)) / max(a, 0.001), a);
            }

            float Rand(float n) { return frac(sin(n * 127.1 + 3.7) * 43758.5453); }

            // Лучи от края к центру: клинья разной длины и толщины. Больше нуля — внутри луча, в метрах
            float Rays(float2 p, float r, float edge, float length)
            {
                float count = max(14, round(6.2832 * _Zone.x * 2));
                float u = (atan2(p.y, p.x) * 0.1591549 + 0.5) * count;
                float n = min(floor(u), count - 1);
                float k = Rand(n);
                float reach = length * (0.25 + 0.75 * k * k) * (1 + 0.1 * sin(_Time.y * 5 + k * 40));
                float side = abs(u - n - 0.5 - (Rand(n + 5) - 0.5) * 0.3);
                return ((1 - edge / reach) * (0.15 + 0.17 * Rand(n + 17)) - side) * 6.2832 * r * _Zone.x / count;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 m = i.p * _Zone.xy;         // метры от центра
                float r = length(i.p);
                float progress = _Zone.z;
                float aa = max(fwidth(m.x), fwidth(m.y)); // один пиксель в метрах

                if (_Kind > 1.5 && _Kind < 2.5)
                {
                    // Метка цели: четыре дуги с тёмной обводкой
                    float turn = abs(frac(atan2(i.p.y, i.p.x) * 0.6366198) - 0.5);
                    float d = min(0.075 - abs(r - 0.88), (0.36 - turn) * 1.5708 * r) * _Zone.x;
                    float rim = 0.022 * _Zone.x;
                    half4 mark = half4(0.013, 0.006, 0.002, 0.8 * smoothstep(0, aa * 1.5, d));
                    return Over(mark, _BaseColor.rgb, smoothstep(rim, rim + aa * 1.5, d)) * half4(1, 1, 1, _Zone.w);
                }

                bool isLine = _Kind > 0.5 && _Kind < 1.5;
                // Метры до края внутрь
                float rim = isLine ? min(_Zone.x - abs(m.x), _Zone.y - abs(m.y)) : (1 - r) * _Zone.x;
                bool isRing = _Kind > 3.5;
                float edge = isRing ? min(rim, r * _Zone.x - _Inner) : rim;
                clip(edge);
                half2 tex = SAMPLE_TEXTURE2D(_ZoneMap, sampler_ZoneMap, isLine ? m * 0.2 : i.p * 0.5 + 0.5).rg;
                half noise = isLine ? tex.g : SAMPLE_TEXTURE2D(_ZoneMap, sampler_ZoneMap, m * 0.2).g;
                half cracks = isLine ? 0 : tex.r;

                if (_Kind > 2.5 && !isRing)
                {
                    // После удара: тёмные трещины и примятая земля, тают
                    half dust = (1 - smoothstep(0.1, 0.95, r + (noise - 0.5) * 0.5)) * 0.3;
                    half4 scar = Over(half4(0.043, 0.020, 0.009, dust), half3(0.010, 0.005, 0.003), smoothstep(0.35, 0.6, cracks) * 0.9);
                    scar.a *= _Zone.w;
                    return scar;
                }

                // Дошла ли заливка до этой точки; фронт чуть рваный, к моменту удара — ровно край
                float along = isLine ? (m.y + _Zone.y) / (2 * _Zone.y) : isRing ? (r * _Zone.x - _Inner) / (_Zone.x - _Inner) : r;
                float metres = isLine ? 2 * _Zone.y : isRing ? _Zone.x - _Inner : _Zone.x;
                float behind = (progress - along) * metres + (noise - 0.5) * 0.45 * (1 - progress);
                half filled = smoothstep(0, max(aa, 0.03), behind);
                half hot = smoothstep(0.8, 1, progress);   // перед самым ударом зона разгорается
                half3 ink = half3(0.030, 0.002, 0.002);

                // Середина почти прозрачная — видно землю и врагов; к краю темнее
                half4 c = half4(0.42, 0.012, 0.008, 0.19 + 0.31 * (1 - smoothstep(0, 0.55 * _Zone.x, edge)));
                // Жар: ярче всего у фронта, позади остывает
                half tail = exp(-max(behind, 0) / (0.3 * metres));
                c = Over(c, lerp(half3(0.80, 0.030, 0.006), half3(1.000, 0.200, 0.012), hot),
                    filled * (0.16 + 0.34 * tail + 0.22 * hot) * (0.8 + 0.4 * noise));

                if (!isLine)
                {
                    float reach = min(0.62 * _Zone.x, 2.4);
                    float ray = Rays(i.p, r, rim, reach);
                    c = Over(c, ink, 0.8 * smoothstep(0, aa, ray));
                    c = Over(c, lerp(half3(0.85, 0.045, 0.010), half3(1.000, 0.360, 0.050), max(hot, 0.55 * filled)),
                        smoothstep(0.045, 0.045 + aa, ray) * saturate(1 - rim / reach * 0.75));
                }

                // Светящийся фронт заливки
                c = Over(c, half3(1.000, 0.420, 0.070), exp(-behind * behind / 0.0049) * 0.9 * step(0.02, progress) * (1 - hot));

                if (isLine)
                {
                    // Стрелки кистью бегут туда, куда пойдёт удар
                    float wobble = (noise - 0.5) * 0.25;
                    float v = frac((m.y + _Zone.y - _Time.y * 2.2 + abs(m.x) * 0.8 + wobble) / 2.2);
                    half inside = smoothstep(0.30, 0.36, edge + wobble * 0.4);
                    c = Over(c, ink, 0.75 * inside * smoothstep(0.58, 0.61, v) * (1 - smoothstep(0.83, 0.86, v)));
                    c = Over(c, lerp(half3(0.85, 0.060, 0.012), half3(1.000, 0.500, 0.100), filled),
                        inside * (0.55 + 0.4 * filled) * smoothstep(0.62, 0.65, v) * (1 - smoothstep(0.79, 0.82, v)));
                }

                // Трещины растут вместе с заливкой
                half crack = smoothstep(0.35, 0.6, cracks) * _Cracks * filled;
                c = Over(c, half3(1.000, 0.570, 0.100), smoothstep(0.08, 0.4, cracks) * _Cracks * filled * 0.55);
                c = Over(c, half3(0.033, 0.004, 0.002), crack * 0.95);

                // Край — ровно граница удара: снаружи линия тушью, внутри яркая полоса
                float band = 0.10 + (isLine ? 0.20 : 0.08) * noise * noise + 0.03 * hot;
                c = Over(c, lerp(half3(0.95, 0.030, 0.008), half3(1.000, 0.420, 0.050), hot), 1 - smoothstep(band, band + max(aa, 0.02), edge));
                c = Over(c, half3(0.035, 0.001, 0.001), 0.95 * (1 - smoothstep(0.04, 0.04 + aa, edge)));
                c.a *= smoothstep(0, aa, edge) * _Zone.w;
                return c;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
