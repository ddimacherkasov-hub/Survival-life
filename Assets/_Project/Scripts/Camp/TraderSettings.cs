using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Обмен у торговца: отдаёшь ресурсы со склада — получаешь расходку. id хранится в сохранениях — не менять.</summary>
    [Serializable]
    public class TraderBarter
    {
        public string id;
        [Tooltip("Что отдаёшь (со склада)")]
        public List<ItemStack> give = new List<ItemStack>();
        [Tooltip("Что получаешь")]
        public ItemStack get = new ItemStack();
        [Tooltip("Сколько раз можно обменять за один приезд")]
        [Min(1)] public int stock = 3;
    }

    /// <summary>
    /// Торговец (этап 8.3): приезжает к воротам раз в intervalHours реального времени (и пока игра закрыта), стоит
    /// stayHours. Каждый приезд — barterSlots случайных обменов из списка и два спецпредложения за просмотр рекламы:
    /// случайное оружие и случайная броня. Создаётся меню Survival Life → Create Default Trader.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Trader Settings", fileName = "TraderSettings")]
    public class TraderSettings : ScriptableObject
    {
        [Header("Расписание (часы реального времени)")]
        [Tooltip("Торговец начинает ездить после этого задания (получена награда); пусто — сразу. Плейтест 18.12: " +
                 "в первый час и так много всего — торговец и его кнопка появляются позже")]
        public string requiredQuestId = "act1_first_night";
        [Tooltip("Первый приезд — через столько после открытия")]
        [Min(0f)] public float firstArrivalHours = 0.25f;
        [Tooltip("Следующий приезд — через столько после прошлого")]
        [Min(0.1f)] public float intervalHours = 12f;
        [Tooltip("Сколько стоит у ворот")]
        [Min(0.1f)] public float stayHours = 4f;

        [Header("Ассортимент")]
        [Tooltip("Сколько обменов показывать за приезд (случайные из списка)")]
        [Min(1)] public int barterSlots = 4;
        public List<TraderBarter> barters = new List<TraderBarter>();
        [Tooltip("Товар «Причала»: если в Затопленном городе оставили воду, часть обменов — от Ады")]
        public List<TraderBarter> pierBarters = new List<TraderBarter>();
        [Tooltip("Сколько обменов «Причала» за приезд, сверх обычных")]
        [Min(0)] public int pierSlots = 2;
        [Tooltip("Спецпредложение 1 (за рекламу): одни случайные припасы отсюда — патроны или фрагмент. Готовое оружие только крафтят")]
        public List<ItemStack> specialSupplies = new List<ItemStack>();
        [Tooltip("Спецпредложение 2 (за рекламу): одна случайная броня отсюда")]
        public List<ItemData> specialArmor = new List<ItemData>();

        public TraderBarter GetBarter(string id) => barters.Find(b => b != null && b.id == id) ?? pierBarters.Find(b => b != null && b.id == id);

        /// <summary>Обмен прислал «Причал».</summary>
        public bool IsPier(TraderBarter barter) => pierBarters.Contains(barter);
    }
}
