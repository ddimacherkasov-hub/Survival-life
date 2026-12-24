// Плашки интерфейса: крашеный лист металла с чернильным краем, сколами, ржавчиной и заклёпками.
// Цвет краски — цвет Image (его меняет код окон), всё остальное рисует шейдер по размеру прямоугольника:
// картинку не растягивает, углы и заклёпки одинаковы на любой кнопке и любом экране. Данные даёт UiPlate.
Shader "SurvivalLife/UI/Plate"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Wear ("Wear: chips, blotches, scratches, streaks", 2D) = "gray" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float4 box : TEXCOORD1; float4 look : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; half4 color : COLOR; float4 box : TEXCOORD0; nointerpolation float4 look : TEXCOORD1; float4 world : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _Wear;
            fixed4 _Color;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.box = v.box;
                o.look = v.look;
                return o;
            }

            #define INK half3(0.012, 0.010, 0.009)

            // Прямоугольник со срезанными углами: меньше нуля — внутри
            float plate(float2 p, float2 h, float cut)
            {
                float2 q = abs(p) - h;
                return max(max(q.x, q.y), (q.x + q.y + cut) * 0.7071);
            }

            // Заклёпка: x — цвет (0.5 — ровно), y — маска
            half2 bolt(float2 p, float2 c, float r, float aa)
            {
                float2 d = p - c;
                float l = length(d);
                half light = 0.5 + 0.55 * dot(d, float2(-0.55, 0.83)) / r;
                light *= smoothstep(r + aa, r - 1.4, l) * 0.75 + 0.25;
                return half2(light, smoothstep(r + 1.2 + aa, r + 1.2 - aa, l));
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 p = i.box.xy, h = i.box.zw;
                float style = i.look.x, cut = i.look.z, seed = i.look.y;
                float aa = max(fwidth(p.y), 0.35);
                float2 uv = (p + seed * float2(511.0, 283.0)) / 300.0;
                half4 n = tex2D(_Wear, uv);
                half lift = tex2D(_Wear, uv + float2(1.4, -1.6) / 300.0).r - n.r; // рельеф скола: свет сверху
                half4 big = tex2D(_Wear, uv * 0.31 + seed);
                half paper = step(2.5, style) * step(style, 3.5);
                half window = step(0.5, style) * step(style, 1.5);
                half button = step(style, 0.5);
                half strip = step(3.5, style) * step(style, 4.5);
                half groove = step(4.5, style);

                float rough = lerp(1.6, 4.5, paper) * (1.0 - strip) * (1.0 - groove);
                float d = plate(p, h - 0.5, cut) + (big.r - 0.25) * rough * 0.6 + (n.r - 0.3) * rough * 0.5;
                if (strip > 0.5) d = -(p.y + h.y) + (n.r - 0.4) * 1.2; // полоса на всю ширину: край только снизу
                float deep = -d;
                half alpha = smoothstep(-aa * 0.5, aa * 0.5, deep);

                half3 paint = i.color.rgb;
                half grey = dot(paint, half3(0.3, 0.59, 0.11));
                paint = lerp(grey.xxx, paint, 0.94) * half3(1.02, 1.0, 0.95);
                paint *= 1.0 - 0.28 * (max(paint.r, max(paint.g, paint.b)) - min(paint.r, min(paint.g, paint.b))); // яркая краска выгорела

                // краска: выцвела пятнами, книзу темнее, к низу — комиксовый растр
                float down = saturate(0.5 - p.y / (2.0 * h.y));
                half3 col = paint * lerp(1.08, 0.74, down) * (0.86 + 0.28 * big.g);
                float2 dots = float2(p.x + p.y, p.x - p.y) * 0.7071 / 5.0;
                float dotR = length(frac(dots) - 0.5);
                float dotSize = (down - 0.45) * 0.62 * (button + 0.55 * window + 0.5 * (1.0 - button - window)) * (1.0 - groove);
                float dotAA = aa / 5.0;
                col *= 1.0 - 0.20 * smoothstep(dotSize + dotAA, dotSize - dotAA, dotR) * step(0.02, dotSize) * (1.0 - paper);

                // износ: у краёв сколов больше, посередине почти нет — под текстом чисто
                float edge = saturate(1.0 - deep / lerp(20.0, 30.0, window));
                float wear = n.r + edge * edge * 0.42 + (big.a - 0.5) * 0.16 - 0.10 - 0.06 * window;
                half amount = (1.0 - paper) * (1.0 - groove);
                half rustHalo = smoothstep(0.80, 0.98, wear) * amount;
                half chip = smoothstep(0.93, 0.955, wear) * amount;
                half3 rust = lerp(half3(0.115, 0.038, 0.014), half3(0.32, 0.115, 0.032), n.g);
                half3 steel = lerp(half3(0.085, 0.078, 0.070), half3(0.20, 0.185, 0.165), n.a);
                col = lerp(col, col * 0.55 + rust * 0.45, rustHalo * 0.85);
                col = lerp(col, lerp(steel, rust, smoothstep(0.30, 0.62, big.r)), chip);
                col *= 1.0 + saturate(abs(lift) * 7.0) * sign(lift) * 0.45 * smoothstep(0.90, 0.94, wear) * amount;

                // потёки ржавчины сверху вниз и тонкие царапины
                half run = smoothstep(0.80, 0.97, tex2D(_Wear, float2(p.x / 210.0 + seed, 0.37 + seed)).a) * saturate(1.0 - (h.y - p.y) / 58.0);
                col = lerp(col, rust * 1.05, run * 0.42 * amount * (1.0 - strip));
                col += (n.b * 0.055 + 0.015 * (n.a - 0.5)) * amount * (0.35 + 2.2 * grey);

                if (window > 0.5)
                {
                    // рама окна: полоса голого металла, чернильная канавка и заклёпки по углам
                    half3 frame = lerp(steel * 1.75, rust * 1.15, smoothstep(0.42, 0.80, n.r + 0.25 * (big.g - 0.5))) * (p.y > 0 ? 1.12 : 0.92);
                    float inner = -plate(p, h - 11.0, 27.0) - (n.g - 0.5) * 1.2; // в углах — косынки под заклёпки
                    col = lerp(frame, col, smoothstep(-aa, aa, inner));
                    col = lerp(col, INK, 0.92 * smoothstep(1.7 + aa, 1.7 - aa, abs(inner)));
                    float2 c = sign(p) * (h - 14.5);
                    half2 b = bolt(p, c, 4.6, aa);
                    col = lerp(col, lerp(rust * 1.6, steel * 2.6, 0.6) * b.x * 1.7, b.y);
                    col = lerp(col, INK, 0.9 * smoothstep(1.1 + aa, 1.1 - aa, abs(length(p - c) - 5.5)));
                }
                else
                {
                    // фаска: свет по верхней кромке, тень по нижней
                    half up = p.y > 0 ? 1.0 : 0.0;
                    half bevel = smoothstep(5.4 + aa, 4.4 - aa, deep) * (1.0 - paper) * (1.0 - groove);
                    col = lerp(col, up > 0.5 ? col * 1.35 + 0.045 : col * 0.52, bevel * (0.55 + 0.45 * button) * (1.0 - chip));
                    if (button > 0.5 && h.x > 95.0 && h.y > 24.0 && i.look.w > 0.5)
                    {
                        float2 c = float2(sign(p.x) * (h.x - 14.0), 0.0);
                        half2 b = bolt(p, c, 4.2, aa);
                        col = lerp(col, lerp(paint, steel * 2.0, 0.75) * b.x * 1.7, b.y);
                        col = lerp(col, INK, 0.85 * smoothstep(1.0 + aa, 1.0 - aa, abs(length(p - c) - 5.0)));
                    }
                }
                if (paper > 0.5)
                {
                    col = paint * (0.90 + 0.14 * big.g) * (1.0 - 0.10 * smoothstep(0.55, 0.9, big.a));
                    col *= 1.0 - 0.30 * edge * edge;
                    col = lerp(col, col * half3(0.80, 0.66, 0.46), 0.55 * smoothstep(0.86, 0.90, big.g) * smoothstep(0.99, 0.93, big.g));
                }
                if (groove > 0.5)
                {
                    col = paint * (0.85 + 0.2 * n.g) * lerp(0.55, 1.15, saturate((h.y - p.y) / max(4.0, h.y)));
                }

                // чернильный контур: толщина гуляет, как от руки
                float ink = lerp(1.7, 2.9, button) + window * 0.9 + 1.5 * (big.g - 0.4) + paper * 0.2;
                col = lerp(col, INK, smoothstep(ink + aa, ink - aa, deep) * lerp(1.0, 0.86, paper));
                if (strip > 0.5)
                {
                    half lip = smoothstep(9.0 + aa, 9.0 - aa, deep);
                    col = lerp(col, lerp(steel * 1.8, rust * 1.2, smoothstep(0.45, 0.8, n.r)), lip);
                    col = lerp(col, INK, saturate(smoothstep(2.6 + aa, 2.6 - aa, deep) + smoothstep(1.2 + aa, 1.2 - aa, abs(deep - 9.6))));
                }

                half4 result = half4(col, i.color.a * alpha);
                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a - 0.001);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
