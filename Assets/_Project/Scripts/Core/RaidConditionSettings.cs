using System;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>Погода в рейде. Новые — только в конец.</summary>
    public enum RaidWeather
    {
        Clear,
        Rain,
        Fog,
    }

    /// <summary>Условия одного рейда: время суток и погода.</summary>
    public readonly struct RaidCondition
    {
        public readonly bool Night;
        public readonly RaidWeather Weather;

        public RaidCondition(bool night, RaidWeather weather)
        {
            Night = night;
            Weather = weather;
        }

        /// <summary>Обычный ясный день: правила и свет как всегда.</summary>
        public bool IsPlain => !Night && Weather == RaidWeather.Clear;
    }

    /// <summary>Как условие меняет правила рейда. Всё — множители к обычным числам, 1 — без изменений.</summary>
    [Serializable]
    public class RaidRules
    {
        [Tooltip("Как далеко видят зомби и рейдеры")]
        [Range(0.2f, 1.5f)] public float enemySight = 1f;
        [Tooltip("Как далеко враги слышат шум (выстрелы, ящики). Сирен и сигнализаций не касается")]
        [Range(0.2f, 1.5f)] public float enemyHearing = 1f;
        [Tooltip("Дальность автоприцела героя. Боссов он видит как обычно")]
        [Range(0.2f, 1.5f)] public float autoAim = 1f;
        [Tooltip("Сколько зомби на карте")]
        [Range(0.5f, 2f)] public float zombies = 1f;
        [Tooltip("Шанс на лишний предмет в каждом ящике (складывается с навыком «Удача»)")]
        [Range(0f, 1f)] public float extraLoot;

        public static RaidRules Combine(RaidRules a, RaidRules b) => new RaidRules
        {
            enemySight = a.enemySight * b.enemySight,
            enemyHearing = a.enemyHearing * b.enemyHearing,
            autoAim = a.autoAim * b.autoAim,
            zombies = a.zombies * b.zombies,
            extraLoot = Mathf.Clamp01(a.extraLoot + b.extraLoot),
        };
    }

    /// <summary>Как условие меняет свет сцены.</summary>
    [Serializable]
    public class RaidLight
    {
        [Tooltip("Умножается на цвет солнца")]
        public Color sun = Color.white;
        [Tooltip("Умножается на рассеянный свет, землю за оградой и фон")]
        public Color air = Color.white;
        [Tooltip("Тени на моделях: −0.4 = на 40 % темнее. Берётся самое тёмное из условий и локации")]
        public Vector3 fill;
        [Tooltip("Насколько видны падающие тени: 1 — как в ясный день")]
        [Range(0f, 1f)] public float shadows = 1f;
        [Tooltip("Мокрая земля: сдвиг цвета по каналам")]
        public Vector3 ground;
    }

    /// <summary>Помещение, где не идёт дождь.</summary>
    [Serializable]
    public class RaidRoom
    {
        public string locationId;
        public Rect area;
    }

    /// <summary>Шансы погоды в одном сезоне базы, доли от 1; остальное — ясно.</summary>
    [Serializable]
    public class RaidWeatherChance
    {
        [Range(0f, 1f)] public float rain;
        [Range(0f, 1f)] public float fog;
    }

    /// <summary>
    /// Ночь и погода в рейдах: правила, свет, фонарь, шансы по сезонам. Лежит в Resources/RaidConditions.asset.
    /// День или ночь игрок выбирает на сборах, погоду решает <c>GameSession.RaidForecast</c>.
    /// </summary>
    [CreateAssetMenu(fileName = "RaidConditions", menuName = "Survival Life/Raid Conditions")]
    public class RaidConditionSettings : ScriptableObject
    {
        public const string ResourcePath = "RaidConditions";

        [Tooltip("id локаций, где всегда ясный день (первая — чтобы новичок спокойно разобрался)")]
        public string[] alwaysPlain = { "farm_outskirts" };
        [Tooltip("Весна, лето, осень, зима")]
        public RaidWeatherChance[] seasons =
        {
            new RaidWeatherChance { rain = 0.35f, fog = 0.15f },
            new RaidWeatherChance { rain = 0.2f, fog = 0.1f },
            new RaidWeatherChance { rain = 0.35f, fog = 0.25f },
            new RaidWeatherChance { rain = 0f, fog = 0.4f },
        };

        [Header("Правила")]
        public RaidRules nightRules = new RaidRules { enemySight = 0.65f, zombies = 1.25f, extraLoot = 0.35f };
        public RaidRules rainRules = new RaidRules { enemyHearing = 0.6f };
        public RaidRules fogRules = new RaidRules { enemySight = 0.65f, autoAim = 0.7f };

        [Header("Свет")]
        public RaidLight night = new RaidLight
        {
            sun = new Color(0.20f, 0.29f, 0.50f), air = new Color(0.26f, 0.34f, 0.55f), fill = new Vector3(-0.84f, -0.78f, -0.62f),
        };
        public RaidLight rain = new RaidLight
        {
            sun = new Color(0.60f, 0.66f, 0.74f), air = new Color(0.78f, 0.84f, 0.92f), shadows = 0.45f, ground = new Vector3(-0.26f, -0.22f, -0.15f),
        };
        public RaidLight fog = new RaidLight
        {
            sun = new Color(0.70f, 0.73f, 0.76f), air = new Color(0.90f, 0.94f, 0.96f), shadows = 0.45f,
        };

        [Header("Фонарь героя ночью")]
        public Color lampColor = new Color(1.05f, 0.92f, 0.66f);
        [Min(1f)] public float lampRange = 15f;
        [Tooltip("Ширина луча, градусы")]
        [Range(10f, 120f)] public float lampAngle = 56f;
        [Tooltip("Свет вокруг героя: радиус в метрах и сила (доля луча)")]
        public Vector2 lampHalo = new Vector2(4.5f, 0.32f);

        [Header("Тени живых ночью и в непогоду")]
        [Tooltip("Насколько тень от фонарика и столбов закрывает их свет. Выключаются вместе с тенями в настройках графики")]
        [Range(0f, 1f)] public float lampShade = 0.88f;
        [Tooltip("Пятно под ногами ночью: насколько темнее земля")]
        [Range(0f, 1f)] public float feetShade = 0.55f;
        [Tooltip("Пятно под ногами днём в дождь и туман")]
        [Range(0f, 1f)] public float feetShadeDay = 0.35f;
        [Tooltip("Насколько темнее ночью место, закрытое от луны")]
        [Range(0f, 1f)] public float moonShade = 0.5f;

        [Header("Туман и дождь")]
        [Tooltip("Альфа — самая большая густота")]
        public Color fogColor = new Color(0.62f, 0.66f, 0.68f, 0.84f);
        public Color fogNightColor = new Color(0.17f, 0.215f, 0.30f, 0.84f);
        [Tooltip("Чисто до / гуще не будет с, метры от героя")]
        public Vector2 fogRange = new Vector2(5f, 14f);
        public Color rainColor = new Color(0.88f, 0.94f, 1f, 0.5f);
        public Color rainNightColor = new Color(0.66f, 0.76f, 0.90f, 0.42f);
        [Tooltip("Капель разом на низком / среднем / высоком качестве")]
        public Vector3Int rainDrops = new Vector3Int(320, 650, 1000);

        [Tooltip("Полы сцены («Floor_…»), над которыми крыши нет: там дождь идёт. Остальные полы — помещения, в них сухо")]
        public string[] openFloors =
        {
            "Floor_Yard", "Floor_Helipad", "Floor_Loading", "Floor_Track", "Floor_Sign", "Floor_Mark", "Floor_Arena", "Floor_Island",
            "Floor_Trucks", "Floor_Basins", "Floor_Chemicals", "Floor_Pumps", "Floor_Pit", "Floor_Bed",
        };

        [Tooltip("Помещения без своего пола (Свалка): место на карте, X и Z")]
        public RaidRoom[] rooms =
        {
            new RaidRoom { locationId = "junkyard", area = new Rect(34f, -209f, 16f, 10f) }, // контора
            new RaidRoom { locationId = "junkyard", area = new Rect(-18f, -198f, 4f, 4f) },  // будка охраны
            new RaidRoom { locationId = "junkyard", area = new Rect(-91f, -19f, 52f, 22f) },  // гараж
        };

        public bool IsAlwaysPlain(string locationId) => Array.IndexOf(alwaysPlain, locationId) >= 0;

        /// <summary>Погода по жребию 0..1 и номеру сезона (0 — весна).</summary>
        public RaidWeather Pick(int season, float roll)
        {
            if (seasons.Length == 0)
            {
                return RaidWeather.Clear;
            }
            RaidWeatherChance chance = seasons[Mathf.Clamp(season, 0, seasons.Length - 1)];
            return roll < chance.rain ? RaidWeather.Rain : roll < chance.rain + chance.fog ? RaidWeather.Fog : RaidWeather.Clear;
        }

        public RaidRules RulesOf(RaidWeather weather) =>
            weather == RaidWeather.Rain ? rainRules : weather == RaidWeather.Fog ? fogRules : new RaidRules();

        public RaidRules RulesFor(RaidCondition condition) =>
            RaidRules.Combine(condition.Night ? nightRules : new RaidRules(), RulesOf(condition.Weather));
    }
}
