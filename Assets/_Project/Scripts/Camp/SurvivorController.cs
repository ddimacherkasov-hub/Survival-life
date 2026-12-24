using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Выжившие лагеря (сцена базы): заселение (пока есть свободные кровати), еда и вода по расписанию
    /// в реальном времени (досчитывается и за время, пока игра была закрыта), настроение, уход недовольных.
    /// Данные — в CampState (сохраняются), баланс — в SurvivorSettings. Дизайн — Docs/02_Design/Survivors.md.
    /// </summary>
    [DefaultExecutionOrder(10)] // после CampController: кровати к Start уже посчитаны
    public class SurvivorController : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private SurvivorSettings settings;
        [Tooltip("Как часто проверять расписание еды (секунды реального времени)")]
        [SerializeField] private float checkInterval = 5f;

        private float nextCheck;

        /// <summary>Кто-то ушёл (имя) — для уведомления на базе.</summary>
        public event Action<string> SurvivorLeft;

        /// <summary>У ворот не хватило места: столько спасённых ушли искать другое убежище.</summary>
        public event Action<int> PendingTurnedAway;

        private GameSession Session => GameSession.Instance;
        private CampState State => Session.Camp;

        public SurvivorSettings Settings => settings;
        public IReadOnlyList<SurvivorState> Survivors => State.survivors;
        public int Beds => camp != null ? camp.BedCapacity : State.bedCapacity;
        public int FreeBeds => Mathf.Max(0, Beds - State.SurvivorsInBeds);
        public int Pending => State.pendingSurvivors;
        public int MaxPending => settings != null ? settings.maxPendingSurvivors : 3;

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            dayCycle = FindAnyObjectByType<DayCycle>();
        }

        private DayCycle dayCycle;

        private void OnEnable()
        {
            if (camp != null)
            {
                camp.BedsChanged += AdmitPending;
            }
        }

        private void OnDisable()
        {
            if (camp != null)
            {
                camp.BedsChanged -= AdmitPending;
            }
        }

        private void Start()
        {
            AdmitPending();
            ProcessMeals();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + checkInterval;
                ProcessMeals();
            }
        }

        // ---------- Заселение ----------

        /// <summary>Ждущие у ворот (спасённые в рейде) заселяются, пока есть свободные кровати.</summary>
        public void AdmitPending()
        {
            bool changed = false;
            while (State.pendingSurvivors > 0 && FreeBeds > 0)
            {
                State.pendingSurvivors--;
                State.survivors.Add(Generate());
                changed = true;
            }
            int max = settings != null ? settings.maxPendingSurvivors : 3;
            if (State.pendingSurvivors > max)
            {
                int gone = State.pendingSurvivors - max;
                State.pendingSurvivors = max;
                changed = true;
                Debug.Log($"[Survivors] У ворот нет места — ушли: {gone}");
                PendingTurnedAway?.Invoke(gone);
            }
            if (changed)
            {
                Session.NotifySurvivorsChanged();
                Session.Save();
            }
        }

        /// <summary>Поселить нового выжившего (нужна свободная кровать). null — места нет.</summary>
        public SurvivorState AddSurvivor()
        {
            if (FreeBeds <= 0)
            {
                return null;
            }
            SurvivorState survivor = Generate();
            Admit(survivor);
            return survivor;
        }

        /// <summary>Поселить готового выжившего (гость у ворот). Кровать проверяет вызывающий.</summary>
        public void Admit(SurvivorState survivor)
        {
            long now = DateTime.UtcNow.Ticks;
            survivor.lastMealUtcTicks = now; // первая еда — через интервал после заселения
            survivor.arrivedUtcTicks = now;
            survivor.job = string.Empty;
            State.survivors.Add(survivor);
            Debug.Log($"[Survivors] Новый выживший {survivor.name}: сила {survivor.strength}, меткость {survivor.aim}, " +
                      $"смекалка {survivor.wits}, выносливость {survivor.endurance}");
            Session.NotifySurvivorsChanged();
            Session.Save();
        }

        /// <summary>
        /// Новый выживший со случайными именем и статами (ещё не в лагере). Изредка это боец: своё имя и вид,
        /// сильный и меткий, но слабый в работе.
        /// </summary>
        public SurvivorState Generate()
        {
            long now = DateTime.UtcNow.Ticks;
            string fighter = PickFighter();
            bool fights = fighter != null;
            return new SurvivorState
            {
                id = Guid.NewGuid().ToString("N").Substring(0, 12),
                name = fighter ?? PickName(),
                strength = fights ? RollFighter(true) : RollStat(),
                aim = fights ? RollFighter(true) : RollStat(),
                wits = fights ? RollFighter(false) : RollStat(),
                endurance = fights ? RollFighter(false) : RollStat(),
                mood = settings != null ? settings.startMood : 70f,
                lastMealUtcTicks = now, // первая еда — через интервал после прихода
                job = string.Empty,
                arrivedUtcTicks = now,
            };
        }

        private int RollStat()
        {
            int min = settings != null ? settings.statMin : 1;
            int max = settings != null ? settings.statMax : 5;
            return UnityEngine.Random.Range(min, Mathf.Max(min, max) + 1);
        }

        /// <summary>Имя свободного бойца, если в этот раз пришёл он; иначе null.</summary>
        private string PickFighter()
        {
            if (settings == null || settings.fighters.Count == 0 || UnityEngine.Random.value >= settings.fighterChance)
            {
                return null;
            }
            List<string> free = settings.fighters.FindAll(n => !State.survivors.Exists(s => SurvivorNames.Key(s.name) == n) &&
                                                               !State.visitors.Exists(s => SurvivorNames.Key(s.name) == n));
            return free.Count > 0 ? free[UnityEngine.Random.Range(0, free.Count)] : null;
        }

        private int RollFighter(bool combat)
        {
            int min = combat ? settings.fighterCombatMin : settings.fighterWorkMin;
            int max = combat ? settings.fighterCombatMax : settings.fighterWorkMax;
            return UnityEngine.Random.Range(min, Mathf.Max(min, max) + 1);
        }

        /// <summary>Случайное имя, по возможности не повторяющееся в лагере.</summary>
        private string PickName()
        {
            if (settings == null || settings.names.Count == 0)
            {
                return "#" + (State.survivors.Count + 1);
            }
            var free = settings.names.FindAll(n => !State.survivors.Exists(s => SurvivorNames.Key(s.name) == n) &&
                                                   !State.visitors.Exists(s => SurvivorNames.Key(s.name) == n));
            List<string> pool = free.Count > 0 ? free : settings.names;
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        // ---------- Еда, вода, настроение ----------

        /// <summary>
        /// Досчитать все приёмы пищи до текущего момента (и за время, пока игра была закрыта), обновить настроение,
        /// отпустить тех, кто недоволен дольше leaveAfterHours (отсчёт недовольства — не раньше текущего момента,
        /// поэтому за одно отсутствие никто не уходит).
        /// </summary>
        public void ProcessMeals()
        {
            if (settings == null || State.survivors.Count == 0)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            long interval = (long)(settings.mealIntervalHours * TimeSpan.TicksPerHour);
            bool changed = false;

            // Все едят по своему расписанию; при нехватке первым ест тот, чья очередь раньше
            foreach (SurvivorState survivor in State.survivors)
            {
                if (survivor.lastMealUtcTicks <= 0 || survivor.lastMealUtcTicks > now)
                {
                    survivor.lastMealUtcTicks = now; // нет данных или часы перевели назад
                }
                while (now - survivor.lastMealUtcTicks >= interval)
                {
                    survivor.lastMealUtcTicks += interval;
                    Eat(survivor, dayCycle != null ? dayCycle.SeasonDataAtReal(survivor.lastMealUtcTicks) : null);
                    changed = true;
                }
            }

            // Недовольные и уход
            long leaveAfter = (long)(settings.leaveAfterHours * TimeSpan.TicksPerHour);
            for (int i = State.survivors.Count - 1; i >= 0; i--)
            {
                SurvivorState survivor = State.survivors[i];
                if (survivor.mood >= settings.leaveMoodThreshold || survivor.IsGrandpa) // дед никуда не уйдёт
                {
                    if (survivor.lowMoodSinceUtcTicks != 0)
                    {
                        survivor.lowMoodSinceUtcTicks = 0;
                        changed = true;
                    }
                    continue;
                }
                if (survivor.lowMoodSinceUtcTicks == 0)
                {
                    survivor.lowMoodSinceUtcTicks = now;
                    changed = true;
                    Debug.Log($"[Survivors] {survivor.name}: плохое настроение ({survivor.mood:0})");
                }
                else if (now - survivor.lowMoodSinceUtcTicks >= leaveAfter)
                {
                    if (camp != null)
                    {
                        camp.ClearJob(survivor); // производство досчитывается по старой скорости
                        camp.ReturnGear(survivor); // вещи остаются на складе
                        survivor.job = string.Empty; // с вылазки тоже не вернётся
                    }
                    State.survivors.RemoveAt(i);
                    changed = true;
                    Debug.Log($"[Survivors] Покинул(а) лагерь: {survivor.name}");
                    SurvivorLeft?.Invoke(survivor.DisplayName);
                }
            }

            if (changed)
            {
                Session.NotifySurvivorsChanged();
                Session.Save();
                AdmitPending(); // освободилась кровать — заселяем ждущих
            }
        }

        private void Eat(SurvivorState survivor, SeasonData season)
        {
            // Сезон: летом пьют больше, зимой едят больше и топят (дробное копится и списывается целыми)
            bool fed = Consume(settings.food, settings.foodPerMeal * (season?.foodFactor ?? 1f), ref State.foodDebt);
            bool watered = Consume(settings.water, settings.waterPerMeal * (season?.waterFactor ?? 1f), ref State.waterDebt);
            float delta = 0f;
            ItemData fuel = dayCycle != null && dayCycle.Seasons != null ? dayCycle.Seasons.heatingFuel : null;
            // Осенью и зимой топят дровами (печь в Доме — вдвое меньше)
            float heating = season != null ? season.heatingFuelPerMeal * (camp != null ? camp.HeatingFactor : 1f) : 0f;
            if (heating > 0f && fuel != null && !Consume(fuel, heating, ref State.fuelDebt))
            {
                delta -= season.moodCold; // мёрзнут
            }
            if (fed && watered)
            {
                delta += settings.moodFed + (camp != null ? camp.FurnitureMoodPerMeal : 0f); // уют: стол, печь
            }
            if (!fed)
            {
                delta -= settings.moodNoFood;
            }
            if (!watered)
            {
                delta -= settings.moodNoWater;
            }
            survivor.mood = Mathf.Clamp(survivor.mood + delta, 0f, 100f);
        }

        /// <summary>Дробный расход: amount + долг прошлых раз, списывается целое; не хватило — долг не растёт.</summary>
        private bool Consume(ItemData item, float amount, ref float debt)
        {
            if (item == null || amount <= 0f)
            {
                return true;
            }
            float need = amount + debt;
            int count = Mathf.FloorToInt(need + 0.0001f);
            if (count <= 0)
            {
                debt = need;
                return true;
            }
            if (!Consume(item, count))
            {
                return false;
            }
            debt = Mathf.Max(0f, need - count);
            return true;
        }

        private bool Consume(ItemData item, int count)
        {
            if (item == null || count <= 0)
            {
                return true;
            }
            return Session.TryPayFromStash(new List<ItemStack> { new ItemStack(item, count) });
        }

        // ---------- Для интерфейса ----------

        public CampController Camp => camp;

        /// <summary>Где работает: название постройки или «без работы».</summary>
        public string JobText(SurvivorState survivor)
        {
            string lotId = survivor.WorkLotId;
            BuildingLot lot = lotId != null && camp != null ? camp.GetLot(lotId) : null;
            if (lot != null && lot.Building != null)
            {
                return Localization.Loc.Format("ui.survivors.works_at", Localization.Loc.Get(lot.Building.nameKey));
            }
            if (survivor.IsGuard)
            {
                return Localization.Loc.Get("ui.survivors.guard_job");
            }
            if (survivor.IsOutpost)
            {
                var outposts = camp != null ? camp.GetComponent<ExpeditionController>() : null;
                return Localization.Loc.Format("ui.survivors.at_outpost", outposts != null
                    ? outposts.LocationName(survivor.OutpostLocationId) : survivor.OutpostLocationId);
            }
            if (survivor.IsAway)
            {
                var expeditions = camp != null ? camp.GetComponent<ExpeditionController>() : null;
                return Localization.Loc.Format("ui.survivors.away", expeditions != null
                    ? expeditions.LocationName(survivor.ExpeditionLocationId) : survivor.ExpeditionLocationId,
                    UI.UiFormat.Time(expeditions != null ? expeditions.SecondsToReturn(survivor) : 0f));
            }
            if (survivor.IsInjuredNow)
            {
                return UI.UiFormat.Warning(Localization.Loc.Format("ui.survivors.injured",
                    UI.UiFormat.Time((float)TimeSpan.FromTicks(survivor.injuredUntilUtcTicks - DateTime.UtcNow.Ticks).TotalSeconds)));
            }
            return Localization.Loc.Get(survivor.HasJob ? "ui.survivors.has_job" : "ui.survivors.no_job");
        }

        public bool IsUnhappy(SurvivorState survivor) => settings != null && survivor.mood < settings.leaveMoodThreshold;

        /// <summary>Сколько секунд до следующей еды выжившего.</summary>
        public float SecondsToMeal(SurvivorState survivor)
        {
            if (settings == null)
            {
                return 0f;
            }
            long next = survivor.lastMealUtcTicks + (long)(settings.mealIntervalHours * TimeSpan.TicksPerHour);
            return Mathf.Max(0f, (float)((next - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond));
        }

        /// <summary>Через сколько часов недовольный уйдёт (если ничего не изменится).</summary>
        public float HoursToLeave(SurvivorState survivor)
        {
            if (settings == null || survivor.lowMoodSinceUtcTicks == 0)
            {
                return -1f;
            }
            double passed = (DateTime.UtcNow.Ticks - survivor.lowMoodSinceUtcTicks) / (double)TimeSpan.TicksPerHour;
            return Mathf.Max(0f, settings.leaveAfterHours - (float)passed);
        }

        /// <summary>На сколько часов хватит запаса со склада (еды или воды — меньшее). -1 — выживших нет.</summary>
        public float SupplyHours(ItemData item, int perMeal)
        {
            int count = State.survivors.Count;
            if (settings == null || item == null || count == 0 || perMeal <= 0)
            {
                return -1f;
            }
            // Сезон сейчас: летом воды уходит больше, зимой — еды
            SeasonData season = dayCycle != null ? dayCycle.CurrentSeasonData : null;
            float factor = season == null ? 1f : item == settings.food ? season.foodFactor : item == settings.water ? season.waterFactor : 1f;
            float perRound = perMeal * count * Mathf.Max(0.01f, factor);
            int meals = Mathf.FloorToInt(Session.CountInStash(item) / perRound);
            return meals * settings.mealIntervalHours;
        }

        /// <summary>
        /// На сколько часов хватит дров на обогрев в этот сезон: -1 — сейчас не топят (весна, лето) или нет выживших.
        /// </summary>
        public float HeatingHours()
        {
            int count = State.survivors.Count;
            SeasonData season = dayCycle != null ? dayCycle.CurrentSeasonData : null;
            ItemData fuel = dayCycle != null && dayCycle.Seasons != null ? dayCycle.Seasons.heatingFuel : null;
            if (settings == null || season == null || fuel == null || count == 0 || season.heatingFuelPerMeal <= 0f)
            {
                return -1f;
            }
            float perRound = season.heatingFuelPerMeal * (camp != null ? camp.HeatingFactor : 1f) * count;
            int meals = Mathf.FloorToInt(Session.CountInStash(fuel) / Mathf.Max(0.01f, perRound));
            return meals * settings.mealIntervalHours;
        }

        /// <summary>Чем топят (дерево) или null.</summary>
        public ItemData HeatingFuel => dayCycle != null && dayCycle.Seasons != null ? dayCycle.Seasons.heatingFuel : null;

        // ---------- Отладка ----------

        /// <summary>Отладка: промотать время на N часов (все приёмы пищи и недовольство — как будто прошло).</summary>
        public void DebugSkipHours(float hours)
        {
            long shift = (long)(hours * TimeSpan.TicksPerHour);
            foreach (SurvivorState survivor in State.survivors)
            {
                survivor.lastMealUtcTicks -= shift;
                if (survivor.lowMoodSinceUtcTicks != 0)
                {
                    survivor.lowMoodSinceUtcTicks -= shift;
                }
            }
            ProcessMeals();
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, SurvivorSettings survivorSettings)
        {
            camp = controller;
            settings = survivorSettings;
        }
#endif
    }
}
