// Зоны на земле: предупреждение об атаке (круг и полоса), трещины после топота, метка цели автоприцела.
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
        // 0 — круг, 1 — полоса, 2 — метка цели, 3 — только трещины
        _Kind ("Kind", Float) = 0
        _Cracks ("Cracks", Float) = 0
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
                float edge = isLine ? min(_Zone.x - abs(m.x), _Zone.y - abs(m.y)) : (1 - r) * _Zone.x;
                clip(edge);
                half2 tex = SAMPLE_TEXTURE2D(_ZoneMap, sampler_ZoneMap, isLine ? m * 0.2 : i.p * 0.5 + 0.5).rg;
                half noise = isLine ? tex.g : SAMPLE_TEXTURE2D(_ZoneMap, sampler_ZoneMap, m * 0.2).g;
                half cracks = isLine ? 0 : tex.r;

                if (_Kind > 2.5)
                {
                    // После удара: тёмные трещины и примятая земля, тают
                    half dust = (1 - smoothstep(0.1, 0.95, r + (noise - 0.5) * 0.5)) * 0.3;
                    half4 scar = Over(half4(0.043, 0.020, 0.009, dust), half3(0.010, 0.005, 0.003), smoothstep(0.35, 0.6, cracks) * 0.9);
                    scar.a *= _Zone.w;
                    return scar;
                }

                // Дошла ли заливка до этой точки; фронт чуть рваный, к моменту удара — ровно край
                float along = isLine ? (m.y + _Zone.y) / (2 * _Zone.y) : r;
                float metres = isLine ? 2 * _Zone.y : _Zone.x;
                float behind = (progress - along) * metres + (noise - 0.5) * 0.5 * (1 - progress);
                half filled = smoothstep(0, max(aa, 0.03), behind);
                half hot = smoothstep(0.8, 1, progress);   // перед самым ударом зона разгорается

                half3 orange = lerp(half3(1.000, 0.107, 0.006), half3(1.000, 0.263, 0.020), hot);
                half4 c = half4(_BaseColor.rgb * 0.75, 0.20 + 0.22 * noise);
                c = Over(c, orange, filled * (0.22 + 0.34 * noise + 0.14 * hot));

                if (isLine)
                {
                    // Шевроны показывают, куда пойдёт удар
                    float v = frac((m.y + _Zone.y + abs(m.x)) / 1.6);
                    c = Over(c, half3(1.000, 0.477, 0.100), smoothstep(0.70, 0.74, v) * (0.16 + 0.24 * filled));
                }

                // Яркая полоска на фронте заливки
                float front = 1 - saturate(abs(behind) / 0.09);
                c = Over(c, half3(1.000, 0.604, 0.133), front * 0.75 * step(0.02, progress) * (1 - hot));

                // Трещины растут вместе с заливкой
                half crack = smoothstep(0.35, 0.6, cracks) * _Cracks * filled;
                c = Over(c, half3(1.000, 0.570, 0.100), smoothstep(0.08, 0.4, cracks) * _Cracks * filled * 0.55);
                c = Over(c, half3(0.033, 0.004, 0.002), crack * 0.95);

                // Край: снаружи тонкая тёмная линия, внутри яркая полоса с рваным внутренним краем
                float band = 0.10 + 0.26 * noise * noise + 0.04 * hot;
                half3 bright = lerp(half3(1.000, 0.051, 0.007), half3(1.000, 0.393, 0.040), hot);
                c = Over(c, bright, 1 - smoothstep(band, band + max(aa, 0.03), edge));
                c = Over(c, half3(0.064, 0.002, 0.001), 0.85 * (1 - smoothstep(0.035, 0.035 + aa, edge)));
                c.a *= smoothstep(0, aa, edge) * _Zone.w;
                return c;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
