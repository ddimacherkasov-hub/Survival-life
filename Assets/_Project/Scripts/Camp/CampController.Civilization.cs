using System;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Поселение («Новая цивилизация»): основать, назвать, выбрать курс. Статус даётся один раз и навсегда.
    /// Прибавки курса спрашивать у <see cref="CourseBonus"/>.
    /// </summary>
    public partial class CampController
    {
        private CivilizationSettings civilizationSettings;

        public CivilizationSettings Civilization =>
            civilizationSettings != null ? civilizationSettings : civilizationSettings = CivilizationSettings.Load();

        private CivilizationState Civ => State.legacy.civ;

        /// <summary>Основали, переименовали или сменили курс.</summary>
        public event Action SettlementChanged;

        public bool IsSettlement => Civ.founded;

        public string SettlementName => string.IsNullOrEmpty(Civ.name) ? Loc.Get("civ.default_name") : Civ.name;

        /// <summary>Сколько народу в поселении: Вилли и выжившие (вылеченный дед — среди них).</summary>
        public int Population => 1 + State.survivors.Count;

        /// <summary>Задание «Новая цивилизация» идёт, поселение ещё не основано.</summary>
        public bool IsFoundingSettlement => !IsSettlement && Civilization != null &&
                                            State.quests.Exists(q => q.id == CivilizationSettings.QuestId && q.status == QuestState.Active);

        /// <summary>Отладка: считать все условия выполненными (до выхода с базы).</summary>
        public bool DebugCivilizationReady { get; set; }

        // ---------- Основать ----------

        public bool CanFound => IsFoundingSettlement && CivilizationGoals.CountDone() >= CivilizationGoals.Count;

        public bool TryFoundSettlement(string name)
        {
            if (!CanFound)
            {
                return false;
            }
            Civ.founded = true;
            Civ.name = CleanName(name);
            Session.AddStat(GameSession.StatCivilization, 1, false);
            GetComponent<CampJournal>()?.Add(Loc.Format("ui.civ.journal", SettlementName), false);
            Debug.Log("[Camp] Поселение основано: " + SettlementName);
            Session.Save();
            SettlementChanged?.Invoke();
            return true;
        }

        public void RenameSettlement(string name)
        {
            if (IsSettlement)
            {
                Civ.name = CleanName(name);
                Session.Save();
                SettlementChanged?.Invoke();
            }
        }

        private static string CleanName(string name)
        {
            string clean = string.Empty;
            foreach (char c in name ?? string.Empty)
            {
                clean += SaveSlots.IsTitleChar(c) ? c.ToString() : string.Empty;
            }
            clean = clean.Trim();
            return clean.Length > CivilizationSettings.MaxNameLength ? clean.Substring(0, CivilizationSettings.MaxNameLength).Trim() : clean;
        }

        // ---------- Курс ----------

        public CourseData Course => IsSettlement && Civilization != null ? Civilization.Course(Civ.course) : null;

        /// <summary>Сколько секунд курс менять ещё нельзя. Первый раз — сразу.</summary>
        public float SecondsToCourse => Course == null ? 0f : Mathf.Clamp((float)TimeSpan.FromTicks(
            Civ.courseUtcTicks + (long)(Civilization.courseHours * TimeSpan.TicksPerHour) - DateTime.UtcNow.Ticks).TotalSeconds, 0f, Civilization.courseHours * 3600f);

        public bool TrySetCourse(CourseData course)
        {
            if (!IsSettlement || course == null || course == Course || SecondsToCourse > 0f)
            {
                return false;
            }
            AccrueAll(); // до смены скорости — по старой
            Civ.course = course.id;
            Civ.courseUtcTicks = DateTime.UtcNow.Ticks;
            Debug.Log("[Camp] Курс поселения: " + course.id);
            OnWorkersChanged(null); // производство пересчитать и показать
            SettlementChanged?.Invoke();
            return true;
        }

        /// <summary>Прибавка от курса сейчас: 0 — курс другой или поселения ещё нет.</summary>
        public float CourseBonus(SettlementCourse course) => Course is { } now && now.course == course ? now.bonus : 0f;

        /// <summary>Курс на оборону: столько прибавляет каждому аванпосту.</summary>
        public int CourseOutpostPower => Course?.outpostPower ?? 0;

        /// <summary>Отладка: курс снова можно сменить.</summary>
        public void DebugFreeCourse() => Civ.courseUtcTicks = 0;
    }
}
