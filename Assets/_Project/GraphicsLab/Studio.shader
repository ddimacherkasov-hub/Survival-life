Shader "SurvivalLife/Lab/Studio"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted color", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal][NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Float) = 1
        [NoScaleOffset] _EmissionMap("Glow Map", 2D) = "black" {}
        [HDR] _EmissionColor("Glow Color", Color) = (0,0,0,1)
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
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _EMISSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _EmissionColor;
                half _BumpScale;
                float _Exposure, _Wrap, _Rim;
            CBUFFER_END
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 norm : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                #if defined(_NORMALMAP)
                    float4 tangent : TEXCOORD4;
                #endif
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, float4 tangent : TANGENT)
            {
                Varyings o;
                o.world = TransformObjectToWorld(pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.norm = TransformObjectToWorldNormal(normal);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.fog = ComputeFogFactor(o.clipPos.z);
                #if defined(_NORMALMAP)
                    o.tangent = float4(TransformObjectToWorldDir(tangent.xyz), tangent.w * GetOddNegativeScale());
                #endif
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                float3 n = normalize(i.norm);
                #if defined(_NORMALMAP)
                    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                    float3 bitangent = i.tangent.w * cross(n, i.tangent.xyz);
                    n = normalize(TransformTangentToWorld(normalTS, half3x3(i.tangent.xyz, bitangent, n)));
                #endif
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.world));
                half diffuse = saturate((dot(n, key.direction) + _Wrap) / (1 + _Wrap));
                half3 fill = lerp(half3(.32,.29,.28), half3(.63,.69,.79), n.y * .5 + .5);
                half3 light = fill + key.color * diffuse * lerp(.55, 1, key.shadowAttenuation);
                half rim = pow(1 - saturate(dot(n,v)), 3) * saturate(dot(n, float3(-.72,.69,0)));
                half3 color = paint * light * _Exposure + half3(.72,.85,1) * rim * _Rim;
                // Preserve local light from campfires and flashes on the painted characters.
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clipPos);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light extra = GetAdditionalLight(lightIndex, i.world, half4(1,1,1,1));
                        color += paint * extra.color * extra.distanceAttenuation * extra.shadowAttenuation
                                 * saturate(dot(n, extra.direction));
                    LIGHT_LOOP_END
                #endif
                #if defined(_EMISSION)
                    color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                #endif
                return half4(MixFog(color, i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
