using System;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>Один пресет графики (Низкое / Среднее / Высокое).</summary>
    [Serializable]
    public class GraphicsPreset
    {
        public string nameKey = "ui.settings.quality.medium";
        [Range(0.5f, 1f)] public float renderScale = 0.8f;
        [Tooltip("Тени по умолчанию для этого пресета (игрок может выключить)")]
        public bool shadows = true;
        [Tooltip("Камера рейда: 30 м до героя, дальний край кадра — около 41 м. Больше — тени грубее")]
        [Min(0f)] public float shadowDistance = 43f;
        [Tooltip("Камера ортографическая: один каскад чётче и дешевле четырёх")]
        [Range(1, 4)] public int shadowCascades = 1;
        [Tooltip("Сглаживание: 1 — нет, 2 / 4 / 8")]
        public int msaa = 1;
        public bool hdr = true;
        [Tooltip("FPS по умолчанию на телефоне (на ПК — 60 / V-Sync)")]
        public int mobileFps = 30;
    }

    /// <summary>
    /// Пресеты графики для настроек. Лежит в Resources/GraphicsPresets.asset (создаёт меню
    /// Survival Life → Create Main Menu Scene). Нет ассета — <see cref="GameSettings"/> берёт значения по умолчанию.
    /// Окончательные цифры подбираются на телефоне.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Graphics Presets", fileName = "GraphicsPresets")]
    public class GraphicsPresets : ScriptableObject
    {
        public const string ResourcePath = "GraphicsPresets";

        public GraphicsPreset low = new GraphicsPreset
        {
            nameKey = "ui.settings.quality.low", renderScale = 0.65f, shadows = false, shadowDistance = 25f,
            shadowCascades = 1, msaa = 1, hdr = false, mobileFps = 30,
        };

        public GraphicsPreset medium = new GraphicsPreset
        {
            nameKey = "ui.settings.quality.medium", renderScale = 0.8f, shadows = true, shadowDistance = 43f,
            shadowCascades = 1, msaa = 2, hdr = true, mobileFps = 30,
        };

        public GraphicsPreset high = new GraphicsPreset
        {
            nameKey = "ui.settings.quality.high", renderScale = 1f, shadows = true, shadowDistance = 43f,
            shadowCascades = 1, msaa = 4, hdr = true, mobileFps = 60,
        };

        public GraphicsPreset Get(int level) => level <= 0 ? low : level == 1 ? medium : high;
    }
}
