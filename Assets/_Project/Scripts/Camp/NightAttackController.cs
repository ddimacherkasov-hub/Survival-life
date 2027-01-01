using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Что с ордой сейчас: спокойно, стоит у ворот (подготовка), бой.</summary>
    public enum NightPhase
    {
        Quiet,
        Prep,
        Battle,
    }

    /// <summary>Чем кончился бой, в котором дрался Вилли (<see cref="NightDefense"/>).</summary>
    public class NightBattleResult
    {
        public bool HeroFell;
        public int HeroKills;
        public int CampKills;
        /// <summary>Сколько зомби пролезло во двор.</summary>
        public int Inside;
        public int Xp;
        public List<ItemStack> Loot = new List<ItemStack>();
    }

    /// <summary>
    /// Ночные нападения (на объекте Camp). Орда приходит в attackHour часов базы — в ближайшую ночь не раньше чем через
    /// hoursBetweenAttacks реальных часов после прошлой — и только когда игрок на базе (26.12): был в рейде или закрыл
    /// игру — орда ждёт у ворот, без него ничего не случится. Сначала подготовка (<see cref="NightPhase.Prep"/>), потом бой:
    /// его ведут <see cref="NightDefense"/> и <see cref="NightBattleView"/>, а здесь — расписание, сила орды,
    /// последствия и отчёт. Вилли упал — остаток орды досчитывается на цифрах, как раньше считалась вся ночь.
    /// </summary>
    [DefaultExecutionOrder(26)]
    public partial class NightAttackController : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private DayCycle dayCycle;
        [SerializeField] private RadioBroadcast radio;

        private float nextCheck;

        /// <summary>Нападение кончилось (отчёт в State.report).</summary>
        public event Action<NightAttackReport> Resolved;

        /// <summary>Орда пошла на приступ.</summary>
        public event Action BattleStarted;

        private GameSession Session => GameSession.Instance;
        private NightAttackState State => Session.Camp.attack;
        private NightAttackSettings Settings => camp != null ? camp.AttackSettings : null;
        private long Now => dayCycle != null ? dayCycle.NowTicks : DateTime.UtcNow.Ticks;
        private float SecondsPerHour => dayCycle != null ? dayCycle.SecondsPerHour : 60f;

        private const float BreachHarm = 0.01f; // меньше — прорывом не считается

        private float prepLeft;
        private bool firstCheck = true;
        private int brokenAtStart;
        private int fenceBrokenAtStart;
        private RaiderController raiders;

        public NightPhase Phase { get; private set; }

        /// <summary>Орда у ворот или уже бой: в рейд не уйти, постройки не двигать.</summary>
        public bool HoldsHero => Phase != NightPhase.Quiet;

        /// <summary>Прожектор на мачте (<see cref="YardLight"/>): орду замечают на столько секунд раньше.</summary>
        public static float EarlySeconds => Quests.LastingGifts.Value(Quests.LastingGifts.YardLight);

        /// <summary>Идёт бой.</summary>
        public bool IsBattle => Phase == NightPhase.Battle;

        /// <summary>Сколько секунд осталось на подготовку.</summary>
        /// <summary>Отсчёт стоит: игрок читает подсказку о первой орде.</summary>
        public bool PrepHeld { get; set; }

        public float PrepLeft => Phase == NightPhase.Prep ? Mathf.Max(0f, prepLeft) : 0f;

        /// <summary>Сила орды, которая сейчас на базе (с разбросом), и сколько из неё перебито.</summary>
        public float BattleStrength => Fight.battleStrength;
        public float BattleSlain => Fight.battleSlain;
        /// <summary>Ущерб от прорвавшихся за этот бой, 0..1.</summary>
        public float BattleHarm => Fight.battleHarm;
        /// <summary>Идёт бой с разведчиками: прорыв ничем не грозит.</summary>
        public bool IsGentleBattle => Fight.draft.gentle;
        /// <summary>Сколько силы этой орды снимет минное поле.</summary>
        public int MinesNow => Fight.draft.mines;
        public NightAttackSettings Numbers => Settings;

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
            raiders = FindAnyObjectByType<RaiderController>();
            if (!TryGetComponent(out NightDefense _))
            {
                gameObject.AddComponent<NightDefense>(); // ведёт бой с Вилли; ставит себя сам, без генератора сцены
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
                Schedule(Now + HoursToTicks(Settings != null ? Settings.firstAttackDelayHours : 1f));
            }
            else if (Settings != null && !State.fighting &&
                     SecondsToAttack > Settings.hoursBetweenAttacks * 3600f + 24f * SecondsPerHour)
            {
                // Назначено ещё по старым числам, когда орда ходила реже (до 27.12) — по новым она придёт раньше
                Schedule(Now + HoursToTicks(Settings.hoursBetweenAttacks));
            }
            Check();
            firstCheck = false;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                AccrueNoise(radio != null && radio.IsOn);
                Check();
            }
            if (Phase == NightPhase.Prep && !PrepHeld && (raiders == null || !raiders.IsBattle))
            {
                prepLeft -= Time.deltaTime; // на паузе и в комиксе не идёт
                if (prepLeft <= 0f)
                {
                    StartBattle();
                }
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
        public int RadioBonus => Mathf.RoundToInt(Capped(BaseStrength * (1f + RadioBonusFraction)) - Capped(BaseStrength));

        /// <summary>Шло бы вещание весь промежуток — на столько процентов сильнее (для подсказки у вышки).</summary>
        public int MaxRadioBonusPercent => Settings != null ? Mathf.RoundToInt(Settings.broadcastStrengthBonus * 100f) : 0;

        /// <summary>Пора? Орда ждёт, пока игрок на базе и пока не кончился дневной налёт рейдеров.</summary>
        private void Check()
        {
            if (Phase != NightPhase.Quiet || Settings == null || State.nextAttackUtcTicks == 0 ||
                raiders != null && raiders.IsBattle)
            {
                return;
            }
            bool resumed = State.fighting && State.battleStrength > 0f;
            if (!resumed && SecondsToAttack > Settings.prepSeconds + EarlySeconds)
            {
                return;
            }
            // Вернулся, а орда уже тут — времени больше: разложить добычу, перевязаться, взять патроны
            Phase = NightPhase.Prep;
            prepLeft = firstCheck ? Mathf.Max(Settings.returnPrepSeconds + EarlySeconds, SecondsToAttack) : Mathf.Max(20f, SecondsToAttack);
            Debug.Log($"[Camp] Орда у ворот: подготовка {prepLeft:0} с");
        }

        /// <summary>Готов раньше времени (кнопка «К бою») или время вышло.</summary>
        public void StartBattle()
        {
            if (Phase == NightPhase.Battle || Settings == null)
            {
                return;
            }
            if (!State.fighting || State.battleStrength <= 0f)
            {
                RollBattle();
            }
            BeginFight();
        }

        private void BeginFight()
        {
            Phase = NightPhase.Battle;
            // Игру закрывали посреди боя — урон и разрушенное до этого тоже в отчёт
            brokenAtStart = Mathf.Max(0, camp.DefenseLots().FindAll(camp.IsBroken).Count - Fight.draft.broken);
            fenceBrokenAtStart = Mathf.Max(0, camp.BrokenSections - Fight.draft.fenceBroken);
            damageDone = Fight.draft.damage;
            Session.Save();
            Debug.Log($"[Camp] Бой: орда {Fight.battleStrength:0.#} (перебито {Fight.battleSlain:0.#}), огонь {Fight.draft.fire}, " +
                      $"мины {Fight.draft.mines}, разведчики {Fight.draft.gentle}");
            BattleStarted?.Invoke();
        }

        /// <summary>Какая орда пришла на этот раз. Дальше, даже если закрыть игру посреди боя, она та же.</summary>
        private void RollBattle()
        {
            NightAttackSettings s = Settings;
            var report = new NightAttackReport { utcTicks = Now, live = true };
            float roll = UnityEngine.Random.Range(1f - s.strengthSpread, 1f + s.strengthSpread);
            float strength = Mathf.Max(1f, Capped(BaseStrength * (1f + RadioBonusFraction) * roll));
            report.radioBonus = Mathf.RoundToInt(strength - Mathf.Max(1f, Capped(BaseStrength * roll)));
            State.broadcastSeconds = 0f; // эфир «услышан» — копится заново
            report.fire = camp.NightFirePower;
            State.battleSilent.Clear();
            report.ammoSpent = camp.SpendDefenseAmmo(State.battleSilent);
            report.mines = camp.SpendMines(); // минное поле заставы — если хватило на перезарядку
            if (IsGentle)
            {
                // Мягкий старт: разведчики — не сильнее обороны (но хоть кто-то), склад не тронут
                report.gentle = true;
                strength = Mathf.Min(strength, Mathf.Max(s.gentleStrength, report.fire + camp.TrapsPower + report.mines));
                report.radioBonus = Mathf.Min(report.radioBonus, Mathf.RoundToInt(strength));
            }
            report.strength = Mathf.Max(1, Mathf.RoundToInt(strength));
            State.battleStrength = strength;
            State.battleSlain = 0f;
            State.battleHarm = 0f;
            State.draft = report;
            State.fighting = true;
        }

        // ---------- По ходу боя ----------

        /// <summary>Зомби убит: столько силы орды больше нет.</summary>
        public void ReportSlain(float strength)
        {
            Fight.battleSlain = Mathf.Min(Fight.battleStrength, Fight.battleSlain + strength);
        }

        /// <summary>Прорвавшиеся хозяйничают во дворе: strengthSeconds — сила × секунды.</summary>
        public void ReportHarm(float strengthSeconds)
        {
            float full = Settings.breachSeconds + Settings.breachSecondsPerStrength * Fight.battleStrength;
            Fight.battleHarm = Mathf.Clamp01(Fight.battleHarm + strengthSeconds / Mathf.Max(1f, full));
        }

        public void ReportTrap(int power) => Fight.draft.traps += power;

        public void ReportFenceMine() => Fight.draft.fenceMines++;

        public void ReportDamage(float amount)
        {
            damageDone += amount;
            Fight.draft.damage = Mathf.RoundToInt(damageDone);
            Fight.draft.broken = Mathf.Max(0, camp.DefenseLots().FindAll(camp.IsBroken).Count - brokenAtStart);
            Fight.draft.fenceBroken = Mathf.Max(0, camp.BrokenSections - fenceBrokenAtStart);
        }

        /// <summary>Отчёт идущего боя: сюда складываются убитые, опыт и добыча, и он сохраняется вместе с игрой.</summary>
        public NightAttackReport Draft => Fight.draft;

        private float damageDone;

        // ---------- Расписание и предупреждение ----------

        /// <summary>
        /// С какой стороны пойдёт главный удар (см. <see cref="NightBattleView.SideIndex"/>): решается заранее, чтобы
        /// радио могло сказать. Чаще туда, где больше турелей: орда идёт на шум.
        /// </summary>
        public int ComingSide
        {
            get
            {
                if (State.comingFrom <= 0)
                {
                    var weights = new float[] { 1f, 1f, 1f, 1f };
                    foreach (BuildingLot lot in camp.DefenseLots())
                    {
                        weights[NightBattleView.SideIndex(lot.transform.position)] += 0.5f;
                    }
                    float roll = UnityEngine.Random.value * (weights[0] + weights[1] + weights[2] + weights[3]);
                    int side = 0;
                    while (side < 3 && (roll -= weights[side]) > 0f)
                    {
                        side++;
                    }
                    State.comingFrom = side + 1;
                }
                return State.comingFrom - 1;
            }
        }

        /// <summary>Радиовышка построена, а орда уже близко: можно сказать, откуда она идёт.</summary>
        public bool RadioWarns => (Phase == NightPhase.Prep || WarningActive) && HasRadio;

        /// <summary>Радиовышка стоит — перед нападением скажет сторону.</summary>
        public bool HasRadio
        {
            get
            {
                foreach (BuildingLot lot in camp.Lots)
                {
                    if (lot != null && !lot.IsEmpty && lot.Level > 0 && camp.IsRadioTower(lot))
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        private void Schedule(long notBefore)
        {
            State.comingFrom = 0;
            float hour = Settings != null ? Settings.attackHour : 2f;
            State.nextAttackUtcTicks = dayCycle != null ? dayCycle.NextHourTicks(hour, notBefore) : notBefore;
        }

        private static long HoursToTicks(float realHours) => (long)(realHours * 3600.0 * TimeSpan.TicksPerSecond);

        public IReadOnlyList<string> BattleKeys => Settings != null ? Settings.battleKeys : new List<string>();

        /// <summary>Сколько реальных секунд до нападения (0 — не назначено или уже).</summary>
        public float SecondsToAttack => State.nextAttackUtcTicks == 0
            ? 0f
            : Mathf.Max(0f, (float)((State.nextAttackUtcTicks - Now) / (double)TimeSpan.TicksPerSecond));

        /// <summary>Нападение скоро — показать предупреждение (за warnHours игровых часов).</summary>
        public bool WarningActive => Settings != null && State.nextAttackUtcTicks != 0 &&
                                     SecondsToAttack > 0f && SecondsToAttack <= (Settings.warnHours + camp.WarnBonusHours) * SecondsPerHour;

        /// <summary>Ожидаемая сила следующей орды (без разброса).</summary>
        public int ExpectedStrength => Mathf.RoundToInt(Capped(BaseStrength * (1f + RadioBonusFraction)));

        /// <summary>Мягкий старт: первые gentleHours реальных часов приходят разведчики — без прорыва.</summary>
        public bool IsGentle => Settings != null && State.startUtcTicks > 0 &&
                                DateTime.UtcNow.Ticks < State.startUtcTicks + (long)(Settings.gentleHours * TimeSpan.TicksPerHour);

        /// <summary>Прибавка к силе за реальные сутки с начала игры (не больше maxDayStrength).</summary>
        private float DayStrength => Settings == null || State.startUtcTicks <= 0
            ? 0f
            : Mathf.Min(Settings.maxDayStrength, Settings.strengthPerDay *
                Mathf.Max(0f, (float)((DateTime.UtcNow.Ticks - State.startUtcTicks) / (double)TimeSpan.TicksPerDay)));

        private float BaseStrength => PlainStrength * GrowthFactor(PlainStrength) * SeasonHordeFactor;

        private float Capped(float strength) => Settings == null ? strength : Mathf.Min(Settings.maxStrength, strength);

        /// <summary>Во сколько раз орда сильнее из-за прокачки: слабый лагерь — 1, развитый — growthMax.</summary>
        private float GrowthFactor(float plain) => Settings == null
            ? 1f
            : Mathf.Lerp(1f, Settings.growthMax, Mathf.InverseLerp(Settings.growthFrom,
                Mathf.Max(Settings.growthFrom + 1f, Settings.growthFull), plain));

        private static int HeroLevel => HeroProgress.Instance != null ? HeroProgress.Instance.Level : 1;

        /// <summary>Сила по размеру лагеря, обороне и уровню Вилли — без роста, сезона и эфира.</summary>
        private float PlainStrength => Settings == null
            ? 0f
            : Settings.baseStrength + DayStrength + Settings.strengthPerSurvivor * Session.Camp.survivors.Count +
               Settings.strengthPerBuildingLevel * camp.CampLevel + Settings.strengthPerAttack * State.attacks +
               Settings.strengthPerWallUpgrade * camp.DefenseUpgrades(turrets: false) +
               Settings.strengthPerFenceLevel * Mathf.Max(0, camp.FenceLevel - 2) +
               Settings.strengthPerTurretUpgrade * camp.DefenseUpgrades(turrets: true) +
               Settings.extraTurretShare * camp.ExtraTurretsFire(Settings.freeTurrets) +
              Settings.strengthPerHeroLevel * (HeroLevel - 1);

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

        /// <summary>
        /// Бой кончился. Вилли упал — остаток орды встречают охрана и турели, на цифрах: огонь против силы, непогашенное
        /// бьёт по обороне, не выдержала — прорыв. Потом последствия, отчёт и дата следующей ночи.
        /// </summary>
        public NightAttackReport FinishBattle(NightBattleResult result)
        {
            if (IsLastStand)
            {
                return FinishStand(result);
            }
            NightAttackSettings s = Settings;
            NightAttackReport report = State.draft;
            float harm = State.battleHarm;
            List<BuildingLot> defense = camp.DefenseLots();
            if (result.HeroFell && !report.gentle)
            {
                // Вилли упал: остаток — на цифрах
                float rest = Mathf.Max(0f, State.battleStrength - State.battleSlain);
                float restFire = report.fire * rest / Mathf.Max(1f, State.battleStrength); // доля огня на оставшихся
                float overflow = Mathf.Max(0f, rest - restFire - camp.TrapsPower);
                report.traps += camp.SpendTraps();
                float damage = overflow * s.damagePerStrength;
                float left = DistributeDamage(defense, camp.DamageFence(damage)); // сначала забор, потом турели
                damageDone += damage - left;
                if (left > 0.5f)
                {
                    harm = Mathf.Max(harm, Mathf.Clamp01(left / Mathf.Max(1f, State.battleStrength * s.damagePerStrength)));
                }
            }
            Tally(report, result, harm);
            Consequences(report, harm);
            State.battleSilent.Clear();

            State.attacks++;
            Session.AddStat(GameSession.StatAttacks, 1, false);
            if (!report.breach)
            {
                Session.AddStat(GameSession.StatAttacksRepelled, 1, false);
            }
            State.draft = new NightAttackReport();
            State.fighting = false;
            State.battleStrength = State.battleSlain = State.battleHarm = 0f;
            Debug.Log($"[Camp] Нападение: орда {report.strength}, огонь {report.fire}, Вилли {report.heroKills}, лагерь {report.campKills}, " +
                      $"урон {report.damage}, разрушено {report.broken}, пролезло {report.inside}, ущерб {harm:0.00}, упал {report.heroFell}");
            Close(report);
            return report;
        }

        /// <summary>Итог боя: кто сколько уложил, что сломано и что собрали.</summary>
        private void Tally(NightAttackReport report, NightBattleResult result, float harm)
        {
            report.heroFell = result.HeroFell;
            report.heroKills = result.HeroKills;
            report.campKills = result.CampKills;
            report.inside = result.Inside;
            report.xp = result.Xp;
            report.damage = Mathf.RoundToInt(damageDone);
            report.broken = Mathf.Max(0, camp.DefenseLots().FindAll(camp.IsBroken).Count - brokenAtStart);
            report.fenceBroken = Mathf.Max(0, camp.BrokenSections - fenceBrokenAtStart);
            report.breach = !report.gentle && harm > BreachHarm;
            report.loot.Clear(); // по ходу боя тут лежало собранное, теперь — сколько влезло на склад
            foreach (ItemStack stack in result.Loot)
            {
                int put = stack != null && !stack.IsEmpty ? Session.AddToStash(stack.item, stack.count) : 0;
                if (put > 0)
                {
                    report.loot.Add(new ItemCount { id = stack.item.id, count = put });
                }
            }
        }

        /// <summary>Показать отчёт, назначить следующую ночь, сохранить.</summary>
        private void Close(NightAttackReport report)
        {
            State.report = report;
            State.hasReport = true;
            damageDone = 0f;
            Phase = NightPhase.Quiet;
            Schedule(Now + HoursToTicks(Settings.hoursBetweenAttacks));
            Resolved?.Invoke(report);
            Session.Save();
        }

        /// <summary>Прорыв: склад, ранения и настроение — тем сильнее, чем дольше орда хозяйничала во дворе (harm 0..1).</summary>
        private void Consequences(NightAttackReport report, float harm)
        {
            NightAttackSettings s = Settings;
            List<SurvivorState> inCamp = Session.Camp.survivors.FindAll(x => !x.IsAway);
            if (!report.breach)
            {
                foreach (SurvivorState survivor in inCamp)
                {
                    survivor.mood = Mathf.Clamp(survivor.mood + s.victoryMood, 0f, 100f);
                }
                return;
            }
            LoseStash(harm * s.maxStashLoss, report);
            long injuredUntil = DateTime.UtcNow.Ticks + camp.InjuryTicks(s.injuryHours);
            foreach (SurvivorState survivor in inCamp)
            {
                float chance = (survivor.IsGuard ? s.guardInjuryChance : s.campInjuryChance) * harm;
                if (!survivor.IsInjuredNow && UnityEngine.Random.value < chance)
                {
                    survivor.injuredUntilUtcTicks = injuredUntil;
                    report.injured.Add(survivor.name);
                }
                bool proud = report.stand && !report.heroFell; // рубеж отстояли — рады, хоть и пролезли
                survivor.mood = Mathf.Clamp(survivor.mood + (proud ? s.victoryMood : -s.breachMood * Mathf.Lerp(0.3f, 1f, harm)), 0f, 100f);
            }
            State.breaches++;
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
            Loc.Get(report.stand ? report.heroFell ? "ui.stand.report_lost_title" : "ui.stand.report_won_title" : IsHardHold(report) ? "ui.attack.report_hard" : report.breach ? "ui.attack.report_breach" : "ui.attack.report_held");

        /// <summary>
        /// «Отогнали с трудом», а не «прорыв!»: Вилли перебил орду, хоть она и побывала во дворе, или прорыв прошёл без
        /// последствий (со склада ничего, никто не ранен).
        /// </summary>
        public static bool IsHardHold(NightAttackReport report) =>
            report != null && report.breach && !(report.stand && report.heroFell) &&
            (report.live && !report.heroFell || report.lost.Count == 0 && report.injured.Count == 0);

        /// <summary>Орда успела похозяйничать во дворе этого боя: будут потери, и чистой победой его не назвать.</summary>
        public bool YardSuffered => !IsGentleBattle && BattleHarm > BreachHarm;

        public string ReportText(NightAttackReport report)
        {
            var lines = new List<string>();
            if (report.offline)
            {
                lines.Add(Loc.Get("ui.attack.report_offline"));
            }
            if (report.stand)
            {
                lines.Add(StandText(report));
            }
            if (report.live)
            {
                lines.Add(Loc.Format("ui.attack.report_live", report.strength, report.heroKills, report.campKills));
                if (report.heroFell && !report.stand)
                {
                    lines.Add(Loc.Get("ui.attack.report_fell"));
                }
                if (report.inside > 0)
                {
                    lines.Add(Loc.Format("ui.attack.report_inside", report.inside));
                }
            }
            else
            {
                lines.Add(Loc.Format("ui.attack.report_battle", report.strength, report.fire));
            }
            if (report.traps > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_traps", report.traps));
            }
            if (report.fenceMines > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_fence_mines", report.fenceMines));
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
            if (report.fenceBroken > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_fence", report.fenceBroken));
            }
            if (report.broken > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_broken", report.broken));
            }
            if (report.breach)
            {
                lines.Add(report.lost.Count > 0
                    ? Loc.Format("ui.attack.report_lost", ItemsText(report.lost))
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
            if (report.loot.Count > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_loot", ItemsText(report.loot)));
            }
            if (report.xp > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_xp", report.xp));
            }
            if (report.gentle)
            {
                lines.Add(Loc.Get("ui.attack.report_gentle"));
            }
            return string.Join("\n", lines);
        }

        private string ItemsText(List<ItemCount> items) => string.Join(", ", items.ConvertAll(item =>
        {
            ItemData data = Session.Items != null ? Session.Items.GetById(item.id) : null;
            return (data != null ? Loc.Get(data.nameKey) : item.id) + " " + item.count;
        }));

        // ---------- Отладка ----------

        /// <summary>Орда у ворот сейчас (отладка): подготовка, потом бой.</summary>
        public void DebugAttackNow()
        {
            State.nextAttackUtcTicks = Now;
            Check();
        }

        /// <summary>Бой сразу (отладка).</summary>
        public void DebugBattleNow() => StartBattle();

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
