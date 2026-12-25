// Дождь в рейде (Raid/RaidWeatherView): капли и всплески — одна сетка, всё движение считает видеокарта, процессор свободен.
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

            #define DRY_MAX 12
            half4 _RainColor;
            float4 _RainArea;   // xy — центр (X, Z), z — половина стороны, w — высота земли
            float4 _RainDry[DRY_MAX]; // помещения рядом: x, z — от; ширина, длина
            float _RainDryCount;

            struct Attributes
            {
                float4 seed : POSITION;   // xyz — случайные 0..1, w не используется
                float4 corner : TEXCOORD0; // xy — угол −1..1, z — 0 капля, 1 всплеск, w — ещё одно случайное
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
                half alpha : TEXCOORD1;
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

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                const float top = 9;
                const float3 fall = normalize(float3(0.10, -1, -0.05));
                float speed = lerp(1.7, 2.3, v.corner.w);
                float life = frac(_Time.y * speed + v.seed.y);
                float turn = floor(_Time.y * speed + v.seed.y) - v.corner.z; // каждый раз новое место; всплеск — там, куда упала прошлая капля
                float side = _RainArea.z * 2;
                float2 place = frac(v.seed.xz + frac(turn * float2(0.754877, 0.569840))) * side;
                // место привязано к миру, а не к герою: дождь не едет вместе с ним
                place = place + floor((_RainArea.xy + _RainArea.z - place) / side) * side;
                float3 land = float3(place.x, _RainArea.w, place.y);
                float3 look = -UNITY_MATRIX_V[2].xyz;
                float3 world;
                float2 under;
                if (v.corner.z < 0.5)
                {
                    float3 at = land - fall * (top * (1 - life));
                    float3 across = normalize(cross(fall, look));
                    world = at + across * (v.corner.x * 0.011) - fall * ((v.corner.y * 0.5 + 0.5) * 0.62);
                    under = at.xz + look.xz * ((_RainArea.w - at.y) / min(look.y, -0.05));
                    o.alpha = 0.75;
                }
                else
                {
                    float grow = saturate(life * 3.2);
                    world = land + float3(v.corner.x, 0, v.corner.y) * lerp(0.05, 0.22, grow) + float3(0, 0.04, 0);
                    under = land.xz;
                    o.alpha = (1 - grow) * 0.9;
                }
                if (Dry(under) || Dry(land.xz))
                {
                    o.alpha = 0;
                    world = land - float3(0, 50, 0);
                }
                o.uv = v.corner.xyz;
                o.positionCS = TransformWorldToHClip(world);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half shape = 1 - abs(i.uv.x);
                if (i.uv.z > 0.5)
                {
                    half r = length(i.uv.xy);
                    shape = smoothstep(0.62, 0.78, r) * (1 - smoothstep(0.88, 1.0, r));
                }
                return half4(_RainColor.rgb, _RainColor.a * i.alpha * shape);
            }
            ENDHLSL
        }
    }
}
