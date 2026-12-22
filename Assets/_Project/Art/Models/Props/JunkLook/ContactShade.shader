// Мягкое затемнение земли у основания предметов: цвет и прозрачность из вершин, без текстур и света.
Shader "SurvivalLife/ContactShade"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+2" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; half4 c : COLOR; };
            struct B { float4 p : SV_POSITION; half4 c : COLOR; };
            B Vert(A i) { B o; o.p = TransformObjectToHClip(i.p.xyz); o.c = i.c; return o; }
            half4 Frag(B i) : SV_Target { return half4(i.c.rgb * i.c.rgb, i.c.a); }
            ENDHLSL
        }
    }
}
