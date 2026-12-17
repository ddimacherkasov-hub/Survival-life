using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// События радиовышки (этап 8.3): как часто ловится сигнал и какие бывают. Data/RadioEvents/RadioEventSettings.asset.
    /// Дизайн — Docs/03_Story/Story_and_Quests.md.
    /// </summary>
    [CreateAssetMenu(fileName = "RadioEventSettings", menuName = "Survival Life/Radio Event Settings")]
    public class RadioEventSettings : ScriptableObject
    {
        [Tooltip("Первый сигнал — через столько часов после постройки вышки")]
        [Min(0f)] public float firstSignalHours = 0.5f;
        [Tooltip("Дальше — раз в столько часов (случайно в пределах)")]
        [Min(0.1f)] public float minIntervalHours = 6f;
        [Min(0.1f)] public float maxIntervalHours = 10f;
        [Tooltip("Ранение на задании: меньше шанс за очко меткости и силы (с вещами)")]
        [Min(0f)] public float injuryPerStat = 0.02f;
        [Range(0f, 1f)] public float minInjuryChance = 0.05f;
        [Tooltip("Раненый приносит эту долю награды (спасённые приходят всё равно)")]
        [Range(0f, 1f)] public float injuredRewardFactor = 0.5f;
        [Tooltip("Сколько часов раненый лежит")]
        [Min(0f)] public float injuryHours = 12f;
        public float injuryMood = 15f;

        public List<RadioEventData> events = new List<RadioEventData>();

        public RadioEventData GetById(string id) => events.Find(e => e != null && e.id == id);
    }
}
