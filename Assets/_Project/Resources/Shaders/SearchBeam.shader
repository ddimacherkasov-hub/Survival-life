// Луч прожектора (Raid/Searchlight.cs): пятно на земле и столб света. Яркость лежит в вершинах, цвет — в материале.
Shader "SurvivalLife/SearchBeam"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+15" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest LEqual ZWrite Off Cull Off Offset -1, -1
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half power : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.power = input.color.a;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(_BeamColor.rgb * input.power, 1);
            }
            ENDHLSL
        }
    }
}
