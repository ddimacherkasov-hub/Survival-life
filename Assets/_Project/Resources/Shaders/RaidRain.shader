// Дождь в рейде (Raid/RaidWeatherView): капли и брызги — одна сетка, всё движение считает видеокарта, процессор свободен.
// Капля падает до первой поверхности сверху: крыша, стена, мешки, машина (_RainTop, карту высот снимает Raid/RainTop), там же и брызги.
// Капля исчезает, если на экране она оказалась бы поверх пола помещения (_RainDry): в закрытых комнатах сухо.
Shader "SurvivalLife/RaidRain"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+500" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest LEqual ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Art/Shaders/HeroLamp.hlsl"

            #define DRY_MAX 12
            TEXTURE2D(_RainTop);
            half4 _RainColor;
            float4 _RainArea;   // xy — центр (X, Z), z — половина стороны, w — высота земли
            float4 _RainTopArea; // xy — угол карты высот (X, Z), z — 1 / сторона, w — 1, если карта есть
            float4 _RainDry[DRY_MAX]; // помещения рядом: x, z — от; ширина, длина
            float _RainDryCount;

            struct Attributes
            {
                float4 seed : POSITION;   // xyz — случайные 0..1, w не используется
                float4 corner : TEXCOORD0; // xy — угол −1..1, z — 0 капля, 1 брызги, 2 круг на земле, w — ещё одно случайное
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;    // xy — угол, z — что рисуем, w — случайное
                half4 color : TEXCOORD1;
                half grow : TEXCOORD2;    // брызги и круг: 0 — удар, 1 — всё погасло
            };

            bool Dry(float2 p)
            {
                for (int k = 0; k < (int)_RainDryCount; k++)
                {
                    float2 d = p - _RainDry[k].xy;
                    if (d.x > 0 && d.y > 0 && d.x < _RainDry[k].z && d.y < _RainDry[k].w)
                    {
                        return true;
                    }
                }
                return false;
            }

            // Высота самой верхней поверхности в точке
            float Top(float2 p)
            {
                float2 uv = (p - _RainTopArea.xy) * _RainTopArea.z;
                bool known = _RainTopArea.w > 0.5 && all(uv > 0) && all(uv < 1);
                return known ? max(SAMPLE_TEXTURE2D_LOD(_RainTop, sampler_PointClamp, uv, 0).r, _RainArea.w) : _RainArea.w;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                const float top = 9;
                float gust = sin(_Time.y * 0.37) + 0.5 * sin(_Time.y * 0.93 + 1.7); // ветер слегка гуляет
                float3 fall = normalize(float3(0.11 + 0.05 * gust, -1, -0.05 - 0.03 * gust));
                float speed = lerp(1.6, 2.4, v.corner.w);
                float life = frac(_Time.y * speed + v.seed.y);
                float turn = floor(_Time.y * speed + v.seed.y) - (v.corner.z > 0.5 ? 1 : 0); // каждый раз новое место; брызги — там, куда упала прошлая капля
                float side = _RainArea.z * 2;
                float2 place = frac(v.seed.xz + frac(turn * float2(0.754877, 0.569840))) * side;
                // место привязано к миру, а не к герою: дождь не едет вместе с ним
                place = place + floor((_RainArea.xy + _RainArea.z - place) / side) * side;
                float3 land = float3(place.x, Top(place), place.y);
                half own = frac(v.seed.x * 17.31 + turn * 0.618034); // у каждой капли свой размер, и каждый раз новый
                float3 look = -UNITY_MATRIX_V[2].xyz;
                float3 world;
                float2 under = land.xz;
                half alpha;
                if (v.corner.z < 0.5)
                {
                    float3 at = land - fall * (top * (1 - life));
                    float3 across = normalize(cross(fall, look));
                    world = at + across * (v.corner.x * lerp(0.007, 0.014, own)) - fall * ((v.corner.y * 0.5 + 0.5) * lerp(0.4, 1.05, v.seed.z));
                    under = at.xz + look.xz * ((_RainArea.w - at.y) / min(look.y, -0.05));
                    alpha = lerp(0.35, 0.95, own) * saturate(life * 6);
                }
                else if (v.corner.z < 1.5)
                {
                    // Брызги: стоят на поверхности лицом к камере
                    o.grow = saturate(life * lerp(2.6, 3.6, own));
                    float size = lerp(0.12, 0.24, own);
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 rise = normalize(float3(0, 1, 0) - look * dot(float3(0, 1, 0), look));
                    world = land + right * (v.corner.x * size) + rise * ((v.corner.y * 0.5 + 0.5) * size * 1.5) - look * 0.12;
                    alpha = o.grow < 1 ? 1 : 0;
                }
                else
                {
                    // Круг расходится только на ровном месте и не от каждой капли
                    o.grow = saturate(life * 1.9);
                    float bump = abs(Top(place + float2(0.2, 0)) - land.y) + abs(Top(place - float2(0, 0.2)) - land.y);
                    float size = lerp(0.03, lerp(0.12, 0.26, own), sqrt(o.grow));
                    world = land + float3(v.corner.x, 0, v.corner.y) * size + float3(0, 0.03, 0);
                    alpha = bump < 0.04 && v.seed.z < 0.5 ? 0.42 * (1 - o.grow) * (1 - o.grow) : 0;
                }
                if (alpha <= 0 || Dry(under) || Dry(land.xz))
                {
                    alpha = 0;
                    world = land - float3(0, 50, 0);
                }
                half3 lit = _RainColor.rgb;
                if (alpha > 0 && (_SLLampPos.w > 0 || _SLNightCount > 0))
                {
                    // В луче фонаря и под лампами капли вспыхивают
                    half3 lamp = min(HeroLamp(float3(world.x, land.y, world.z), float3(0, 1, 0)), 1.6);
                    lit = lit * 0.8 + lamp * 0.45;
                    alpha *= 0.75 + dot(lamp, 0.45);
                }
                o.color = half4(lit, saturate(_RainColor.a * alpha));
                o.uv = float4(v.corner.xyz, own);
                o.positionCS = TransformWorldToHClip(world);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half shape;
                if (i.uv.z < 0.5)
                {
                    // Снизу ярче, хвост тает
                    half tail = 1 - (i.uv.y * 0.5 + 0.5);
                    shape = (1 - abs(i.uv.x)) * tail * (0.4 + 0.6 * tail);
                }
                else if (i.uv.z < 1.5)
                {
                    half2 p = half2(i.uv.x, i.uv.y * 0.5 + 0.5);
                    half t = i.grow;
                    shape = 0;
                    // Венчик: тонкие струйки разлетаются от удара и вытянуты по своему пути, поэтому это не точки
                    half back = max(t - 0.17, 0);
                    for (int k = 0; k < 6; k++)
                    {
                        half odd = frac(i.uv.w * 7.7 + k * 0.618);
                        half2 speed = half2((k - 2.5) * 0.36 + (odd - 0.5) * 0.35, 1.5 + 1.9 * odd);
                        half2 tip = half2(speed.x * t, speed.y * t * (1 - t));
                        half2 way = tip - half2(speed.x * back, speed.y * back * (1 - back));
                        half2 from = p - tip + way;
                        half along = saturate(dot(from, way) / max(dot(way, way), 0.0001));
                        half thick = lerp(0.03, 0.085, along) * (1.15 - 0.5 * t);
                        shape += (1 - smoothstep(thick * 0.35, thick, length(from - way * along))) * (0.35 + 0.65 * along);
                    }
                    half2 b = p * half2(2.2, 6.5);
                    shape += (1 - smoothstep(0.2, 1, length(b))) * saturate(0.8 - t * 3); // сам удар
                    shape = saturate(shape) * saturate((1 - t) * 1.6) * 0.85;
                }
                else
                {
                    half r = length(i.uv.xy);
                    half turn = atan2(i.uv.y, i.uv.x);
                    half torn = saturate(0.55 + 0.6 * sin(turn * 2 + i.uv.w * 21) * sin(turn + i.uv.w * 9)); // круг рваный, не по циркулю
                    shape = smoothstep(0.35, 0.82, r) * (1 - smoothstep(0.82, 1.0, r)) * torn;
                }
                return half4(i.color.rgb, i.color.a * shape);
            }
            ENDHLSL
        }
    }
}
