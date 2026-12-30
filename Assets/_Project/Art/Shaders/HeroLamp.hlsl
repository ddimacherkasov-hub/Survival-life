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

// Тени живых ночью (Raid/NightShade.cs): ближайшие к герою люди и зомби, первый — сам герой. Днём счётчик — ноль
#define SHADE_MEN 10
float _SLShadeCount;
float4 _SLShadeMan[SHADE_MEN];  // xyz — где стоит, w — полуширина тела
float4 _SLShadeLook[SHADE_MEN]; // x — рост, y — насколько видна тень (появляется и гаснет плавно), z — как широко расставлены ноги
half4 _SLShadeRules;            // x — сила теней от ламп (0 — выключены), y — сила пятна под ногами, z — насколько темнее тень от луны

// Сколько света лампы загородили люди: 0 — ничего, 1 — всё. Силуэт — ноги, плечи, голова; чем дальше от тела, тем мягче край
half ManShade(float3 p, float3 lamp, int first)
{
    half shade = 0;
    float2 ray = lamp.xz - p.xz;
    float away = max(length(ray), 0.05);
    ray /= away;
    for (int i = first; i < (int)_SLShadeCount; i++)
    {
        float2 to = _SLShadeMan[i].xz - p.xz;
        float ahead = dot(to, ray);
        half wide = _SLShadeMan[i].w;
        if (ahead < 0 || ahead > away)
        {
            continue;
        }
        half side = abs(to.x * ray.y - to.y * ray.x);
        half high = (lerp(p.y, lamp.y, ahead / away) - _SLShadeMan[i].y) / _SLShadeLook[i].x; // 0 — подошвы, 1 — макушка
        half soft = 0.05 + 0.055 * ahead;
        half body = wide * (0.74 + 0.26 * smoothstep(0.38, 0.6, high) - 0.55 * smoothstep(0.76, 0.88, high));
        half dark = 1 - smoothstep(body - soft * 0.6, body + soft, side);
        half legs = _SLShadeLook[i].z * wide * saturate(1 - high * 2.2); // просвет между ногами
        dark *= smoothstep(legs - soft * 0.6, legs + 0.02, side + 0.02);
        dark *= 1 - smoothstep(0.97, 1.03, high);
        dark *= p.y - _SLShadeMan[i].y > 0.3 && dot(to, to) < 1 ? 0 : 1; // то, что у человека в руках, сам он не затеняет
        dark *= 1 - 0.85 * smoothstep(2.5, 7.0, ahead); // дальше тень тает: стая вплотную не съедает весь луч
        shade = max(shade, dark * _SLShadeLook[i].y);
    }
    return shade * _SLShadeRules.x;
}

// Мягкое пятно под ногами. Множитель к цвету земли
half FeetShade(float3 p)
{
    half shade = 0;
    for (int i = 0; i < (int)_SLShadeCount; i++)
    {
        float2 to = (p.xz - _SLShadeMan[i].xz) / (_SLShadeMan[i].w * 2.1);
        half spot = saturate(1 - dot(to, to));
        shade = max(shade, spot * spot * _SLShadeLook[i].y * step(abs(p.y - _SLShadeMan[i].y), 0.35));
    }
    return 1 - shade * _SLShadeRules.y;
}

// Луна светит слабо, и её тени терялись: ночью место, закрытое от неё, темнее. open — сколько луны доходит
half MoonShade(half open)
{
    return 1 - _SLShadeRules.z * (1 - open);
}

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
        half power = fade * beam * facing * inside.x * inside.y;
        if (_SLNightAim[i].w > 0.5 && power > 0.02) // рядом с этим фонарём есть кто-то живой
        {
            power *= 1 - ManShade(positionWS, _SLNightPlace[i].xyz, 0);
        }
        light += _SLNightTint[i].rgb * power;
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
    half power = max(beam, halo) * facing;
    if (_SLShadeCount > 1.5 && _SLShadeRules.x > 0 && power > 0.02)
    {
        power *= 1 - ManShade(positionWS, _SLLampPos.xyz, 1); // сам герой держит фонарь, его тени от него нет
    }
    return lamps + _SLLampColor.rgb * power;
}
#endif
