using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>
    /// Подарки навсегда: награды больших заданий, которых нет на складе. Подарок действует, когда за его задание получена награда,
    /// поэтому в сохранение ничего отдельно не пишется. Числа — Resources/LastingGifts.asset (собирает Survival Life → Flood → Build City List),
    /// тексты — gift.&lt;id&gt;.name и gift.&lt;id&gt;.about ({0} — число в процентах, {1} — в штуках), карточки — окно навыков.
    /// Урон подарки не поднимают. Новый подарок — строка в ассете и вызов <see cref="Value"/> там, где он работает.
    /// </summary>
    public class LastingGifts : ScriptableObject
    {
        public const string ResourcePath = "LastingGifts";
        /// <summary>id подарков, не менять.</summary>
        public const string CityMap = "city_map", MartaBag = "marta_bag", Waders = "waders", LoadBelt = "load_belt", RiverPump = "river_pump", BennoToken = "benno_token",
            FlareGun = "flare_gun", TomKeys = "tom_keys", TomLamp = "tom_lamp", HomeRun = "home_run", CompanyRadio = "company_radio", YardLight = "yard_light", Apc = "apc_call";

        [Serializable]
        public class Gift
        {
            public string id;
            [Tooltip("Задание, за которое дают")]
            public string questId;
            [Tooltip("Сила подарка: 0.5 — на 50% больше или вдвое слабее, смотря что это; 1 и больше — штуки (ячейки, слоты)")]
            public float value;
        }

        [SerializeField] private List<Gift> gifts = new List<Gift>();

        public IReadOnlyList<Gift> Gifts => gifts;

        /// <summary>Unity держит загруженный ассет у себя: повторный вызов дешёвый, но каждый кадр всё равно не звать.</summary>
        public static LastingGifts Load() => Resources.Load<LastingGifts>(ResourcePath);

        /// <summary>Подарок уже у героя.</summary>
        public static bool Has(string id) => Find(id) != null;

        /// <summary>Сила подарка; 0 — его ещё нет.</summary>
        public static float Value(string id) => Find(id)?.value ?? 0f;

        /// <summary>Сколько вылечит бинт или аптечка с сумкой Марты.</summary>
        public static float Heal(float amount) => amount * (1f + Value(MartaBag));

        /// <summary>Лишние ячейки рюкзака: «Разгрузка» Гордона.</summary>
        public static int PackSlots => Mathf.RoundToInt(Value(LoadBelt));

        /// <summary>Лишние сейв-слоты: жетон Бенно.</summary>
        public static int SafeSlots => Mathf.Min(Mathf.RoundToInt(Value(BennoToken)), Items.Inventory.SafeSlotMax - Items.Inventory.SafeSlotCount);

        /// <summary>Что уже подарили, по порядку.</summary>
        public List<Gift> Owned() => gifts.FindAll(IsOwned);

        private static Gift Find(string id)
        {
            LastingGifts all = Load();
            Gift gift = all != null ? all.gifts.Find(g => g.id == id) : null;
            return gift != null && IsOwned(gift) ? gift : null;
        }

        private static bool IsOwned(Gift gift)
        {
            GameSession session = GameSession.Instance;
            return session != null && session.Camp.quests != null &&
                   session.Camp.quests.Exists(q => q.id == gift.questId && q.status == QuestState.Claimed);
        }

#if UNITY_EDITOR
        public void SetupInEditor(params Gift[] all) => gifts = new List<Gift>(all);
#endif
    }
}
