using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Рейдеры на базе (этап 9.1): рост угрозы, гонец у ворот, дань, торг. Часы — реального времени
    /// (налёт — по часам базы). Дизайн — Docs/02_Design/Raiders.md. Меню Survival Life → Create Default Raiders.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Raider Settings", fileName = "RaiderSettings")]
    public class RaiderSettings : ScriptableObject
    {
        [Header("Когда включаются")]
        [Tooltip("Рейдеры замечают лагерь после этого задания (получена награда)")]
        public string requiredQuestId = "act1_garden";

        [Header("Угроза 0–100: рост в реальный час")]
        [Min(0f)] public float threatPerHour = 2f;
        [Tooltip("Ценное на складе (в «единицах», см. ниже) больше этого — угроза растёт быстрее")]
        [Min(1f)] public float wealthThreshold = 30f;
        [Tooltip("Доп. рост, когда ценного вдвое больше порога (и больше)")]
        [Min(0f)] public float wealthThreatPerHour = 3f;
        [Tooltip("Доп. рост, пока идёт радиовещание")]
        [Min(0f)] public float broadcastThreatPerHour = 1f;

        [Header("Что ценное (дань, богатство склада)")]
        public List<ItemCategory> valuableCategories = new List<ItemCategory>
            { ItemCategory.Ammo, ItemCategory.Medical, ItemCategory.Throwable };
        [Tooltip("Ещё ценное, кроме категорий (топливо)")]
        public List<ItemData> extraValuables = new List<ItemData>();
        [Tooltip("Патрон весит меньше аптечки: столько «единиц» богатства за штуку")]
        [Min(0f)] public float ammoWealthWeight = 0.1f;

        [Header("Угроза падает")]
        [Min(0f)] public float payThreatDrop = 30f;
        [Tooltip("За каждого рейдера, убитого в рейде")]
        [Min(0f)] public float killThreatDrop = 1f;
        [Tooltip("Главарь ранен (лагерь рейдеров): угроза в 0 и столько реальных часов тишины — ни роста, ни гонцов, ни налётов")]
        [Min(0f)] public float leaderWoundedPauseHours = 36f;

        [Header("Как показывать")]
        [Tooltip("Ниже — «спокойно», выше — «присматриваются»")]
        [Range(0f, 100f)] public float watchThreshold = 25f;
        [Tooltip("Выше — «злые»")]
        [Range(0f, 100f)] public float angryThreshold = 60f;

        [Header("Гонец у ворот")]
        [Tooltip("Гонцы приходят, когда угроза не ниже")]
        [Range(0f, 100f)] public float envoyThreshold = 40f;
        [Tooltip("Первый гонец — через столько после того, как угроза дошла до порога")]
        [Min(0f)] public float firstEnvoyHours = 0.5f;
        [Min(0.1f)] public float envoyMinHours = 8f;
        [Min(0.1f)] public float envoyMaxHours = 14f;
        [Tooltip("Ждёт ответа (реальные часы); не ответили — отказ")]
        [Min(0.05f)] public float answerHours = 4f;
        [Tooltip("Дань — доля ценного со склада: при угрозе на пороге гонца")]
        [Range(0f, 1f)] public float tributeMin = 0.2f;
        [Tooltip("… и при угрозе 100")]
        [Range(0f, 1f)] public float tributeMax = 0.4f;
        [Tooltip("Дань — не больше стольких видов вещей (самые ценные стопки)")]
        [Min(1)] public int tributeMaxKinds = 4;

        [Header("Торг (смекалка лучшего выжившего в лагере)")]
        [Range(0f, 1f)] public float haggleBaseChance = 0.25f;
        [Range(0f, 0.2f)] public float haggleChancePerWits = 0.06f;
        [Range(0f, 1f)] public float haggleMaxChance = 0.85f;

        [Header("Налёт (расчёт — шаг 9.2)")]
        [Tooltip("После отказа — в этот час базы, не раньше чем через minRaidDelayGameHours")]
        [Range(0f, 24f)] public float raidHour = 12f;
        [Min(0f)] public float minRaidDelayGameHours = 12f;
        [Tooltip("Торг провалился — налёт почти сразу: через столько часов базы")]
        [Min(0f)] public float angryRaidGameHours = 1f;

        public bool IsValuable(ItemData item) =>
            item != null && (valuableCategories.Contains(item.category) || extraValuables.Contains(item));

        /// <summary>«Единицы» богатства за штуку: патроны легче.</summary>
        public float WealthWeight(ItemData item) =>
            !IsValuable(item) ? 0f : item.category == ItemCategory.Ammo ? ammoWealthWeight : 1f;
    }
}
