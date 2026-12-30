Shader "SurvivalLife/Props/ChainFence"
{
    // Same lighting as the prop studio shader (wrap diffuse, sky fill, edge light), plus
    // vertex colour for the large rust and dirt patches and optional alpha clip for the chain-link mesh.
    Properties
    {
        [HideInInspector] _HeroMask("1: hero silhouette is not drawn over it", Float) = 0
        [MainTexture] _BaseMap("Painted color", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Cutoff("Alpha clip", Range(0,1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha clip", Float) = 0
        _Exposure("Exposure", Range(0.5,2)) = 1.01
        _Wrap("Diffuse wrap", Range(0,1)) = 0.4
        _Rim("Edge light", Range(0,0.5)) = 0.05
        _Snow("Winter snow on top (0 = indoors)", Range(0,1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull [_Cull]
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            half4 _SLFill; // SceneLook: сдвиг заполняющего света и глубина теней, ноль = как раньше
            half4 _SLSeason; // BaseLook: a — снег на верхних гранях, ноль = без снега
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cutoff;
                float _Exposure, _Wrap, _Rim, _Snow;
            CBUFFER_END
            half4 Albedo(float2 uv, half4 vertexColor)
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(c.a - _Cutoff);
                #endif
                // The tint stays in its stored (sRGB) values: a gentler multiplier that keeps thin wire readable.
                c.rgb *= vertexColor.rgb;
                return c;
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            // Модель заслонила героя: снять метку «герой виден» (бит 0, ставит Studio), иначе RaidSilhouette его здесь не рисует.
            Stencil { Ref [_HeroMask] WriteMask 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Art/Shaders/Haze.hlsl"
            #include "Assets/_Project/Art/Shaders/HeroLamp.hlsl"
            struct Attributes
            {
                float3 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 norm : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                half4 color : TEXCOORD4;
            };
            Varyings Vert(Attributes a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Varyings o;
                o.world = TransformObjectToWorld(a.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.norm = TransformObjectToWorldNormal(a.normal);
                o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.clipPos.z);
                o.color = a.color;
                return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 paint = Albedo(i.uv, i.color).rgb;
                float3 n = normalize(i.norm) * IS_FRONT_VFACE(face, 1, -1);
                paint = lerp(paint, half3(.46,.51,.59), _SLSeason.a * _Snow * .85 * smoothstep(.45, .85, n.y));
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.world));
                half diffuse = saturate((dot(n, key.direction) + _Wrap) / (1 + _Wrap));
                half3 fill = lerp(half3(.32,.29,.28), half3(.63,.69,.79), n.y * .5 + .5);
                fill *= 1 + _SLFill.rgb;
                half3 light = fill + key.color * diffuse * lerp(.55 * (1 - _SLFill.a), 1, key.shadowAttenuation);
                half rim = pow(1 - saturate(dot(n,v)), 3) * saturate(dot(n, float3(-.72,.69,0)));
                half3 color = paint * light * _Exposure + half3(.72,.85,1) * rim * _Rim;
                color += paint * HeroLamp(i.world, n);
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
                return half4(SceneHaze(MixFog(color, i.fog), i.world), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float3 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 clipPos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Varyings o;
                float3 world = TransformObjectToWorld(a.pos);
                float3 normal = TransformObjectToWorldNormal(a.normal);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 dir = normalize(_LightPosition - world);
                #else
                    float3 dir = _LightDirection;
                #endif
                o.clipPos = TransformWorldToHClip(ApplyShadowBias(world, normal, dir));
                #if UNITY_REVERSED_Z
                    o.clipPos.z = min(o.clipPos.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.clipPos.z = max(o.clipPos.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { Albedo(i.uv, 1); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 clipPos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Varyings o; o.clipPos = TransformObjectToHClip(a.pos); o.uv = TRANSFORM_TEX(a.uv, _BaseMap); return o;
            }
            half4 Frag(Varyings i) : SV_Target { Albedo(i.uv, 1); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            struct Attributes { float3 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 clipPos : SV_POSITION; float2 uv : TEXCOORD0; float3 norm : TEXCOORD1; };
            Varyings Vert(Attributes a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Varyings o; o.clipPos = TransformObjectToHClip(a.pos); o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                o.norm = TransformObjectToWorldNormal(a.normal); return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                Albedo(i.uv, 1);
                float3 n = normalize(i.norm) * IS_FRONT_VFACE(face, 1, -1);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n);
                    return half4(PackFloat2To888(saturate(oct * .5 + .5)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
