using System.Collections.Generic;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Save
{
    /// <summary>
    /// Уровни опасности локаций. Победа над боссом на уровне I открывает II, победа на II — III. Уровень II открыт везде,
    /// где босс уже побеждён, в том числе в старых сохранениях. Победы на II и выше — счётчики игры <c>boss_kills:junkyard:2</c>,
    /// поэтому формат сохранения не менялся. Выбор на сборах не сохраняется: после перезапуска игры — снова I.
    /// В походе по локациям держится выбранный уровень, но не выше открытого на новом месте.
    /// </summary>
    public partial class GameSession
    {
        private readonly Dictionary<string, int> chosenDanger = new Dictionary<string, int>();
        private readonly Dictionary<string, int> dangerBefore = new Dictionary<string, int>();
        private RaidDangerSettings dangerSettings;
        private int tripDanger = 1;    // выбран на сборах, на весь поход
        private int currentDanger = 1; // действует на этой локации

        public RaidDangerSettings DangerSettings
        {
            get
            {
                if (dangerSettings == null)
                {
                    dangerSettings = Resources.Load<RaidDangerSettings>(RaidDangerSettings.ResourcePath);
                    if (dangerSettings == null)
                    {
                        dangerSettings = ScriptableObject.CreateInstance<RaidDangerSettings>();
                    }
                }
                return dangerSettings;
            }
        }

        /// <summary>Есть ли на локации уровни (без босса — нет, там всегда I).</summary>
        public bool HasDanger(LocationData location) => location != null && location.HasBoss && DangerSettings.Max > 1;

        /// <summary>До какого уровня локация открыта: 1, 2 или 3.</summary>
        public int OpenDanger(LocationData location)
        {
            if (!HasDanger(location) || !IsLocationPassed(location))
            {
                return 1;
            }
            int open = 2;
            while (open < DangerSettings.Max && BossWinsAt(location.id, open) > 0)
            {
                open++;
            }
            return open;
        }

        /// <summary>Сколько раз босс локации побеждён на этом уровне (на уровне I — всего, со всеми уровнями).</summary>
        public int BossWinsAt(string locationId, int level) => GetStat(BossWinsKey(locationId, level));

        /// <summary>Счётчик побед: <c>boss_kills:junkyard</c> — всего, <c>boss_kills:junkyard:2</c> — на уровне II.</summary>
        public static string BossWinsKey(string locationId, int level) =>
            Raid.RaidStats.BossKillsAtPrefix + locationId + (level > 1 ? ":" + level : string.Empty);

        /// <summary>Уровень, выбранный на сборах для этой локации.</summary>
        public int ChosenDanger(LocationData location) =>
            location != null && chosenDanger.TryGetValue(location.id, out int level) ? Mathf.Clamp(level, 1, OpenDanger(location)) : 1;

        public void ChooseDanger(LocationData location, int level)
        {
            if (location != null)
            {
                chosenDanger[location.id] = Mathf.Clamp(level, 1, OpenDanger(location));
            }
        }

        /// <summary>Уровень рейда, который идёт сейчас; вне рейда — 1.</summary>
        public int CurrentDanger => inRaid ? currentDanger : 1;

        public RaidDangerLevel DangerRules => DangerSettings.RulesFor(CurrentDanger);

        /// <summary>На каком уровне окажется герой, если уйдёт отсюда на другую локацию.</summary>
        public int TravelDanger(LocationData location) => Mathf.Min(tripDanger, OpenDanger(location));

        /// <summary>Уровень, который открылся на этой локации в нынешнем рейде; 0 — ничего нового.</summary>
        public int NewDanger(LocationData location) =>
            location != null && dangerBefore.TryGetValue(location.id, out int before) && OpenDanger(location) > before ? OpenDanger(location) : 0;

        private void PlanDanger(LocationData location)
        {
            currentDanger = tripDanger = ChosenDanger(location);
            dangerBefore.Clear();
            if (locationDatabase == null)
            {
                return;
            }
            foreach (LocationData each in locationDatabase.Locations)
            {
                if (each != null)
                {
                    dangerBefore[each.id] = OpenDanger(each);
                }
            }
        }

        /// <summary>Что открылось за рейд: локация и её новый уровень.</summary>
        private void ReportDanger(RaidResult result)
        {
            foreach (KeyValuePair<string, int> before in dangerBefore)
            {
                int now = OpenDanger(locationDatabase != null ? locationDatabase.GetById(before.Key) : null);
                if (now > before.Value)
                {
                    result.OpenedDanger.Add(new KeyValuePair<string, int>(before.Key, now));
                }
            }
            dangerBefore.Clear();
        }
    }
}
