using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>Запись дневника о зомби, рейдере или боссе. Числа и слабости не хранятся: их читают из данных врага.</summary>
    [Serializable]
    public class DiaryEntry
    {
        public ZombieData zombie;
        [Tooltip("Вместо zombie — у рейдеров")]
        public RaiderData raider;
        [Tooltip("Портрет с прозрачным фоном: из него же силуэт")]
        public Texture2D picture;
        [Tooltip("Только у боссов: id локации")]
        public string bossLocationId;
        [Tooltip("Счётчик, после которого заметка другая: diary.<id>.text_later")]
        public string laterStat;

        public string Id => zombie != null ? zombie.id : raider.id;
        public string NameKey => zombie != null ? zombie.nameKey : raider.nameKey;
        /// <summary>Заметка Вилли.</summary>
        public string TextKey => "diary." + Id + (!string.IsNullOrEmpty(laterStat) && GameSession.Instance.GetStat(laterStat) > 0 ? ".text_later" : ".text");
        public bool IsBoss => !string.IsNullOrEmpty(bossLocationId);

        /// <summary>Сколько таких убито. Босс мог быть побеждён раньше, чем победы стали считать, — тогда 1.</summary>
        public int Kills
        {
            get
            {
                GameSession session = GameSession.Instance;
                int kills = session.GetStat(RaidStats.KillsByTypePrefix + Id);
                return IsBoss ? Mathf.Max(kills, session.BossWinsAt(bossLocationId, 1), TrophySet.IsWon(bossLocationId) ? 1 : 0) : kills;
            }
        }

        /// <summary>Запись открыта: победили — или это босс, о котором в бою дали совет (его можно перечитать до победы).</summary>
        public bool IsOpen => Kills > 0 || IsBoss && GameSession.Instance.Camp.tutorial.done.Contains(TipPrefix + Id);

        /// <summary>Начало id совета о боссе в пройденных шагах обучения: <c>tip_boss_butcher</c> (в сохранении — не менять).</summary>
        public const string TipPrefix = "tip_";

        /// <summary>Открыта, но в дневнике её ещё не читали.</summary>
        public bool IsNew => IsOpen && GameSession.Instance.GetStat(DiaryBook.SeenPrefix + Id) == 0;

        public void MarkSeen()
        {
            if (IsNew)
            {
                GameSession.Instance.AddStat(DiaryBook.SeenPrefix + Id, 1, false);
            }
        }
    }

    /// <summary>
    /// Дневник Вилли: кто в нём может быть и записки. Своего списка в сохранении нет: запись открыта, если есть счётчик убийств
    /// (<c>kills:armored</c>), босс — если побеждён или о нём уже дали совет в бою, записка — если получена награда за её задание. Поэтому в старых играх
    /// всё уже убитое и найденное открыто сразу. Ассет Resources/Diary собирает Survival Life → Diary → Build.
    /// </summary>
    public class DiaryBook : ScriptableObject
    {
        public const string ResourcePath = "Diary";

        /// <summary>Счётчик «запись уже читали»: <c>diary_seen:armored</c>.</summary>
        public const string SeenPrefix = "diary_seen:";
        /// <summary>1 — дневник появился в этой игре, 2 — его уже открывали.</summary>
        private const string Begun = "diary_begun";

        [Tooltip("Раскрытая тетрадь 1800×936")]
        public Texture2D page;
        public Sprite icon;
        public QuestDatabase quests;
        [Tooltip("Зомби и рейдеры, по порядку на странице")]
        public List<DiaryEntry> enemies = new List<DiaryEntry>();
        public List<DiaryEntry> bosses = new List<DiaryEntry>();

        public static DiaryBook Load() => Resources.Load<DiaryBook>(ResourcePath);

        public IEnumerable<DiaryEntry> Entries
        {
            get
            {
                foreach (DiaryEntry entry in enemies)
                {
                    yield return entry;
                }
                foreach (DiaryEntry entry in bosses)
                {
                    yield return entry;
                }
            }
        }

        public List<DiaryEntry> NewOnes => new List<DiaryEntry>(Entries).FindAll(e => e.IsNew);

        /// <summary>
        /// Первый запуск с дневником. В старой игре открытых записей сразу много: они не «новые», метка будет только
        /// на самой кнопке, пока дневник не открыли в первый раз.
        /// </summary>
        public void Begin()
        {
            GameSession session = GameSession.Instance;
            if (session.GetStat(Begun) > 0)
            {
                return;
            }
            foreach (DiaryEntry entry in Entries)
            {
                entry.MarkSeen();
            }
            session.AddStat(Begun, 1, false);
        }

        /// <summary>Дневник открыли.</summary>
        public void MarkOpened()
        {
            GameSession session = GameSession.Instance;
            session.AddStat(Begun, 2 - session.GetStat(Begun), false);
        }

        /// <summary>Есть что прочитать: новая запись или дневник, в который ещё не заглядывали.</summary>
        public bool HasNews
        {
            get
            {
                bool untouched = GameSession.Instance.GetStat(Begun) < 2;
                foreach (DiaryEntry entry in Entries)
                {
                    if (entry.IsNew || (untouched && entry.IsOpen))
                    {
                        return true;
                    }
                }
                return untouched && Notes(out _).Count > 0;
            }
        }

        /// <summary>
        /// Найденные записки по порядку истории и сколько их всего. Записки о судьбе деда (hiddenUntilDone) — одна из трёх,
        /// поэтому в счёт идут за одну.
        /// </summary>
        public List<QuestData> Notes(out int total)
        {
            var found = new List<QuestData>();
            total = 0;
            bool fate = false;
            if (quests == null)
            {
                return found;
            }
            List<QuestState> states = GameSession.Instance.Camp.quests;
            foreach (QuestData quest in quests.Quests)
            {
                if (quest == null || string.IsNullOrEmpty(quest.recordKey))
                {
                    continue;
                }
                if (!quest.hiddenUntilDone || !fate)
                {
                    total++;
                }
                fate |= quest.hiddenUntilDone;
                if (states != null && states.Exists(s => s.id == quest.id && s.status == QuestState.Claimed))
                {
                    found.Add(quest);
                }
            }
            found.Sort((a, b) => a.order.CompareTo(b.order));
            return found;
        }
    }
}
