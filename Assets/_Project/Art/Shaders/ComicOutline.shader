// Экранные контуры «тушью» (стиль графической новеллы): по скачкам глубины и нормалей рисует тёмные линии
// по силуэтам и крупным изломам всех непрозрачных объектов. Ставится в рендерер меню
// Survival Life → Graphics → Setup Comic Style (Full Screen Pass, перед прозрачными — частицы без контуров).
// На низком качестве графики выключается глобально (_ComicOutlineOff = 1, GameSettings).
Shader "SurvivalLife/ComicOutline"
{
    Properties
    {
        _OutlineColor ("Ink Color", Color) = (0.07, 0.05, 0.05, 1)
        _Thickness ("Thickness (pixels)", Range(0.5, 4)) = 1.3
        _DepthSensitivity ("Depth Sensitivity", Range(0, 5)) = 1
        _NormalSensitivity ("Normal Sensitivity", Range(0, 5)) = 1
        _FadeDistance ("Fade Distance (m)", Float) = 80
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "ComicOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            half4 _OutlineColor;
            float _Thickness;
            float _DepthSensitivity;
            float _NormalSensitivity;
            float _FadeDistance;
            float _ComicOutlineOff;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_ComicOutlineOff > 0.5)
                {
                    return color;
                }

                float2 texel = _Thickness / _ScreenParams.xy;
                float depth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float3 normal = SampleSceneNormals(uv);

                float2 offsets[4] = { float2(texel.x, 0), float2(-texel.x, 0), float2(0, texel.y), float2(0, -texel.y) };
                float depthEdge = 0;
                float normalEdge = 0;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float d = LinearEyeDepth(SampleSceneDepth(uv + offsets[i]), _ZBufferParams);
                    depthEdge = max(depthEdge, abs(d - depth) / max(depth, 0.001));
                    float3 n = SampleSceneNormals(uv + offsets[i]);
                    normalEdge = max(normalEdge, 1.0 - saturate(dot(n, normal)));
                }

                float edge = saturate(smoothstep(0.015, 0.05, depthEdge * _DepthSensitivity) +
                                      smoothstep(0.2, 0.4, normalEdge * _NormalSensitivity));
                edge *= saturate(1.0 - depth / max(_FadeDistance, 1.0)) * 0.7 + 0.3;
                return half4(lerp(color.rgb, _OutlineColor.rgb, edge * _OutlineColor.a), color.a);
            }
            ENDHLSL
        }
    }
}
