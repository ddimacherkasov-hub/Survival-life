using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Старые союзники («Наследие выживших»): по рации после Конферансье никто не верит, нужен живой гонец с подарком. Вернулся —
    /// связь есть, и союзник раз в supplyHours присылает припасы на склад. Кого послать, выбирает игрок. Время — реальное (UTC).
    /// Ставит себя на объект лагеря само, в сцене его нет.
    /// </summary>
    [DefaultExecutionOrder(27)]
    public class LegacyController : MonoBehaviour
    {
        private CampController camp;
        private ExpeditionController expeditions;
        private CampJournal journal;
        private float nextCheck;

        /// <summary>Гонец вернулся, связь есть: текст для плашки.</summary>
        public event Action<string> Contacted;
        public event Action Changed;

        private GameSession Session => GameSession.Instance;
        private LegacyState State => Session.Camp.legacy;
        public LegacySettings Settings => camp != null ? camp.Legacy : null;
        public IReadOnlyList<AllyData> Allies => Settings != null ? Settings.allies : new List<AllyData>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CampController found = FindAnyObjectByType<CampController>();
            if (found != null && found.GetComponent<LegacyController>() == null)
            {
                found.gameObject.AddComponent<LegacyController>();
            }
        }

        private void Awake()
        {
            camp = GetComponent<CampController>();
            expeditions = GetComponent<ExpeditionController>();
            journal = GetComponent<CampJournal>();
        }

        private void Start() => Process(); // пока игра была закрыта

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                Process();
            }
        }

        public AllyData Ally(string id)
        {
            foreach (AllyData ally in Allies)
            {
                if (ally.id == id)
                {
                    return ally;
                }
            }
            return null;
        }

        public string AllyName(string id) => Loc.Get("ally." + id + ".name");

        private AllyState StateOf(AllyData ally) => State.allies.Find(a => a != null && a.id == ally.id);

        public bool IsInTouch(AllyData ally) => StateOf(ally) != null;

        public SurvivorState Messenger(AllyData ally) => Session.Camp.survivors.Find(s => s != null && s.AllyId == ally.id);

        // ---------- Гонец ----------

        /// <summary>Почему нельзя послать гонца (ключ Loc) или null.</summary>
        public string CheckSend(AllyData ally)
        {
            if (ally == null || IsInTouch(ally) || Messenger(ally) != null)
            {
                return "ui.hq.ally_busy";
            }
            if (camp.OutpostSlots <= 0)
            {
                return "ui.outposts.no_hq";
            }
            if (!Session.HasForCamp(ally.gift))
            {
                return "ui.outposts.no_resources";
            }
            return BestMessenger(ally) == null ? "ui.expeditions.nobody" : null;
        }

        /// <summary>Кого посоветовать: у кого меньше шанс раны.</summary>
        public SurvivorState BestMessenger(AllyData ally) => SurvivorPick.Best(Session.Camp.survivors, s => -InjuryChance(s, ally), true);

        public float InjuryChance(SurvivorState survivor, AllyData ally)
        {
            ExpeditionSettings trips = expeditions != null ? expeditions.Settings : null;
            int stats = camp.StatWithGear(survivor, SurvivorStat.Aim) + camp.StatWithGear(survivor, SurvivorStat.Strength);
            return trips != null ? Mathf.Max(trips.minInjuryChance, ally.injuryChance - trips.injuryPerStat * stats) : ally.injuryChance;
        }

        public bool TrySend(AllyData ally, SurvivorState survivor)
        {
            if (CheckSend(ally) != null || !SurvivorPick.CanLeave(survivor) || !Session.Camp.survivors.Contains(survivor) ||
                !Session.TryPayForCamp(ally.gift))
            {
                return false;
            }
            camp.ClearJob(survivor);
            survivor.job = SurvivorState.AllyJobPrefix + ally.id;
            survivor.expeditionStartUtcTicks = DateTime.UtcNow.Ticks;
            Debug.Log($"[Camp] Гонец к {ally.id}: {survivor.name}, {ally.hours:0.#} ч");
            Commit();
            return true;
        }

        private static long EndOf(SurvivorState messenger, AllyData ally) => messenger.expeditionStartUtcTicks + Hours(ally.hours);

        public float SecondsToReturn(SurvivorState messenger)
        {
            AllyData ally = messenger != null ? Ally(messenger.AllyId) : null;
            return ally != null ? Seconds(EndOf(messenger, ally)) : 0f;
        }

        public float SecondsToSupply(AllyData ally) => StateOf(ally) is { } state ? Seconds(state.nextSupplyUtcTicks) : 0f;

        // ---------- Время ----------

        private void Process()
        {
            if (Session == null || Settings == null)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            bool changed = false;
            foreach (SurvivorState survivor in Session.Camp.survivors.ToArray())
            {
                if (survivor == null || !survivor.IsMessenger)
                {
                    continue;
                }
                AllyData ally = Ally(survivor.AllyId);
                if (ally == null)
                {
                    survivor.job = string.Empty; // такого союзника больше нет — просто вернулся
                    changed = true;
                }
                else if (EndOf(survivor, ally) <= now)
                {
                    Return(survivor, ally, now);
                    changed = true;
                }
            }
            foreach (AllyData ally in Allies)
            {
                changed |= Supply(ally, now);
            }
            if (changed)
            {
                Commit();
            }
        }

        private void Return(SurvivorState survivor, AllyData ally, long now)
        {
            long end = EndOf(survivor, ally);
            bool injured = UnityEngine.Random.value < InjuryChance(survivor, ally);
            survivor.job = string.Empty;
            survivor.expeditionStartUtcTicks = 0;
            if (injured)
            {
                survivor.injuredUntilUtcTicks = end + camp.InjuryTicks(expeditions.Settings.injuryHours);
                survivor.AddMood(-expeditions.Settings.injuryMood);
                if (!survivor.IsInjuredAt(now))
                {
                    survivor.injuredUntilUtcTicks = 0;
                }
            }
            if (!IsInTouch(ally))
            {
                State.allies.Add(new AllyState { id = ally.id, nextSupplyUtcTicks = end + Hours(ally.supplyHours) });
            }
            string text = Loc.Format("ui.hq.ally_contacted", survivor.DisplayName, AllyName(ally.id));
            if (injured)
            {
                text += " " + Loc.Get("ui.expeditions.injured");
            }
            Debug.Log($"[Camp] Связь с {ally.id} есть" + (injured ? ", гонец ранен" : string.Empty));
            journal?.Add(text, injured);
            Contacted?.Invoke(text);
        }

        /// <summary>Посылки союзника на склад: сколько сроков прошло, столько и пришло.</summary>
        private bool Supply(AllyData ally, long now)
        {
            AllyState state = StateOf(ally);
            if (state == null || state.nextSupplyUtcTicks > now)
            {
                return false;
            }
            int times = 0;
            while (state.nextSupplyUtcTicks <= now)
            {
                state.nextSupplyUtcTicks += Hours(ally.supplyHours);
                times++;
            }
            var parts = new List<string>();
            int lost = 0;
            foreach (ItemStack stack in ally.supply)
            {
                if (stack == null || stack.IsEmpty)
                {
                    continue;
                }
                int count = Mathf.RoundToInt(stack.count * times * (1f + camp.CourseBonus(SettlementCourse.Roads)));
                int added = Session.AddToStash(stack.item, count);
                lost += count - added;
                if (added > 0)
                {
                    parts.Add(Loc.Get(stack.item.nameKey) + " +" + added);
                }
            }
            Session.AddStat(GameSession.StatDeliveries, times, false);
            string text = Loc.Format("ui.hq.ally_sent", AllyName(ally.id), parts.Count > 0 ? string.Join(", ", parts) : Loc.Get("ui.expeditions.nothing"));
            if (lost > 0)
            {
                text += " " + Loc.Format("ui.expeditions.lost", lost);
            }
            journal?.Add(text, false);
            return true;
        }

        private void Commit()
        {
            Session.NotifySurvivorsChanged();
            Session.Save();
            Changed?.Invoke();
        }

        private static long Hours(float hours) => (long)(hours * TimeSpan.TicksPerHour);

        private static float Seconds(long utcTicks) => Mathf.Max(0f, (float)TimeSpan.FromTicks(utcTicks - DateTime.UtcNow.Ticks).TotalSeconds);

        // ---------- Отладка ----------

        public void DebugSkipHours(float hours)
        {
            foreach (SurvivorState survivor in Session.Camp.survivors)
            {
                if (survivor != null && survivor.IsMessenger)
                {
                    survivor.expeditionStartUtcTicks -= Hours(hours);
                }
            }
            foreach (AllyState ally in State.allies)
            {
                ally.nextSupplyUtcTicks -= Hours(hours);
            }
            Process();
        }
    }
}
