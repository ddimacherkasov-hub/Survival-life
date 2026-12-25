// Дымка за краем карты (SceneLook): внутри ограды её нет, дальше предметы и земля постепенно уходят в цвет воздуха.
#ifndef SURVIVAL_HAZE
#define SURVIVAL_HAZE
float4 _SLHazeArea;  // xy — центр карты (X, Z), zw — половина размера
half4 _SLHazeColor;  // a — самая большая густота, ноль = дымки нет
float4 _SLHazeRange; // x — где начинается, y — где самая густая, м от ограды

half HazeAmount(float3 positionWS)
{
    float beyond = length(max(abs(positionWS.xz - _SLHazeArea.xy) - _SLHazeArea.zw, 0));
    return _SLHazeColor.a * smoothstep(_SLHazeRange.x, max(_SLHazeRange.y, _SLHazeRange.x + 0.01), beyond);
}

half3 SceneHaze(half3 color, float3 positionWS) { return lerp(color, _SLHazeColor.rgb, HazeAmount(positionWS)); }
#endif
