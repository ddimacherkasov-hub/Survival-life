// Метка «здесь персонаж виден»: ставится перед силуэтами (Silhouette.shader) на всех, кто рядом с героем.
// Силуэт на помеченных местах не рисуется, поэтому враг не просвечивает красным сквозь себя, соседа или своё оружие.
// Цвет и глубину не трогает. Бит 3 трафарета (8); бит 0 — «виден герой» (GraphicsLab/Studio.shader).
// Лежит в Resources, чтобы шейдер попал в сборку. Материал создаёт Visual/SeeThroughController.
Shader "SurvivalLife/SilhouetteMark"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+9" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Mark"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest LEqual
            ZWrite Off
            Cull Off
            ColorMask 0
            Stencil { Ref 8 WriteMask 8 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // Чуть к камере: тело уже в глубине, без запаса метка мерцала бы на нём же
                positionWS += GetWorldSpaceNormalizeViewDir(positionWS) * 0.06;
                return TransformWorldToHClip(positionWS);
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
