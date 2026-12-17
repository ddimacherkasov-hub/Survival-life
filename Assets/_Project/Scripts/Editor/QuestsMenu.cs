using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Quests;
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
            public QuestGoal[] Goals;
            public (string item, int count)[] Rewards = new (string, int)[0];
            /// <summary>Есть запись (quest.&lt;id&gt;.record) — страница дневника и т.п.</summary>
            public bool Record;
        }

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

                // Акт 1 «Выжить»: своя еда и вода → стены и первая ночь → первые выжившие → своя община
                new Spec
                {
                    Id = "act1_garden", DevName = "Своя еда", File = "Q_Act1_Garden", Order = 10,
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Build, building = Building("garden") } },
                    Rewards = new[] { ("wood", 10), ("water", 5) },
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
                    Goals = new[] { new QuestGoal { type = QuestGoalType.Build, building = Building("wall") } },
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
                    quest.goals = new List<QuestGoal>(spec.Goals);
                    quest.recordKey = spec.Record ? "quest." + spec.Id + ".record" : null;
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
