// Главное меню: тёплый свет в окнах. Рисуется вторым материалом поверх модели и светится только там, где на развёртке стекло
Shader "SurvivalLife/MenuWindows"
{
    Properties
    {
        [MainTexture] _BaseMap ("Painted color", 2D) = "black" {}
        [HDR] _Glow ("Light", Color) = (2.1, 0.86, 0.20, 1)
        _Region ("UV region of the glass (min, max)", Vector) = (0, 0, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Glow;
                float4 _Region;
            CBUFFER_END
            struct Varyings { float4 clipPos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.clipPos = TransformObjectToHClip(pos);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half inside = step(_Region.x, i.uv.x) * step(_Region.y, i.uv.y) * step(i.uv.x, _Region.z) * step(i.uv.y, _Region.w);
                half glass = smoothstep(0.015, 0.05, c.b - c.r) * step(c.g * 0.9, c.b) * inside;
                return half4(_Glow.rgb * (0.62 + 0.7 * c.g), glass);
            }
            ENDHLSL
        }
    }
}
