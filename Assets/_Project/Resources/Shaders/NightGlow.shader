// Фонарь ночью (Raid/NightLamps.cs): мягкое сияние вокруг лампы и слабый столб света под ней.
Shader "SurvivalLife/NightGlow"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest LEqual ZWrite Off Cull Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float4 _GlowShape; // ширина и высота в метрах, лампа выше нижнего края на z; w — есть ли столб света
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 at : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.at = float2((input.uv.x - 0.5) * _GlowShape.x, input.uv.y * _GlowShape.y - _GlowShape.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float away = length(input.at);
                half core = smoothstep(0.34, 0.10, away);
                half halo = saturate(1 - away / (_GlowShape.x * 0.5));
                halo = halo * halo * halo * 0.55;
                float down = saturate(-input.at.y / max(_GlowShape.z, 0.01));
                float half_ = lerp(0.16, _GlowShape.x * 0.42, down);
                half beam = smoothstep(1.0, 0.35, abs(input.at.x) / half_) * step(input.at.y, 0) * (1 - down) * 0.13 * _GlowShape.w;
                return half4(_GlowColor.rgb * (halo + beam) + lerp(_GlowColor.rgb, 1, 0.6) * core, 1);
            }
            ENDHLSL
        }
    }
}
