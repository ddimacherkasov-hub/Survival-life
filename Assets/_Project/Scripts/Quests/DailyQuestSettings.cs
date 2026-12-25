using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>
    /// Квесты на день: из чего выбирать, сколько убить в рейде «без урона», что в ящике дня и в большом ящике.
    /// Лежит в Resources: список нужен и на базе, и в рейде (пауза), а сцены про него не знают.
    /// Создаёт меню Survival Life → Create Default Quests.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Life/Daily Quest Settings", fileName = "DailyQuests")]
    public class DailyQuestSettings : ScriptableObject
    {
        public const string ResourcePath = "Quests/DailyQuests";

        [Serializable]
        public class RareItem
        {
            public ItemData item;
            [Min(1)] public int count = 1;
            [Tooltip("Кладётся в ящик, когда эта локация открыта. Пусто — с самого начала")]
            public string fromLocation;
        }

        [Tooltip("Квесты на день (у каждого QuestData.daily). Новые — сюда и в базу заданий")]
        public List<QuestData> pool = new List<QuestData>();
        [Tooltip("После какого задания открываются квесты на день")]
        public QuestData unlockAfter;
        [Tooltip("Пока босс этой локации жив, игрок — новичок: у целей берётся easyCount")]
        public string noviceUntilBoss = "junkyard";
        [Tooltip("«Рейд без урона» засчитывается, если убито не меньше")]
        [Min(0)] public int cleanRaidKills = 10;

        [Header("Ящик дня: за все три задания")]
        public List<ItemStack> box = new List<ItemStack>();
        [Header("Большой ящик: за каждые столько полных дней (пропуск счёт не сжигает)")]
        [Min(1)] public int bigBoxDays = 5;
        public List<ItemStack> bigBox = new List<ItemStack>();
        [Min(1)] public int bigBoxRares = 2;
        [Header("Редкая вещь (от ранних к поздним)")]
        public List<RareItem> rares = new List<RareItem>();

        public static DailyQuestSettings Load() => Resources.Load<DailyQuestSettings>(ResourcePath);

        public QuestData GetById(string id) => pool.Find(q => q != null && q.id == id);

        /// <summary>Сколько нужно для цели: новичку меньше.</summary>
        public static int Target(QuestGoal goal, bool easy) =>
            Mathf.Max(1, easy && goal.easyCount > 0 ? goal.easyCount : goal.count);

        /// <summary>Редкие вещи, которые игроку уже по пути: сначала гранаты, с первых локаций — фрагменты и пластины.</summary>
        public List<RareItem> RaresFor(GameSession session)
        {
            var open = rares.FindAll(r => r != null && r.item != null && IsOpen(session, r.fromLocation));
            // Как только пошли фрагменты и пластины, гранаты в ящик больше не кладём
            return open.Exists(r => !string.IsNullOrEmpty(r.fromLocation))
                ? open.FindAll(r => !string.IsNullOrEmpty(r.fromLocation))
                : open;
        }

        private static bool IsOpen(GameSession session, string locationId)
        {
            if (string.IsNullOrEmpty(locationId))
            {
                return true;
            }
            LocationData location = session.Locations != null ? session.Locations.GetById(locationId) : null;
            return location != null && session.CanStartRaid(location);
        }
    }
}
