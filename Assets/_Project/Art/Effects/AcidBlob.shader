// Летящий сгусток кислоты (плевок, снаряд Матки): шар дрожит и вытягивается, внутри светлее, край тёмный, сверху мокрый блик.
Shader "SurvivalLife/AcidBlob"
{
    Properties { _BaseColor ("Colour", Color) = (0.36, 0.62, 0.035, 1) _Wobble ("Wobble", Range(0, 0.5)) = 0.24 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Wobble;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normal : TEXCOORD0; half lump : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                float3 q = input.positionOS.xyz * 2; float t = _Time.y * 9;
                float lump = sin(q.x * 2.9 + t) * sin(q.y * 3.7 - t * 0.8) + 0.6 * sin(q.z * 4.3 + t * 1.3) * sin(q.x * 3.1 - t);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz * (1 + lump * _Wobble * 0.75));
                o.normal = TransformObjectToWorldNormal(input.normalOS);
                o.lump = lump;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal), view = normalize(UNITY_MATRIX_V[2].xyz);
                Light sun = GetMainLight();
                half face = saturate(dot(n, view)), day = saturate(dot(n, sun.direction));
                half3 c = _BaseColor.rgb * lerp(0.30, 1.0, smoothstep(0.15, 0.75, face)) * (0.75 + 0.45 * day);
                c = lerp(c, half3(0.66, 0.88, 0.14), smoothstep(0.55, 1.0, face) * 0.45 + saturate(i.lump) * 0.25);
                half gloss = saturate(dot(n, normalize(view + sun.direction + half3(0, 0.4, 0))));
                c += half3(0.95, 1.0, 0.70) * smoothstep(0.93, 0.97, gloss);
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
