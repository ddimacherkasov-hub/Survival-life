Shader "SurvivalLife/Props/ExitFlag"
{
    // Флажок выхода: свет как у остальных предметов локаций (ChainFence.shader), плюс карта нормалей и ветер в вершинах.
    // Цвет вершин: rgb — тень в складках, a — как далеко точка ткани от древка (0 — не качается).
    // Сдвиг один и тот же во всех проходах, поэтому тень качается вместе с тканью. Фаза берётся из места предмета: разные выходы качаются не в такт.
    Properties
    {
        [MainTexture] _BaseMap("Painted color", 2D) = "white" {}
        [NoScaleOffset][Normal] _BumpMap("Normals", 2D) = "bump" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _BumpScale("Normal strength", Range(0,2)) = 1
        _Cutoff("Alpha clip", Range(0,1)) = 0.4
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha clip", Float) = 0
        _Exposure("Exposure", Range(0.5,2)) = 1.01
        _Wrap("Diffuse wrap", Range(0,1)) = 0.3
        _Rim("Edge light", Range(0,0.5)) = 0.05
        _Through("Light through cloth", Range(0,1)) = 0
        _Sway("Sway, metres", Range(0,0.4)) = 0
        _Wind("Wind (world x, z)", Vector) = (0.35, 0.2, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull [_Cull]
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            half4 _SLFill; // SceneLook: сдвиг заполняющего света и глубина теней, ноль = как раньше
            half4 _SLSeason; // BaseLook: a — снег на верхних гранях, ноль = без снега
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Wind;
                half4 _BaseColor;
                half _Cutoff, _BumpScale, _Through;
                float _Exposure, _Wrap, _Rim, _Sway;
            CBUFFER_END

            // Волна бежит по ткани от древка к краю; край ещё и медленно ходит по ветру и приподнимается.
            float3 Blow(float3 world, half far, inout float3 normal)
            {
                float2 wind = normalize(_Wind.xy + float2(1e-4, 0));
                float3 across = normalize(float3(-wind.y * 0.55 + wind.x * 0.45, 0, wind.x * 0.55 + wind.y * 0.45));
                float t = _Time.y, phase = dot(float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23), float2(0.73, 1.31));
                float gust = 0.72 + 0.28 * sin(t * 0.57 + phase * 1.7);
                float amount = far * sqrt(far) * _Sway * gust;
                float a = t * 3.3 - far * 6.5 + phase, b = t * 5.7 - far * 11 + phase * 2.1 + world.y * 3;
                world += across * (amount * (sin(a) * 0.62 + sin(b) * 0.24));
                world.xz += wind * (amount * 0.5 * sin(t * 0.9 + phase));
                world.y += amount * 0.4 * sin(t * 1.25 + phase * 1.3);
                normal = normalize(normal + float3(wind.x, 0, wind.y) * (amount * (cos(a) * 4.2 + cos(b) * 2.4) * dot(normal, across)));
                return world;
            }

            half4 Albedo(float2 uv)
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(c.a - _Cutoff);
                #endif
                return c;
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            // Модель заслонила героя: снять метку «герой виден» (как у остальных предметов), иначе RaidSilhouette его здесь не рисует.
            Stencil { Ref 0 WriteMask 1 Comp Always Pass Replace }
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
                float3 pos : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 norm : TEXCOORD1;
                float4 tang : TEXCOORD2;
                float3 uvFog : TEXCOORD3;
                half3 color : TEXCOORD4;
            };
            Varyings Vert(Attributes a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Varyings o;
                o.norm = TransformObjectToWorldNormal(a.normal);
                o.world = Blow(TransformObjectToWorld(a.pos), a.color.a, o.norm);
                o.clipPos = TransformWorldToHClip(o.world);
                o.tang = float4(TransformObjectToWorldDir(a.tangent.xyz), a.tangent.w * GetOddNegativeScale());
                o.uvFog = float3(TRANSFORM_TEX(a.uv, _BaseMap), ComputeFogFactor(o.clipPos.z));
                o.color = a.color.rgb;
                return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 paint = Albedo(i.uvFog.xy).rgb * i.color;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uvFog.xy), _BumpScale);
                float3 n = normalize(i.norm), t = normalize(i.tang.xyz - n * dot(i.tang.xyz, n));
                n = normalize(t * bump.x + cross(n, t) * i.tang.w * bump.y + n * bump.z) * IS_FRONT_VFACE(face, 1, -1);
                paint = lerp(paint, half3(.46,.51,.59), _SLSeason.a * .85 * smoothstep(.45, .85, n.y));
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.world));
                float facing = dot(n, key.direction);
                half diffuse = max(saturate((facing + _Wrap) / (1 + _Wrap)), saturate(-facing) * _Through); // тонкая ткань светится насквозь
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
                return half4(SceneHaze(MixFog(color, i.uvFog.z), i.world), 1);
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
            struct Attributes { float3 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 clipPos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Varyings o;
                float3 normal = TransformObjectToWorldNormal(a.normal);
                float3 world = Blow(TransformObjectToWorld(a.pos), a.color.a, normal);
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
            half4 Frag(Varyings i) : SV_Target { Albedo(i.uv); return 0; }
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
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 clipPos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Varyings o; float3 n = float3(0, 1, 0);
                o.clipPos = TransformWorldToHClip(Blow(TransformObjectToWorld(a.pos), a.color.a, n)); o.uv = TRANSFORM_TEX(a.uv, _BaseMap); return o;
            }
            half4 Frag(Varyings i) : SV_Target { Albedo(i.uv); return 0; }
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
            struct Attributes { float3 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 clipPos : SV_POSITION; float2 uv : TEXCOORD0; float3 norm : TEXCOORD1; };
            Varyings Vert(Attributes a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Varyings o; o.norm = TransformObjectToWorldNormal(a.normal);
                o.clipPos = TransformWorldToHClip(Blow(TransformObjectToWorld(a.pos), a.color.a, o.norm)); o.uv = TRANSFORM_TEX(a.uv, _BaseMap); return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                Albedo(i.uv);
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
