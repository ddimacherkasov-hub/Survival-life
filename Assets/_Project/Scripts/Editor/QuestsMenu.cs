using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Create Default Quests — создаёт недостающие задания (Data/Quests/Q_*.asset) и базу заданий.
    /// Существующие ассеты не трогает (правятся в Inspector). Вызывается и генератором сцены базы.
    /// id заданий хранятся в сохранениях — не менять.
    /// </summary>
    public static class QuestsMenu
    {
        private const string Folder = "Assets/_Project/Data/Quests";
        private const string DatabasePath = Folder + "/QuestDatabase.asset";
        private const string BuildingsFolder = "Assets/_Project/Data/Buildings";
        private const string ItemDatabasePath = "Assets/_Project/Data/Items/ItemDatabase.asset";

        private class Spec
        {
            public string Id;
            public string DevName;
            public string File;
            public QuestKind Kind = QuestKind.Story;
            public int Order;
            public string[] Requires = new string[0];
            /// <summary>Открывается, только если счётчик равен числу (ветка выбора).</summary>
            public (string stat, int value) Branch;
            /// <summary>Открывается, только когда открыта эта локация.</summary>
            public string Location;
            /// <summary>Награда не вещью: текст — quest.&lt;id&gt;.gift, действие — в коде по id.</summary>
            public bool Gift;
            public QuestGoal[] Goals;
            public (string item, int count)[] Rewards = new (string, int)[0];
            /// <summary>Есть запись (quest.&lt;id&gt;.record) — страница дневника и т.п.</summary>
            public bool Record;
            public string RecordStat;
            // 8.4: сезонное / просьба выжившего
            public bool Seasonal;
            public Season Season;
            public bool Request;
            public float ExpireHours = 8f;
            public SurvivorStat RewardStat;
            public int RewardStatAmount;
            public float RewardMood;
            public float FailMood;
            // 8.5: заказ на рейд
            public bool Contract;
            public string ContractLocation;
            public bool BossAgain;
            // Исход выбора: скрыто, пока не выполнено
            public bool Hidden;
            // Только после финала (судьба деда решена)
            public bool AfterFinale;
            // Квест на день
            public bool Daily;
            public DailySlot Slot;
            public DailyNeed Need;
            public float Weight = 1f;
        }

        /// <summary>Квест на день: цель — счётчик игры, новичку easy (0 — столько же), location — где это можно сделать.</summary>
        private static Spec DailySpec(DailySlot slot, int order, string id, string devName, string stat, int count, int easy,
            (string item, int count)[] rewards, string location = null, DailyNeed need = DailyNeed.None, float weight = 1f) => new Spec
        {
            Id = "daily_" + id, DevName = "День: " + devName, File = "Q_Daily_" + Pascal(id),
            Kind = QuestKind.Daily, Order = order, Daily = true, Slot = slot, Need = need, Weight = weight, ContractLocation = location,
            Goals = new[]
            {
                new QuestGoal { type = QuestGoalType.Stat, stat = stat, count = count, easyCount = easy, textKey = "quest.goal.daily_" + id },
            },
            Rewards = rewards,
        };

        private const string DailyFolder = "Assets/_Project/Resources/Quests";
        private const string DailySettingsPath = DailyFolder + "/DailyQuests.asset";

        /// <summary>Настройки квестов на день: ящики, редкие вещи. Создаёт, если нет; в готовые дописывает только новые квесты.</summary>
        private static void UpdateDailySettings(List<QuestData> all, ItemDatabase items)
        {
            var settings = AssetDatabase.LoadAssetAtPath<DailyQuestSettings>(DailySettingsPath);
            if (settings == null)
            {
                if (!AssetDatabase.IsValidFolder(DailyFolder))
                {
                    AssetDatabase.CreateFolder("Assets/_Project/Resources", "Quests");
                }
                settings = ScriptableObject.CreateInstance<DailyQuestSettings>();
                settings.unlockAfter = all.Find(q => q.id == "act1_first_night");
                void Add(List<ItemStack> list, string id, int count) => list.Add(new ItemStack(items.GetById(id), count));
                Add(settings.box, "medkit", 1);
                Add(settings.box, "parts", 3);
                Add(settings.bigBox, "medkit", 2);
                Add(settings.bigBox, "metal", 15);
                Add(settings.bigBox, "parts", 8);
                void Rare(string id, int count, string from) => settings.rares.Add(
                    new DailyQuestSettings.RareItem { item = items.GetById(id), count = count, fromLocation = from });
                Rare("grenade", 1, null);
                Rare("molotov", 1, null);
                Rare("rifle_fragment", 1, "meat_plant");
                Rare("assault_rifle_fragment", 1, "hospital");
                Rare("armor_plate", 1, "oil_depot");
                AssetDatabase.CreateAsset(settings, DailySettingsPath);
                Debug.Log("[Survival Life] Созданы настройки квестов на день " + DailySettingsPath);
            }
            bool changed = false;
            foreach (QuestData quest in all)
            {
                if (quest != null && quest.daily && !settings.pool.Contains(quest))
                {
                    settings.pool.Add(quest);
                    changed = true;
                }
            }
            if (changed)
            {
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
        }

        private const string ContractSettingsPath = Folder + "/RaidContractSettings.asset";

        /// <summary>Настройки заказов на рейд (8.5): создаёт, если нет; существующие не трогает.</summary>
        public static RaidContractSettings GetOrCreateContractSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<RaidContractSettings>(ContractSettingsPath);
            if (settings != null)
            {
                return settings;
            }
            GetOrCreateDatabase();
            settings = ScriptableObject.CreateInstance<RaidContractSettings>();
            AssetDatabase.CreateAsset(settings, ContractSettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Созданы настройки заказов на рейд " + ContractSettingsPath);
            return settings;
        }

        private const string StorySettingsPath = Folder + "/SurvivorStorySettings.asset";

        /// <summary>Настройки историй выживших (8.4): создаёт, если нет; существующие не трогает.</summary>
        public static SurvivorStorySettings GetOrCreateStorySettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SurvivorStorySettings>(StorySettingsPath);
            if (settings != null)
            {
                return settings;
            }
            GetOrCreateDatabase(); // папка и шаблоны просьб
            settings = ScriptableObject.CreateInstance<SurvivorStorySettings>();
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            ItemData food = items != null ? items.GetById("food_can") : null;
            if (food != null)
            {
                settings.reconcileCost.Add(new ItemStack(food, 3));
            }
            AssetDatabase.CreateAsset(settings, StorySettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Созданы настройки историй выживших " + StorySettingsPath);
            return settings;
        }

        private static QuestGoal HandIn(ItemData item, int count) =>
            new QuestGoal { type = QuestGoalType.HaveItems, item = item, count = count, consume = true };

        [MenuItem("Survival Life/Create Default Quests")]
        public static void CreateDefaultQuests()
        {
            GetOrCreateDatabase();
        }

        public static QuestDatabase GetOrCreateDatabase()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Quests");
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            BuildingData Building(string id) =>
                AssetDatabase.LoadAssetAtPath<BuildingData>(BuildingsFolder + "/B_" + Pascal(id) + ".asset");
            ItemData Item(string id) => items != null ? items.GetById(id) : null;

            // Личная история Вилли «Где дед?» (8.2а): страницы дневника деда, голос в эфире, финал в луна-парке
            var specs = new List<Spec>
            {
                new Spec
                {
                    Id = "personal_empty_house", DevName = "Пустой дом", File = "Q_Personal_1_EmptyHouse",
                    Kind = QuestKind.Personal, Order = 10, Record = true,
                    Goals = new[]
                    {
                        new QuestGoal
                        {
                            type = QuestGoalType.Stat, stat = GameSession.StatHouseEntered,
                            textKey = "quest.goal.enter_house",
                        },
                    },
                    Rewards = new[] { ("food_can", 3), ("water", 3) },
                },
                new Spec
                {
                    Id = "personal_cellar", DevName = "Погреб деда", File = "Q_Personal_1b_Cellar",
                    Kind = QuestKind.Personal, Order = 15, Record = true, Requires = new[] { "personal_empty_house" },
                    Goals = new[]
                    {
                        new QuestGoal
                        {
                            type = QuestGoalType.Build, building = Building("house"), level = 2,
                            textKey = "quest.goal.repair_house",
                        },
                    },
                    // Уникальная награда — дедово ружьё (дробовик раньше мастерской) и запасы
                    Rewards = new[] { ("shotgun", 1), ("ammo_shotgun", 12), ("food_can", 5), ("fuel", 3) },
                },
                new Spec
                {
                    Id = "personal_tower", DevName = "Вышка деда", File = "Q_Personal_2_Tower",
                    Kind = QuestKind.Personal, Order = 20, Record = true, Requires = new[] { "personal_empty_house" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Build, building = Building("radio_tower") } },
                    Rewards = new[] { ("parts", 3) },
                },
                new Spec
                {
                    Id = "personal_junkyard", DevName = "Страница со свалки", File = "Q_Personal_3_Junkyard",
                    Kind = QuestKind.Personal, Order = 30, Record = true, Requires = new[] { "personal_tower" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.BossDefeated, locationId = "junkyard" } },
                    Rewards = new[] { ("ammo_shotgun", 12), ("medkit", 1) },
                },
                new Spec
                {
                    Id = "personal_voice", DevName = "Голос в эфире", File = "Q_Personal_4_Voice",
                    Kind = QuestKind.Personal, Order = 40, Record = true, Requires = new[] { "personal_junkyard" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.RadioParts, count = 3 } },
                    Rewards = new[] { ("medkit", 2) },
                },
                new Spec
                {
                    Id = "personal_decoder", DevName = "Расшифровка", File = "Q_Personal_5_Decoder",
                    Kind = QuestKind.Personal, Order = 50, Record = true, Requires = new[] { "personal_voice" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.RadioParts, count = 5 } },
                    Rewards = new[] { ("metal", 10), ("parts", 5) },
                },
                new Spec
                {
                    Id = "personal_finale", DevName = "Звезда шоу", File = "Q_Personal_6_Finale",
                    Kind = QuestKind.Personal, Order = 60, Record = true, Requires = new[] { "personal_decoder" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.BossDefeated, locationId = "amusement_park" } },
                },

                // Судьба деда (финал): исходы выбора — скрыты, пока не случились (GrandpaController ставит счётчик)
                new Spec
                {
                    Id = "personal_fate_cured", DevName = "Дед дома", File = "Q_Personal_7_Cured",
                    Kind = QuestKind.Personal, Order = 70, Record = true, Hidden = true, Requires = new[] { "personal_finale" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatGrandpaCured } },
                },
                new Spec
                {
                    Id = "personal_fate_farewell", DevName = "Прощание", File = "Q_Personal_7_Farewell",
                    Kind = QuestKind.Personal, Order = 71, Record = true, Hidden = true, Requires = new[] { "personal_finale" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatGrandpaFarewell } },
                    Rewards = new[] { ("grandpa_headphones", 1) },
                },
                new Spec
                {
                    Id = "personal_fate_lost", DevName = "Не успели", File = "Q_Personal_7_Lost",
                    Kind = QuestKind.Personal, Order = 72, Record = true, Hidden = true, Requires = new[] { "personal_finale" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatGrandpaLost } },
                    Rewards = new[] { ("grandpa_headphones", 1) },
                },

                // «Наследие выживших» (после финала): штаб → старые союзники → аванпосты → снабжение → управляющий
                new Spec
                {
                    Id = "legacy_hq", DevName = "Наследие: командный пункт", File = "Q_Legacy_1_Hq", Order = 200, AfterFinale = true,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Build, building = Building("hq") } },
                    Rewards = new[] { ("food_can", 10), ("cloth", 10), ("metal", 15) },
                },
                new Spec
                {
                    Id = "legacy_allies", DevName = "Наследие: старые друзья", File = "Q_Legacy_2_Allies", Order = 201,
                    Requires = new[] { "legacy_hq" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Allies, count = 2 } },
                    Rewards = new[] { ("medkit", 2), ("parts", 10) },
                },
                new Spec
                {
                    Id = "legacy_outposts", DevName = "Наследие: свои люди на местах", File = "Q_Legacy_3_Outposts", Order = 202,
                    Requires = new[] { "legacy_allies" },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.Build, building = Building("hq"), level = 2 },
                        new QuestGoal { type = QuestGoalType.Outposts, count = 2 },
                    },
                    Rewards = new[] { ("ammo_rifle", 40), ("grenade", 2), ("wood", 30) },
                },
                new Spec
                {
                    Id = "legacy_supply", DevName = "Наследие: снабжение", File = "Q_Legacy_4_Supply", Order = 203,
                    Requires = new[] { "legacy_outposts" },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatDeliveries, count = 4 },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("food_can"), count = 30 },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("water"), count = 30 },
                    },
                    Rewards = new[] { ("metal", 20), ("fuel", 10) },
                },
                new Spec
                {
                    Id = CampController.ManagerQuestId, DevName = "Наследие: управляющий", File = "Q_Legacy_5_Manager", Order = 204,
                    Record = true, Requires = new[] { "legacy_supply" }, RewardMood = 20f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Manager } },
                    Rewards = new[] { ("parts", 15), ("medkit", 3) },
                },
                new Spec
                {
                    Id = LastStandSettings.QuestId, DevName = "Последний рубеж", File = "Q_Legacy_6_LastStand", Order = 205,
                    Record = true, Requires = new[] { CampController.ManagerQuestId }, RewardMood = 30f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatLastStand } },
                    Rewards = new[] { ("parts", 30), ("metal", 40), ("serum", 2), ("medkit", 5), ("ammo_rifle_ap", 60) },
                },
                new Spec
                {
                    Id = CivilizationSettings.QuestId, DevName = "Новая цивилизация", File = "Q_Legacy_7_Civilization", Order = 206,
                    Record = true, Requires = new[] { LastStandSettings.QuestId }, RewardMood = 40f,
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.Civilization, count = CivilizationGoals.Count },
                        new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatCivilization },
                    },
                    Rewards = new[] { ("wood", 60), ("metal", 60), ("parts", 40), ("medkit", 5), ("serum", 3) },
                },

                // Промышленный район (после финала): сигнал → рота → журнал смены → чертёж → Вахтёр → свой аванпост.
                // Награда за Вахтёра — дробовик «Разряд». Страницы журнала ставит Raid/WorksLog
                new Spec
                {
                    Id = "works_signal", DevName = "Завод: сигнал", File = "Q_Works_1_Signal", Order = 210, AfterFinale = true,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatRaidsSurvivedAtPrefix + "industrial_zone" } },
                    Rewards = new[] { ("ammo_rifle", 40), ("medkit", 2), ("bandage", 5) },
                },
                new Spec
                {
                    Id = "works_company", DevName = "Завод: Железная рота", File = "Q_Works_2_Company", Order = 211, Requires = new[] { "works_signal" },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.Stat, stat = "kills:company_shooter", count = 6 },
                        new QuestGoal { type = QuestGoalType.Stat, stat = "kills:company_brawler", count = 4 },
                        new QuestGoal { type = QuestGoalType.Stat, stat = "kills:company_sniper", count = 2 },
                    },
                    Rewards = new[] { ("ammo_shotgun", 40), ("grenade", 3), ("metal", 25) },
                },
                new Spec
                {
                    Id = WorksLog.QuestId, DevName = "Завод: журнал смены", File = "Q_Works_3_Log", Order = 212, Record = true, Requires = new[] { "works_company" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = WorksLog.StatPages, count = 3 } },
                    Rewards = new[] { ("parts", 15), ("fuel", 5) },
                },
                new Spec
                {
                    Id = "works_blueprint", DevName = "Завод: чертёж Норы", File = "Q_Works_4_Blueprint", Order = 213, Record = true, Requires = new[] { WorksLog.QuestId },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("metal"), count = 40, consume = true },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("parts"), count = 25, consume = true },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("cloth"), count = 10, consume = true },
                    },
                    Rewards = new[] { ("medkit", 3), ("ammo_rifle_ap", 40), ("armor_plate", 1) },
                },
                new Spec
                {
                    Id = "works_watchman", DevName = "Завод: последняя смена", File = "Q_Works_5_Watchman", Order = 214, Record = true, Requires = new[] { "works_blueprint" }, RewardMood = 15f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.BossDefeated, locationId = "industrial_zone" } },
                    Rewards = new[] { ("arc_shotgun", 1), ("parts", 20) },
                },
                new Spec
                {
                    Id = "works_outpost", DevName = "Завод: теперь наш", File = "Q_Works_6_Outpost", Order = 215, Record = true, Requires = new[] { "works_watchman" }, RewardMood = 20f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.OutpostAt, locationId = "industrial_zone" } },
                    Rewards = new[] { ("metal", 60), ("parts", 30), ("serum", 2) },
                },

                // Военный сектор (после завода): накладная → прожекторы → красная карта → рация Норы → Седьмой → аванпост, и Нора на ферме.
                // Награда за Седьмого — винтовка «Гвоздь». Счётчики ставят SearchlightYard, PassCard и рация на складе (MilitarySetup)
                new Spec
                {
                    Id = "mil_waybill", DevName = "База: накладная", File = "Q_Mil_1_Waybill", Order = 220, Requires = new[] { "works_watchman" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatRaidsSurvivedAtPrefix + "military_sector" } },
                    Rewards = new[] { ("ammo_rifle", 40), ("medkit", 2), ("grenade", 2) },
                },
                new Spec
                {
                    Id = "mil_lights", DevName = "База: без света", File = "Q_Mil_2_Lights", Order = 221, Requires = new[] { "mil_waybill" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = SearchlightYard.StatOut, count = 3 } },
                    Rewards = new[] { ("ammo_rifle_ap", 30), ("parts", 15) },
                },
                new Spec
                {
                    Id = "mil_card", DevName = "База: красная карта", File = "Q_Mil_3_Card", Order = 222, Requires = new[] { "mil_lights" },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.Stat, stat = "kills:company_officer" },
                        new QuestGoal { type = QuestGoalType.Stat, stat = PassCard.StatCards },
                    },
                    Rewards = new[] { ("medkit", 3), ("grenade", 4), ("fuel", 5) },
                },
                new Spec
                {
                    Id = "mil_voice", DevName = "База: голос снизу", File = "Q_Mil_4_Voice", Order = 223, Record = true, Requires = new[] { "mil_card" },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.Stat, stat = "nora_radio" },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("parts"), count = 40, consume = true },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("metal"), count = 50, consume = true },
                    },
                    Rewards = new[] { ("ammo_rifle_ap", 40), ("armor_plate", 1), ("serum", 1) },
                },
                new Spec
                {
                    Id = "mil_seven", DevName = "База: Седьмой", File = "Q_Mil_5_Seven", Order = 224, Record = true, Requires = new[] { "mil_voice" }, RewardMood = 15f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.BossDefeated, locationId = "military_sector" } },
                    Rewards = new[] { ("parts", 30) }, // «Гвоздь» отдаёт сама Нора (Raid/NoraRescue)
                },
                new Spec
                {
                    Id = NoraAtHome.QuestId, DevName = "База: Нора дома", File = "Q_Mil_6_Home", Order = 225, Record = true, Requires = new[] { "mil_seven" }, RewardMood = 20f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = NoraAtHome.StatSaved, ever = true } },
                    Rewards = new[] { ("metal", 80), ("parts", 40), ("serum", 2) },
                },

                // Затопленный город (после Военского сектора): сигнал → «Причал» → шлюз рынка → долг → приказ → Паромщик → выбор про воду.
                // Счётчики — Raid/Flood/CityStory. Лодка Ады — только у тех, кто оставил воду
                new Spec
                {
                    Id = "city_signal", DevName = "Город: здесь никого нет", File = "Q_City_1_Signal", Order = 230, Requires = new[] { "mil_seven" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatRaidsSurvivedAtPrefix + CityStory.LocationId } },
                    Rewards = new[] { ("ammo_rifle", 40), ("medkit", 3) },
                },
                new Spec
                {
                    Id = "city_roofs", DevName = "Город: «Причал»", File = "Q_City_2_Roofs", Order = 231, Requires = new[] { "city_signal" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatAda, ever = true } },
                    Rewards = new[] { ("cloth", 20), ("food_can", 5), ("water", 5) },
                },
                new Spec
                {
                    Id = "city_market", DevName = "Город: вода уходит", File = "Q_City_3_Market", Order = 232, Requires = new[] { "city_roofs" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatMarket, ever = true } },
                    Rewards = new[] { ("ammo_rifle_ap", 40), ("parts", 20) },
                },
                new Spec
                {
                    Id = "city_supplies", DevName = "Город: долг за лекарства", File = "Q_City_4_Supplies", Order = 233, Requires = new[] { "city_market" },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("medkit"), count = 5, consume = true },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("wood"), count = 40, consume = true },
                    },
                    Rewards = new[] { ("armor_plate", 1), ("serum", 1) },
                },
                new Spec
                {
                    Id = "city_order", DevName = "Город: чей приказ", File = "Q_City_5_Order", Order = 234, Record = true, Requires = new[] { "city_supplies" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatOrder, ever = true } },
                    Rewards = new[] { ("metal", 60), ("parts", 30) },
                },
                new Spec
                {
                    Id = "city_ferryman", DevName = "Город: последний рейс", File = "Q_City_6_Ferryman", Order = 235, Record = true, Requires = new[] { "city_order" }, RewardMood = 15f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.BossDefeated, locationId = CityStory.LocationId } },
                    Rewards = new[] { ("harpoon", 1), ("parts", 30) },
                },
                new Spec
                {
                    Id = "city_choice", DevName = "Город: вода или дорога", File = "Q_City_7_Choice", Order = 236, Record = true, Requires = new[] { "city_ferryman" }, RewardMood = 10f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatWater, ever = true } },
                    Rewards = new[] { ("metal", 60), ("parts", 30), ("serum", 2) },
                },
                new Spec
                {
                    Id = CityStory.BoatQuest, DevName = "Город: лодка Ады", File = "Q_City_8_Boat", Order = 237, Requires = new[] { "city_choice" }, Branch = (CityStory.StatWater, CityStory.Kept),
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("wood"), count = 30, consume = true },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("parts"), count = 15, consume = true },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("fuel"), count = 6, consume = true },
                    },
                    Rewards = new[] { ("ammo_rifle_ap", 40), ("medkit", 3) },
                },

                // «Список Элиаса» — большое побочное задание города (Raid/Flood/CityList): журнал в кассе → люди из списка, в любом порядке.
                // Награды — подарки навсегда (LastingGifts), поэтому id не менять
                new Spec
                {
                    Id = "city_list", DevName = "Список: журнал Элиаса", File = "Q_CityList_1_Log", Kind = QuestKind.Side, Order = 250, Record = true, Gift = true, Requires = new[] { "city_roofs" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatList, ever = true } },
                },
                new Spec
                {
                    Id = "city_marta", DevName = "Список: Марта", File = "Q_CityList_2_Marta", Kind = QuestKind.Side, Order = 251, Gift = true, Requires = new[] { "city_list" }, RewardMood = 5f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatMarta, ever = true } },
                    Rewards = new[] { ("medkit", 3) },
                },
                new Spec
                {
                    Id = "city_lucas", DevName = "Список: Лукас", File = "Q_CityList_3_Lucas", Kind = QuestKind.Side, Order = 252, Gift = true, Requires = new[] { "city_list" }, RewardMood = 5f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatLucas, ever = true } },
                    Rewards = new[] { ("food_can", 10) },
                },

                new Spec
                {
                    Id = "city_gordon", DevName = "Список: Гордон", File = "Q_CityList_4_Gordon", Kind = QuestKind.Side, Order = 253, Gift = true, Requires = new[] { "city_list" }, RewardMood = 5f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatGordon, ever = true } },
                    Rewards = new[] { ("metal", 20) },
                },
                new Spec
                {
                    Id = "city_irene", DevName = "Список: Ирэн", File = "Q_CityList_5_Irene", Kind = QuestKind.Side, Order = 254, Gift = true, Requires = new[] { "city_list" }, RewardMood = 5f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatIrene, ever = true } },
                    Rewards = new[] { ("parts", 12) },
                },
                new Spec
                {
                    Id = "city_benno", DevName = "Список: Бенно", File = "Q_CityList_6_Benno", Kind = QuestKind.Side, Order = 255, Record = true, RecordStat = CityStory.StatLetter, Gift = true, Requires = new[] { "city_list" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatBenno, ever = true } },
                    Rewards = new[] { ("fuel", 6) },
                },
                new Spec
                {
                    Id = "city_evening", DevName = "Список: Вечерний рейс", File = "Q_CityList_7_Evening", Kind = QuestKind.Side, Order = 256, Record = true, Gift = true,
                    Requires = new[] { "city_marta", "city_lucas", "city_gordon", "city_irene", "city_benno" }, RewardMood = 10f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = CityStory.StatEvening, ever = true } },
                    Rewards = new[] { ("parts", 20), ("medkit", 3) },
                },

                // «Ночная смена» — большое задание завода (Raid/Works/NightShift): вырванный лист → вагон на третьем пути → …
                // Награда за лист — подарок навсегда (LastingGifts), поэтому id не менять
                new Spec
                {
                    Id = NightShift.FirstQuest, DevName = "Ночная смена: вырванный лист", File = "Q_Shift_1_Page", Kind = QuestKind.Side, Order = 260, Record = true, Gift = true, Requires = new[] { "works_watchman" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = NightShift.StatPage, ever = true } },
                },
                new Spec
                {
                    Id = "shift_wagon", DevName = "Ночная смена: третий путь", File = "Q_Shift_2_Wagon", Kind = QuestKind.Side, Order = 261, Record = true, Requires = new[] { NightShift.FirstQuest }, RewardMood = 5f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = NightShift.StatWagon, ever = true } },
                    Rewards = new[] { ("medkit", 3), ("ammo_rifle_ap", 30) },
                },

                // Награда за водителя — подарок навсегда «Фонарь Тома» (LastingGifts)
                new Spec
                {
                    Id = NightShift.DriverQuest, DevName = "Ночная смена: грузчик", File = "Q_Shift_3_Driver", Kind = QuestKind.Side, Order = 262, Record = true, Gift = true, Requires = new[] { "shift_wagon" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = NightShift.StatDriver, ever = true } },
                },
                new Spec
                {
                    Id = "shift_battery", DevName = "Ночная смена: аккумулятор", File = "Q_Shift_4_Battery", Kind = QuestKind.Side, Order = 263, Record = true, Requires = new[] { NightShift.DriverQuest },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = NightShift.StatBattery, ever = true } },
                    Rewards = new[] { ("parts", 12), ("fuel", 6) },
                },

                // Награда за ворота — подарок навсегда «Рейс домой» (LastingGifts)
                new Spec
                {
                    Id = NightShift.GateQuest, DevName = "Ночная смена: открыть ворота", File = "Q_Shift_5_Gate", Kind = QuestKind.Side, Order = 264, Record = true, Gift = true, Requires = new[] { "shift_battery" }, RewardMood = 10f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = NightShift.StatGate, ever = true } },
                },

                // «Семь имён» — большое задание Военского сектора. Ход — Raid/Sector/SevenNames, имена раскладывают в UI/NamesWindow.
                // Награда за папку — подарок навсегда «Рация роты» (LastingGifts)
                new Spec
                {
                    Id = SevenNames.FolderQuest, DevName = "Семь имён: вычеркнутая графа", File = "Q_Names_1_Folder", Kind = QuestKind.Side, Order = 270, Record = true, Gift = true, Requires = new[] { NoraAtHome.QuestId },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = SevenNames.StatFolder, ever = true } },
                },
                new Spec
                {
                    Id = SevenNames.ThingsQuest, DevName = "Семь имён: чужие вещи", File = "Q_Names_2_Things", Kind = QuestKind.Side, Order = 271, Record = true, Requires = new[] { SevenNames.FolderQuest },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = SevenNames.StatThings, count = 6, ever = true } },
                    Rewards = new[] { ("armor_plate", 2), ("parts", 20) },
                },
                new Spec
                {
                    Id = SevenNames.MatchQuest, DevName = "Семь имён: шесть строк", File = "Q_Names_3_Match", Kind = QuestKind.Side, Order = 272, Record = true, Requires = new[] { SevenNames.ThingsQuest }, RewardMood = 5f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = SevenNames.StatKnown, ever = true } },
                    Rewards = new[] { ("medkit", 3), ("ammo_rifle_ap", 40) },
                },

                // Награда за Дойла — подарок навсегда «Прожектор на ферму» (LastingGifts)
                new Spec
                {
                    Id = SevenNames.DoyleQuest, DevName = "Семь имён: сварщик", File = "Q_Names_4_Welder", Kind = QuestKind.Side, Order = 273, Record = true, Gift = true, Requires = new[] { SevenNames.MatchQuest }, RewardMood = 5f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = SevenNames.StatDoyle, ever = true } },
                },

                // Финал: семь имён по громкой связи. Награда — подарок навсегда «Броневик» (LastingGifts); бирки в доме деда — TrophyRoom
                new Spec
                {
                    Id = SevenNames.CallQuest, DevName = "Семь имён: перекличка", File = "Q_Names_5_Call", Kind = QuestKind.Side, Order = 274, Record = true, Gift = true, Requires = new[] { SevenNames.DoyleQuest }, RewardMood = 10f,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = SevenNames.StatRead, ever = true } },
                },

                // Научный комплекс (последняя локация): дыра в заборе → генератор → гермодверь → журнал Хейла → Восьмой.
                // Счётчики — Raid/Science/LabStory. Всё можно успеть и раньше задания (ever). Награда за Восьмого — очищенная R-7 (PlayerSkills)
                new Spec
                {
                    Id = "lab_fence", DevName = "Комплекс: дыра в заборе", File = "Q_Lab_1_Fence", Order = 240, Requires = new[] { "city_choice" }, Location = LabFloors.LocationId,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatRaidsSurvivedAtPrefix + LabFloors.LocationId, ever = true } },
                    Rewards = new[] { ("ammo_rifle", 40), ("medkit", 3) },
                },
                new Spec
                {
                    Id = "lab_power", DevName = "Комплекс: куда ведут провода", File = "Q_Lab_2_Power", Order = 241, Requires = new[] { "lab_fence" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = LabStory.StatPower, ever = true } },
                    Rewards = new[] { ("parts", 20), ("fuel", 10) },
                },
                new Spec
                {
                    Id = "lab_gate", DevName = "Комплекс: три замка", File = "Q_Lab_3_Gate", Order = 242, Requires = new[] { "lab_power" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = LabSite.StatGate, ever = true } },
                    Rewards = new[] { ("metal", 60), ("armor_plate", 1) },
                },
                new Spec
                {
                    Id = "lab_log", DevName = "Комплекс: журнал Хейла", File = "Q_Lab_4_Log", Order = 243, Record = true, Requires = new[] { "lab_gate" },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.Stat, stat = LiftCard.StatCard, ever = true },
                        new QuestGoal { type = QuestGoalType.Stat, stat = LabStory.StatPages, count = LabStory.Pages, ever = true },
                    },
                    Rewards = new[] { ("serum", 2), ("ammo_rifle_ap", 40) },
                },
                new Spec
                {
                    Id = LabStory.SerumQuest, DevName = "Комплекс: откройте дверь", File = "Q_Lab_5_Eight", Order = 244, Record = true, Requires = new[] { "lab_log" }, RewardMood = 20f, Gift = true,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.BossDefeated, locationId = LabFloors.LocationId } },
                },

                // Акт 1 «Выжить»: своя еда и вода → стены и первая ночь → первые выжившие → своя община
                new Spec
                {
                    Id = "act1_garden", DevName = "Своя еда", File = "Q_Act1_Garden", Order = 10,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Build, building = Building("garden") } },
                    Rewards = new[] { ("wood", 10), ("water", 5) },
                },
                // 18.12 (второй плейтест): дерево — главный дефицит; дровяник сразу после огорода, награда окупает его вчетверо
                new Spec
                {
                    Id = "act1_woodpile", DevName = "Дрова", File = "Q_Act1_Woodpile", Order = 15,
                    Requires = new[] { "act1_garden" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Build, building = Building("woodpile") } },
                    Rewards = new[] { ("wood", 20) },
                },
                new Spec
                {
                    Id = "act1_supplies", DevName = "Запас на чёрный день", File = "Q_Act1_Supplies", Order = 20,
                    Requires = new[] { "act1_garden" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.HaveItems, item = Item("food_can"), count = 10 } },
                    Rewards = new[] { ("bandage", 2), ("medkit", 1) },
                },
                new Spec
                {
                    Id = "act1_palisade", DevName = "Стены", File = "Q_Act1_Palisade", Order = 30,
                    Requires = new[] { "act1_garden" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Build, building = Building("fence"), level = 2 } },
                    Rewards = new[] { ("ammo_pistol", 20) },
                },
                new Spec
                {
                    Id = "act1_first_night", DevName = "Первая ночь", File = "Q_Act1_FirstNight", Order = 40,
                    Requires = new[] { "act1_palisade" },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatAttacksRepelled },
                    },
                    Rewards = new[] { ("metal", 5), ("parts", 3) },
                },
                new Spec
                {
                    Id = "act1_well", DevName = "Вода", File = "Q_Act1_Well", Order = 25,
                    Requires = new[] { "act1_garden" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Build, building = Building("well") } },
                    Rewards = new[] { ("wood", 10), ("cloth", 5) },
                },
                new Spec
                {
                    Id = "act1_first_survivor", DevName = "Не один", File = "Q_Act1_FirstSurvivor", Order = 50,
                    Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Survivors, count = 1 } },
                    Rewards = new[] { ("food_can", 5), ("bandage", 2) },
                },
                new Spec
                {
                    Id = "act1_community", DevName = "Своя община", File = "Q_Act1_Community", Order = 60,
                    Requires = new[] { "act1_first_survivor" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Survivors, count = 3 } },
                    Rewards = new[] { ("metal", 10), ("parts", 5), ("medkit", 2) },
                },

                // ---------- Сезонные (8.4): каждый год в свой сезон, после первого выжившего (18.12; было — после «Своей еды»:
                // штраф настроения некому, а в первый час и так много всего). Заказы — после «Первой ночи» ----------
                new Spec
                {
                    Id = "season_spring_repair", DevName = "Весна: после зимы", File = "Q_Season_Spring_Repair",
                    Kind = QuestKind.Season, Order = 10, Seasonal = true, Season = Season.Spring, FailMood = 5f,
                    Requires = new[] { "act1_first_survivor" },
                    Goals = new[] { HandIn(Item("wood"), 15), HandIn(Item("metal"), 5) },
                    Rewards = new[] { ("food_can", 6), ("parts", 3) },
                },
                new Spec
                {
                    Id = "season_spring_scout", DevName = "Весна: разведка", File = "Q_Season_Spring_Scout",
                    Kind = QuestKind.Season, Order = 11, Seasonal = true, Season = Season.Spring, FailMood = 5f,
                    Requires = new[] { "act1_first_survivor" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatRaidsSurvived, count = 2 } },
                    Rewards = new[] { ("ammo_pistol", 30), ("bandage", 3) },
                },
                new Spec
                {
                    Id = "season_summer_drought", DevName = "Лето: засуха", File = "Q_Season_Summer_Drought",
                    Kind = QuestKind.Season, Order = 20, Seasonal = true, Season = Season.Summer, FailMood = 10f,
                    Requires = new[] { "act1_first_survivor" },
                    Goals = new[] { HandIn(Item("water"), 12) },
                    Rewards = new[] { ("food_can", 10) },
                },
                new Spec
                {
                    Id = "season_summer_nights", DevName = "Лето: жаркие ночи", File = "Q_Season_Summer_Nights",
                    Kind = QuestKind.Season, Order = 21, Seasonal = true, Season = Season.Summer, FailMood = 5f,
                    Requires = new[] { "act1_first_survivor" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = GameSession.StatAttacksRepelled, count = 2 } },
                    Rewards = new[] { ("ammo_shotgun", 10), ("metal", 6) },
                },
                new Spec
                {
                    Id = "season_autumn_stock", DevName = "Осень: запасы на зиму", File = "Q_Season_Autumn_Stock",
                    Kind = QuestKind.Season, Order = 30, Seasonal = true, Season = Season.Autumn, FailMood = 10f,
                    Requires = new[] { "act1_first_survivor" },
                    Goals = new[]
                    {
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("food_can"), count = 20 },
                        new QuestGoal { type = QuestGoalType.HaveItems, item = Item("fuel"), count = 10 },
                    },
                    Rewards = new[] { ("cloth", 6), ("medkit", 1) },
                },
                new Spec
                {
                    Id = "season_autumn_warm", DevName = "Осень: утепление", File = "Q_Season_Autumn_Warm",
                    Kind = QuestKind.Season, Order = 31, Seasonal = true, Season = Season.Autumn, FailMood = 5f,
                    RewardMood = 10f, Requires = new[] { "act1_first_survivor" },
                    Goals = new[] { HandIn(Item("cloth"), 8) },
                    Rewards = new[] { ("fuel", 6) },
                },
                new Spec
                {
                    Id = "season_winter_heat", DevName = "Зима: тепло в доме", File = "Q_Season_Winter_Heat",
                    Kind = QuestKind.Season, Order = 40, Seasonal = true, Season = Season.Winter, FailMood = 15f,
                    Requires = new[] { "act1_first_survivor" },
                    Goals = new[] { HandIn(Item("wood"), 20), new QuestGoal { type = QuestGoalType.SurviveDays, count = 3 } }, // печь топят дровами (18.12)
                    Rewards = new[] { ("parts", 6), ("ammo_rifle", 10) },
                },
                new Spec
                {
                    Id = "season_winter_hunger", DevName = "Зима: голод", File = "Q_Season_Winter_Hunger",
                    Kind = QuestKind.Season, Order = 41, Seasonal = true, Season = Season.Winter, FailMood = 15f,
                    RewardMood = 15f, Requires = new[] { "act1_first_survivor" },
                    Goals = new[] { HandIn(Item("food_can"), 12) },
                },

                // ---------- Просьбы выживших (8.4): шаблоны, выдаёт SurvivorStories; {0} — имя ----------
                new Spec
                {
                    Id = "request_medicine", DevName = "Просьба: лекарство", File = "Q_Request_Medicine",
                    Kind = QuestKind.Survivor, Order = 10, Request = true, ExpireHours = 6f,
                    RewardMood = 25f, FailMood = 15f, RewardStat = SurvivorStat.Endurance, RewardStatAmount = 1,
                    Goals = new[] { HandIn(Item("medkit"), 1) },
                },
                new Spec
                {
                    Id = "request_warm", DevName = "Просьба: тёплая одежда", File = "Q_Request_Warm",
                    Kind = QuestKind.Survivor, Order = 11, Request = true, ExpireHours = 8f,
                    RewardMood = 20f, FailMood = 10f, RewardStat = SurvivorStat.Strength, RewardStatAmount = 1,
                    Goals = new[] { HandIn(Item("cloth"), 6) },
                },
                new Spec
                {
                    Id = "request_dinner", DevName = "Просьба: нормальный ужин", File = "Q_Request_Dinner",
                    Kind = QuestKind.Survivor, Order = 12, Request = true, ExpireHours = 6f,
                    RewardMood = 25f, FailMood = 10f,
                    Goals = new[] { HandIn(Item("food_can"), 5), HandIn(Item("water"), 3) },
                },
                new Spec
                {
                    Id = "request_practice", DevName = "Просьба: потренироваться в стрельбе", File = "Q_Request_Practice",
                    Kind = QuestKind.Survivor, Order = 13, Request = true, ExpireHours = 8f,
                    RewardMood = 15f, FailMood = 10f, RewardStat = SurvivorStat.Aim, RewardStatAmount = 1,
                    Goals = new[] { HandIn(Item("ammo_pistol"), 20) },
                },
                new Spec
                {
                    Id = "request_tinker", DevName = "Просьба: детали для поделки", File = "Q_Request_Tinker",
                    Kind = QuestKind.Survivor, Order = 14, Request = true, ExpireHours = 8f,
                    RewardMood = 15f, FailMood = 10f, RewardStat = SurvivorStat.Wits, RewardStatAmount = 1,
                    Goals = new[] { HandIn(Item("parts"), 4), HandIn(Item("metal"), 4) },
                },

                // ---------- Заказы на рейд (8.5): шаблоны, выдаёт RaidContracts; цели — счётчики Raid/RaidStats ----------
                new Spec
                {
                    Id = "contract_kills", DevName = "Заказ: расчистка округи", File = "Q_Contract_Kills",
                    Kind = QuestKind.Raid, Order = 10, Contract = true, ContractLocation = null, BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills", count = 25, textKey = "quest.goal.contract_kills" } },
                    Rewards = new[] { ("ammo_pistol", 30), ("bandage", 2) },
                },
                new Spec
                {
                    Id = "contract_farm", DevName = "Заказ: окрестности фермы", File = "Q_Contract_Farm",
                    Kind = QuestKind.Raid, Order = 11, Contract = true, ContractLocation = "farm_outskirts", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills_at:farm_outskirts", count = 20, textKey = "quest.goal.contract_farm" } },
                    Rewards = new[] { ("food_can", 6), ("ammo_pistol", 20) },
                },
                new Spec
                {
                    Id = "contract_junkyard", DevName = "Заказ: чистка свалки", File = "Q_Contract_Junkyard",
                    Kind = QuestKind.Raid, Order = 12, Contract = true, ContractLocation = "junkyard", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills_at:junkyard", count = 25, textKey = "quest.goal.contract_junkyard" } },
                    Rewards = new[] { ("metal", 10), ("parts", 5) },
                },
                new Spec
                {
                    Id = "contract_brutes", DevName = "Заказ: толстяки", File = "Q_Contract_Brutes",
                    Kind = QuestKind.Raid, Order = 13, Contract = true, ContractLocation = "junkyard", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills:brute", count = 4, textKey = "quest.goal.contract_brutes" } },
                    Rewards = new[] { ("ammo_shotgun", 12), ("grenade", 1) },
                },
                new Spec
                {
                    Id = "contract_meat_plant", DevName = "Заказ: холодильники", File = "Q_Contract_MeatPlant",
                    Kind = QuestKind.Raid, Order = 14, Contract = true, ContractLocation = "meat_plant", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills_at:meat_plant", count = 25, textKey = "quest.goal.contract_meat_plant" } },
                    Rewards = new[] { ("food_can", 10), ("ammo_shotgun", 10) },
                },
                new Spec
                {
                    Id = "contract_runners", DevName = "Заказ: бегуны", File = "Q_Contract_Runners",
                    Kind = QuestKind.Raid, Order = 15, Contract = true, ContractLocation = "meat_plant", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills:runner", count = 10, textKey = "quest.goal.contract_runners" } },
                    Rewards = new[] { ("ammo_rifle", 15), ("bandage", 3) },
                },
                new Spec
                {
                    Id = "contract_hospital", DevName = "Заказ: палаты", File = "Q_Contract_Hospital",
                    Kind = QuestKind.Raid, Order = 16, Contract = true, ContractLocation = "hospital", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills_at:hospital", count = 25, textKey = "quest.goal.contract_hospital" } },
                    Rewards = new[] { ("medkit", 2), ("bandage", 4) },
                },
                new Spec
                {
                    Id = "contract_police", DevName = "Заказ: полицейские", File = "Q_Contract_Police",
                    Kind = QuestKind.Raid, Order = 17, Contract = true, ContractLocation = "hospital", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills:police", count = 6, textKey = "quest.goal.contract_police" } },
                    Rewards = new[] { ("ammo_rifle", 15), ("helmet_scavenger", 1) },
                },
                new Spec
                {
                    Id = "contract_oil_depot", DevName = "Заказ: нефтебаза", File = "Q_Contract_OilDepot",
                    Kind = QuestKind.Raid, Order = 18, Contract = true, ContractLocation = "oil_depot", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills_at:oil_depot", count = 25, textKey = "quest.goal.contract_oil_depot" } },
                    Rewards = new[] { ("fuel", 10), ("molotov", 3) },
                },
                new Spec
                {
                    Id = "contract_charred", DevName = "Заказ: обугленные", File = "Q_Contract_Charred",
                    Kind = QuestKind.Raid, Order = 19, Contract = true, ContractLocation = "oil_depot", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills:charred", count = 8, textKey = "quest.goal.contract_charred" } },
                    Rewards = new[] { ("fuel", 6), ("ammo_rifle_inc", 10) },
                },
                new Spec
                {
                    Id = "contract_boss_junkyard", DevName = "Заказ: снова Бугай", File = "Q_Contract_Boss_Junkyard",
                    Kind = QuestKind.Raid, Order = 20, Contract = true, ContractLocation = "junkyard", BossAgain = true,
                    ExpireHours = 48f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "boss_kills:junkyard", count = 1, textKey = "quest.goal.contract_boss_junkyard" } },
                    Rewards = new[] { ("parts", 8), ("ammo_rifle", 20) },
                },
                new Spec
                {
                    Id = "contract_boss_meat_plant", DevName = "Заказ: снова Мясник", File = "Q_Contract_Boss_MeatPlant",
                    Kind = QuestKind.Raid, Order = 21, Contract = true, ContractLocation = "meat_plant", BossAgain = true,
                    ExpireHours = 48f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "boss_kills:meat_plant", count = 1, textKey = "quest.goal.contract_boss_meat_plant" } },
                    Rewards = new[] { ("medkit", 2), ("ammo_rifle_ap", 10) },
                },
                new Spec
                {
                    Id = "contract_boss_hospital", DevName = "Заказ: снова Крикун", File = "Q_Contract_Boss_Hospital",
                    Kind = QuestKind.Raid, Order = 22, Contract = true, ContractLocation = "hospital", BossAgain = true,
                    ExpireHours = 48f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "boss_kills:hospital", count = 1, textKey = "quest.goal.contract_boss_hospital" } },
                    Rewards = new[] { ("medkit", 3), ("grenade", 2) },
                },
                new Spec
                {
                    Id = "contract_boss_oil_depot", DevName = "Заказ: снова Пироман", File = "Q_Contract_Boss_OilDepot",
                    Kind = QuestKind.Raid, Order = 23, Contract = true, ContractLocation = "oil_depot", BossAgain = true,
                    ExpireHours = 48f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "boss_kills:oil_depot", count = 1, textKey = "quest.goal.contract_boss_oil_depot" } },
                    Rewards = new[] { ("acid_grenade", 2), ("armor_scavenger", 1) },
                },
                new Spec
                {
                    Id = "contract_treatment_plant", DevName = "Заказ: очистные", File = "Q_Contract_TreatmentPlant",
                    Kind = QuestKind.Raid, Order = 24, Contract = true, ContractLocation = "treatment_plant", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills_at:treatment_plant", count = 25, textKey = "quest.goal.contract_treatment_plant" } },
                    Rewards = new[] { ("water", 15), ("acid_grenade", 2) },
                },
                new Spec
                {
                    Id = "contract_boss_treatment_plant", DevName = "Заказ: снова Матка", File = "Q_Contract_Boss_TreatmentPlant",
                    Kind = QuestKind.Raid, Order = 25, Contract = true, ContractLocation = "treatment_plant", BossAgain = true,
                    ExpireHours = 48f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "boss_kills:treatment_plant", count = 1, textKey = "quest.goal.contract_boss_treatment_plant" } },
                    Rewards = new[] { ("medkit", 3), ("ammo_rifle_ap", 15) },
                },
                // Луна-парк — финальная локация: заказы дороже, зрителей больше
                new Spec
                {
                    Id = "contract_amusement_park", DevName = "Заказ: луна-парк", File = "Q_Contract_AmusementPark",
                    Kind = QuestKind.Raid, Order = 28, Contract = true, ContractLocation = "amusement_park", BossAgain = false,
                    ExpireHours = 24f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills_at:amusement_park", count = 30, textKey = "quest.goal.contract_amusement_park" } },
                    Rewards = new[] { ("ammo_rifle_inc", 15), ("medkit", 2), ("parts", 6) },
                },
                new Spec
                {
                    Id = "contract_boss_amusement_park", DevName = "Заказ: снова Конферансье", File = "Q_Contract_Boss_AmusementPark",
                    Kind = QuestKind.Raid, Order = 29, Contract = true, ContractLocation = "amusement_park", BossAgain = true,
                    ExpireHours = 48f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "boss_kills:amusement_park", count = 1, textKey = "quest.goal.contract_boss_amusement_park" } },
                    Rewards = new[] { ("armor_scavenger", 1), ("ammo_shotgun_inc", 12), ("grenade", 2) },
                },
                // Лагерь рейдеров (9.5): только когда его выследили (карьер открыт)
                new Spec
                {
                    Id = "contract_raiders", DevName = "Заказ: перебить рейдеров", File = "Q_Contract_Raiders",
                    Kind = QuestKind.Raid, Order = 26, Contract = true, ContractLocation = "raider_camp",
                    ExpireHours = 48f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "kills:raider", count = 8, textKey = "quest.goal.contract_raiders" } },
                    Rewards = new[] { ("food_can", 6), ("ammo_rifle", 20), ("medkit", 1) },
                },
                new Spec
                {
                    Id = "contract_boss_raider_camp", DevName = "Заказ: ранить Сорванца", File = "Q_Contract_Boss_RaiderCamp",
                    Kind = QuestKind.Raid, Order = 27, Contract = true, ContractLocation = "raider_camp",
                    ExpireHours = 48f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Stat, stat = "boss_kills:raider_camp", count = 1, textKey = "quest.goal.contract_boss_raider_camp" } },
                    Rewards = new[] { ("medkit", 2), ("grenade", 2), ("ammo_rifle_ap", 15) },
                },
                new Spec
                {
                    Id = "contract_fragment", DevName = "Заказ: обломок винтовки", File = "Q_Contract_Fragment",
                    Kind = QuestKind.Raid, Order = 30, Contract = true, ContractLocation = "junkyard",
                    ExpireHours = 48f, Requires = new[] { "act1_first_night" },
                    Goals = new[] { HandIn(Item("rifle_fragment"), 1) },
                    Rewards = new[] { ("ammo_rifle", 20), ("parts", 6) },
                },

                // ---------- Квесты на день: каждый день по одному боевому, рейдовому и базовому, выдаёт DailyQuests ----------
                DailySpec(DailySlot.Fight, 10, "bat", "битой", RaidStats.BatKills, 20, 10, new[] { ("ammo_pistol", 20), ("bandage", 1) }),
                DailySpec(DailySlot.Fight, 11, "head", "в голову", RaidStats.HeadKills, 10, 5, new[] { ("ammo_pistol", 25), ("bandage", 1) }),
                DailySpec(DailySlot.Fight, 12, "kills", "зомби", RaidStats.Kills, 40, 20, new[] { ("ammo_pistol", 20), ("ammo_shotgun", 6) }),
                DailySpec(DailySlot.Fight, 13, "runners", "бегуны", "kills:runner", 5, 0, new[] { ("ammo_shotgun", 10), ("bandage", 1) }, "meat_plant"),
                DailySpec(DailySlot.Fight, 14, "brutes", "толстяки", "kills:brute", 3, 0, new[] { ("ammo_shotgun", 10), ("bandage", 1) }, "junkyard"),
                DailySpec(DailySlot.Fight, 15, "police", "полицейские", "kills:police", 4, 0, new[] { ("ammo_rifle", 12), ("bandage", 1) }, "hospital"),
                DailySpec(DailySlot.Fight, 16, "charred", "обугленные", "kills:charred", 5, 0, new[] { ("ammo_rifle", 15), ("bandage", 1) }, "oil_depot"),
                DailySpec(DailySlot.Fight, 17, "spitters", "плевуны", "kills:spitter", 4, 0, new[] { ("ammo_rifle", 15), ("bandage", 1) }, "treatment_plant"),
                DailySpec(DailySlot.Raid, 20, "return", "вернуться живым", GameSession.StatRaidsSurvived, 2, 0, new[] { ("metal", 5), ("parts", 3) }),
                DailySpec(DailySlot.Raid, 21, "crates", "ящики", RaidStats.Crates, 12, 6, new[] { ("metal", 5), ("parts", 3) }),
                DailySpec(DailySlot.Raid, 22, "clean", "рейд без урона", GameSession.StatCleanRaids, 1, 0, new[] { ("metal", 6), ("parts", 5) }, weight: 0.6f),
                DailySpec(DailySlot.Raid, 23, "boss", "снова босс", RaidStats.BossKills, 1, 0, new[] { ("metal", 6), ("parts", 6) }, null, DailyNeed.AnyBossDefeated, 0.7f),
                DailySpec(DailySlot.Base, 30, "craft", "крафт", GameSession.StatCraftBatches, 3, 2, new[] { ("food_can", 4), ("water", 4) }, null, DailyNeed.Craft),
                DailySpec(DailySlot.Base, 31, "horde", "отбить орду", GameSession.StatAttacksRepelled, 1, 0, new[] { ("wood", 10), ("metal", 4) }, weight: 0.7f),
                DailySpec(DailySlot.Base, 32, "harvest", "урожай", GameSession.StatHarvested, 15, 6, new[] { ("food_can", 3), ("cloth", 3) }, null, DailyNeed.Production),
                DailySpec(DailySlot.Base, 33, "expedition", "вылазка", GameSession.StatExpeditionsSent, 1, 0, new[] { ("food_can", 4), ("water", 4) }, null, DailyNeed.Expedition),
            };

            var database = AssetDatabase.LoadAssetAtPath<QuestDatabase>(DatabasePath);
            bool created = database == null;
            if (created)
            {
                database = ScriptableObject.CreateInstance<QuestDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
            }
            var list = new List<QuestData>(database.Quests);
            var byId = new Dictionary<string, QuestData>();
            foreach (QuestData quest in list)
            {
                if (quest != null)
                {
                    byId[quest.id] = quest;
                }
            }

            bool changed = created;
            foreach (Spec spec in specs)
            {
                string path = Folder + "/" + spec.File + ".asset";
                var quest = AssetDatabase.LoadAssetAtPath<QuestData>(path);
                if (quest == null)
                {
                    quest = ScriptableObject.CreateInstance<QuestData>();
                    quest.id = spec.Id;
                    quest.devName = spec.DevName;
                    quest.titleKey = "quest." + spec.Id + ".title";
                    quest.descriptionKey = "quest." + spec.Id + ".desc";
                    quest.kind = spec.Kind;
                    quest.order = spec.Order;
                    quest.needStat = spec.Branch.stat;
                    quest.needValue = spec.Branch.value;
                    quest.needLocationId = spec.Location;
                    quest.rewardKey = spec.Gift ? "quest." + spec.Id + ".gift" : null;
                    quest.goals = new List<QuestGoal>(spec.Goals);
                    quest.recordKey = spec.Record ? "quest." + spec.Id + ".record" : null;
                    quest.recordStat = spec.RecordStat;
                    quest.seasonal = spec.Seasonal;
                    quest.season = spec.Season;
                    quest.survivorRequest = spec.Request;
                    quest.expireHours = spec.ExpireHours;
                    quest.rewardStat = spec.RewardStat;
                    quest.rewardStatAmount = spec.RewardStatAmount;
                    quest.rewardMood = spec.RewardMood;
                    quest.failMood = spec.FailMood;
                    quest.raidContract = spec.Contract;
                    quest.contractLocationId = spec.ContractLocation;
                    quest.requiresBossDefeated = spec.BossAgain;
                    quest.hiddenUntilDone = spec.Hidden;
                    quest.afterFinale = spec.AfterFinale;
                    quest.daily = spec.Daily;
                    quest.dailySlot = spec.Slot;
                    quest.dailyNeed = spec.Need;
                    quest.dailyWeight = spec.Weight;
                    foreach (var (id, count) in spec.Rewards)
                    {
                        ItemData item = Item(id);
                        if (item != null)
                        {
                            quest.rewards.Add(new ItemStack(item, count));
                        }
                        else
                        {
                            Debug.LogWarning($"[Survival Life] Задание {spec.Id}: нет предмета {id}");
                        }
                    }
                    AssetDatabase.CreateAsset(quest, path);
                    Debug.Log("[Survival Life] Создано задание " + path);
                    changed = true;
                }
                byId[quest.id] = quest;
                if (!list.Contains(quest))
                {
                    list.Add(quest);
                    changed = true;
                }
            }
            // Связи — после создания всех (задание может требовать любое другое)
            foreach (Spec spec in specs)
            {
                QuestData quest = byId[spec.Id];
                if (quest.requires.Count == 0 && spec.Requires.Length > 0)
                {
                    foreach (string id in spec.Requires)
                    {
                        if (byId.TryGetValue(id, out QuestData required))
                        {
                            quest.requires.Add(required);
                        }
                    }
                    EditorUtility.SetDirty(quest);
                    changed = true;
                }
            }

            if (changed)
            {
                database.SetQuests(list);
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssets();
            }
            UpdateDailySettings(list, items);
            return database;
        }

        private static string Pascal(string id)
        {
            var parts = id.Split('_');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length > 0)
                {
                    parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
                }
            }
            return string.Join(string.Empty, parts);
        }
    }
}
