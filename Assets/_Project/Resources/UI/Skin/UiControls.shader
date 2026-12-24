// Экранное управление и полоски боя: круглые кнопки, стик, кольца и шкалы из того же крашеного металла, что и плашки (UiPlate.shader).
// Цвет краски — цвет Image; размер, вид и заполнение передаёт UiPlate. Картинка нужна только значкам на кнопках.
Shader "SurvivalLife/UI/Controls"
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

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 box : TEXCOORD1; float4 look : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; half4 color : COLOR; float4 box : TEXCOORD0; nointerpolation float4 look : TEXCOORD1; float4 world : TEXCOORD2; float2 uv : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MainTex;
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
                o.uv = v.uv;
                return o;
            }

            #define INK half3(0.012, 0.010, 0.009)
            #define SUN float2(-0.42, 0.91)

            float band(float x, float a, float b, float aa) { return smoothstep(a - aa, a + aa, x) * smoothstep(b + aa, b - aa, x); }

            // Слой col поверх результата
            void over(inout half4 r, half3 col, half a)
            {
                half total = a + r.a * (1.0 - a);
                r.rgb = lerp(r.rgb, col, a / max(total, 0.001));
                r.a = total;
            }

            half3 faded(half3 c)
            {
                half grey = dot(c, half3(0.3, 0.59, 0.11));
                c = lerp(grey.xxx, c, 0.94) * half3(1.02, 1.0, 0.95);
                return c * (1.0 - 0.28 * (max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b))));
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 p = i.box.xy, h = i.box.zw;
                float style = i.look.x, seed = i.look.y, value = i.look.z;
                float aa = max(fwidth(p.x), 0.35) * 0.75;
                float r = min(h.x, h.y);
                float l = length(p);
                float2 dir = p / max(l, 0.001);
                float2 uv = (p + seed * float2(511.0, 283.0)) / 300.0;
                half4 n = tex2D(_Wear, uv);
                half4 big = tex2D(_Wear, uv * 0.31 + seed);
                half3 rust = lerp(half3(0.115, 0.038, 0.014), half3(0.32, 0.115, 0.032), n.g);
                half3 steel = lerp(half3(0.085, 0.078, 0.070), half3(0.20, 0.185, 0.165), n.a);
                half3 metal = lerp(steel * 1.45, rust * 0.95, smoothstep(0.46, 0.92, n.r + 0.25 * (big.g - 0.5)));
                half3 paint = faded(i.color.rgb);
                if (style < 7.5) paint = lerp(dot(paint, half3(0.3, 0.59, 0.11)).xxx * half3(1.05, 1.0, 0.9), paint, 0.80) * 0.62; // эмаль на солнце выгорела и закоптилась
                half4 res = half4(INK, 0.0);

                if (style < 9.5) // 7 — круглая кнопка, 8 — чаша стика, 9 — шляпка стика
                {
                    bool dish = style > 7.5 && style < 8.5, cap = style > 8.5;
                    float R = cap ? r - 12.0 : r - 1.0; // вокруг шляпки — место под тень
                    float deep = R - l + (n.r - 0.4) * 1.3;
                    float ink = dish ? 3.0 : clamp(r * 0.03, 2.2, 3.4);
                    float rim = cap ? 13.0 : dish ? 15.0 : clamp(r * 0.115, 6.5, 13.0);
                    float inner = deep - ink - rim; // больше нуля — внутри обода

                    if (cap)
                    {
                        float shade = length(p - float2(3.0, -7.0)) - R;
                        over(res, INK, 0.55 * smoothstep(7.0, -7.0, shade));
                    }
                    // обод: валик голого металла, свет сверху слева
                    float t = saturate((deep - ink) / rim);
                    half light = dot(dir, SUN) * (0.5 - t) * 2.0;
                    half3 ring = metal * (0.95 + 0.75 * light + 0.35 * smoothstep(0.35, 0.0, abs(t - 0.42)));
                    if (cap)
                    {
                        float ridge = sin(atan2(p.y, p.x) * 40.0); // насечка, чтобы палец не соскальзывал
                        ring *= 0.72 + 0.42 * smoothstep(-0.5, 0.5, ridge);
                    }
                    over(res, ring, smoothstep(-aa, aa, deep));
                    if (!cap && r > 60.0)
                    {
                        // заклёпки по диагоналям обода
                        float2 c = sign(p) * 0.7071 * (R - ink - rim * 0.5);
                        float2 d = p - c;
                        float b = rim * 0.27, bl = length(d);
                        half glow = 0.5 + 0.55 * dot(d, SUN) / b;
                        res.rgb = lerp(res.rgb, lerp(rust * 1.6, steel * 2.6, 0.6) * glow * 1.7, smoothstep(b + aa, b - aa, bl));
                        res.rgb = lerp(res.rgb, INK, 0.85 * band(bl, b, b + 1.6, aa));
                    }

                    half inside = smoothstep(-aa, aa, inner);
                    if (dish)
                    {
                        // чаша: тёмная, сквозь неё видно землю и зомби
                        half well = 0.44 + 0.34 * smoothstep(34.0, 0.0, inner) + 0.10 * step(0.93, n.r);
                        half3 col = i.color.rgb * (0.8 + 0.5 * big.g) + n.b * 0.05;
                        res.rgb = lerp(res.rgb, col, inside);
                        res.a = lerp(res.a, well * i.color.a, inside);
                        // стрелки сторон: краска по трафарету
                        float2 q = abs(p.x) > abs(p.y) ? float2(abs(p.x), p.y) : float2(abs(p.y), p.x);
                        float tip = R - ink - rim - 13.0;
                        float arrow = max(q.x - tip, 0.0) + max(abs(q.y) - (tip - q.x) * 0.78, (tip - 17.0) - q.x);
                        half stencil = 1.0 - smoothstep(0.66, 0.74, n.r);
                        over(res, INK, 0.75 * smoothstep(2.6 + aa, 2.6 - aa, arrow));
                        over(res, half3(0.82, 0.76, 0.62) * (0.85 + 0.3 * big.g), stencil * smoothstep(aa, -aa, arrow));
                    }
                    else
                    {
                        // краска: выцвела, книзу темнее и с комиксовым растром, у обода стёрта до железа
                        float face = R - ink - rim;
                        float down = saturate(0.5 - p.y / (2.0 * face));
                        half3 col = paint * lerp(1.15, 0.58, down) * (0.70 + 0.55 * big.g);
                        if (cap)
                        {
                            float hollow = l - face * 0.56; // вмятина под палец: свет наоборот
                            half bowl = smoothstep(2.0, -9.0, hollow);
                            col = lerp(col, paint * lerp(0.62, 1.12, down) * (0.86 + 0.28 * big.g), bowl);
                            col *= 1.0 + 0.55 * dot(dir, -SUN) * band(hollow, -3.0, 2.5, 1.5);
                            col = lerp(col, INK, 0.55 * band(hollow, 2.4, 3.6, aa));
                        }
                        float2 dots = float2(p.x + p.y, p.x - p.y) * 0.7071 / 5.0;
                        float size = (down - 0.45) * 0.62;
                        col *= 1.0 - 0.20 * smoothstep(size + aa / 5.0, size - aa / 5.0, length(frac(dots) - 0.5)) * step(0.02, size);

                        float edge = saturate(1.0 - inner / max(10.0, face * 0.30));
                        float wear = n.r + edge * edge * 0.42 + (big.a - 0.5) * 0.22 - 0.05;
                        half chip = smoothstep(0.93, 0.955, wear);
                        col = lerp(col, col * 0.55 + rust * 0.45, smoothstep(0.80, 0.98, wear) * 0.85);
                        col = lerp(col, lerp(steel, rust, smoothstep(0.30, 0.62, big.r)), chip);
                        half run = smoothstep(0.80, 0.97, tex2D(_Wear, float2(p.x / 210.0 + seed, 0.37 + seed)).a) * saturate(1.0 - (face - p.y) / (face * 0.8));
                        col = lerp(col, rust * 1.05, run * 0.42);
                        col += n.b * 0.035;
                        col *= lerp(1.0, 0.62 + 0.5 * dot(dir, -SUN), smoothstep(7.0, 0.0, inner) * (cap ? 0.35 : 0.9)); // тень от обода
                        res.rgb = lerp(res.rgb, col, inside);
                        res.a = lerp(res.a, i.color.a, inside);
                    }
                    // чернильные линии: край и канавка между ободом и серединой
                    half line2 = band(inner, -1.0, 1.0, aa) + band(deep, -aa, ink * (0.8 + 0.5 * big.g), aa) * smoothstep(-aa, aa, deep);
                    res.rgb = lerp(res.rgb, INK, saturate(line2) * 0.95);
                    res.a = max(res.a, saturate(line2) * 0.95 * step(0.0, deep));
                }
                else if (style < 10.5) // 10 — обод мини-карты: середина пустая
                {
                    float deep = r - 1.0 - l + (n.r - 0.4) * 1.3;
                    float t = saturate((deep - 3.0) / value);
                    half light = dot(dir, SUN) * (0.5 - t) * 2.0;
                    half3 ring = metal * (0.95 + 0.75 * light + 0.35 * smoothstep(0.35, 0.0, abs(t - 0.42)));
                    float2 c = sign(p) * (abs(p.x) > abs(p.y) ? float2(1.0, 0.0) : float2(0.0, 1.0)) * (r - 4.0 - value * 0.5);
                    float b = value * 0.27, bl = length(p - c);
                    ring = lerp(ring, lerp(rust * 1.6, steel * 2.6, 0.6) * (0.5 + 0.55 * dot(p - c, SUN) / b) * 1.7, smoothstep(b + aa, b - aa, bl));
                    ring = lerp(ring, INK, 0.85 * band(bl, b, b + 1.6, aa));
                    ring = lerp(ring, INK, smoothstep(3.0 + aa, 3.0 - aa, deep));
                    float inner = deep - 3.0 - value;
                    res = half4(lerp(ring, INK, smoothstep(-aa, aa, inner)), smoothstep(-aa, aa, deep));
                    res.a *= 1.0 - smoothstep(2.0 - aa, 2.0 + aa, inner) * (1.0 - 0.5 * smoothstep(14.0, 2.0, inner)); // мягкая тень внутрь
                }
                else if (style < 11.5) // 11 — счётчик: тёмный жетон с цветным ободком
                {
                    float deep = r - 1.0 - l;
                    half3 col = half3(0.016, 0.014, 0.012) * (0.8 + 0.5 * big.g) * (p.y > 0.0 ? 1.0 : 1.25);
                    half3 ring = lerp(paint, metal, smoothstep(0.62, 0.78, n.r)) * (1.0 + 0.35 * dot(dir, SUN));
                    col = lerp(col, ring, band(deep, 2.4, 6.2, aa));
                    col = lerp(col, INK, max(smoothstep(2.4 + aa, 2.4 - aa, deep), band(deep, 6.2, 7.4, aa)));
                    res = half4(col, smoothstep(-aa, aa, deep));
                }
                else if (style < 12.5) // 12 — дуга перезарядки по ободу кнопки, по часовой от верха
                {
                    float rim = clamp(r * 0.115, 6.5, 13.0), ink = clamp(r * 0.03, 2.2, 3.4);
                    float deep = r - 1.0 - l;
                    float turn = atan2(p.x, p.y) / 6.2831853;
                    turn = turn < 0.0 ? turn + 1.0 : turn;
                    half on = step(turn, value) * step(0.001, value);
                    half body = band(deep, ink, ink + rim, aa);
                    half3 col = i.color.rgb * (1.0 - 0.22 * abs((deep - ink) / rim - 0.45));
                    res = half4(col, body * on);
                }
                else if (style < 13.5) // 13 — заливка шкалы: краска до отметки value
                {
                    float x = p.x + h.x, cutAt = value * h.x * 2.0;
                    float down = saturate(0.5 - p.y / (2.0 * h.y));
                    half3 col = paint * lerp(1.16, 0.66, smoothstep(0.30, 0.75, down)) * (0.88 + 0.24 * big.g);
                    col += 0.16 * band(down, 0.10, 0.24, 0.05) * (1.0 - step(0.8, n.r));
                    float2 dots = float2(p.x + p.y, p.x - p.y) * 0.7071 / 5.0;
                    float size = (down - 0.5) * 0.55;
                    col *= 1.0 - 0.2 * smoothstep(size + aa / 5.0, size - aa / 5.0, length(frac(dots) - 0.5)) * step(0.02, size);
                    col = lerp(col, col * 0.5 + rust * 0.3, smoothstep(0.86, 0.94, n.r));
                    col = lerp(col, INK, 0.9 * smoothstep(2.6 + aa, 2.6 - aa, cutAt - x) * step(value, 0.995));
                    res = half4(col, step(x, cutAt));
                }
                else if (style < 14.5) // 14 — корпус шкалы: железная рамка вокруг тёмного желоба
                {
                    float2 q = abs(p) - (h - 1.0);
                    float d = -max(max(q.x, q.y), (q.x + q.y + 6.0) * 0.7071) + (n.r - 0.4) * 1.4;
                    half3 frame = metal * (p.y > 0.0 ? 1.18 : 0.86);
                    float inner = min(h.x - abs(p.x), h.y - abs(p.y)) - value;
                    half3 well = half3(0.011, 0.010, 0.009) * (0.8 + 0.5 * n.g);
                    half3 col = lerp(frame, well, smoothstep(-aa, aa, inner));
                    col = lerp(col, INK, max(smoothstep(2.4 + aa, 2.4 - aa, d), 0.9 * band(inner, -1.2, 0.8, aa)));
                    res = half4(col, smoothstep(-aa, aa, d) * lerp(1.0, 0.86, smoothstep(-aa, aa, inner)));
                }
                else // 15 — значок на кнопке: краска по трафарету, местами стёрлась
                {
                    half4 s = tex2D(_MainTex, i.uv);
                    half grey = dot(s.rgb, half3(0.3, 0.59, 0.11));
                    half bare = smoothstep(0.72, 0.80, n.r + 0.12 * (big.a - 0.5)) * smoothstep(0.35, 0.6, grey);
                    half3 col = s.rgb * lerp(half3(1.0, 0.97, 0.88), half3(0.88, 0.80, 0.68), saturate(0.5 - p.y / (2.0 * h.y)));
                    col = lerp(col, col * 0.62 + rust * 0.12, bare);
                    res = half4(col * i.color.rgb, s.a);
                }

                res.a *= style > 9.5 ? i.color.a : 1.0; // у кнопок и стика прозрачна только середина, обод плотный
                #ifdef UNITY_UI_CLIP_RECT
                res.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(res.a - 0.001);
                #endif
                return res;
            }
            ENDCG
        }
    }
}
