using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Рейдеры на базе (этап 9.1, на объекте Camp). После задания «Своя еда» банда замечает лагерь: угроза 0–100
    /// растёт в реальном времени (и пока игра закрыта) — быстрее, если склад богатый и идёт радиовещание. Угроза
    /// не ниже порога — днём к воротам приходит гонец и требует дань (долю ценного со склада). Ответы: отдать (угроза
    /// падает), поторговаться (смекалка; успех — дань вдвое меньше, провал — налёт почти сразу), отказать или
    /// застрелить гонца (налёт на следующий день). Не ответили за answerHours — отказ.
    /// Налёт (9.2) — днём, на цифрах: сила банды (растёт с угрозой) против огня лагеря — охрана, все остальные
    /// «к оружию» вполсилы, турели. Частокол держит людей хуже. Отбились — трофеи, угроза падает, но охранника могут
    /// ранить; прорыв — уносят ценное (оно лежит в лагере рейдеров), раненые. Пока игра закрыта — при входе.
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
            /// <summary>Гонец с чёрным рынком ушёл (отпустили или не дождался) — без налёта.</summary>
            MarketLeft,
        }

        [SerializeField] private RaiderSettings settings;
        [SerializeField] private CampController camp;
        [SerializeField] private DayCycle dayCycle;
        [Tooltip("Гонец у ворот — виден, пока ждёт ответа")]
        [SerializeField] private GameObject envoy;

        private float nextCheck;
        private bool starting;

        /// <summary>Гонец пришёл к воротам.</summary>
        public event Action EnvoyArrived;
        /// <summary>Разговор с гонцом кончился (и как).</summary>
        public event Action<Answer> Answered;
        /// <summary>Налёт посчитан (отчёт — Report).</summary>
        public event Action<RaiderRaidReport> RaidResolved;
        /// <summary>Что-то изменилось (для окон).</summary>
        public event Action Changed;
        /// <summary>Разведка нашла лагерь банды (имя разведчика).</summary>
        public event Action<string> CampFound;

        private ExpeditionController expeditions;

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
        public bool HasReport => IsActive && State.hasReport;
        public RaiderRaidReport Report => State.report;
        public int Raids => State.raids;
        public int RaidsRepelled => State.raidsRepelled;

        public Mood CurrentMood => Threat >= settings.angryThreshold ? Mood.Angry
            : Threat >= settings.watchThreshold ? Mood.Watching : Mood.Calm;

        private void Awake()
        {
            if (dayCycle == null)
            {
                dayCycle = FindAnyObjectByType<DayCycle>();
            }
            if (camp == null)
            {
                camp = GetComponent<CampController>();
            }
            expeditions = GetComponent<ExpeditionController>();
        }

        private void OnEnable()
        {
            if (expeditions != null)
            {
                expeditions.Returned += OnExpeditionReturned;
            }
        }

        private void OnDisable()
        {
            if (expeditions != null)
            {
                expeditions.Returned -= OnExpeditionReturned;
            }
        }

        // ---------- Разведка лагеря (9.5) ----------

        public bool CampIsFound => Session != null && Session.IsRaiderCampFound;

        /// <summary>Шанс, что выживший выследит лагерь на вылазке.</summary>
        public float ScoutChance(SurvivorState survivor)
        {
            if (!IsActive || CampIsFound || survivor == null)
            {
                return 0f;
            }
            int stats = camp != null
                ? camp.StatWithGear(survivor, SurvivorStat.Aim) + camp.StatWithGear(survivor, SurvivorStat.Wits)
                : survivor.GetStat(SurvivorStat.Aim) + survivor.GetStat(SurvivorStat.Wits);
            return Mathf.Min(settings.scoutMaxChance,
                settings.scoutBaseChance + stats * settings.scoutChancePerStat + State.raids * settings.scoutChancePerRaid);
        }

        private void OnExpeditionReturned(ExpeditionReport report) => TryScout(report.Survivor, UnityEngine.Random.value);

        /// <summary>Бросок разведки (roll 0–1): меньше шанса — лагерь найден.</summary>
        public bool TryScout(SurvivorState survivor, float roll)
        {
            float chance = ScoutChance(survivor);
            if (chance <= 0f || roll >= chance)
            {
                return false;
            }
            FindCamp(survivor.DisplayName);
            return true;
        }

        private void FindCamp(string scout)
        {
            Session.MarkRaiderCampFound();
            Debug.Log($"[Camp] Выследили лагерь рейдеров ({scout})");
            CampFound?.Invoke(scout);
            Changed?.Invoke();
        }

        /// <summary>Отладка: лагерь найден сразу.</summary>
        public void DebugFindCamp()
        {
            if (IsActive && !CampIsFound)
            {
                FindCamp("—");
            }
        }

        private void Start()
        {
            starting = true;
            Process(); // что было, пока игра закрыта
            starting = false;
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
                State.activeSinceUtcTicks = now;
                Session.Save();
                Changed?.Invoke();
            }

            bool changed = ApplyRaidNews(now);
            changed |= Grow(now);

            // Гонец ждёт ответа — не дождался (торговец с чёрного рынка просто уходит)
            if (State.envoyUntilUtcTicks > 0 && now >= State.envoyUntilUtcTicks)
            {
                if (State.market)
                {
                    EndEnvoy(Answer.MarketLeft, RaidReason.None, false);
                }
                else
                {
                    EndEnvoy(Answer.Ignored, RaidReason.Ignored, false);
                }
                changed = true;
            }
            // Налёт
            if (State.raidUtcTicks > 0 && now >= State.raidUtcTicks)
            {
                var reason = (RaidReason)State.raidReason;
                State.raidUtcTicks = 0;
                State.raidReason = 0;
                State.nextEnvoyUtcTicks = now + Hours(UnityEngine.Random.Range(settings.envoyMinHours, settings.envoyMaxHours));
                Resolve(reason, starting);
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
            // Мягкий старт: первые earlyHours банда присматривается — растёт медленнее
            float early = 0f;
            if (State.activeSinceUtcTicks > 0)
            {
                long earlyEnd = State.activeSinceUtcTicks + Hours(settings.earlyHours);
                early = Mathf.Max(0f, (float)((Math.Min(now, earlyEnd) - from) / (double)TimeSpan.TicksPerHour));
            }
            float before = State.threat;
            float grow = hours * ThreatPerHour - early * (settings.threatPerHour - settings.earlyThreatPerHour);
            State.threat = Mathf.Min(100f, State.threat + Mathf.Max(0f, grow));
            if (!RaidsAllowed)
            {
                // Лагерь ещё слабый (Дом 1, без турелей): гонцов и налётов нет — угроза ниже порога гонца
                State.threat = Mathf.Min(State.threat, Mathf.Max(0f, settings.envoyThreshold - 1f));
            }
            return Mathf.FloorToInt(before) != Mathf.FloorToInt(State.threat);
        }

        /// <summary>Банда уже приходит с гонцами и налётами: Дом raidsMinHomeLevel или есть турель.</summary>
        public bool RaidsAllowed => settings == null || camp == null ||
                                    camp.HomeLevel >= settings.raidsMinHomeLevel || camp.HasTurret;

        /// <summary>Идут первые earlyCapDays суток с тех пор, как банда заметила лагерь (сила с потолком).</summary>
        public bool EarlyCap => State.activeSinceUtcTicks > 0 && settings != null &&
                                DateTime.UtcNow.Ticks < State.activeSinceUtcTicks + Hours(settings.earlyCapDays * 24f);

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
                State.threat < settings.envoyThreshold || !RaidsAllowed)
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

        /// <summary>
        /// Гонец у ворот: посчитать дань. false — на складе нечего брать.
        /// Платили дань marketMinPaid раз подряд — с шансом marketChance он приходит с чёрным рынком (market: 1 — всегда, 0 — никогда).
        /// </summary>
        private bool Arrive(long now, float marketRoll = -1f)
        {
            float roll = marketRoll >= 0f ? marketRoll : UnityEngine.Random.value;
            if (State.paidStreak >= settings.marketMinPaid && settings.marketLots.Count > 0 && roll < settings.marketChance)
            {
                ArriveWithMarket(now);
                return true;
            }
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

        public bool CanPay => EnvoyHere && !State.market && Session.HasInStash(Tribute);

        /// <summary>Отдать дань: ресурсы уходят, угроза падает, гонец уходит.</summary>
        public bool Pay()
        {
            if (!CanPay || !Session.TryPayFromStash(Tribute))
            {
                return false;
            }
            State.threat = Mathf.Max(0f, State.threat - settings.payThreatDrop);
            State.paidStreak++;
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

        public bool CanHaggle => EnvoyHere && !State.market && !State.haggled;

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

        /// <summary>Отказать — налёт на следующий день. Гонца с чёрным рынком — просто отпустить.</summary>
        public void Refuse()
        {
            if (IsMarket)
            {
                EndEnvoy(Answer.MarketLeft, RaidReason.None, false);
            }
            else if (EnvoyHere)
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
            State.market = false;
            State.marketLots.Clear();
            if (answer != Answer.Paid)
            {
                State.paidStreak = 0; // отказ, выстрел, молчание, провал торга, чёрный рынок — копить заново
            }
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

        // ---------- Чёрный рынок (9.6) ----------

        /// <summary>У ворот гонец с товаром, а не за данью.</summary>
        public bool IsMarket => EnvoyHere && State.market;
        public int PaidStreak => State.paidStreak;
        public int MarketLotCount => IsMarket ? State.marketLots.Count : 0;

        private void ArriveWithMarket(long now)
        {
            State.tribute.Clear();
            State.haggled = false;
            State.market = true;
            State.marketLots.Clear();
            var pool = new List<TraderBarter>(settings.marketLots.FindAll(
                l => l != null && l.get != null && l.get.item != null && Session.CanBeFound(l.get.item)));
            for (int i = 0; i < settings.marketOffers && pool.Count > 0; i++)
            {
                int pick = UnityEngine.Random.Range(0, pool.Count);
                State.marketLots.Add(new ItemCount { id = pool[pick].id, count = pool[pick].stock });
                pool.RemoveAt(pick);
            }
            State.envoyUntilUtcTicks = now + Hours(settings.answerHours);
            Session.Save();
            UpdateEnvoy();
            EnvoyArrived?.Invoke();
        }

        /// <summary>Лот гонца по номеру (null — нет такого).</summary>
        public TraderBarter MarketLot(int index) =>
            index >= 0 && index < MarketLotCount ? settings.GetMarketLot(State.marketLots[index].id) : null;

        /// <summary>Сколько этого лота у гонца осталось.</summary>
        public int MarketLotLeft(int index) => index >= 0 && index < MarketLotCount ? State.marketLots[index].count : 0;

        public TradeCheck CanBuyMarket(int index)
        {
            TraderBarter lot = MarketLot(index);
            if (lot == null)
            {
                return TradeCheck.NotHere;
            }
            if (MarketLotLeft(index) <= 0)
            {
                return TradeCheck.SoldOut;
            }
            if (!Session.HasInStash(lot.give))
            {
                return TradeCheck.NotEnough;
            }
            return Session.Fits(new[] { lot.get }, lot.give) ? TradeCheck.Ok : TradeCheck.StashFull;
        }

        /// <summary>Купить лот: ресурсы уходят, товар — на склад, угроза чуть падает. Гонец ждёт дальше.</summary>
        public bool BuyMarket(int index)
        {
            if (CanBuyMarket(index) != TradeCheck.Ok)
            {
                return false;
            }
            TraderBarter lot = MarketLot(index);
            if (!Session.TryPayFromStash(lot.give))
            {
                return false;
            }
            Session.AddToStash(lot.get.item, lot.get.count);
            State.marketLots[index].count--;
            State.threat = Mathf.Max(0f, State.threat - settings.marketDealThreatDrop);
            Session.AddStat(GameSession.StatRaiderMarketDeals);
            Session.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Отладка: гонец с чёрным рынком сейчас.</summary>
        public void DebugMarketNow()
        {
            if (IsActive && !EnvoyHere && settings.marketLots.Count > 0)
            {
                State.raidUtcTicks = 0;
                State.raidReason = 0;
                ArriveWithMarket(DateTime.UtcNow.Ticks);
                Changed?.Invoke();
            }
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

        // ---------- Налёт (9.2) ----------

        private float GameHourSeconds => dayCycle != null ? dayCycle.SecondsPerHour : 60f;

        /// <summary>Идёт бой на базе (вид): последние battleGameHours часов базы перед расчётом.</summary>
        public bool IsBattle => RaidPending && SecondsToRaid <= settings.battleGameHours * GameHourSeconds;

        public IReadOnlyList<string> BattleKeys => settings != null ? settings.battleKeys : new List<string>();

        /// <summary>Ожидаемая сила банды (без разброса) — растёт с угрозой, числом выживших и прокачкой турелей.</summary>
        public int ExpectedStrength
        {
            get
            {
                if (settings == null)
                {
                    return 0;
                }
                float strength = settings.raidBaseStrength + Threat * settings.raidStrengthPerThreat +
                                 settings.raidStrengthPerSurvivor * Session.Camp.survivors.Count +
                                 settings.raidStrengthPerTurretUpgrade * (camp != null ? camp.DefenseUpgrades(turrets: true) : 0);
                if (EarlyCap)
                {
                    // Первые дни — не больше, чем лагерь способен отбить с трудом
                    strength = Mathf.Min(strength, settings.earlyCapBase + settings.earlyCapFireFactor * RaidFirePower);
                }
                return Mathf.RoundToInt(strength);
            }
        }

        /// <summary>Огонь лагеря днём: охрана + все остальные «к оружию» (вполсилы) + турели (огнемёт слабее, миниган сильнее).</summary>
        public int RaidFirePower => camp == null ? 0 : camp.GuardsPower + NonGuardsPower + camp.TurretsRaidPower;

        /// <summary>Кто не в охране, не ранен и не на вылазке — стреляет с долей силы охранника.</summary>
        public int NonGuardsPower
        {
            get
            {
                if (camp == null)
                {
                    return 0;
                }
                float power = 0f;
                foreach (SurvivorState survivor in Session.Camp.survivors)
                {
                    if (survivor != null && !survivor.IsGuard && !survivor.IsAway && !survivor.IsInjuredNow)
                    {
                        power += camp.GuardPower(survivor) * settings.nonGuardFireFactor;
                    }
                }
                return Mathf.RoundToInt(power);
            }
        }

        /// <summary>Посчитать налёт (по расписанию, при входе — офлайн, или отладка).</summary>
        public RaiderRaidReport Resolve(RaidReason reason, bool offline)
        {
            NightAttackSettings night = camp.AttackSettings;
            var report = new RaiderRaidReport { utcTicks = DateTime.UtcNow.Ticks, reason = (int)reason, offline = offline };
            float roll = UnityEngine.Random.Range(1f - settings.raidStrengthSpread, 1f + settings.raidStrengthSpread);
            report.strength = Mathf.Max(1, Mathf.RoundToInt(ExpectedStrength * roll));
            report.fire = RaidFirePower;
            report.ammoSpent = camp.SpendDefenseAmmo();

            // Урон по обороне: царапины + непогашенное; забор принимает его хуже (wallEffectiveness)
            int overflow = Mathf.Max(0, report.strength - report.fire);
            float overflowDamage = overflow * night.damagePerStrength;
            float scratch = report.strength * night.damagePerStrength * night.scratchFactor;
            float effectiveness = Mathf.Max(0.1f, settings.wallEffectiveness);
            float raw = scratch + overflowDamage / effectiveness;
            List<BuildingLot> defense = camp.DefenseLots();
            int brokenBefore = defense.FindAll(camp.IsBroken).Count;
            int fenceBefore = camp.BrokenSections;
            float leftRaw = DistributeDamage(defense, camp.DamageFence(raw)); // сначала забор, потом турели
            report.damage = Mathf.RoundToInt(raw - leftRaw);
            report.broken = defense.FindAll(camp.IsBroken).Count - brokenBefore;
            report.fenceBroken = camp.BrokenSections - fenceBefore;
            float left = Mathf.Min(overflowDamage, leftRaw * effectiveness);
            report.breach = overflow > 0 && left > 0.5f;

            List<SurvivorState> inCamp = Session.Camp.survivors.FindAll(x => x != null && !x.IsAway);
            long injuredUntil = DateTime.UtcNow.Ticks + camp.InjuryTicks(night.injuryHours);
            if (report.breach)
            {
                Steal(Mathf.Clamp01(left / Mathf.Max(1f, overflowDamage)) * settings.maxStolen, report);
                foreach (SurvivorState survivor in inCamp)
                {
                    Injure(survivor, survivor.IsGuard ? night.guardInjuryChance : night.campInjuryChance, injuredUntil, report);
                    survivor.mood = Mathf.Clamp(survivor.mood - night.breachMood, 0f, 100f);
                }
            }
            else
            {
                foreach (SurvivorState survivor in inCamp)
                {
                    if (survivor.IsGuard)
                    {
                        Injure(survivor, settings.guardInjuryOnWin, injuredUntil, report);
                    }
                    survivor.mood = Mathf.Clamp(survivor.mood + night.victoryMood, 0f, 100f);
                }
                State.threat = Mathf.Max(0f, State.threat - settings.repelThreatDrop);
                GiveTrophies(report);
                State.raidsRepelled++;
                Session.AddStat(GameSession.StatRaiderRaidsRepelled, 1, false);
            }
            State.raids++;
            Session.AddStat(GameSession.StatRaiderRaids, 1, false);
            State.report = report;
            State.hasReport = true;
            Session.Save();
            Debug.Log($"[Camp] Налёт рейдеров: сила {report.strength}, огонь {report.fire}, урон {report.damage}, " +
                      $"разрушено {report.broken}, прорыв {report.breach}, офлайн {offline}");
            RaidResolved?.Invoke(report);
            Changed?.Invoke();
            return report;
        }

        private static void Injure(SurvivorState survivor, float chance, long until, RaiderRaidReport report)
        {
            if (!survivor.IsInjuredNow && UnityEngine.Random.value < chance)
            {
                survivor.injuredUntilUtcTicks = until;
                report.injured.Add(survivor.name);
            }
        }

        /// <summary>Урон кусками по случайным неразрушенным постройкам обороны. Возвращает, сколько не принято.</summary>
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
                damage -= camp.DamageLot(standing[UnityEngine.Random.Range(0, standing.Count)], Mathf.Min(chunk, damage));
            }
            return Mathf.Max(0f, damage);
        }

        /// <summary>Прорыв: уносят долю ценного и оружия со склада — к себе в лагерь (RaiderStolen).</summary>
        private void Steal(float fraction, RaiderRaidReport report)
        {
            if (fraction <= 0f)
            {
                return;
            }
            foreach (ItemStack stack in new List<ItemStack>(Session.Stash))
            {
                if (stack == null || stack.item == null ||
                    !settings.IsValuable(stack.item) && stack.item.category != ItemCategory.Weapon)
                {
                    continue;
                }
                // Дробная часть — шансом: одиночное оружие тоже могут унести
                float exact = stack.count * fraction;
                int take = Mathf.FloorToInt(exact) + (UnityEngine.Random.value < exact - Mathf.Floor(exact) ? 1 : 0);
                if (take <= 0)
                {
                    continue;
                }
                take = Session.RemoveFromStash(stack.item, take);
                if (take > 0)
                {
                    Session.AddRaiderStolen(stack.item, take);
                    ItemCount entry = report.stolen.Find(s => s.id == stack.item.id);
                    if (entry != null)
                    {
                        entry.count += take;
                    }
                    else
                    {
                        report.stolen.Add(new ItemCount { id = stack.item.id, count = take });
                    }
                }
            }
        }

        /// <summary>Отбились: трофеи с убитых (сколько влезет на склад).</summary>
        private void GiveTrophies(RaiderRaidReport report)
        {
            var pool = settings.trophies.FindAll(t => t != null && t.item != null && t.count > 0);
            for (int i = 0; i < settings.trophyRolls && pool.Count > 0; i++)
            {
                ItemStack pick = pool[UnityEngine.Random.Range(0, pool.Count)];
                int added = Session.AddToStash(pick.item, pick.count);
                if (added > 0)
                {
                    report.trophies.Add(new ItemCount { id = pick.item.id, count = added });
                }
            }
        }

        /// <summary>Отчёт прочитан.</summary>
        public void DismissReport()
        {
            State.hasReport = false;
            Session.Save();
            Changed?.Invoke();
        }

        public string ReportTitle(RaiderRaidReport report) =>
            Loc.Get(report.breach ? "ui.raiders.report_breach" : "ui.raiders.report_held");

        public string ReportText(RaiderRaidReport report)
        {
            var lines = new List<string>();
            if (report.offline)
            {
                lines.Add(Loc.Get("ui.raiders.report_offline"));
            }
            lines.Add(Loc.Format("ui.raiders.report_battle", report.strength, report.fire));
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
                lines.Add(report.stolen.Count > 0
                    ? Loc.Format("ui.raiders.report_stolen", ItemList(report.stolen))
                    : Loc.Get("ui.raiders.report_stolen_none"));
            }
            else
            {
                if (report.trophies.Count > 0)
                {
                    lines.Add(Loc.Format("ui.raiders.report_trophies", ItemList(report.trophies)));
                }
                lines.Add(Loc.Get("ui.raiders.report_threat_down"));
            }
            if (report.injured.Count > 0)
            {
                lines.Add(Loc.Format("ui.attack.report_injured", string.Join(", ", report.injured.ConvertAll(SurvivorNames.Show))));
            }
            lines.Add(Loc.Get(report.breach ? "ui.attack.report_mood_down" : "ui.attack.report_mood_up"));
            return string.Join("\n", lines);
        }

        private string ItemList(List<ItemCount> items)
        {
            var parts = new List<string>();
            foreach (ItemCount entry in items)
            {
                ItemData data = Session.Items != null ? Session.Items.GetById(entry.id) : null;
                parts.Add((data != null ? Loc.Get(data.nameKey) : entry.id) + " " + entry.count);
            }
            return string.Join(", ", parts);
        }

        /// <summary>Отладка: налёт сейчас (как после отказа) — бой на базе, расчёт через battleGameHours.</summary>
        public void DebugRaidNow()
        {
            if (!IsActive)
            {
                return;
            }
            State.envoyUntilUtcTicks = 0;
            State.tribute.Clear();
            State.market = false;
            State.marketLots.Clear();
            UpdateEnvoy();
            State.raidReason = (int)RaidReason.Refused;
            State.raidUtcTicks = DateTime.UtcNow.Ticks + (long)(Mathf.Max(1f, settings.battleGameHours * GameHourSeconds - 0.2f) * TimeSpan.TicksPerSecond);
            Session.Save();
            Changed?.Invoke();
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
            camp = GetComponent<CampController>();
            settings = raiderSettings;
            dayCycle = cycle;
            envoy = envoyFigure;
        }

        public void SetDayCycleInEditor(DayCycle cycle) => dayCycle = cycle;
#endif
    }
}
