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
        public string requiredQuestId = "act1_first_night"; // до 18.12 — act1_garden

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

        [Header("Разведка лагеря (вылазки выживших, 9.5)")]
        [Tooltip("Шанс, что вернувшийся с вылазки выживший выследил лагерь банды (пока он не найден)")]
        [Range(0f, 1f)] public float scoutBaseChance = 0.1f;
        [Tooltip("+ к шансу за каждое очко меткости и смекалки разведчика")]
        [Range(0f, 0.2f)] public float scoutChancePerStat = 0.015f;
        [Tooltip("+ к шансу за каждый налёт на базу (следы банды свежие)")]
        [Range(0f, 0.5f)] public float scoutChancePerRaid = 0.1f;
        [Tooltip("Потолок шанса")]
        [Range(0f, 1f)] public float scoutMaxChance = 0.6f;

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

        [Header("Чёрный рынок (9.6): гонец вместо дани приносит товар")]
        [Tooltip("Сколько раз подряд надо заплатить дань, чтобы гонец мог прийти торговать")]
        [Min(1)] public int marketMinPaid = 2;
        [Tooltip("Шанс, что такой гонец придёт с товаром, а не за данью")]
        [Range(0f, 1f)] public float marketChance = 0.6f;
        [Tooltip("Сколько разных лотов он приносит")]
        [Min(1)] public int marketOffers = 3;
        [Tooltip("Угроза падает за каждую сделку")]
        [Min(0f)] public float marketDealThreatDrop = 5f;
        [Tooltip("Товар: редкое, чего нет у торговца; курс хуже торговца. id лотов хранятся в сохранениях — не менять")]
        public List<TraderBarter> marketLots = new List<TraderBarter>();

        [Header("Налёт (9.2): когда")]
        [Tooltip("После отказа — в этот час базы, не раньше чем через minRaidDelayGameHours")]
        [Range(0f, 24f)] public float raidHour = 12f;
        [Min(0f)] public float minRaidDelayGameHours = 12f;
        [Tooltip("Торг провалился — налёт почти сразу: через столько часов базы")]
        [Min(0f)] public float angryRaidGameHours = 1f;
        [Tooltip("Бой на базе (вид) — последние столько часов базы перед расчётом")]
        [Min(0f)] public float battleGameHours = 1f;

        [Header("Налёт (9.2): бой на цифрах. Урон по обороне, раны и настроение — как у ночной орды (NightAttackSettings)")]
        [Tooltip("Сила банды = база + угроза × это, ± разброс")]
        [Min(0f)] public float raidBaseStrength = 10f;
        [Min(0f)] public float raidStrengthPerThreat = 0.3f;
        [Tooltip("+ к силе банды за каждого выжившего в лагере (больше людей — больше добычи, больше стволов везут)")]
        [Min(0f)] public float raidStrengthPerSurvivor = 1f;
        [Tooltip("+ к силе банды за каждый уровень турели выше 1-го (гонец видел оборону — везут больше стрелков)")]
        [Min(0f)] public float raidStrengthPerTurretUpgrade = 6f;
        [Range(0f, 0.5f)] public float raidStrengthSpread = 0.15f;

        [Header("Мягкий старт (плейтест 17.12): банда сначала присматривается")]
        [Tooltip("Столько реальных часов после того, как банда заметила лагерь, угроза растёт медленнее")]
        [Min(0f)] public float earlyHours = 48f;
        [Tooltip("… вот так (вместо threatPerHour; богатство склада и радио добавляются как обычно)")]
        [Min(0f)] public float earlyThreatPerHour = 1f;
        [Tooltip("Гонцы и налёты — не раньше Дома этого уровня или первой турели (до того угроза — ниже порога гонца)")]
        [Min(1)] public int raidsMinHomeLevel = 2;
        [Tooltip("Первые столько суток сила банды не больше: база + огонь лагеря × множитель")]
        [Min(0f)] public float earlyCapDays = 5f;
        [Min(0f)] public float earlyCapBase = 10f;
        [Min(0f)] public float earlyCapFireFactor = 2f;
        [Tooltip("«Все к оружию»: кто не в охране (и не ранен, не на вылазке), стреляет с такой долей силы охранника")]
        [Range(0f, 1f)] public float nonGuardFireFactor = 0.5f;
        [Tooltip("Частокол держит людей хуже: принимает урон с такой эффективностью (перелезают, стреляют поверх)")]
        [Range(0.1f, 1f)] public float wallEffectiveness = 0.5f;
        [Tooltip("Прорыв: уносят до такой доли ценного (и оружия со склада) — по доле непогашенного")]
        [Range(0f, 1f)] public float maxStolen = 0.4f;
        [Tooltip("Даже отбились — охранник ранен с таким шансом (люди стреляют в ответ)")]
        [Range(0f, 1f)] public float guardInjuryOnWin = 0.15f;
        [Tooltip("Отбились — угроза падает")]
        [Min(0f)] public float repelThreatDrop = 20f;
        [Tooltip("Отбились — трофеи с убитых: столько случайных из списка")]
        [Min(0)] public int trophyRolls = 2;
        public List<ItemStack> trophies = new List<ItemStack>();
        [Tooltip("Реплики охраны в бою (ключи Loc)")]
        public List<string> battleKeys = new List<string>
        {
            "chatter.raid.1", "chatter.raid.2", "chatter.raid.3", "chatter.raid.4", "chatter.raid.5", "chatter.raid.6",
        };

        public TraderBarter GetMarketLot(string id) => marketLots.Find(l => l != null && l.id == id);

        public bool IsValuable(ItemData item) =>
            item != null && (valuableCategories.Contains(item.category) || extraValuables.Contains(item));

        /// <summary>«Единицы» богатства за штуку: патроны легче.</summary>
        public float WealthWeight(ItemData item) =>
            !IsValuable(item) ? 0f : item.category == ItemCategory.Ammo ? ammoWealthWeight : 1f;
    }
}
