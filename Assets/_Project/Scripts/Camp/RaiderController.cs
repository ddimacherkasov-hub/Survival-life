using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Рейдеры на базе (этап 9.1, на объекте Camp). После задания «Своя еда» банда замечает лагерь: угроза 0–100
    /// растёт в реальном времени (и пока игра закрыта) — быстрее, если склад богатый и идёт радиовещание. Угроза
    /// не ниже порога — днём к воротам приходит гонец и требует дань (долю ценного со склада). Ответы: отдать (угроза
    /// падает), поторговаться (смекалка; успех — дань вдвое меньше, провал — налёт почти сразу), отказать или
    /// застрелить гонца (налёт на следующий день). Не ответили за answerHours — отказ. Сам налёт — шаг 9.2.
    /// Из рейда: убитые рейдеры снижают угрозу, раненый главарь — угроза 0 и тишина (GameSession.Register…).
    /// </summary>
    [DefaultExecutionOrder(28)]
    public class RaiderController : MonoBehaviour
    {
        public enum Mood
        {
            Calm,
            Watching,
            Angry,
        }

        /// <summary>Почему назначен налёт (RaiderState.raidReason).</summary>
        public enum RaidReason
        {
            None,
            Refused,
            Ignored,
            EnvoyShot,
            HaggleFailed,
        }

        /// <summary>Чем кончился разговор с гонцом.</summary>
        public enum Answer
        {
            Paid,
            HaggleWon,
            HaggleLost,
            Refused,
            Shot,
            Ignored,
        }

        [SerializeField] private RaiderSettings settings;
        [SerializeField] private DayCycle dayCycle;
        [Tooltip("Гонец у ворот — виден, пока ждёт ответа")]
        [SerializeField] private GameObject envoy;

        private float nextCheck;

        /// <summary>Гонец пришёл к воротам.</summary>
        public event Action EnvoyArrived;
        /// <summary>Разговор с гонцом кончился (и как).</summary>
        public event Action<Answer> Answered;
        /// <summary>Пришло время налёта (расчёт — шаг 9.2).</summary>
        public event Action<RaidReason> RaidDue;
        /// <summary>Что-то изменилось (для окон).</summary>
        public event Action Changed;

        public RaiderSettings Settings => settings;
        private GameSession Session => GameSession.Instance;
        private RaiderState State => Session.Camp.raiders;

        public bool IsActive => settings != null && Session != null && State.active;
        public float Threat => IsActive ? Mathf.Clamp(State.threat, 0f, 100f) : 0f;
        public bool IsPaused => IsActive && State.pauseUntilUtcTicks > DateTime.UtcNow.Ticks;
        public float SecondsOfPause => IsPaused ? Seconds(State.pauseUntilUtcTicks) : 0f;
        public bool EnvoyHere => IsActive && State.envoyUntilUtcTicks > 0;
        public float SecondsToAnswer => EnvoyHere ? Seconds(State.envoyUntilUtcTicks) : 0f;
        public bool RaidPending => IsActive && State.raidUtcTicks > 0;
        public float SecondsToRaid => RaidPending ? Seconds(State.raidUtcTicks) : 0f;
        public RaidReason PendingRaidReason => (RaidReason)State.raidReason;
        public bool Haggled => State.haggled;

        public Mood CurrentMood => Threat >= settings.angryThreshold ? Mood.Angry
            : Threat >= settings.watchThreshold ? Mood.Watching : Mood.Calm;

        private void Awake()
        {
            if (dayCycle == null)
            {
                dayCycle = FindAnyObjectByType<DayCycle>();
            }
        }

        private void Start()
        {
            Process(); // что было, пока игра закрыта
            UpdateEnvoy();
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
            if (settings == null || Session == null)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            if (!State.active)
            {
                if (!IsQuestClaimed(settings.requiredQuestId))
                {
                    return;
                }
                State.active = true;
                State.threat = 0f;
                State.lastUtcTicks = now;
                Session.Save();
                Changed?.Invoke();
            }

            bool changed = ApplyRaidNews(now);
            changed |= Grow(now);

            // Гонец ждёт ответа — не дождался
            if (State.envoyUntilUtcTicks > 0 && now >= State.envoyUntilUtcTicks)
            {
                EndEnvoy(Answer.Ignored, RaidReason.Ignored, false);
                changed = true;
            }
            // Налёт
            if (State.raidUtcTicks > 0 && now >= State.raidUtcTicks)
            {
                var reason = (RaidReason)State.raidReason;
                State.raidUtcTicks = 0;
                State.raidReason = 0;
                State.nextEnvoyUtcTicks = now + Hours(UnityEngine.Random.Range(settings.envoyMinHours, settings.envoyMaxHours));
                Session.Save();
                RaidDue?.Invoke(reason);
                changed = true;
            }
            changed |= ProcessEnvoySchedule(now);

            if (changed)
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Новости из рейда: убитые рейдеры, раненый главарь.</summary>
        private bool ApplyRaidNews(long now)
        {
            bool changed = false;
            if (State.pendingKills > 0)
            {
                State.threat = Mathf.Max(0f, State.threat - State.pendingKills * settings.killThreatDrop);
                State.pendingKills = 0;
                changed = true;
            }
            if (State.leaderWoundedUtcTicks > 0)
            {
                State.threat = 0f;
                State.pauseUntilUtcTicks = State.leaderWoundedUtcTicks + Hours(settings.leaderWoundedPauseHours);
                State.leaderWoundedUtcTicks = 0;
                State.envoyUntilUtcTicks = 0;
                State.tribute.Clear();
                State.raidUtcTicks = 0;
                State.raidReason = 0;
                State.nextEnvoyUtcTicks = 0;
                UpdateEnvoy();
                changed = true;
            }
            if (changed)
            {
                Session.Save();
            }
            return changed;
        }

        /// <summary>Рост угрозы с прошлой проверки (тишина после ранения главаря — без роста).</summary>
        private bool Grow(long now)
        {
            long from = Math.Max(State.lastUtcTicks, State.pauseUntilUtcTicks);
            State.lastUtcTicks = now;
            if (now <= from)
            {
                return false;
            }
            float hours = (float)((now - from) / (double)TimeSpan.TicksPerHour);
            float before = State.threat;
            State.threat = Mathf.Min(100f, State.threat + hours * ThreatPerHour);
            return Mathf.FloorToInt(before) != Mathf.FloorToInt(State.threat);
        }

        /// <summary>Сколько угроза прибавляет в реальный час сейчас.</summary>
        public float ThreatPerHour
        {
            get
            {
                if (settings == null)
                {
                    return 0f;
                }
                float rate = settings.threatPerHour;
                float wealth = Wealth;
                if (wealth > settings.wealthThreshold)
                {
                    rate += settings.wealthThreatPerHour * Mathf.Clamp01(wealth / settings.wealthThreshold - 1f);
                }
                if (Session.Camp.broadcastOn)
                {
                    rate += settings.broadcastThreatPerHour;
                }
                return rate;
            }
        }

        /// <summary>Богатство склада в «единицах» (патроны легче).</summary>
        public float Wealth
        {
            get
            {
                float wealth = 0f;
                foreach (ItemStack stack in Session.Stash)
                {
                    if (stack != null && stack.item != null)
                    {
                        wealth += stack.count * settings.WealthWeight(stack.item);
                    }
                }
                return wealth;
            }
        }

        public bool RichStash => settings != null && Wealth > settings.wealthThreshold;

        // ---------- Гонец ----------

        private bool ProcessEnvoySchedule(long now)
        {
            if (State.envoyUntilUtcTicks > 0 || State.raidUtcTicks > 0 || now < State.pauseUntilUtcTicks ||
                State.threat < settings.envoyThreshold)
            {
                return false;
            }
            if (State.nextEnvoyUtcTicks == 0)
            {
                State.nextEnvoyUtcTicks = now + Hours(settings.firstEnvoyHours);
                Session.Save();
                return true;
            }
            if (now < State.nextEnvoyUtcTicks || dayCycle != null && dayCycle.IsNight)
            {
                return false; // гонцы приходят днём
            }
            if (!Arrive(now))
            {
                State.nextEnvoyUtcTicks = now + Hours(1f); // брать нечего — заглянут позже
                Session.Save();
            }
            return true;
        }

        /// <summary>Гонец у ворот: посчитать дань. false — на складе нечего брать.</summary>
        private bool Arrive(long now)
        {
            List<ItemCount> tribute = ComputeTribute();
            if (tribute.Count == 0)
            {
                return false;
            }
            State.tribute.Clear();
            State.tribute.AddRange(tribute);
            State.haggled = false;
            State.envoyUntilUtcTicks = now + Hours(settings.answerHours);
            Session.Save();
            UpdateEnvoy();
            EnvoyArrived?.Invoke();
            return true;
        }

        /// <summary>Доля ценного со склада (растёт с угрозой), самые ценные стопки.</summary>
        public List<ItemCount> ComputeTribute()
        {
            float t = Mathf.InverseLerp(settings.envoyThreshold, 100f, State.threat);
            float share = Mathf.Lerp(settings.tributeMin, settings.tributeMax, t);
            var stacks = new List<(ItemData item, int count)>();
            foreach (ItemStack stack in Session.Stash)
            {
                if (stack != null && stack.item != null && stack.count > 0 && settings.IsValuable(stack.item))
                {
                    int index = stacks.FindIndex(s => s.item == stack.item);
                    if (index >= 0)
                    {
                        stacks[index] = (stack.item, stacks[index].count + stack.count);
                    }
                    else
                    {
                        stacks.Add((stack.item, stack.count));
                    }
                }
            }
            stacks.Sort((a, b) => (b.count * settings.WealthWeight(b.item)).CompareTo(a.count * settings.WealthWeight(a.item)));
            var tribute = new List<ItemCount>();
            foreach ((ItemData item, int count) in stacks)
            {
                if (tribute.Count >= settings.tributeMaxKinds)
                {
                    break;
                }
                int take = Mathf.Min(count, Mathf.RoundToInt(count * share));
                if (take > 0)
                {
                    tribute.Add(new ItemCount { id = item.id, count = take });
                }
            }
            if (tribute.Count == 0 && stacks.Count > 0)
            {
                tribute.Add(new ItemCount { id = stacks[0].item.id, count = 1 }); // хоть что-то
            }
            return tribute;
        }

        /// <summary>Дань: предмет и сколько.</summary>
        public List<ItemStack> Tribute
        {
            get
            {
                var list = new List<ItemStack>();
                foreach (ItemCount entry in State.tribute)
                {
                    ItemData item = Session.Items != null ? Session.Items.GetById(entry.id) : null;
                    if (item != null && entry.count > 0)
                    {
                        list.Add(new ItemStack(item, entry.count));
                    }
                }
                return list;
            }
        }

        public bool CanPay => EnvoyHere && Session.HasInStash(Tribute);

        /// <summary>Отдать дань: ресурсы уходят, угроза падает, гонец уходит.</summary>
        public bool Pay()
        {
            if (!CanPay || !Session.TryPayFromStash(Tribute))
            {
                return false;
            }
            State.threat = Mathf.Max(0f, State.threat - settings.payThreatDrop);
            Session.AddStat(GameSession.StatRaiderTributes);
            EndEnvoy(Answer.Paid, RaidReason.None, false);
            return true;
        }

        /// <summary>Лучшая смекалка в лагере (кто не на вылазке) и у кого.</summary>
        public SurvivorState BestHaggler
        {
            get
            {
                SurvivorState best = null;
                foreach (SurvivorState survivor in Session.Camp.survivors)
                {
                    if (survivor != null && !survivor.IsAway &&
                        (best == null || survivor.GetStat(SurvivorStat.Wits) > best.GetStat(SurvivorStat.Wits)))
                    {
                        best = survivor;
                    }
                }
                return best;
            }
        }

        /// <summary>Шанс торга 0..1 (без выживших — только базовый, за всех говорит герой).</summary>
        public float HaggleChance
        {
            get
            {
                SurvivorState best = BestHaggler;
                int wits = best != null ? best.GetStat(SurvivorStat.Wits) : 0;
                return Mathf.Min(settings.haggleMaxChance, settings.haggleBaseChance + wits * settings.haggleChancePerWits);
            }
        }

        public bool CanHaggle => EnvoyHere && !State.haggled;

        /// <summary>
        /// Поторговаться: успех — дань вдвое меньше (гонец ждёт ответа дальше), провал — гонец уходит злым,
        /// налёт почти сразу. roll — для тестов (0..1; меньше шанса — успех).
        /// </summary>
        public bool Haggle(float roll = -1f)
        {
            if (!CanHaggle)
            {
                return false;
            }
            State.haggled = true;
            if ((roll >= 0f ? roll : UnityEngine.Random.value) < HaggleChance)
            {
                foreach (ItemCount entry in State.tribute)
                {
                    entry.count = Mathf.Max(1, Mathf.CeilToInt(entry.count * 0.5f));
                }
                Session.Save();
                Answered?.Invoke(Answer.HaggleWon);
                Changed?.Invoke();
                return true;
            }
            EndEnvoy(Answer.HaggleLost, RaidReason.HaggleFailed, true);
            return false;
        }

        /// <summary>Отказать — налёт на следующий день.</summary>
        public void Refuse()
        {
            if (EnvoyHere)
            {
                EndEnvoy(Answer.Refused, RaidReason.Refused, false);
            }
        }

        /// <summary>Застрелить гонца — то же, что отказ: налёт на следующий день.</summary>
        public void ShootEnvoy()
        {
            if (EnvoyHere)
            {
                Session.AddStat(GameSession.StatRaiderEnvoysShot);
                EndEnvoy(Answer.Shot, RaidReason.EnvoyShot, false);
            }
        }

        private void EndEnvoy(Answer answer, RaidReason raid, bool soon)
        {
            long now = DateTime.UtcNow.Ticks;
            State.envoyUntilUtcTicks = 0;
            State.tribute.Clear();
            State.haggled = false;
            if (raid != RaidReason.None)
            {
                State.raidUtcTicks = RaidTime(now, soon);
                State.raidReason = (int)raid;
                State.nextEnvoyUtcTicks = 0; // следующий — после налёта
            }
            else
            {
                State.nextEnvoyUtcTicks = now + Hours(UnityEngine.Random.Range(settings.envoyMinHours, settings.envoyMaxHours));
            }
            Session.Save();
            UpdateEnvoy();
            Answered?.Invoke(answer);
            Changed?.Invoke();
        }

        /// <summary>Когда налёт: провал торга — через angryRaidGameHours; иначе — в raidHour следующего дня базы.</summary>
        private long RaidTime(long now, bool soon)
        {
            float secondsPerHour = dayCycle != null ? dayCycle.SecondsPerHour : 60f;
            long gameHour = (long)(secondsPerHour * TimeSpan.TicksPerSecond);
            if (soon || dayCycle == null)
            {
                return now + (long)((soon ? settings.angryRaidGameHours : settings.minRaidDelayGameHours) * gameHour);
            }
            long offset = dayCycle.DebugOffsetTicks;
            long after = now + offset + (long)(settings.minRaidDelayGameHours * gameHour);
            return dayCycle.NextHourTicks(settings.raidHour, after) - offset;
        }

        private void UpdateEnvoy()
        {
            if (envoy != null && Session != null)
            {
                envoy.SetActive(EnvoyHere);
            }
        }

        private bool IsQuestClaimed(string questId)
        {
            if (string.IsNullOrEmpty(questId))
            {
                return true;
            }
            QuestState state = Session.Camp.quests.Find(q => q.id == questId);
            return state != null && state.status == QuestState.Claimed;
        }

        // ---------- Время и отладка ----------

        private static long Hours(float hours) => (long)(hours * TimeSpan.TicksPerHour);

        private static float Seconds(long untilTicks) =>
            Mathf.Max(0f, (float)((untilTicks - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond));

        /// <summary>Отладка: прибавить угрозы.</summary>
        public void DebugAddThreat(float amount)
        {
            if (IsActive)
            {
                State.threat = Mathf.Clamp(State.threat + amount, 0f, 100f);
                Session.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>Отладка: гонец сейчас (даже ночью и при низкой угрозе).</summary>
        public void DebugEnvoyNow()
        {
            if (IsActive && !EnvoyHere)
            {
                State.raidUtcTicks = 0;
                State.raidReason = 0;
                Arrive(DateTime.UtcNow.Ticks);
                Changed?.Invoke();
            }
        }

        /// <summary>Отладка и тесты: сдвинуть всё расписание на реальные часы вперёд.</summary>
        public void DebugSkipHours(float hours)
        {
            long shift = Hours(hours);
            if (State.lastUtcTicks > 0)
            {
                State.lastUtcTicks -= shift;
            }
            if (State.pauseUntilUtcTicks > 0)
            {
                State.pauseUntilUtcTicks -= shift;
            }
            if (State.nextEnvoyUtcTicks > 0)
            {
                State.nextEnvoyUtcTicks -= shift;
            }
            if (State.envoyUntilUtcTicks > 0)
            {
                State.envoyUntilUtcTicks -= shift;
            }
            if (State.raidUtcTicks > 0)
            {
                State.raidUtcTicks -= shift;
            }
            Process();
        }

#if UNITY_EDITOR
        public void SetupInEditor(RaiderSettings raiderSettings, DayCycle cycle, GameObject envoyFigure)
        {
            settings = raiderSettings;
            dayCycle = cycle;
            envoy = envoyFigure;
        }

        public void SetDayCycleInEditor(DayCycle cycle) => dayCycle = cycle;
#endif
    }
}
