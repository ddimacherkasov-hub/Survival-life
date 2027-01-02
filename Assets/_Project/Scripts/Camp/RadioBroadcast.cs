using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Радиовещание с радиовышки: пока включено, раз в broadcastIntervalHours (реальное время, досчитывается и офлайн)
    /// подаётся сигнал — с шансом по уровню вышки к воротам приходит гость (если есть свободная кровать),
    /// и списывается топливо за следующий период (нет топлива — вещание выключается).
    /// Гость ждёт у ворот visitorWaitHours: герой подходит к воротам — принять или отказать. Дизайн — Docs/02_Design/Survivors.md.
    /// </summary>
    [DefaultExecutionOrder(20)] // после CampController и SurvivorController
    public class RadioBroadcast : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private SurvivorController survivors;
        [Tooltip("Точка у ворот (герой подходит сюда, чтобы принять гостя)")]
        [SerializeField] private Transform gate;
        [Tooltip("Неактивная фигура гостя: копии ставятся у ворот снаружи")]
        [SerializeField] private GameObject visitorTemplate;
        [Tooltip("3D-модели гостей; пусто — капсулы")]
        [SerializeField] private SurvivorLooks looks;
        [SerializeField] private float checkInterval = 1f;
        [Tooltip("Бункер вместо лагеря: вместо вышки рубка связи, кровати в жилых отсеках")]
        [SerializeField] private BunkerWork bunker;

        private readonly List<GameObject> markers = new List<GameObject>();
        private readonly List<SurvivorState> shown = new List<SurvivorState>();
        private float nextCheck;
        private bool heroWasNearGate;

        /// <summary>Пришёл гость (имя).</summary>
        public event Action<string> VisitorArrived;
        /// <summary>Гость не дождался ответа и ушёл (имя).</summary>
        public event Action<string> VisitorLeft;
        /// <summary>Вещание выключилось само: кончилось топливо или нет вышки.</summary>
        public event Action BroadcastStopped;
        /// <summary>Герой подошёл к воротам, а там ждут гости.</summary>
        public event Action GateApproached;
        /// <summary>Вещание включили/выключили, гость пришёл/ушёл/принят.</summary>
        public event Action Changed;

        private GameSession Session => GameSession.Instance;
        private CampState State => Session.Camp;
        private float Faster => bunker != null ? bunker.Hurry : 1f; // проба бункера: часы спешат
        private SurvivorSettings Settings => survivors != null ? survivors.Settings : null;

        public bool IsOn => State.broadcastOn;
        public IReadOnlyList<SurvivorState> Visitors => State.visitors;

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (survivors == null)
            {
                survivors = FindAnyObjectByType<SurvivorController>();
            }
            if (visitorTemplate != null)
            {
                visitorTemplate.SetActive(false);
            }
        }

        private void Start()
        {
            Process();
            heroWasNearGate = IsHeroNearGate;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + checkInterval;
                Process();
            }
            // Подошёл к воротам, а там гости — сказать окну выживших (оно откроется)
            bool near = IsHeroNearGate;
            if (near && !heroWasNearGate && State.visitors.Count > 0)
            {
                GateApproached?.Invoke();
            }
            heroWasNearGate = near;
        }

        // ---------- Вышка ----------

        /// <summary>Уровень достроенной радиовышки (0 — нет).</summary>
        public int TowerLevel
        {
            get
            {
                if (bunker != null)
                {
                    return bunker.RadioLevel;
                }
                if (camp == null)
                {
                    return 0;
                }
                foreach (BuildingLot lot in camp.Lots)
                {
                    if (!lot.IsEmpty && lot.Building.id == CampController.RadioTowerId && lot.Level > 0)
                    {
                        return lot.Level;
                    }
                }
                return 0;
            }
        }

        public float ArrivalChance => Settings != null ? Settings.ArrivalChance(TowerLevel) : 0f;

        public bool HasFuelForBroadcast => Settings == null || Settings.fuel == null || Settings.fuelPerBroadcast <= 0 ||
                                            Session.CountInStash(Settings.fuel) >= Settings.fuelPerBroadcast;

        /// <summary>Можно включить: вышка есть, топлива хватает на первый период.</summary>
        public bool CanTurnOn => !IsOn && TowerLevel > 0 && HasFuelForBroadcast;

        /// <summary>Сколько секунд до следующего сигнала (0 — выключено).</summary>
        public float SecondsToSignal
        {
            get
            {
                if (!IsOn || Settings == null)
                {
                    return 0f;
                }
                long next = State.broadcastUtcTicks + IntervalTicks;
                return Mathf.Max(0f, (float)((next - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond)) * Faster;
            }
        }

        /// <summary>На сколько часов хватит топлива на складе (без текущего оплаченного периода). -1 — бесплатно.</summary>
        public float FuelHours
        {
            get
            {
                if (Settings == null || Settings.fuel == null || Settings.fuelPerBroadcast <= 0)
                {
                    return -1f;
                }
                return Session.CountInStash(Settings.fuel) / Settings.fuelPerBroadcast * Settings.broadcastIntervalHours;
            }
        }

        private long IntervalTicks => (long)(Settings.broadcastIntervalHours * TimeSpan.TicksPerHour / Faster);

        public bool TurnOn()
        {
            if (!CanTurnOn || !PayFuel())
            {
                return false;
            }
            State.broadcastOn = true;
            State.broadcastUtcTicks = DateTime.UtcNow.Ticks;
            Debug.Log("[Radio] Вещание включено");
            OnChanged();
            return true;
        }

        public void TurnOff()
        {
            if (!IsOn)
            {
                return;
            }
            State.broadcastOn = false;
            Debug.Log("[Radio] Вещание выключено");
            OnChanged();
        }

        private bool PayFuel()
        {
            SurvivorSettings settings = Settings;
            if (settings == null || settings.fuel == null || settings.fuelPerBroadcast <= 0)
            {
                return true;
            }
            return Session.TryPayFromStash(new List<ItemStack> { new ItemStack(settings.fuel, settings.fuelPerBroadcast) });
        }

        // ---------- Сигналы и гости ----------

        /// <summary>Досчитать сигналы до текущего момента (и офлайн), отпустить гостей, которые не дождались.</summary>
        public void Process()
        {
            if (Settings == null || bunker != null && bunker.ForShow)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            bool changed = false;
            if (IsOn)
            {
                if (State.broadcastUtcTicks <= 0 || State.broadcastUtcTicks > now)
                {
                    State.broadcastUtcTicks = now; // нет данных или часы перевели назад
                }
                while (IsOn && now - State.broadcastUtcTicks >= IntervalTicks)
                {
                    State.broadcastUtcTicks += IntervalTicks;
                    Signal(State.broadcastUtcTicks, false);
                    changed = true;
                }
            }
            changed |= ExpireVisitors(now);
            if (changed)
            {
                OnChanged();
            }
            else
            {
                UpdateMarkers();
            }
        }

        /// <summary>Сигнал в момент atTicks: шанс гостя, затем плата за следующий период.</summary>
        private void Signal(long atTicks, bool forceArrival)
        {
            ExpireVisitors(atTicks);
            int level = TowerLevel;
            if (level <= 0)
            {
                State.broadcastOn = false;
                Debug.Log("[Radio] Вещание выключено: нет радиовышки");
                BroadcastStopped?.Invoke();
                return;
            }
            bool room = State.visitors.Count < Settings.maxVisitors && survivors.FreeBeds > State.visitors.Count;
            if (room && (forceArrival || UnityEngine.Random.value < Settings.ArrivalChance(level)))
            {
                SurvivorState visitor = survivors.Generate();
                visitor.arrivedUtcTicks = atTicks;
                State.visitors.Add(visitor);
                Debug.Log($"[Radio] У ворот гость: {visitor.DisplayName}");
                VisitorArrived?.Invoke(visitor.DisplayName);
            }
            if (!forceArrival && !PayFuel())
            {
                State.broadcastOn = false;
                Debug.Log("[Radio] Вещание выключено: нет топлива");
                BroadcastStopped?.Invoke();
            }
        }

        /// <summary>Привести гостя к воротам (спасённый по сигналу бедствия, 8.3): ждёт ответа, как пришедший на вещание.</summary>
        public void AddVisitor(SurvivorState visitor, long atTicks)
        {
            if (visitor == null)
            {
                return;
            }
            visitor.arrivedUtcTicks = atTicks;
            State.visitors.Add(visitor);
            Debug.Log($"[Radio] У ворот спасённый: {visitor.DisplayName}");
            VisitorArrived?.Invoke(visitor.DisplayName);
            OnChanged();
        }

        private bool ExpireVisitors(long nowTicks)
        {
            long wait = (long)(Settings.visitorWaitHours * TimeSpan.TicksPerHour / Faster);
            bool changed = false;
            for (int i = State.visitors.Count - 1; i >= 0; i--)
            {
                SurvivorState visitor = State.visitors[i];
                if (nowTicks - visitor.arrivedUtcTicks >= wait)
                {
                    State.visitors.RemoveAt(i);
                    changed = true;
                    Debug.Log($"[Radio] Гость не дождался и ушёл: {visitor.DisplayName}");
                    VisitorLeft?.Invoke(visitor.DisplayName);
                }
            }
            return changed;
        }

        /// <summary>Через сколько часов гость уйдёт.</summary>
        public float HoursToLeave(SurvivorState visitor)
        {
            if (Settings == null)
            {
                return 0f;
            }
            double passed = (DateTime.UtcNow.Ticks - visitor.arrivedUtcTicks) / (double)TimeSpan.TicksPerHour * Faster;
            return Mathf.Max(0f, Settings.visitorWaitHours - (float)passed);
        }

        public bool IsHeroNearGate
        {
            get
            {
                if (gate == null || camp == null || camp.Hero == null || Settings == null)
                {
                    return false;
                }
                Vector3 delta = camp.Hero.position - gate.position;
                delta.y = 0f;
                return delta.magnitude <= Settings.gateRadius;
            }
        }

        public bool CanAccept(SurvivorState visitor) => visitor != null && State.visitors.Contains(visitor) &&
                                                       (bunker != null || IsHeroNearGate) && survivors.FreeBeds > 0; // в бункере гермодверь открывают из рубки

        /// <summary>Принять гостя в лагерь (герой у ворот, есть кровать).</summary>
        public bool Accept(SurvivorState visitor)
        {
            if (!CanAccept(visitor))
            {
                return false;
            }
            State.visitors.Remove(visitor);
            survivors.Admit(visitor);
            Session.AddStat(GameSession.StatRecruited, 1, false);
            OnChanged();
            return true;
        }

        /// <summary>Отказать гостю (можно издалека).</summary>
        public void Decline(SurvivorState visitor)
        {
            if (visitor != null && State.visitors.Remove(visitor))
            {
                Debug.Log($"[Radio] Отказ гостю: {visitor.DisplayName}");
                OnChanged();
            }
        }

        private void OnChanged()
        {
            UpdateMarkers();
            Session.Save();
            Changed?.Invoke();
            Session.NotifySurvivorsChanged();
        }

        /// <summary>Фигуры гостей у ворот снаружи.</summary>
        private void UpdateMarkers()
        {
            if (visitorTemplate == null || gate == null)
            {
                return;
            }
            // У каждого гостя своя модель: на этом месте теперь другой человек — фигура новая
            for (int i = markers.Count - 1; i >= 0; i--)
            {
                if (i >= State.visitors.Count || shown[i] != State.visitors[i])
                {
                    Destroy(markers[i]);
                    markers.RemoveAt(i);
                    shown.RemoveAt(i);
                }
            }
            for (int i = 0; i < State.visitors.Count; i++)
            {
                if (i < shown.Count && shown[i] == State.visitors[i])
                {
                    continue;
                }
                GameObject marker = Instantiate(visitorTemplate, gate);
                marker.name = "Visitor_" + i;
                marker.transform.localPosition = visitorTemplate.transform.localPosition + Vector3.right * (1.2f * i);
                marker.SetActive(true);
                if (looks != null)
                {
                    looks.Dress(ResidentFigure.Attach(marker, looks.SkinFor(State.visitors[i])), State.visitors[i]);
                }
                markers.Insert(i, marker);
                shown.Insert(i, State.visitors[i]);
            }
        }

        // ---------- Отладка ----------

        /// <summary>Отладка: сигнал прямо сейчас, гость приходит наверняка (если есть место), топливо не тратится.</summary>
        public void DebugSignalNow()
        {
            if (Settings == null)
            {
                return;
            }
            Signal(DateTime.UtcNow.Ticks, true);
            OnChanged();
        }

        /// <summary>Отладка: промотать время на N часов (сигналы и ожидание гостей).</summary>
        public void DebugSkipHours(float hours)
        {
            long shift = (long)(hours * TimeSpan.TicksPerHour / Faster);
            if (IsOn)
            {
                State.broadcastUtcTicks -= shift;
            }
            foreach (SurvivorState visitor in State.visitors)
            {
                visitor.arrivedUtcTicks -= shift;
            }
            Process();
        }

#if UNITY_EDITOR
        public void SetBunkerInEditor(BunkerWork work) => bunker = work;

        public void SetupInEditor(CampController controller, SurvivorController survivorController, Transform gatePoint,
            GameObject template)
        {
            camp = controller;
            survivors = survivorController;
            gate = gatePoint;
            visitorTemplate = template;
        }

        public void SetLooksInEditor(SurvivorLooks survivorLooks) => looks = survivorLooks;
#endif
    }
}
