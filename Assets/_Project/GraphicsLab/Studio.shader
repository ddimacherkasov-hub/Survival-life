Shader "SurvivalLife/Lab/Studio"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted color", 2D) = "white" {}
        _Exposure("Exposure", Range(0.5,2)) = 1.12
        _Wrap("Diffuse wrap", Range(0,1)) = 0.55
        _Rim("Edge light", Range(0,0.5)) = 0.14
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _HeroMask("Visible hero stencil", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            Stencil { Ref 1 WriteMask [_HeroMask] Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Exposure, _Wrap, _Rim;
            CBUFFER_END
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 norm : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.norm = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float3 n = normalize(i.norm);
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.world));
                half diffuse = saturate((dot(n, key.direction) + _Wrap) / (1 + _Wrap));
                half3 fill = lerp(half3(.32,.29,.28), half3(.63,.69,.79), n.y * .5 + .5);
                half3 light = fill + key.color * diffuse * lerp(.55, 1, key.shadowAttenuation);
                half rim = pow(1 - saturate(dot(n,v)), 3) * saturate(dot(n, float3(-.72,.69,0)));
                half3 color = paint * light * _Exposure + half3(.72,.85,1) * rim * _Rim;
                return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
