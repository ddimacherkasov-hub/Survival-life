Shader "SurvivalLife/RaidSilhouette"
{
    Properties
    {
        _SilhouetteColor ("Color", Color) = (0.35,0.65,1,0.55)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "HiddenHero"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZTest Greater
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha

            // Studio marks the visible pixels with bit 0. Mark the hidden ones after
            // their first blend too, so overlapping limbs do not stack opacity.
            Stencil { Ref 0 ReadMask 1 WriteMask 1 Comp Equal Pass Invert }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _SilhouetteColor;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalVS : TEXCOORD0;
            };
            Varyings Vert(float3 p : POSITION, float3 n : NORMAL)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(p);
                // Move along the view axis so the orthographic silhouette stays aligned.
                world += GetWorldSpaceNormalizeViewDir(world) * .025;
                o.positionCS = TransformWorldToHClip(world);
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(n));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalVS);
                half edge = 1 - smoothstep(.08, .62, abs(n.z));
                half light = saturate(.52 + .38 * n.y - .2 * n.x);
                half3 fill = _SilhouetteColor.rgb * (.43 + .65 * light);
                half3 rim = half3(.37,.88,1);
                return half4(lerp(fill,rim,edge),lerp(_SilhouetteColor.a,.95,edge));
            }
            ENDHLSL
        }
    }
}
