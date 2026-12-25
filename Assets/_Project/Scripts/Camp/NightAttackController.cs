using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Ночные нападения на цифрах (этап 6.2, на объекте Camp). Орда приходит в attackHour часов базы — в ближайшую ночь
    /// не раньше чем через hoursBetweenAttacks реальных часов после прошлой. Бой: огонь (охрана + турели с патронами)
    /// против силы орды; непогашенное бьёт по частоколу и турелям; не выдержали — прорыв: пропадает часть склада,
    /// ранения, настроение. Пока игра закрыта — одно нападение за отсутствие, считается при входе.
    /// Отчёт сохраняется и показывается утром (NightReportWindow).
    /// </summary>
    [DefaultExecutionOrder(26)]
    public class NightAttackController : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private DayCycle dayCycle;
        [SerializeField] private RadioBroadcast radio;

        private float nextCheck;

        /// <summary>Нападение посчитано (отчёт в State.report).</summary>
        public event Action<NightAttackReport> Resolved;

        private GameSession Session => GameSession.Instance;
        private NightAttackState State => Session.Camp.attack;
        private NightAttackSettings Settings => camp != null ? camp.AttackSettings : null;
        private long Now => dayCycle != null ? dayCycle.NowTicks : DateTime.UtcNow.Ticks;
        private float SecondsPerHour => dayCycle != null ? dayCycle.SecondsPerHour : 60f;

        public int Attacks => State.attacks;
        public bool HasReport => State.hasReport;
        public NightAttackReport Report => State.report;

        private void Awake()
        {
            if (camp == null)
            {
                camp = GetComponent<CampController>();
            }
            if (dayCycle == null)
            {
                dayCycle = FindAnyObjectByType<DayCycle>();
            }
            if (radio == null)
            {
                radio = GetComponent<RadioBroadcast>();
            }
            // Пока игра была закрыта: вещание было включено — шло всё это время (до того, как радио досчитает топливо)
            AccrueNoise(Session != null && Session.Camp.broadcastOn);
        }

        private void Start()
        {
            if (State.startUtcTicks == 0)
            {
                // Новая игра — отсюда; старое сохранение (до версии 31) — мягкий старт уже прошёл, сутки считаем от сейчас
                float gentle = Settings != null ? Settings.gentleHours : 0f;
                State.startUtcTicks = State.nextAttackUtcTicks == 0
                    ? DateTime.UtcNow.Ticks
                    : DateTime.UtcNow.Ticks - (long)(gentle * TimeSpan.TicksPerHour);
            }
            if (State.nextAttackUtcTicks == 0)
            {
                // Новая игра или сохранение до нападений: первое — не сразу
                Schedule(Now + HoursToTicks(Settings != null ? Settings.firstAttackDelayHours : 1f, true));
            }
            else
            {
                Check(true);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                AccrueNoise(radio != null && radio.IsOn);
                Check(false);
            }
        }

        // ---------- Риск радио (6.4) ----------

        /// <summary>Учесть время с прошлого учёта: шло вещание — копится «шум» для следующей орды.</summary>
        private void AccrueNoise(bool broadcasting)
        {
            if (Session == null)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            if (broadcasting && State.noiseUtcTicks > 0 && now > State.noiseUtcTicks)
            {
                State.broadcastSeconds += (float)((now - State.noiseUtcTicks) / (double)TimeSpan.TicksPerSecond);
                State.broadcastSeconds = Mathf.Min(State.broadcastSeconds, IntervalSeconds);
            }
            State.noiseUtcTicks = now;
        }

        private float IntervalSeconds => Settings != null ? Mathf.Max(1f, Settings.hoursBetweenAttacks * 3600f) : 7200f;

        /// <summary>Насколько орда сильнее из-за эфира (доля, 0..broadcastStrengthBonus).</summary>
        public float RadioBonusFraction => Settings == null
            ? 0f
            : Mathf.Clamp01(State.broadcastSeconds / IntervalSeconds) * Settings.broadcastStrengthBonus;

        /// <summary>Сколько силы прибавит эфир к следующей орде (если вещание дальше не пойдёт).</summary>
        public int RadioBonus => Mathf.RoundToInt(BaseStrength * RadioBonusFraction);

        /// <summary>Шло бы вещание весь промежуток — на столько процентов сильнее (для подсказки у вышки).</summary>
        public int MaxRadioBonusPercent => Settings != null ? Mathf.RoundToInt(Settings.broadcastStrengthBonus * 100f) : 0;

        private void Check(bool atStart)
        {
            if (Settings == null || State.nextAttackUtcTicks == 0 || Now < State.nextAttackUtcTicks)
            {
                return;
            }
            long attackAt = State.nextAttackUtcTicks;
            Resolve(atStart);
            // Следующее — через интервал после этого; если и оно уже прошло (долго не было) — от сейчас, не подряд
            long next = attackAt + HoursToTicks(Settings.hoursBetweenAttacks, true);
            if (next <= Now)
            {
                next = Now + HoursToTicks(Settings.hoursBetweenAttacks * 0.5f, true);
            }
            Schedule(next);
            Session.Save();
        }

        // ---------- Расписание и предупреждение ----------

        private void Schedule(long notBefore)
        {
            float hour = Settings != null ? Settings.attackHour : 2f;
            State.nextAttackUtcTicks = dayCycle != null ? dayCycle.NextHourTicks(hour, notBefore) : notBefore;
        }

        private long HoursToTicks(float hours, bool realHours)
        {
            double seconds = realHours ? hours * 3600.0 : hours * SecondsPerHour;
            return (long)(seconds * TimeSpan.TicksPerSecond);
        }

        /// <summary>Идёт бой на базе: последние battleHours игровых часов перед расчётом (6.3).</summary>
        public bool IsBattle => Settings != null && State.nextAttackUtcTicks != 0 && Now < State.nextAttackUtcTicks &&
                                SecondsToAttack <= Settings.battleHours * SecondsPerHour;

        /// <summary>Сколько секунд длится бой.</summary>
        public float BattleSeconds => Settings != null ? Settings.battleHours * SecondsPerHour : 0f;

        public IReadOnlyList<string> BattleKeys => Settings != null ? Settings.battleKeys : new List<string>();

        /// <summary>Сколько реальных секунд до нападения (0 — не назначено или уже).</summary>
        public float SecondsToAttack => State.nextAttackUtcTicks == 0
            ? 0f
            : Mathf.Max(0f, (float)((State.nextAttackUtcTicks - Now) / (double)TimeSpan.TicksPerSecond));

        /// <summary>Нападение скоро — показать предупреждение (за warnHours игровых часов).</summary>
        public bool WarningActive => Settings != null && State.nextAttackUtcTicks != 0 &&
                                     SecondsToAttack > 0f && SecondsToAttack <= (Settings.warnHours + camp.WarnBonusHours) * SecondsPerHour;

        /// <summary>Ожидаемая сила следующей орды (без разброса).</summary>
        public int ExpectedStrength => Mathf.RoundToInt(BaseStrength * (1f + RadioBonusFraction));

        /// <summary>Мягкий старт: первые gentleHours реальных часов приходят разведчики — без прорыва.</summary>
        public bool IsGentle => Settings != null && State.startUtcTicks > 0 &&
                                DateTime.UtcNow.Ticks < State.startUtcTicks + (long)(Settings.gentleHours * TimeSpan.TicksPerHour);

        /// <summary>Прибавка к силе за реальные сутки с начала игры (не больше maxDayStrength).</summary>
        private float DayStrength => Settings == null || State.startUtcTicks <= 0
            ? 0f
            : Mathf.Min(Settings.maxDayStrength, Settings.strengthPerDay *
                Mathf.Max(0f, (float)((DateTime.UtcNow.Ticks - State.startUtcTicks) / (double)TimeSpan.TicksPerDay)));

        private float BaseStrength => Settings == null
            ? 0f
            : (Settings.baseStrength + DayStrength + Settings.strengthPerSurvivor * Session.Camp.survivors.Count +
               Settings.strengthPerBuildingLevel * camp.CampLevel + Settings.strengthPerAttack * State.attacks +
               Settings.strengthPerWallUpgrade * camp.DefenseUpgrades(turrets: false) +
               Settings.strengthPerTurretUpgrade * camp.DefenseUpgrades(turrets: true) +
               Settings.extraTurretShare * camp.ExtraTurretsFire(Settings.freeTurrets)) * SeasonHordeFactor;

        /// <summary>Сезон в ночь нападения (6.5): осенью орда сильнее, зимой вялая.</summary>
        public float SeasonHordeFactor
        {
            get
            {
                if (dayCycle == null || dayCycle.Seasons == null)
                {
                    return 1f;
                }
                long at = State.nextAttackUtcTicks != 0 ? State.nextAttackUtcTicks : Now;
                return dayCycle.SeasonDataAt(at)?.hordeFactor ?? 1f;
            }
        }

        // ---------- Бой ----------

        /// <summary>Посчитать нападение сейчас (по расписанию, при входе — офлайн, или отладка).</summary>
        public NightAttackReport Resolve(bool offline)
        {
            NightAttackSettings s = Settings;
            var report = new NightAttackReport { utcTicks = Now, offline = offline };
            float spread = s.strengthSpread;
            float roll = UnityEngine.Random.Range(1f - spread, 1f + spread);
            float strength = BaseStrength * (1f + RadioBonusFraction) * roll;
            report.strength = Mathf.Max(1, Mathf.RoundToInt(strength));
            report.radioBonus = Mathf.RoundToInt(BaseStrength * RadioBonusFraction * roll);
            State.broadcastSeconds = 0f; // эфир «услышан» — копится заново
            report.fire = camp.NightFirePower;
            report.ammoSpent = camp.SpendTurretAmmo();
            report.traps = camp.SpendTraps(); // колья и проволока перед оградой — сгорают за ночь
            report.mines = camp.SpendMines(); // минное поле заставы — если хватило на перезарядку
            if (IsGentle)
            {
                // Мягкий старт: разведчики — не сильнее обороны, только царапают
                report.gentle = true;
                report.strength = Mathf.Min(report.strength, Mathf.Max(1, report.fire + report.traps + report.mines));
                report.radioBonus = Mathf.Min(report.radioBonus, report.strength);
            }

            // Урон по обороне: царапины от любой орды + всё, что не погасили ловушки и огонь
            int overflow = report.gentle ? 0 : Mathf.Max(0, report.strength - report.traps - report.mines - report.fire);
            float overflowDamage = overflow * s.damagePerStrength;
            float total = report.strength * s.damagePerStrength * s.scratchFactor + overflowDamage;
            List<BuildingLot> defense = camp.DefenseLots();
            int brokenBefore = defense.FindAll(camp.IsBroken).Count;
            float left = DistributeDamage(defense, total);
            report.damage = Mathf.RoundToInt(total - left);
            report.broken = defense.FindAll(camp.IsBroken).Count - brokenBefore;

            report.breach = overflow > 0 && left > 0.5f;
            List<SurvivorState> inCamp = Session.Camp.survivors.FindAll(x => !x.IsAway);
            if (report.breach)
            {
                float fraction = Mathf.Clamp01(left / Mathf.Max(1f, overflowDamage)) * s.maxStashLoss;
                LoseStash(fraction, report);
                long injuredUntil = DateTime.UtcNow.Ticks + camp.InjuryTicks(s.injuryHours);
                foreach (SurvivorState survivor in inCamp)
                {
                    float chance = survivor.IsGuard ? s.guardInjuryChance : s.campInjuryChance;
                    if (!survivor.IsInjuredNow && UnityEngine.Random.value < chance)
                    {
                        survivor.injuredUntilUtcTicks = injuredUntil;
                        report.injured.Add(survivor.name);
                    }
                    survivor.mood = Mathf.Clamp(survivor.mood - s.breachMood, 0f, 100f);
                }
                State.breaches++;
            }
            else
            {
                foreach (SurvivorState survivor in inCamp)
                {
                    survivor.mood = Mathf.Clamp(survivor.mood + s.victoryMood, 0f, 100f);
                }
            }

            State.attacks++;
            Session.AddStat(GameSession.StatAttacks, 1, false);
            if (!report.breach)
            {
                Session.AddStat(GameSession.StatAttacksRepelled, 1, false);
            }
            State.report = report;
            State.hasReport = true;
            Debug.Log($"[Camp] Нападение: орда {report.strength}, огонь {report.fire}, урон {report.damage}, " +
                      $"разрушено {report.broken}, прорыв {report.breach}, офлайн {offline}");
            Resolved?.Invoke(report);
            return report;
        }

        /// <summary>Урон кусками по случайным неразрушенным постройкам обороны. Возвращает, сколько не принято (некому).</summary>
        private float DistributeDamage(List<BuildingLot> defense, float damage)
        {
            if (defense.Count == 0)
            {
                return damage;
            }
            float chunk = Mathf.Max(5f, damage / (defense.Count * 2f));
            int guard = 1000;
            while (damage > 0.01f && guard-- > 0)
            {
                List<BuildingLot> standing = defense.FindAll(l => !camp.IsBroken(l));
                if (standing.Count == 0)
                {
                    break;
                }
                BuildingLot target = standing[UnityEngine.Random.Range(0, standing.Count)];
                damage -= camp.DamageLot(target, Mathf.Min(chunk, damage));
            }
            return Mathf.Max(0f, damage);
        }

        /// <summary>Прорыв: со склада пропадает доля ресурсов, еды, патронов и медицины.</summary>
        private void LoseStash(float fraction, NightAttackReport report)
        {
            if (fraction <= 0f)
            {
                return;
            }
            var stacks = new List<ItemStack>(Session.Stash);
            foreach (ItemStack stack in stacks)
            {
                if (stack.item == null)
                {
                    continue;
                }
                ItemCategory category = stack.item.category;
                if (category != ItemCategory.Resource && category != ItemCategory.Food &&
                    category != ItemCategory.Ammo && category != ItemCategory.Medical)
                {
                    continue;
                }
                int lose = Mathf.RoundToInt(stack.count * fraction);
                if (lose > 0)
                {
                    lose = Session.RemoveFromStash(stack.item, lose);
                    report.lost.Add(new ItemCount { id = stack.item.id, count = lose });
                }
            }
        }

        // ---------- Отчёт ----------

        /// <summary>Отчёт показан и закрыт.</summary>
        public void DismissReport()
        {
            State.hasReport = false;
            Session.Save();
        }

        public string ReportTitle(NightAttackReport report) =>
            Loc.Get(IsHardHold(report) ? "ui.attack.report_hard" : report.breach ? "ui.attack.report_breach" : "ui.attack.report_held");

        /// <summary>Прорыв без последствий (со склада ничего, никто не ранен) — «отогнали с трудом», не «прорыв!».</summary>
        public static bool IsHardHold(NightAttackReport report) =>
            report != null && report.breach && report.lost.Count == 0 && report.injured.Count == 0;

        public string ReportText(NightAttackReport report)
        {
            var lines = new List<string>();
            if (report.offline)
            {
                lines.Add(Loc.Get("ui.attack.report_offline"));
            }
            lines.Add(Loc.Format("ui.attack.report_battle", report.strength, report.fire));
            if (report.traps > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_traps", report.traps));
            }
            if (report.mines > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_mines", report.mines));
            }
            if (report.radioBonus > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_radio", report.radioBonus));
            }
            if (report.ammoSpent > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_ammo", report.ammoSpent));
            }
            if (report.damage > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_damage", report.damage));
            }
            if (report.broken > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_broken", report.broken));
            }
            if (report.breach)
            {
                var lost = new List<string>();
                foreach (ItemCount item in report.lost)
                {
                    ItemData data = Session.Items != null ? Session.Items.GetById(item.id) : null;
                    lost.Add((data != null ? Loc.Get(data.nameKey) : item.id) + " " + item.count);
                }
                lines.Add(lost.Count > 0
                    ? Loc.Format("ui.attack.report_lost", string.Join(", ", lost))
                    : Loc.Get("ui.attack.report_lost_none"));
                if (report.injured.Count > 0)
                {
                    lines.Add(Loc.Format("ui.attack.report_injured", string.Join(", ", report.injured.ConvertAll(SurvivorNames.Show))));
                }
                lines.Add(Loc.Get("ui.attack.report_mood_down"));
            }
            else
            {
                lines.Add(Loc.Get("ui.attack.report_mood_up"));
            }
            if (report.gentle)
            {
                lines.Add(Loc.Get("ui.attack.report_gentle"));
            }
            return string.Join("\n", lines);
        }

        // ---------- Отладка ----------

        /// <summary>Орда сейчас (отладка): посчитать и назначить следующее как обычно.</summary>
        public void DebugAttackNow()
        {
            State.nextAttackUtcTicks = Now;
            Check(false);
        }

        /// <summary>Ночь нападения (отладка): бой начинается сейчас, расчёт — через battleHours игровых часов.</summary>
        public void DebugBattleNow()
        {
            State.nextAttackUtcTicks = Now + (long)(Mathf.Max(1f, BattleSeconds - 0.2f) * TimeSpan.TicksPerSecond);
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, DayCycle cycle, RadioBroadcast broadcast)
        {
            camp = controller;
            dayCycle = cycle;
            radio = broadcast;
        }
#endif
    }
}
