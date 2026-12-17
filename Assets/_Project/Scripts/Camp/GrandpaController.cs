using System;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Судьба деда (финал личной линии «Где дед?»). После задания «Звезда шоу» дед на ферме, но укушен — игрок решает:
    /// <b>лечить</b> (нужен Лазарет; первая доза — Сыворотка из Больницы, ещё дозы — аптечки раз в сутки реального времени;
    /// пропуск — деду хуже, grandpaMaxMisses пропусков подряд — не спасти) или <b>отпустить</b>.
    /// Вылечили — дед живёт в лагере особым выжившим; отпустили или не спасли — могила у дома и дедовы наушники
    /// (награда скрытого задания). Исходы — счётчики игры, их подхватывают скрытые личные задания (запись в дневнике).
    /// Числа — в SurvivorSettings. Состояние — CampState.grandpa. Время идёт и пока игра закрыта.
    /// </summary>
    public class GrandpaController : MonoBehaviour
    {
        /// <summary>Задание, после которого дед на ферме и ждёт решения.</summary>
        public const string FinaleQuestId = "personal_finale";
        private const string InfirmaryId = "infirmary";

        public enum DoseCheck
        {
            Ok,
            NotTreating,
            NotYet,
            NoInfirmary,
            NoItem,
        }

        [SerializeField] private CampController camp;
        [Tooltip("Могила у дома — видна, если деда отпустили или не спасли")]
        [SerializeField] private GameObject grave;

        private float nextCheck;
        private SurvivorController survivors;

        /// <summary>Что-то изменилось (для окна).</summary>
        public event Action Changed;
        /// <summary>Пропущена доза (сколько подряд).</summary>
        public event Action<int> DoseMissed;

        private GameSession Session => GameSession.Instance;
        private GrandpaState State => Session.Camp.grandpa;
        private SurvivorSettings Settings => camp != null ? camp.SurvivorSettings : null;

        public int Stage => Session != null ? State.stage : GrandpaState.None;
        public bool AwaitsChoice => Stage == GrandpaState.Choice;
        public bool IsTreating => Stage == GrandpaState.Treatment;
        /// <summary>Решение ещё не принято или лечение идёт — кнопка на экране видна.</summary>
        public bool IsOpenStory => AwaitsChoice || IsTreating;
        public int Doses => State.doses;
        public int DosesNeeded => Settings != null ? Settings.grandpaDoses : 3;
        public int Misses => State.misses;
        public int MaxMisses => Settings != null ? Settings.grandpaMaxMisses : 2;
        public bool HasInfirmary => FindInfirmary();

        /// <summary>Чем лечить сейчас: первая доза — Сыворотка, дальше — аптечки.</summary>
        public ItemData NextDoseItem
        {
            get
            {
                if (Settings == null || Session.Items == null)
                {
                    return null;
                }
                return Session.Items.GetById(State.doses == 0 ? Settings.serumItemId : Settings.doseItemId);
            }
        }

        /// <summary>Секунд до следующей дозы (0 — пора).</summary>
        public float SecondsToDose => IsTreating ? Seconds(State.doseDueUtcTicks) : 0f;

        /// <summary>Секунд, пока доза ещё вовремя (потом — пропуск).</summary>
        public float SecondsToMiss => IsTreating ? Seconds(State.doseDueUtcTicks + DoseTicks) : 0f;

        private long DoseTicks => (long)((Settings != null ? Settings.grandpaDoseHours : 24f) * TimeSpan.TicksPerHour);

        private void Awake()
        {
            if (camp == null)
            {
                camp = GetComponent<CampController>();
            }
            survivors = GetComponent<SurvivorController>();
        }

        private void Start()
        {
            Process();
            UpdateGrave();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                Process();
            }
        }

        public void Process()
        {
            if (Session == null || Settings == null)
            {
                return;
            }
            if (State.stage == GrandpaState.None && IsQuestClaimed(FinaleQuestId))
            {
                State.stage = GrandpaState.Choice;
                Session.Save();
                Debug.Log("[Grandpa] Дед на ферме, укушен — ждёт решения");
                Changed?.Invoke();
            }
            if (State.stage != GrandpaState.Treatment)
            {
                return;
            }
            // Пропуски (и пока игра закрыта): каждые doseHours после срока без дозы
            long now = DateTime.UtcNow.Ticks;
            bool missed = false;
            while (State.stage == GrandpaState.Treatment && now >= State.doseDueUtcTicks + DoseTicks)
            {
                State.misses++;
                State.doseDueUtcTicks += DoseTicks;
                missed = true;
                Debug.Log($"[Grandpa] Пропущена доза ({State.misses} подряд)");
                if (State.misses >= MaxMisses)
                {
                    Finish(GrandpaState.Lost, GameSession.StatGrandpaLost);
                }
            }
            if (missed)
            {
                Session.Save();
                if (State.stage == GrandpaState.Treatment)
                {
                    DoseMissed?.Invoke(State.misses);
                }
                Changed?.Invoke();
            }
        }

        // ---------- Решение ----------

        /// <summary>Начать лечение можно, когда есть Лазарет и Сыворотка (первая доза — сразу).</summary>
        public bool CanTreat
        {
            get
            {
                if (!AwaitsChoice || !HasInfirmary)
                {
                    return false;
                }
                ItemData serum = NextDoseItem;
                return serum != null && Session.CountInStash(serum) > 0;
            }
        }

        /// <summary>Лечить: дед ложится в Лазарет и сразу получает Сыворотку; дальше — аптечки раз в сутки.</summary>
        public bool StartTreatment()
        {
            if (!CanTreat)
            {
                return false;
            }
            State.stage = GrandpaState.Treatment;
            State.doses = 0;
            State.misses = 0;
            State.doseDueUtcTicks = DateTime.UtcNow.Ticks;
            Debug.Log("[Grandpa] Лечение началось");
            if (!GiveDose())
            {
                Session.Save();
                Changed?.Invoke();
            }
            return true;
        }

        /// <summary>Отпустить (и посреди лечения тоже).</summary>
        public void LetGo()
        {
            if (IsOpenStory)
            {
                Finish(GrandpaState.Farewell, GameSession.StatGrandpaFarewell);
                Session.Save();
                Changed?.Invoke();
            }
        }

        public DoseCheck CanGiveDose()
        {
            if (!IsTreating)
            {
                return DoseCheck.NotTreating;
            }
            if (DateTime.UtcNow.Ticks < State.doseDueUtcTicks)
            {
                return DoseCheck.NotYet;
            }
            if (!HasInfirmary)
            {
                return DoseCheck.NoInfirmary;
            }
            ItemData item = NextDoseItem;
            return item != null && Session.CountInStash(item) > 0 ? DoseCheck.Ok : DoseCheck.NoItem;
        }

        /// <summary>Дать дозу: последняя — дед здоров.</summary>
        public bool GiveDose()
        {
            if (CanGiveDose() != DoseCheck.Ok)
            {
                return false;
            }
            ItemData item = NextDoseItem;
            if (!Session.TryPayFromStash(new System.Collections.Generic.List<ItemStack> { new ItemStack(item, 1) }))
            {
                return false;
            }
            State.doses++;
            State.misses = 0;
            State.doseDueUtcTicks = DateTime.UtcNow.Ticks + DoseTicks;
            Debug.Log($"[Grandpa] Доза {State.doses}/{DosesNeeded}: {item.id}");
            if (State.doses >= DosesNeeded)
            {
                Cure();
            }
            Session.Save();
            Changed?.Invoke();
            return true;
        }

        private void Cure()
        {
            State.stage = GrandpaState.Cured;
            if (!Session.Camp.survivors.Exists(s => s.IsGrandpa))
            {
                SurvivorSettings settings = Settings;
                var grandpa = new SurvivorState
                {
                    id = SurvivorState.GrandpaId,
                    name = Loc.Get("grandpa.name"),
                    strength = settings.grandpaStrength,
                    aim = settings.grandpaAim,
                    wits = settings.grandpaWits,
                    endurance = settings.grandpaEndurance,
                    mood = 90f,
                    job = string.Empty,
                };
                if (survivors != null)
                {
                    survivors.Admit(grandpa); // кровать не нужна — это его дом
                }
                else
                {
                    Session.Camp.survivors.Add(grandpa);
                }
            }
            Session.AddStat(GameSession.StatGrandpaCured, 1, false);
            Debug.Log("[Grandpa] Дед вылечен — живёт в лагере");
        }

        private void Finish(int stage, string stat)
        {
            State.stage = stage;
            Session.AddStat(stat, 1, false);
            Debug.Log("[Grandpa] Исход: " + stat);
            UpdateGrave();
        }

        private void UpdateGrave()
        {
            if (grave != null && Session != null)
            {
                bool show = State.stage == GrandpaState.Farewell || State.stage == GrandpaState.Lost;
                if (grave.activeSelf != show)
                {
                    grave.SetActive(show);
                }
            }
        }

        private bool FindInfirmary()
        {
            if (camp == null)
            {
                return false;
            }
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot != null && !lot.IsEmpty && lot.Level > 0 && lot.Building.id == InfirmaryId)
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsQuestClaimed(string questId)
        {
            QuestState state = Session.Camp.quests.Find(q => q.id == questId);
            return state != null && state.status == QuestState.Claimed;
        }

        private static float Seconds(long untilTicks) =>
            Mathf.Max(0f, (float)((untilTicks - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond));

        // ---------- Отладка и тесты ----------

        /// <summary>Отладка: финал пройден — дед ждёт решения.</summary>
        public void DebugStart()
        {
            if (State.stage == GrandpaState.None)
            {
                State.stage = GrandpaState.Choice;
                Session.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>Отладка и тесты: сдвинуть сроки лечения на реальные часы вперёд.</summary>
        public void DebugSkipHours(float hours)
        {
            if (IsTreating)
            {
                State.doseDueUtcTicks -= (long)(hours * TimeSpan.TicksPerHour);
                Process();
                Changed?.Invoke();
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, GameObject graveObject)
        {
            camp = controller;
            grave = graveObject;
        }
#endif
    }
}
