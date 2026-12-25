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
        // Clothes of the camp residents: four parts by mask channels, colour alpha = 1 when dyed (Wardrobe)
        [Toggle(_OUTFIT)] _Outfit("Clothes", Float) = 0
        [NoScaleOffset] _OutfitMask("Cloth parts", 2D) = "black" {}
        [NoScaleOffset] _OutfitPattern("Plaid, stripes, camo, sleeves", 2D) = "black" {}
        _OutfitMean("Mean brightness of the painted parts", Vector) = (0.2,0.2,0.2,0.2)
        _OutfitPatterns("Pattern of the parts, 0 = none", Vector) = (0,0,0,0)
        _OutfitColor0("Part 1", Color) = (1,1,1,0)
        _OutfitColor1("Part 2", Color) = (1,1,1,0)
        _OutfitColor2("Part 3", Color) = (1,1,1,0)
        _OutfitColor3("Part 4", Color) = (1,1,1,0)
        _OutfitSecond0("Part 1 second", Color) = (1,1,1,1)
        _OutfitSecond1("Part 2 second", Color) = (1,1,1,1)
        _OutfitSecond2("Part 3 second", Color) = (1,1,1,1)
        _OutfitSecond3("Part 4 second", Color) = (1,1,1,1)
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
            #pragma shader_feature_local_fragment _OUTFIT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Art/Shaders/HeroLamp.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_OutfitMask);
            TEXTURE2D(_OutfitPattern);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _EmissionColor;
                half _BumpScale;
                float _Exposure, _Wrap, _Rim;
                float4 _OutfitMean, _OutfitPatterns;
                half4 _OutfitColor0, _OutfitColor1, _OutfitColor2, _OutfitColor3;
                half4 _OutfitSecond0, _OutfitSecond1, _OutfitSecond2, _OutfitSecond3;
            CBUFFER_END
            #if defined(_OUTFIT)
                // The new cloth keeps the painted folds and dirt: brightness relative to the mean of this part.
                half3 Dye(half3 color, float shade, half amount, half4 first, half4 second, float pattern, half4 patterns)
                {
                    half woven = dot(patterns, half4(abs(pattern - float4(1,2,3,4)) < .5));
                    shade = min(shade > 1 ? 1 + (shade - 1) * .6 : shade, 1.7);
                    return lerp(color, lerp(first.rgb, second.rgb, woven) * shade, amount * first.a);
                }
                half3 Outfit(half3 color, float2 uv)
                {
                    half4 parts = SAMPLE_TEXTURE2D(_OutfitMask, sampler_BaseMap, uv);
                    half4 patterns = SAMPLE_TEXTURE2D(_OutfitPattern, sampler_BaseMap, uv);
                    float4 shade = dot(color, half3(.2126,.7152,.0722)) / _OutfitMean;
                    color = Dye(color, shade.x, parts.x, _OutfitColor0, _OutfitSecond0, _OutfitPatterns.x, patterns);
                    color = Dye(color, shade.y, parts.y, _OutfitColor1, _OutfitSecond1, _OutfitPatterns.y, patterns);
                    color = Dye(color, shade.z, parts.z, _OutfitColor2, _OutfitSecond2, _OutfitPatterns.z, patterns);
                    return Dye(color, shade.w, parts.w, _OutfitColor3, _OutfitSecond3, _OutfitPatterns.w, patterns);
                }
            #endif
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
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                #if defined(_OUTFIT)
                    paint = Outfit(paint, i.uv);
                #endif
                paint *= _BaseColor.rgb;
                float3 n = normalize(i.norm);
                #if defined(_NORMALMAP)
                    half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                    float3 bitangent = i.tangent.w * cross(n, i.tangent.xyz);
                    n = normalize(TransformTangentToWorld(normalTS, half3x3(i.tangent.xyz, bitangent, n)));
                #endif
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.world));
                half diffuse = saturate((dot(n, key.direction) + _Wrap) / (1 + _Wrap));
                half3 fill = lerp(half3(.32,.29,.28), half3(.63,.69,.79), n.y * .5 + .5) * (1 - _SLDark.rgb);
                half3 light = fill + key.color * diffuse * lerp(.55, 1, key.shadowAttenuation);
                half rim = pow(1 - saturate(dot(n,v)), 3) * saturate(dot(n, float3(-.72,.69,0)));
                half3 color = paint * light * _Exposure + half3(.72,.85,1) * rim * _Rim;
                color += paint * HeroLamp(i.world, n);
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
