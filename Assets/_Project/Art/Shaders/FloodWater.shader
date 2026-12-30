// Вода затопленных улиц (Raid/Flood/FloodWater.cs). Земля под ней плоская: глубина каждой точки приходит из сетки (uv.x — сколько метров
// воды при полном разливе, меньше нуля — суша), _Drop — на сколько уже спустили. Поэтому берег сам отступает, когда открыт шлюз.
// Поверхность приподнята, чтобы закрыть ноги, но не выше _Rise, а к берегу опускается до земли.
// Мелко — светлая и прозрачная, глубоко — тёмная: где не пройти, видно сразу. Без отражений и без чтения экрана: для слабых телефонов.
Shader "SurvivalLife/FloodWater"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R waves, G ripples, B blotches)", 2D) = "gray" {}
        _Shallow ("Shallow", Color) = (0.13, 0.27, 0.27, 1)
        _Deep ("Deep", Color) = (0.018, 0.062, 0.085, 1)
        _Sky ("Reflected sky", Color) = (0.48, 0.58, 0.62, 1)
        _Foam ("Shore line and rings", Color) = (0.62, 0.72, 0.70, 1)
        _Mud ("Wet ground left behind", Color) = (0.050, 0.043, 0.034, 1)
        _Drop ("Drained, m", Float) = 0
        _Rise ("Surface above the ground, m", Float) = 0.42
        _DeepFrom ("Deep from, m", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Sky, _Foam, _Mud;
                float _Drop, _Rise, _DeepFrom;
            CBUFFER_END
            #include "Assets/_Project/Art/Models/Props/JunkGround/GroundLight.hlsl"
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);

            // Кто сейчас стоит в воде: круги вокруг ног (FloodWater.cs). xy — место, z — насколько быстро идёт, 0…1
            #define FLOOD_MEN 8
            float _SLFloodCount;
            float4 _SLFloodMan[FLOOD_MEN];

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 bed : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionWS.y += 0.03 + clamp(input.uv.x - _Drop, 0, _Rise);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.bed = float2(input.uv.x, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                half3 still = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 9.7 + float2(0.37, 0.11)).rgb;
                half3 slow = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 12 + float2(0.006, 0.004) * _Time.y).rgb;
                half3 fast = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p.yx / 5.3 - float2(0.013, 0.008) * _Time.y).rgb;

                float full = i.bed.x + (still.b - 0.5) * 0.30 * saturate(1.2 - i.bed.x);
                float d = full - _Drop;
                clip(max(d, min(full, 0.45 - d)) + 0.22); // суша, где воды не было

                half body = smoothstep(0.0, 0.03, d), deep = smoothstep(_DeepFrom - 0.28, _DeepFrom + 0.05, d);
                half3 c = lerp(_Shallow.rgb, _Deep.rgb, deep) * (0.80 + 0.45 * still.g);
                half alpha = lerp(0.52 + 0.30 * saturate(d * 2), 0.97, deep);

                half wave = slow.r * 0.6 + fast.r * 0.4;
                // Крупные пятна разной густоты: без них на открытой воде виден повтор узора
                half patches = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p.yx / 47 + float2(0.21, 0.63)).b;
                c = lerp(c, _Sky.rgb * lerp(0.62, 0.40, deep), smoothstep(0.52, 0.80, wave) * lerp(0.26, 0.05 + 0.22 * patches, deep));
                half glint = wave + (fast.g - 0.45) * 0.22; // тонкие светлые штрихи, как в комиксе
                half line1 = smoothstep(0.66, 0.69, glint) * (1 - smoothstep(0.695, 0.73, glint)) * smoothstep(0.48, 0.66, slow.g);
                c = lerp(c, _Sky.rgb, line1 * lerp(0.42, 0.26, deep));

                half shore = saturate(1 - abs(d - 0.075 - 0.035 * sin(_Time.y * 0.9 + slow.g * 14)) / 0.032);
                half rings = 0;
                for (int k = 0; k < (int)_SLFloodCount; k++)
                {
                    float2 to = p - _SLFloodMan[k].xy;
                    float r = length(to);
                    if (r < 2.2)
                    {
                        half wide = 1 - r / 2.2;
                        half run = saturate(1 - abs(frac(r * 1.25 - _Time.y * 1.3) - 0.5) / 0.11) * wide * _SLFloodMan[k].z;
                        half feet = saturate(1 - abs(r - 0.42 - 0.05 * fast.g) / 0.06) * 0.8;
                        rings = max(rings, max(run, feet));
                    }
                }
                half foam = max(shore * 0.75, rings * (1 - deep * 0.6));
                c = lerp(c, _Foam.rgb, foam);
                alpha = max(alpha, foam * 0.9);

                // Мокрая земля: полоска у берега и всё дно, которое открылось
                half wet = max(smoothstep(-0.16, 0.0, d), step(0.0, full) * 0.85) * (0.50 + 0.25 * still.g);
                c = lerp(_Mud.rgb, c, body);
                alpha = lerp(wet, alpha, body);
                return half4(GroundLight(c, i.positionWS, i.positionCS, i.bed.y), alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
