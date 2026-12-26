// Силуэт персонажа сквозь стены: рисуется только там, где персонажа закрывает что-то ближе к камере
// (ZTest Greater) и это не сам персонаж и не другой: видимых помечает SilhouetteMark.shader.
// Материалы создаёт Visual/SeeThroughController (герой — синий, зомби в зоне видимости героя — красный).
// Лежит в Resources, чтобы шейдер попал в сборку.
Shader "SurvivalLife/Silhouette"
{
    Properties
    {
        _SilhouetteColor ("Color", Color) = (0.3, 0.6, 1, 0.55)
        _Bias ("Shift to camera, m", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Greater
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            // Не поверх видимого героя (1) и видимых персонажей (8, ставит SilhouetteMark). Закрашенное место
            // помечаем тоже: руки поверх тела не делают силуэт гуще
            Stencil { Ref 0 ReadMask 9 WriteMask 8 Comp Equal Pass Invert }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SilhouetteColor;
                float _Bias;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // К камере на 0.5 м (у огромных боссов больше): силуэт виден, только если преграда заметно ближе (стена, а не своя рука)
                positionWS += normalize(GetCameraPositionWS() - positionWS) * _Bias;
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return _SilhouetteColor;
            }
            ENDHLSL
        }
    }
}
