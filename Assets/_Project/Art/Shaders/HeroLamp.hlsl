// Фонарь героя ночью (Raid/HeroLamp.cs): один на всю сцену и без лимита источников света на предмет — иначе на телефоне
// большая земля могла бы остаться без него. Край луча ровный, как всё в комикс-стиле. Стены и машины луч не пропускают:
// скрипт меряет лучами, как далеко видно в каждую сторону.
#ifndef SURVIVAL_HERO_LAMP
#define SURVIVAL_HERO_LAMP
#define HERO_LAMP_RAYS 32
half4 _SLDark;       // насколько темнее заполняющий свет на людях, зомби и вещах (Studio.shader) ночью и в непогоду; ноль = как раньше
float4 _SLLampPos;   // xyz — лампа, w — дальность; ноль = фонаря нет
float4 _SLLampDir;   // xy — куда светит по земле (X, Z), z — половина угла в радианах, w — радиус света вокруг героя
half4 _SLLampColor;  // rgb — цвет и сила, a — сила света вокруг героя (доля)
float _SLLampReach[HERO_LAMP_RAYS]; // докуда достаёт луч: от левого края к правому, м

// Фонари на карте ночью (Raid/NightLamps.cs): ближайшие к герою. Днём и там, где их нет, счётчик — ноль
#define NIGHT_LAMPS 12
float _SLNightCount;
float4 _SLNightPlace[NIGHT_LAMPS];  // xyz — лампа, w — радиус пятна
float4 _SLNightTint[NIGHT_LAMPS];   // rgb — цвет и сила
float4 _SLNightAim[NIGHT_LAMPS];    // xy — куда светит прожектор (X, Z), z — косинус половины луча; −2 — светит вокруг
float4 _SLNightBounds[NIGHT_LAMPS]; // докуда доходит: X и Z от, X и Z до

half3 NightLamps(float3 positionWS, float3 normalWS)
{
    half3 light = 0;
    for (int i = 0; i < (int)_SLNightCount; i++)
    {
        float3 way = _SLNightPlace[i].xyz - positionWS;
        float away = max(length(way.xz), 0.01);
        float2 inside = step(_SLNightBounds[i].xy, positionWS.xz) * step(positionWS.xz, _SLNightBounds[i].zw);
        half fade = saturate(1 - away / _SLNightPlace[i].w);
        fade *= 2 - fade;
        half beam = smoothstep(_SLNightAim[i].z, _SLNightAim[i].z + 0.05, dot(-way.xz / away, _SLNightAim[i].xy));
        half facing = 0.12 + 0.88 * saturate(dot(normalWS, normalize(way)) * 1.6);
        light += _SLNightTint[i].rgb * (fade * beam * facing * inside.x * inside.y);
    }
    return light;
}

half3 HeroLamp(float3 positionWS, float3 normalWS)
{
    half3 lamps = _SLNightCount > 0.5 ? NightLamps(positionWS, normalWS) : 0;
    if (_SLLampPos.w <= 0.0)
    {
        return lamps;
    }
    float3 way = _SLLampPos.xyz - positionWS;
    float away = max(length(way.xz), 0.01);
    float2 toPoint = -way.xz / away;
    float side = atan2(_SLLampDir.x * toPoint.y - _SLLampDir.y * toPoint.x, dot(toPoint, _SLLampDir.xy)); // + влево
    float place = (0.5 - 0.5 * side / _SLLampDir.z) * (HERO_LAMP_RAYS - 1);
    int ray = (int)clamp(place, 0, HERO_LAMP_RAYS - 2);
    float reach = lerp(_SLLampReach[ray], _SLLampReach[ray + 1], saturate(place - ray));
    half beam = 1 - smoothstep(0.93, 1.0, abs(side) / _SLLampDir.z);
    beam *= 1 - smoothstep(reach, reach + 0.35, away);
    half fade = saturate(1 - away / _SLLampPos.w);
    beam *= fade * (2 - fade);
    half halo = (1 - smoothstep(0.35, 1.0, away / _SLLampDir.w)) * _SLLampColor.a;
    half facing = smoothstep(0.0, 0.15, dot(normalWS, normalize(way)));
    return lamps + _SLLampColor.rgb * (max(beam, halo) * facing);
}
#endif
