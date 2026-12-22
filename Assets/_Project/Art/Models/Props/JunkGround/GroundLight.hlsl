// Свет для земли и наклеек: та же ступенька «свет / тень», что в Toon.shader, но нормаль всегда вверх — дешевле.
#ifndef SURVIVAL_GROUND_LIGHT
#define SURVIVAL_GROUND_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

half4 _SLFill; // SceneLook: ноль = тени как раньше

half3 GroundLight(half3 albedo, float3 positionWS, float4 positionCS, half fogFactor)
{
    const half3 up = half3(0, 1, 0);
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalWS = up;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    half4 shadowMask = half4(1, 1, 1, 1);
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, shadowMask);
    half lit = smoothstep(0.02, 0.08, sun.direction.y) * smoothstep(0.35, 0.65, sun.shadowAttenuation);
    half3 ambient = SampleSH(up) * 0.35;
    half3 color = albedo * lerp(lerp(half3(0.45, 0.36, 0.38), half3(0.50, 0.55, 0.74), _SLFill.a) * (sun.color * 0.35 + ambient), sun.color + ambient, lit);
#if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light light = GetAdditionalLight(lightIndex, positionWS, shadowMask);
        color += albedo * light.color * (light.distanceAttenuation * light.shadowAttenuation * smoothstep(0.0, 0.15, light.direction.y));
    LIGHT_LOOP_END
#endif
    return MixFog(color, fogFactor);
}
#endif
