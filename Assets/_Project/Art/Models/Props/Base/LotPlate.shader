// Участок базы: утоптанная земля с рваным краем вместо цветной плиты. Цвет состояния приходит в _BaseColor (BuildingLot), по нему
// шейдер выбирает вид: свободный — разрыхлённая земля и меловая линия с колышками, занятый — плотная земля, закрытый — почти трава,
// стройка, выбор и подсветка — цветная линия и подкраска земли.
Shader "SurvivalLife/LotPlate"
{
    Properties
    {
        [NoScaleOffset] _Dirt ("Dirt (A height)", 2D) = "gray" {}
        _BaseColor ("State colour", Color) = (0.78, 0.72, 0.55, 1)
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
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            #include "Assets/_Project/Art/Models/Props/JunkGround/GroundLight.hlsl"
            TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 plate : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float2 size = float2(length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20)), length(float3(UNITY_MATRIX_M._m02, UNITY_MATRIX_M._m12, UNITY_MATRIX_M._m22)));
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionWS.y = 0.02;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.plate = float4(input.positionOS.xz * size, size * 0.5);
                if (input.normalOS.y < 0.5) o.positionCS = float4(2, 2, 2, 1); // видна только верхняя грань
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 dirt = SAMPLE_TEXTURE2D(_Dirt, sampler_Dirt, i.positionWS.xz / 7.0);
                half blotch = SAMPLE_TEXTURE2D(_Dirt, sampler_Dirt, i.positionWS.zx / 23.0).a;
                float2 edge = i.plate.zw - abs(i.plate.xy);
                half inside = min(edge.x, edge.y);
                inside = min(inside, 0.55 - length(max(0.55 - edge, 0))); // скруглённые углы

                half3 state = sqrt(_BaseColor.rgb);
                half top = max(state.r, max(state.g, state.b)), sat = top - min(state.r, min(state.g, state.b));
                half alarm = smoothstep(0.36, 0.52, sat);                    // стройка, выбран, можно поставить
                half open = smoothstep(0.50, 0.66, top) * (1 - alarm);        // свободен или герой рядом
                half closed = 1 - smoothstep(0.30, 0.38, top);

                half body = smoothstep(0.15, 0.24, inside + (dirt.a - 0.5) * 0.5 + (blotch - 0.5) * 0.6);
                half rake = 0.90 + 0.10 * smoothstep(-0.35, 0.05, sin(i.plate.y * 13.0 + blotch * 4.0 + dirt.a * 1.5));
                half built = saturate(1 - open - closed - alarm);
                half3 c = dirt.rgb * lerp(0.86, 1.16 * rake, open) * lerp(0.92, 1.08, blotch);
                c *= 1 - 0.38 * built * smoothstep(0.15, 0.60, inside);      // земля у стен темнее: постройка стоит, а не парит
                c = lerp(c, c * 0.45 + _BaseColor.rgb * 0.40, alarm * 0.75);
                half alpha = body * lerp(0.94, 0.40, closed);

                half cord = smoothstep(0.075, 0.045, abs(inside - 0.20)) * smoothstep(0.22, 0.42, dirt.a + 0.25 * alarm) * max(open * 0.72, alarm * 0.95);
                half3 cordColour = lerp(half3(0.62, 0.56, 0.42), _BaseColor.rgb * 1.15, alarm);
                c = lerp(c, cordColour, cord);
                alpha = max(alpha, cord);
                float2 corner = abs(edge - 0.24);
                half peg = step(max(corner.x, corner.y), 0.085) * saturate(open + alarm);
                c = lerp(c, half3(0.30, 0.20, 0.11), peg);
                alpha = max(alpha, peg);
                half cover = dirt.a * 0.45 + 0.30 * open + 0.55 * alarm;
                c = SeasonGround(c, cover);
                // Снег засыпает землю, но не разметку: верёвка с колышками и подсветка видны и зимой
                half snow = smoothstep(0.0, 0.45, _SLSeason.a * 1.45 - cover);
                c = lerp(c, c * 0.35 + _BaseColor.rgb * 0.50, alarm * 0.75 * snow);
                c = lerp(c, lerp(half3(0.26, 0.20, 0.13), _BaseColor.rgb * 1.15, alarm), cord * snow);
                c = lerp(c, half3(0.30, 0.20, 0.11), peg * snow);
                half3 lit = GroundLight(c, i.positionWS, i.positionCS, i.fog);
                lit += _BaseColor.rgb * alarm * (0.10 * body + 0.35 * cord); // выбор места виден и ночью
                return half4(lit, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
