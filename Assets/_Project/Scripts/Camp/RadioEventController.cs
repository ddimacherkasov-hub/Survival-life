using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// События радиовышки (этап 8.3, на объекте Camp). Пока стоит вышка, раз в несколько часов реального времени
    /// (и пока игра закрыта) ловится сигнал — один за раз:
    /// бедствие и караван — отправить свободного выжившего (уходит на N часов, может вернуться раненым; бедствие
    /// приводит к воротам спасённого), тайник — записать координаты и самому вернуться живым из рейда на ту локацию.
    /// Не ответил за answerHours — сигнал пропал. Данные — <see cref="RadioEventSettings"/>.
    /// </summary>
    [DefaultExecutionOrder(26)] // после ExpeditionController и RadioBroadcast
    public class RadioEventController : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private SurvivorController survivors;
        [SerializeField] private RadioBroadcast broadcast;
        [SerializeField] private RadioEventSettings settings;
        [Tooltip("Бункер вместо лагеря: вместо вышки рубка связи, кровати в жилых отсеках")]
        [SerializeField] private BunkerWork bunker;

        private float nextCheck;

        /// <summary>Поймали новый сигнал.</summary>
        public event Action<RadioEventData> Signal;
        /// <summary>Событие кончилось (вернулся выживший, найден тайник или сигнал пропал).</summary>
        public event Action<RadioEventLog> Finished;
        /// <summary>Что-то изменилось (для окон).</summary>
        public event Action Changed;

        public RadioEventSettings Settings => settings;
        private GameSession Session => GameSession.Instance;
        private CampState State => Session.Camp;
        private float Faster => bunker != null ? bunker.Hurry : 1f; // проба бункера: часы спешат
        private RadioEventState Event => State.radioEvent;

        /// <summary>Текущий сигнал (предложен или выполняется) или null.</summary>
        public RadioEventData Current => Event.IsEmpty || settings == null ? null : settings.GetById(Event.id);
        public bool IsOffered => Current != null && Event.status == RadioEventState.Offered;
        public bool IsSurvivorAway => Current != null && Event.status == RadioEventState.SurvivorSent;
        public bool IsCacheAccepted => Current != null && Event.status == RadioEventState.CacheAccepted;
        public RadioEventLog LastLog => State.radioLog;

        /// <summary>Локация записанного тайника или null.</summary>
        public string CacheLocationId => IsCacheAccepted ? Event.locationId : null;

        /// <summary>Локация тайника текущего сигнала (предложен или записан) или null.</summary>
        public string CacheLocationIdOffered => Current != null && Current.type == RadioEventType.Cache ? Event.locationId : null;

        private void Awake()
        {
            if (camp == null)
            {
                camp = GetComponent<CampController>();
            }
            if (survivors == null)
            {
                survivors = FindAnyObjectByType<SurvivorController>();
            }
            if (broadcast == null)
            {
                broadcast = FindAnyObjectByType<RadioBroadcast>();
            }
        }

        private void Start()
        {
            Process(); // что случилось, пока игра была закрыта (и тайник после рейда)
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                Process();
            }
        }

        // ---------- Вышка и расписание ----------

        /// <summary>Уровень достроенной радиовышки (0 — нет).</summary>
        public int TowerLevel
        {
            get
            {
                int level = bunker != null ? bunker.RadioLevel : 0;
                if (camp != null)
                {
                    foreach (BuildingLot lot in camp.Lots)
                    {
                        if (!lot.IsEmpty && lot.Building.id == CampController.RadioTowerId)
                        {
                            level = Mathf.Max(level, lot.Level);
                        }
                    }
                }
                return level;
            }
        }

        /// <summary>Через сколько секунд поймается следующий сигнал (0 — сейчас занято или вышки нет).</summary>
        public float SecondsToNextSignal =>
            Event.IsEmpty && State.nextRadioEventUtcTicks > 0 ? Seconds(State.nextRadioEventUtcTicks) : 0f;

        public void Process()
        {
            if (settings == null || bunker != null && bunker.ForShow)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            bool changed = false;

            RadioEventData data = Current;
            if (!Event.IsEmpty && data == null)
            {
                Event.id = null; // событие убрали из данных
                Event.status = 0;
                changed = true;
            }
            else if (data != null)
            {
                changed |= ProcessCurrent(data, now);
            }

            if (TowerLevel <= 0)
            {
                if (State.nextRadioEventUtcTicks != 0 && Event.IsEmpty)
                {
                    State.nextRadioEventUtcTicks = 0; // вышку снесли — после новой начнём заново
                    changed = true;
                }
            }
            else if (State.nextRadioEventUtcTicks == 0)
            {
                State.nextRadioEventUtcTicks = now + Hours(settings.firstSignalHours);
                changed = true;
            }
            else if (Event.IsEmpty && now >= State.nextRadioEventUtcTicks)
            {
                changed |= Offer(now, null);
            }

            if (changed)
            {
                Session.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>Тайник на ферме, а она закрылась насовсем — координаты ведут на другую локацию.</summary>
        private bool MoveCache()
        {
            LocationData place = Session.Locations != null ? Session.Locations.GetById(Event.locationId) : null;
            if (!Session.IsLocationFinished(place) ||
                (Event.status == RadioEventState.CacheAccepted && Session.RaidsSurvivedAt(place.id) > Event.baseline))
            {
                return false; // оттуда уже вернулись — тайник найден
            }
            List<LocationData> places = CacheLocations();
            if (places.Count == 0)
            {
                return false;
            }
            Event.locationId = places[UnityEngine.Random.Range(0, places.Count)].id;
            Event.baseline = Session.RaidsSurvivedAt(Event.locationId);
            return true;
        }

        private bool ProcessCurrent(RadioEventData data, long now)
        {
            if (MoveCache())
            {
                return true;
            }
            switch (Event.status)
            {
                case RadioEventState.Offered:
                    if (now >= Event.offeredUtcTicks + Hours(data.answerHours))
                    {
                        Finish(new RadioEventLog { id = data.id, missed = true, utcTicks = now }, now);
                        return true;
                    }
                    return false;
                case RadioEventState.SurvivorSent:
                    SurvivorState survivor = State.survivors.Find(s => s.RadioEventId == data.id);
                    if (survivor == null)
                    {
                        Finish(new RadioEventLog { id = data.id, missed = true, utcTicks = now }, now);
                        return true;
                    }
                    long end = Event.startUtcTicks + Hours(data.tripHours);
                    if (now >= end)
                    {
                        ReturnSurvivor(survivor, data, end, now);
                        return true;
                    }
                    return false;
                case RadioEventState.CacheAccepted:
                    if (Session.RaidsSurvivedAt(Event.locationId) > Event.baseline)
                    {
                        GiveCache(data, now);
                        return true;
                    }
                    if (now >= Event.startUtcTicks + Hours(data.answerHours))
                    {
                        Finish(new RadioEventLog { id = data.id, missed = true, utcTicks = now }, now);
                        return true;
                    }
                    return false;
            }
            return false;
        }

        /// <summary>Поймать сигнал: forced — конкретный (отладка/тест), иначе случайный по весам.</summary>
        private bool Offer(long now, RadioEventData forced)
        {
            int level = TowerLevel;
            RadioEventData data = forced;
            string location = null;
            if (data == null)
            {
                var pool = new List<RadioEventData>();
                int total = 0;
                foreach (RadioEventData candidate in settings.events)
                {
                    if (candidate == null || candidate.weight <= 0 || candidate.minTowerLevel > level ||
                        candidate.type == RadioEventType.Cache && CacheLocations().Count == 0)
                    {
                        continue;
                    }
                    // Тот же сигнал два раза подряд — только если других нет
                    if (candidate.id == State.radioLog.id && settings.events.Count > 1)
                    {
                        continue;
                    }
                    pool.Add(candidate);
                    total += candidate.weight;
                }
                int roll = UnityEngine.Random.Range(0, Mathf.Max(1, total));
                foreach (RadioEventData candidate in pool)
                {
                    roll -= candidate.weight;
                    if (roll < 0)
                    {
                        data = candidate;
                        break;
                    }
                }
            }
            if (data == null)
            {
                State.nextRadioEventUtcTicks = now + NextInterval();
                return true;
            }
            if (data.type == RadioEventType.Cache)
            {
                List<LocationData> places = CacheLocations();
                if (places.Count == 0)
                {
                    State.nextRadioEventUtcTicks = now + NextInterval();
                    return true;
                }
                location = places[UnityEngine.Random.Range(0, places.Count)].id;
            }
            Event.id = data.id;
            Event.status = RadioEventState.Offered;
            Event.offeredUtcTicks = now;
            Event.startUtcTicks = 0;
            Event.locationId = location;
            Event.baseline = 0;
            Debug.Log($"[Radio] Сигнал: {data.id}" + (location != null ? " (" + location + ")" : string.Empty));
            Signal?.Invoke(data);
            return true;
        }

        /// <summary>Куда можно спрятать тайник: локации, куда можно пойти в рейд.</summary>
        private List<LocationData> CacheLocations()
        {
            var list = new List<LocationData>();
            if (Session.Locations != null)
            {
                foreach (LocationData location in Session.Locations.Locations)
                {
                    if (location != null && Session.CanStartRaid(location) && location.id != GameSession.RaiderCampId)
                    {
                        list.Add(location);
                    }
                }
            }
            return list;
        }

        private long NextInterval() =>
            (long)(Hours(UnityEngine.Random.Range(settings.minIntervalHours, Mathf.Max(settings.minIntervalHours, settings.maxIntervalHours))) *
                   GrandpaIntervalFactor);

        /// <summary>Дед в лагере (или его наушники на складе) — сигналы ловятся чаще.</summary>
        public float GrandpaIntervalFactor
        {
            get
            {
                SurvivorSettings survivorSettings = camp != null ? camp.SurvivorSettings : survivors != null ? survivors.Settings : null;
                if (survivorSettings == null)
                {
                    return 1f;
                }
                if (State.survivors.Exists(s => s != null && s.IsGrandpa && !s.IsAway))
                {
                    return survivorSettings.grandpaRadioFactor;
                }
                ItemData headphones = Session.Items != null ? Session.Items.GetById(survivorSettings.headphonesItemId) : null;
                return headphones != null && Session.CountInStash(headphones) > 0 ? survivorSettings.headphonesRadioFactor : 1f;
            }
        }

        private void Finish(RadioEventLog log, long now)
        {
            Event.id = null;
            Event.status = 0;
            Event.locationId = null;
            State.radioLog = log;
            State.nextRadioEventUtcTicks = now + NextInterval();
            if (!log.missed)
            {
                Session.AddStat(GameSession.StatRadioEvents, 1, false);
            }
            Debug.Log($"[Radio] Событие {log.id} кончилось: " + (log.missed ? "пропущено" : "выполнено"));
            Finished?.Invoke(log);
        }

        // ---------- Ответ ----------

        /// <summary>Кого посоветовать: лучшая сумма меткости и выносливости, сначала из свободных. null — некого.</summary>
        public SurvivorState Candidate() => SurvivorPick.Best(bunker != null ? State.survivors.FindAll(bunker.CanSend) : State.survivors, s => PickScore(s), true);

        private int PickScore(SurvivorState survivor) =>
            Stat(survivor, SurvivorStat.Aim) + Stat(survivor, SurvivorStat.Endurance);

        private int Stat(SurvivorState survivor, SurvivorStat stat) => survivors.Settings.StatWithGear(survivor, stat);

        public float InjuryChance(SurvivorState survivor, RadioEventData data)
        {
            if (survivor == null || data == null)
            {
                return 0f;
            }
            int stats = Stat(survivor, SurvivorStat.Aim) + Stat(survivor, SurvivorStat.Strength);
            return Mathf.Clamp01(Mathf.Max(settings.minInjuryChance, data.injuryChance - settings.injuryPerStat * stats));
        }

        /// <summary>Отправить того, кого выбрал игрок (бедствие, караван).</summary>
        public bool SendSurvivor(SurvivorState survivor)
        {
            RadioEventData data = Current;
            if (!IsOffered || data.type == RadioEventType.Cache || !SurvivorPick.CanLeave(survivor) || !State.survivors.Contains(survivor) || bunker != null && !bunker.CanSend(survivor))
            {
                return false;
            }
            if (bunker != null)
            {
                bunker.ClearJob(survivor);
            }
            else
            {
                camp.ClearJob(survivor);
            }
            long now = DateTime.UtcNow.Ticks;
            survivor.job = SurvivorState.RadioJobPrefix + data.id;
            survivor.expeditionStartUtcTicks = now;
            Event.status = RadioEventState.SurvivorSent;
            Event.startUtcTicks = now;
            Debug.Log($"[Radio] {survivor.name} ушёл(ла) по сигналу {data.id} ({data.tripHours} ч)");
            Session.NotifySurvivorsChanged();
            Session.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Записать координаты тайника: засчитается следующее возвращение живым с этой локации.</summary>
        public bool AcceptCache()
        {
            RadioEventData data = Current;
            if (!IsOffered || data.type != RadioEventType.Cache || string.IsNullOrEmpty(Event.locationId))
            {
                return false;
            }
            Event.status = RadioEventState.CacheAccepted;
            Event.startUtcTicks = DateTime.UtcNow.Ticks;
            Event.baseline = Session.RaidsSurvivedAt(Event.locationId);
            Session.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Не отвечать: сигнал пропадает, следующий — как обычно.</summary>
        public void Decline()
        {
            if (Current == null || Event.status != RadioEventState.Offered && Event.status != RadioEventState.CacheAccepted)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            Finish(new RadioEventLog { id = Event.id, missed = true, utcTicks = now }, now);
            Session.Save();
            Changed?.Invoke();
        }

        private void ReturnSurvivor(SurvivorState survivor, RadioEventData data, long endTicks, long now)
        {
            var log = new RadioEventLog { id = data.id, survivorName = survivor.name, utcTicks = endTicks };
            log.injured = UnityEngine.Random.value < InjuryChance(survivor, data);
            survivor.job = string.Empty;
            survivor.expeditionStartUtcTicks = 0;
            GiveRewards(data, log, log.injured ? settings.injuredRewardFactor : 1f);

            for (int i = 0; i < data.rescued && survivors != null && broadcast != null; i++)
            {
                SurvivorState visitor = survivors.Generate();
                broadcast.AddVisitor(visitor, endTicks);
                Session.AddStat(GameSession.StatRescued, 1, false);
                log.rescued++;
            }
            if (log.injured)
            {
                survivor.injuredUntilUtcTicks = endTicks + (bunker != null ? (long)(settings.injuryHours * TimeSpan.TicksPerHour) : camp.InjuryTicks(settings.injuryHours)); // в бункере лечение считает Лазарет
                survivor.mood = Mathf.Max(0f, survivor.mood - settings.injuryMood);
                if (!survivor.IsInjuredAt(now))
                {
                    survivor.injuredUntilUtcTicks = 0;
                }
            }
            Session.NotifySurvivorsChanged();
            Finish(log, now);
        }

        private void GiveCache(RadioEventData data, long now)
        {
            var log = new RadioEventLog { id = data.id, utcTicks = now };
            GiveRewards(data, log, 1f);
            Finish(log, now);
        }

        private void GiveRewards(RadioEventData data, RadioEventLog log, float factor)
        {
            foreach (ItemStack stack in data.rewards)
            {
                if (stack == null || stack.item == null)
                {
                    continue;
                }
                int count = Mathf.RoundToInt(stack.count * factor);
                if (count <= 0)
                {
                    continue;
                }
                int added = Session.AddToStash(stack.item, count);
                log.lost += count - added;
                if (added > 0)
                {
                    log.loot.Add(new ItemCount { id = stack.item.id, count = added });
                }
            }
        }

        // ---------- Время ----------

        /// <summary>Сколько секунд осталось ответить (предложен) или дойти до тайника (записан).</summary>
        public float SecondsToAnswer
        {
            get
            {
                RadioEventData data = Current;
                if (data == null)
                {
                    return 0f;
                }
                long from = Event.status == RadioEventState.CacheAccepted ? Event.startUtcTicks : Event.offeredUtcTicks;
                return Seconds(from + Hours(data.answerHours));
            }
        }

        /// <summary>Через сколько секунд вернётся ушедший по сигналу.</summary>
        public float SecondsToReturn
        {
            get
            {
                RadioEventData data = Current;
                return IsSurvivorAway ? Seconds(Event.startUtcTicks + Hours(data.tripHours)) : 0f;
            }
        }

        private long Hours(float hours) => (long)(hours * TimeSpan.TicksPerHour / Faster);

        private float Seconds(long untilTicks) =>
            Mathf.Max(0f, (float)((untilTicks - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond)) * Faster;

        // ---------- Тексты ----------

        public string Title(RadioEventData data) => data != null ? Loc.Get(data.titleKey) : string.Empty;

        /// <summary>Перехват эфира ({0} — локация тайника).</summary>
        public string Transcript(RadioEventData data) =>
            data != null ? Loc.Format(data.textKey, LocationName(Event.locationId)) : string.Empty;

        /// <summary>Для строки выжившего: «по сигналу: Семья на заправке».</summary>
        public string TripName => Loc.Format("ui.radio_event.trip", Title(Current));

        public string LocationName(string locationId)
        {
            LocationData location = Session.Locations != null && locationId != null ? Session.Locations.GetById(locationId) : null;
            return location != null ? Loc.Get(location.nameKey) : locationId ?? string.Empty;
        }

        public string RewardText(RadioEventData data)
        {
            var parts = new List<string>();
            if (data != null)
            {
                if (data.rescued > 0)
                {
                    parts.Add(Loc.Format("ui.radio_event.reward_rescued", data.rescued));
                }
                foreach (ItemStack stack in data.rewards)
                {
                    if (stack != null && stack.item != null)
                    {
                        parts.Add(Loc.Get(stack.item.nameKey) + " " + stack.count);
                    }
                }
            }
            return string.Join(", ", parts);
        }

        /// <summary>Итог последнего события одной строкой.</summary>
        public string LogText(RadioEventLog log)
        {
            if (log == null || string.IsNullOrEmpty(log.id) || settings == null)
            {
                return string.Empty;
            }
            RadioEventData data = settings.GetById(log.id);
            string title = Title(data);
            if (log.missed)
            {
                return Loc.Format("ui.radio_event.log_missed", title);
            }
            var parts = new List<string>();
            if (log.rescued > 0)
            {
                parts.Add(Loc.Format("ui.radio_event.log_rescued", log.rescued));
            }
            foreach (ItemCount count in log.loot)
            {
                ItemData item = Session.Items != null ? Session.Items.GetById(count.id) : null;
                parts.Add((item != null ? Loc.Get(item.nameKey) : count.id) + " +" + count.count);
            }
            string what = parts.Count > 0 ? string.Join(", ", parts) : Loc.Get("ui.expeditions.nothing");
            string text = string.IsNullOrEmpty(log.survivorName)
                ? Loc.Format("ui.radio_event.log_cache", title, what)
                : Loc.Format("ui.radio_event.log_returned", SurvivorNames.Show(log.survivorName), title, what);
            if (log.injured)
            {
                text += " " + Loc.Get("ui.expeditions.injured");
            }
            if (log.lost > 0)
            {
                text += " " + Loc.Format("ui.expeditions.lost", log.lost);
            }
            return text;
        }

        // ---------- Отладка ----------

        /// <summary>Отладка: поймать сигнал сейчас (если занято — ничего). id — конкретный, иначе случайный.</summary>
        public bool DebugSignalNow(string id = null)
        {
            if (settings == null || !Event.IsEmpty || TowerLevel <= 0)
            {
                return false;
            }
            Offer(DateTime.UtcNow.Ticks, id != null ? settings.GetById(id) : null);
            Session.Save();
            Changed?.Invoke();
            return !Event.IsEmpty;
        }

        /// <summary>Отладка: промотать часы (ответ, дорогу выжившего, расписание).</summary>
        public void DebugSkipHours(float hours)
        {
            long shift = Hours(hours);
            if (State.nextRadioEventUtcTicks > 0)
            {
                State.nextRadioEventUtcTicks -= shift;
            }
            if (!Event.IsEmpty)
            {
                Event.offeredUtcTicks -= shift;
                Event.startUtcTicks -= shift;
            }
            Process();
        }

#if UNITY_EDITOR
        public void SetBunkerInEditor(BunkerWork work) => bunker = work;

        public void SetupInEditor(CampController controller, SurvivorController survivorController, RadioBroadcast radio,
            RadioEventSettings eventSettings)
        {
            camp = controller;
            survivors = survivorController;
            broadcast = radio;
            settings = eventSettings;
        }
#endif
    }
}
