// Земля рейдовой карты одним материалом: грунт и асфальт (альфа — высота) по карте смешивания.
// Splat: R — колеи и сырая грязь, G — асфальт, B — масло и копоть, A — крупные светлые и тёмные пятна (прячут повтор плитки).
// Три чтения текстур на пиксель, без карт нормалей: рассчитано на слабые телефоны.
Shader "SurvivalLife/Ground"
{
    Properties
    {
        [NoScaleOffset] _Earth ("Earth (A height)", 2D) = "gray" {}
        [NoScaleOffset] _Asphalt ("Asphalt (A height)", 2D) = "gray" {}
        [NoScaleOffset] _Splat ("Splat", 2D) = "black" {}
        _Area ("Area: min X, min Z, size X, size Z", Vector) = (-105, -225, 210, 450)
        _Tile ("Metres per tile: earth, asphalt", Vector) = (10, 9, 0, 0)
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Mud ("Mud Tint", Color) = (0.68, 0.64, 0.61, 1)
        _Oil ("Oil Colour", Color) = (0.13, 0.115, 0.10, 1)
        // край второго слоя: полуширина перехода, вес высоты, тень под краем первого слоя; w — сила крупных пятен
        _Edge ("Edge: half width, height weight, rim shade, patches", Vector) = (0.08, 0.45, 0, 0.2)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Area, _Tile, _Edge;
            half4 _Tint, _Mud, _Oil;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "GroundLight.hlsl"
            TEXTURE2D(_Earth); SAMPLER(sampler_Earth);
            TEXTURE2D(_Asphalt); SAMPLER(sampler_Asphalt);
            TEXTURE2D(_Splat); SAMPLER(sampler_Splat);
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 uv : TEXCOORD1; float2 uvSplat : TEXCOORD2; half fog : TEXCOORD3; };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float4(o.positionWS.xz / _Tile.x, o.positionWS.xz / _Tile.y);
                o.uvSplat = (o.positionWS.xz - _Area.xy) / _Area.zw;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 s = SAMPLE_TEXTURE2D(_Splat, sampler_Splat, i.uvSplat);
                half4 earth = SAMPLE_TEXTURE2D(_Earth, sampler_Earth, i.uv.xy);
                half4 asphalt = SAMPLE_TEXTURE2D(_Asphalt, sampler_Asphalt, i.uv.zw);
                // высота делает край рваным: камешки торчат из грязи, трещины асфальта забиты землёй
                half cut = s.g + (asphalt.a - earth.a) * _Edge.y;
                half road = smoothstep(0.5 - _Edge.x, 0.5 + _Edge.x, cut);
                half height = lerp(earth.a, asphalt.a, road);
                half3 c = lerp(earth.rgb, asphalt.rgb, road);
                half mud = smoothstep(0.25, 0.75, s.r + (0.5 - height) * 0.7);
                c *= lerp(half3(1, 1, 1), _Mud.rgb, mud);
                c *= 1 - _Edge.z * road * (1 - smoothstep(0.5 + _Edge.x, 0.5 + _Edge.x * 7, cut));
                c *= lerp(1 - _Edge.w, 1 + _Edge.w, s.a);
                half oil = smoothstep(0.38, 0.62, s.b + (0.5 - height) * 0.55);
                c = lerp(c, _Oil.rgb * (0.8 + 0.5 * height), oil * 0.86);
                c = SeasonGround(c, height * 0.45 + mud * 0.55 + oil * 0.2);
                return half4(GroundLight(c * _Tint.rgb, i.positionWS, i.positionCS, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(Attributes input) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(input); return TransformObjectToHClip(input.positionOS.xyz); }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        // Нормали для экранных контуров (ComicOutline): ровная земля контуров не даёт
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(Attributes input) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(input); return TransformObjectToHClip(input.positionOS.xyz); }
            half4 Frag() : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
