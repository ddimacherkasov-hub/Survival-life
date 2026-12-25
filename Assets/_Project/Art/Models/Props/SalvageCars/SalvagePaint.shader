Shader "SurvivalLife/Props/SalvagePaint"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted color", 2D) = "white" {}
        _BodyTint("Enamel", Color) = (1,1,1,1)
        _Repaint("Repaint", Range(0,1)) = 0
        _Heap("Stack",Float) = 0
        _Weathering("Weathering", Range(0,1)) = 0.5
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
            Cull [_Cull]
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
                half4 _BaseColor, _EmissionColor, _BodyTint;
                half _Repaint, _Weathering, _Heap;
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
                half3 local : TEXCOORD5;
                #if defined(_NORMALMAP)
                    float4 tangent : TEXCOORD4;
                #endif
            };
            Varyings Vert(float3 pos : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, float4 tangent : TANGENT)
            {
                Varyings o;
                o.local = pos;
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
                // Refinish light neutral enamel, retaining the baked rust, glass and rubber.
                half lum = dot(paint, half3(0.24,0.67,0.09));
                half h = i.local.y;
                half z = i.local.z;
                if (_Heap < 0.5)
                {
                    half glass = smoothstep(0.945,1.035,h)*(1.0-smoothstep(1.335,1.405,h));
                    glass *= smoothstep(-1.6,-1.37,z)*(1.0-smoothstep(.965,1.085,z));
                    half oxide = smoothstep(.009,.174,paint.r - paint.b);
                    half fittings = smoothstep(1.94,2.025,abs(z))*(1.0-smoothstep(.675,.785,h));
                    half wheel = smoothstep(0.6,0.8,abs(i.local.x))*(1.0-smoothstep(.37,.52,h));
                    half pillar = smoothstep(.565,.68,abs(i.local.x)) * (1.0-smoothstep(-1.11,-.995,z-.42*(h-1.0)));
                    glass *= 1.0 - pillar;
                    glass *= 1.0 - smoothstep(.36,.49,lum);
                    half enamel = smoothstep(.054,.195,lum) * (1.0-oxide) * (1.0-glass) * (1.0-max(fittings,wheel));
                    half3 colorCoat = lum * _BodyTint.rgb + (paint-lum)*.16;
                    paint = lerp(paint, max(0.0,colorCoat),enamel*_Repaint);
                    paint *= 1.0 - glass * 0.24;
                }
                else
                {
                    half red = smoothstep(.018,.105,paint.r-max(paint.b,paint.g))*smoothstep(1.28,1.86,h);
                    red *= 1.0-smoothstep(.32,.54,lum);
                    half3 colorCoat = (lum+.025)*_BodyTint.rgb*2.25;
                    paint = lerp(paint,colorCoat,red*_Repaint);
                    half cream = smoothstep(.34,.75,lum);
                    paint *= 1.0 - cream * .36;
                }
                paint *= .77+.23*smoothstep(0.0,.64,h);
                half faded = dot(paint,half3(.26,.62,.12));
                paint = lerp(paint, faded*half3(1.10,1.01,0.90),_Weathering*.34);
                paint = paint*(1.0-_Weathering*.16)+half3(.015,.010,.006)*_Weathering;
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
