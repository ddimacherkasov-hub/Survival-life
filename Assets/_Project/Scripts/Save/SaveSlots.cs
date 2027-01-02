using System;
using System.Collections.Generic;
using System.IO;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Player;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>Прохождение в слоте — для карточки в главном меню.</summary>
    public class SlotInfo
    {
        public int Slot;
        /// <summary>Подпись игрока. Пусто — не подписано, показывать «Прохождение N».</summary>
        public string Title;
        public int HeroLevel;
        public int Survivors;
        public int Raids;
        /// <summary>Имя поселения («Новая цивилизация»); null — ещё не основано.</summary>
        public string Settlement;
        /// <summary>Номер суток с начала календаря, 0 — первые.</summary>
        public int DayIndex;
        /// <summary>Пройденные локации по порядку.</summary>
        public List<LocationData> Passed = new List<LocationData>();
        /// <summary>Сколько всего локаций показывать: лагерь рейдеров — только когда найден.</summary>
        public int KnownLocations;
        /// <summary>Где побеждён последний из новых боссов; null — ни одного.</summary>
        public LocationData LastBoss;
        /// <summary>Первое идущее задание сюжета — то же, что в строке цели на базе; null — нет.</summary>
        public QuestData Goal;
        /// <summary>Когда играли в последний раз (местное время).</summary>
        public DateTime Played;
    }

    /// <summary>
    /// Три прохождения. У каждого свои файлы — лагерь, герой и подпись, рядом у каждого запасная копия (<see cref="SaveFile"/>).
    /// Имена файлов первого слота — прежние, поэтому игра, начатая до появления слотов, сама стала первым прохождением.
    /// Какой слот открыт, помнит устройство; <see cref="GameSession"/> и <see cref="HeroProgress"/> берут пути отсюда.
    /// </summary>
    public static class SaveSlots
    {
        public const int Count = 3;
        public const int MaxTitleLength = 20;

        /// <summary>Не прохождение, а его копия для пробы бункера: свои файлы, в меню её нет.</summary>
        public const int Probe = -1;

        private const string CurrentKey = "save.slot";

        /// <summary>Открытый слот, 0..2.</summary>
        public static int Current => Mathf.Clamp(PlayerPrefs.GetInt(CurrentKey, 0), 0, Count - 1);

        public static string CampPath(int slot) => PathOf("survival_life_save", slot);
        public static string HeroPath(int slot) => PathOf("survival_life_hero", slot);
        private static string TitlePath(int slot) => PathOf("survival_life_slot", slot);

        private static string PathOf(string name, int slot) =>
            Path.Combine(Application.persistentDataPath, name + (slot == Probe ? "_bunker" : slot > 0 ? "_" + (slot + 1) : string.Empty) + ".json");

        /// <summary>
        /// Снять для пробы копию открытого прохождения; fresh — даже если копия уже есть. Файлы прохождения только читаются:
        /// SaveFile.Read переименовал бы испорченный. Читать нечего — проба начнёт с пустого склада.
        /// </summary>
        public static void CopyForProbe(bool fresh)
        {
            if (!fresh && SaveFile.Exists(CampPath(Probe)))
            {
                return;
            }
            SaveFile.Delete(CampPath(Probe));
            string from = CampPath(Current);
            if (File.Exists(from))
            {
                SaveFile.Write(CampPath(Probe), File.ReadAllText(from));
            }
        }

        public static bool Exists(int slot) => SaveFile.Exists(CampPath(slot));

        /// <summary>
        /// <see cref="Read"/> вернул null: слот пустой или лагерь в нём не читается? Повреждённый нельзя показывать пустым:
        /// новая игра в нём стёрла бы героя, а его файл обычно цел.
        /// </summary>
        public static bool IsDamaged(int slot) => SaveFile.IsDamaged(CampPath(slot));

        /// <summary>
        /// Освободить слот для новой игры. Повреждённый лагерь откладывается, а Вилли с уровнем и навыками остаётся.
        /// </summary>
        public static void PrepareNew(int slot)
        {
            if (!IsDamaged(slot))
            {
                Delete(slot); // остатки: подпись без игры, если её закрыли на комиксе
                return;
            }
            if (slot == Current)
            {
                CloseSession();
            }
            SaveFile.PutAside(CampPath(slot));
        }

        /// <summary>Открыть слот: следующая сцена загрузит его с диска, от прошлого прохождения в памяти ничего не останется.</summary>
        public static void Select(int slot)
        {
            CloseSession();
            PlayerPrefs.SetInt(CurrentKey, Mathf.Clamp(slot, 0, Count - 1));
            PlayerPrefs.Save();
        }

        /// <summary>Закрыть прохождение (в главном меню). Сохранить его нужно до этого.</summary>
        public static void CloseSession()
        {
            GameSession.Close();
            HeroProgress.Close();
        }

        /// <summary>Удалить прохождение вместе с запасными копиями. Остальные слоты не трогает.</summary>
        public static void Delete(int slot)
        {
            if (slot == Current)
            {
                CloseSession();
            }
            SaveFile.Delete(CampPath(slot));
            SaveFile.Delete(HeroPath(slot));
            SaveFile.Delete(TitlePath(slot));
        }

        // ---------- Подпись ----------

        [Serializable]
        private class TitleData
        {
            public int version;
            public string title;
        }

        public static void SetTitle(int slot, string title)
        {
            try
            {
                SaveFile.Write(TitlePath(slot), JsonUtility.ToJson(new TitleData { version = 1, title = CleanTitle(title) }));
            }
            catch (Exception e)
            {
                Debug.LogError("[SaveSlots] Не удалось сохранить подпись: " + e.Message);
            }
        }

        private static string GetTitle(int slot) =>
            CleanTitle(SaveFile.Read<TitleData>(TitlePath(slot), saved => saved.version > 0)?.title);

        /// <summary>Можно ли ввести этот знак: угловые скобки сломали бы разметку надписей.</summary>
        public static bool IsTitleChar(char c) => c != '<' && c != '>' && !char.IsControl(c);

        private static string CleanTitle(string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                return string.Empty;
            }
            string clean = string.Concat(Array.FindAll(title.ToCharArray(), IsTitleChar)).Trim();
            return clean.Length > MaxTitleLength ? clean.Substring(0, MaxTitleLength).Trim() : clean;
        }

        // ---------- Сводка ----------

        /// <summary>То, что карточке нужно из файла лагеря (остальные поля файла пропускаются).</summary>
        [Serializable]
        private class CampFile
        {
            public int version;
            public CampState camp;
        }

        /// <summary>Прочитать слот, не открывая его. null — пусто или не читается ни сохранение, ни его копия.</summary>
        public static SlotInfo Read(int slot, LocationDatabase locations, QuestDatabase quests, DayCycleSettings day)
        {
            string path = CampPath(slot);
            CampFile file = SaveFile.Read<CampFile>(path, saved => saved.version > 0);
            if (file == null)
            {
                return null;
            }
            CampState camp = file.camp ?? new CampState();
            var info = new SlotInfo
            {
                Slot = slot,
                Title = GetTitle(slot),
                HeroLevel = HeroProgress.ReadLevel(slot),
                Survivors = camp.survivors?.Count ?? 0,
                Raids = GameSession.StatOf(camp, GameSession.StatRaids),
                Played = PlayedAt(path),
                Settlement = camp.legacy?.civ is { founded: true } civ
                    ? string.IsNullOrEmpty(civ.name) ? Localization.Loc.Get("civ.default_name") : civ.name : null,
            };
            if (camp.calendarStartUtcTicks > 0)
            {
                info.DayIndex = DayCycle.DayIndex(day, camp.calendarStartUtcTicks, DateTime.UtcNow.Ticks);
            }
            foreach (LocationData location in locations.Locations)
            {
                bool passed = GameSession.IsLocationPassed(camp, location);
                if (passed)
                {
                    info.Passed.Add(location);
                }
                bool known = location.hiddenUntilOpen ? GameSession.IsLocationPassed(camp, locations.GetById(location.requiredLocationId)) &&
                        (location.id != Raid.LabFloors.LocationId || Raid.CityStory.IsRoadOpen(camp))
                    : location.id != GameSession.RaiderCampId || camp.raiders is { campFound: true };
                if (passed || known)
                {
                    info.KnownLocations++;
                }
            }
            if (camp.defeatedBosses != null && camp.defeatedBosses.Count > 0)
            {
                info.LastBoss = locations.GetById(camp.defeatedBosses[camp.defeatedBosses.Count - 1]);
            }
            info.Goal = GoalOf(camp, quests);
            return info;
        }

        /// <summary>Слот, в который играли последним (null — все пустые).</summary>
        public static SlotInfo Latest(IEnumerable<SlotInfo> slots)
        {
            SlotInfo latest = null;
            foreach (SlotInfo info in slots)
            {
                if (info != null && (latest == null || info.Played > latest.Played))
                {
                    latest = info;
                }
            }
            return latest;
        }

        private static DateTime PlayedAt(string path)
        {
            foreach (string file in new[] { path, path + ".tmp", path + ".bak" })
            {
                if (File.Exists(file))
                {
                    return File.GetLastWriteTime(file);
                }
            }
            return DateTime.MinValue;
        }

        private static QuestData GoalOf(CampState camp, QuestDatabase quests)
        {
            QuestData best = null;
            foreach (QuestData quest in quests.Quests)
            {
                if (quest == null || quest.seasonal || quest.IsTemplate || quest.hiddenUntilDone ||
                    quest.kind != QuestKind.Story && quest.kind != QuestKind.Personal ||
                    camp.quests == null || !camp.quests.Exists(q => q.id == quest.id && q.status == QuestState.Active))
                {
                    continue;
                }
                // Как в журнале: личная история Вилли — первой
                bool personal = quest.kind == QuestKind.Personal;
                bool bestPersonal = best != null && best.kind == QuestKind.Personal;
                if (best == null || (personal == bestPersonal ? quest.order < best.order : personal))
                {
                    best = quest;
                }
            }
            return best;
        }
    }
}
