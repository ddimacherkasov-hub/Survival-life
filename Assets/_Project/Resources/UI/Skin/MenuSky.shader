// Небо главного меню: закат в духе комикса — плавный верх, рваные полосы облаков с тёмным низом и светлой кромкой, зарево у горизонта
Shader "SurvivalLife/MenuSky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.10, 0.12, 0.22, 1)
        _Middle ("Middle", Color) = (0.44, 0.24, 0.27, 1)
        _Horizon ("Horizon", Color) = (0.98, 0.52, 0.22, 1)
        _Cloud ("Cloud shade", Color) = (0.20, 0.13, 0.19, 1)
        _Rim ("Cloud rim", Color) = (1.0, 0.62, 0.30, 1)
        _Sun ("Glow direction", Vector) = (0.3, 0.06, 1, 0)
        _Noise ("Wear map (R, G)", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Zenith, _Middle, _Horizon, _Cloud, _Rim;
            float4 _Sun;
            sampler2D _Noise;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }

            float cloud(float2 uv)
            {
                return tex2Dlod(_Noise, float4(uv, 0, 0)).g * 0.62 + tex2Dlod(_Noise, float4(uv * 2.7 + 0.31, 0, 0)).g * 0.26
                     + tex2Dlod(_Noise, float4(uv * 6.3 + 0.77, 0, 0)).r * 0.12;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = normalize(_Sun.xyz);
                float h = max(d.y, 0.0);
                half3 col = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(-0.01, 0.12, h));
                col = lerp(col, _Zenith.rgb, smoothstep(0.07, 0.34, h));
                float glow = saturate(dot(normalize(float3(d.x, d.y * 1.6, d.z)), sun));
                col += _Horizon.rgb * (pow(glow, 12.0) * 0.30 + pow(glow, 3.0) * 0.10);

                float2 uv = float2(atan2(d.x, d.z) * 0.30 + _Time.y * 0.0011, h * 1.7);
                float c = cloud(uv), below = cloud(uv - float2(0.0, 0.035)); // край, обращённый к солнцу, светлее
                float band = smoothstep(0.02, 0.07, h) * smoothstep(0.55, 0.20, h);
                float mask = smoothstep(0.52, 0.60, c) * band;
                half rim = smoothstep(0.02, 0.16, c - below) * (0.35 + 0.65 * pow(glow, 2.0));
                half3 body = lerp(lerp(_Cloud.rgb, _Middle.rgb, 0.35), _Cloud.rgb, smoothstep(0.55, 0.80, c));
                col = lerp(col, lerp(body, _Rim.rgb, rim), mask * 0.88);
                return half4(col, 1);
            }
            ENDCG
        }
    }
}
