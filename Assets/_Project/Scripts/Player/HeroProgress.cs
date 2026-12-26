using System;
using System.Collections.Generic;
using SurvivalLife.Save;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Player
{
    /// <summary>
    /// Прогресс героя между рейдами: уровень, опыт, свободные очки, вложенные очки навыков.
    /// Живёт всю игру (DontDestroyOnLoad), хранится ОТДЕЛЬНО от сохранения лагеря —
    /// в своём файле у каждого прохождения (<see cref="SaveSlots.HeroPath"/>, поле version, сейчас 1), рядом запасная копия (<see cref="SaveFile"/>).
    /// Настройки (<see cref="HeroProgressionSettings"/>) задаёт тот, у кого есть ссылка: в рейде — PlayerSkills,
    /// на базе — сцена базы (вызвать <see cref="SetSettings"/>).
    /// </summary>
    [AutoStaticsCleanup]
    public partial class HeroProgress : MonoBehaviour
    {
        private const int SaveVersion = 1;

        private static HeroProgress instance;

        private int slot; // прохождение (SaveSlots)
        private HeroProgressionSettings settings;
        private readonly Dictionary<string, int> skillPoints = new Dictionary<string, int>();
        private bool loaded;

        public static HeroProgress Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[HeroProgress]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<HeroProgress>();
                    instance.slot = SaveSlots.Current;
                    instance.Load();
                }
                return instance;
            }
        }

        /// <summary>Закрыть прохождение: следующее обращение к <see cref="Instance"/> прочитает героя выбранного слота.</summary>
        public static void Close()
        {
            if (instance != null)
            {
                instance.loaded = false;
                Destroy(instance.gameObject);
                instance = null;
            }
        }

        /// <summary>Уровень героя в слоте, не открывая его (карточка в главном меню).</summary>
        public static int ReadLevel(int slot) =>
            Mathf.Max(1, SaveFile.Read<SaveData>(SaveSlots.HeroPath(slot), saved => saved.version > 0)?.level ?? 1);

        public HeroProgressionSettings Settings => settings;
        public int Level { get; private set; } = 1;
        /// <summary>Опыт внутри текущего уровня.</summary>
        public int Xp { get; private set; }
        public int UnspentPoints { get; private set; }
        public bool IsMaxLevel => settings != null && Level >= settings.maxLevel;
        public int XpToNext => settings != null ? settings.XpToNext(Level) : 100;

        /// <summary>Сколько опыта и уровней дал последний рейд (для экрана итогов на базе).</summary>
        public int LastRaidXp { get; private set; }
        public int LastRaidLevels { get; private set; }

        /// <summary>Изменились уровень, опыт или навыки.</summary>
        public event Action Changed;

        public void SetSettings(HeroProgressionSettings value)
        {
            if (value != null && settings != value)
            {
                settings = value;
                Changed?.Invoke();
            }
        }

        public int GetPoints(string skillId)
        {
            return skillId != null && skillPoints.TryGetValue(skillId, out int p) ? p : 0;
        }

        /// <summary>Итоговое значение навыка (очки × прибавка). Нет настроек или навыка — 0.</summary>
        public float Value(string skillId)
        {
            HeroSkillDefinition def = settings != null ? settings.Find(skillId) : null;
            return def != null ? def.ValueAt(GetPoints(skillId)) : 0f;
        }

        public bool CanAddPoint(string skillId)
        {
            HeroSkillDefinition def = settings != null ? settings.Find(skillId) : null;
            return def != null && UnspentPoints > 0 && GetPoints(skillId) < def.maxPoints;
        }

        /// <summary>Свободные очки, которые есть куда вложить: все навыки полные — 0, напоминать незачем.</summary>
        public int PointsToSpend
        {
            get
            {
                if (UnspentPoints <= 0 || settings == null)
                {
                    return 0;
                }
                int room = 0;
                foreach (HeroSkillDefinition def in settings.skills)
                {
                    room += def != null ? Mathf.Max(0, def.maxPoints - GetPoints(def.id)) : 0;
                }
                return Mathf.Min(UnspentPoints, room);
            }
        }

        public bool TryAddPoint(string skillId)
        {
            if (!CanAddPoint(skillId))
            {
                return false;
            }
            skillPoints[skillId] = GetPoints(skillId) + 1;
            UnspentPoints--;
            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Сколько очков вложено в навыки.</summary>
        public int SpentPoints
        {
            get
            {
                int sum = 0;
                foreach (int points in skillPoints.Values)
                {
                    sum += points;
                }
                return sum;
            }
        }

        /// <summary>Вернуть все вложенные очки, чтобы распределить их заново. Уровень и опыт не меняются.</summary>
        public void ResetSkills()
        {
            UnspentPoints += SpentPoints;
            skillPoints.Clear();
            Save();
            Changed?.Invoke();
        }

        /// <summary>Добавить опыт (в рейде — только при выходе). Возвращает, сколько уровней получено.</summary>
        public int AddXp(int amount)
        {
            if (amount <= 0 || settings == null)
            {
                return 0;
            }
            int levels = 0;
            Xp += amount;
            while (Level < settings.maxLevel && Xp >= settings.XpToNext(Level))
            {
                Xp -= settings.XpToNext(Level);
                Level++;
                UnspentPoints += settings.pointsPerLevel;
                levels++;
            }
            if (Level >= settings.maxLevel)
            {
                Xp = 0;
            }
            Save();
            Changed?.Invoke();
            return levels;
        }

        /// <summary>Итог рейда: записать, сколько опыта и уровней получено (для базы).</summary>
        public void RecordRaid(int xp, int levels)
        {
            LastRaidXp = xp;
            LastRaidLevels = levels;
        }

        // ---------- Сохранение ----------

        [Serializable]
        private class SaveData
        {
            public int version;
            public int level = 1;
            public int xp;
            public int unspentPoints;
            public List<SkillEntry> skills = new List<SkillEntry>();
        }

        [Serializable]
        private class SkillEntry
        {
            public string id;
            public int points;
        }

        private string SavePath => SaveSlots.HeroPath(slot);

        private void Load()
        {
            loaded = true;
            try
            {
                var data = SaveFile.Read<SaveData>(SavePath, saved => saved.version > 0);
                if (data == null)
                {
                    return;
                }
                Level = Mathf.Max(1, data.level);
                Xp = Mathf.Max(0, data.xp);
                UnspentPoints = Mathf.Max(0, data.unspentPoints);
                skillPoints.Clear();
                if (data.skills != null)
                {
                    foreach (SkillEntry e in data.skills)
                    {
                        if (e != null && !string.IsNullOrEmpty(e.id) && e.points > 0)
                        {
                            skillPoints[e.id] = e.points;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HeroProgress] Не удалось прочитать " + SavePath + ": " + e.Message);
            }
        }

        /// <summary>Записать на диск. false — не записалось.</summary>
        public bool Save()
        {
            if (!loaded)
            {
                return false;
            }
            var data = new SaveData
            {
                version = SaveVersion,
                level = Level,
                xp = Xp,
                unspentPoints = UnspentPoints,
            };
            foreach (KeyValuePair<string, int> pair in skillPoints)
            {
                data.skills.Add(new SkillEntry { id = pair.Key, points = pair.Value });
            }
            try
            {
                SaveFile.Write(SavePath, JsonUtility.ToJson(data, true));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HeroProgress] Не удалось сохранить: " + e.Message);
                return false;
            }
        }

        /// <summary>Новая игра: уровень 1, опыт и навыки по нулям, файл героя удалён.</summary>
        public void ResetProgress()
        {
            SaveFile.Delete(SavePath);
            Level = 1;
            Xp = 0;
            UnspentPoints = 0;
            LastRaidXp = 0;
            LastRaidLevels = 0;
            skillPoints.Clear();
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        /// <summary>Отладка: сбросить прогресс героя (уровень 1, всё по нулям).</summary>
        [UnityEditor.MenuItem("Survival Life/Debug/Reset Hero Progress")]
        private static void DebugReset()
        {
            if (instance != null)
            {
                instance.ResetProgress();
            }
            else
            {
                SaveFile.Delete(SaveSlots.HeroPath(SaveSlots.Current));
            }
            Debug.Log("[HeroProgress] Прогресс героя сброшен");
        }

        /// <summary>Отладка: +1 уровень (в Play).</summary>
        [UnityEditor.MenuItem("Survival Life/Debug/Hero +1 Level (Play)")]
        private static void DebugLevelUp()
        {
            if (instance != null && instance.settings != null)
            {
                instance.AddXp(instance.XpToNext - instance.Xp);
            }
        }
#endif
    }
}
