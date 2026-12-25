Shader "SurvivalLife/Props/SchoolBusPaint"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted color", 2D) = "white" {}
        _Coat("Enamel RGB and coverage", Vector) = (1,1,1,0)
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
            #include "Assets/_Project/Art/Shaders/Haze.hlsl"
            #include "Assets/_Project/Art/Shaders/HeroLamp.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);
            half4 _SLFill; // SceneLook: сдвиг заполняющего света и глубина теней, ноль = как раньше
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _EmissionColor;
                half4 _Coat;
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
                float3 localPos : TEXCOORD6;
                #if defined(_NORMALMAP)
                    float4 tangent : TEXCOORD4;
                #endif
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, float4 tangent : TANGENT)
            {
                Varyings o;
                o.localPos = pos;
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
                // The three LOD meshes share the same local axes, with the nose at negative Z.
                // Preserve tyres, glass and dark trim. Carry the fine rust and grime through the coat.
                half y = i.localPos.y;
                half lum = dot(paint, half3(.24,.67,.09));
                half roof = smoothstep(2.62h,2.96h,y);
                half panel = smoothstep(.54h,.9h,y);
                half warm = smoothstep(.005h,.036h,paint.r-paint.b);
                half glass = smoothstep(1.76h,1.94h,y)*(1.0h-smoothstep(2.55h,2.78h,y));
                half trim = smoothstep(4.89h,5.06h,-i.localPos.z)*(1.0h-smoothstep(1.08h,1.28h,y));
                half cabin = (1.0h-smoothstep(.94h,1.15h,abs(i.localPos.x))) * (1.0h-smoothstep(2.52h,2.87h,y));
                cabin *= smoothstep(-3.87h,-3.54h,i.localPos.z)*(1.0h-smoothstep(4.8h,5.1h,i.localPos.z));
                half yellow = smoothstep(.14h,.54h,(paint.r-paint.b)/max(.025h,paint.r));
                half mask = smoothstep(.038h,.115h,lum+roof*.021h)*panel;
                mask *= lerp(warm,1.0h,roof*.85h)*(1.0h-glass*(1.0h-yellow));
                mask *= (1.0h-max(trim,cabin)) * lerp(yellow,1.0h,roof);
                half3 enamel = (lum + .017h)*_Coat.rgb;
                paint = lerp(paint,enamel,mask*_Coat.a);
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
                fill *= 1 + _SLFill.rgb;
                half3 light = fill + key.color * diffuse * lerp(.55 * (1 - _SLFill.a), 1, key.shadowAttenuation);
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
                return half4(SceneHaze(MixFog(color, i.fog), i.world),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

