using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Чем кончилась вылазка (для окон и уведомлений).</summary>
    public class ExpeditionReport
    {
        public string SurvivorName;
        /// <summary>Кто ходил (для разведки лагеря рейдеров).</summary>
        public SurvivorState Survivor;
        public string LocationId;
        public bool Injured;
        public readonly List<ItemStack> Loot = new List<ItemStack>();
        /// <summary>Не поместилось на склад — пропало.</summary>
        public int Lost;
    }

    /// <summary>
    /// Вылазки (на объекте Camp): «Отправить» на локацию с побеждённым боссом — уходит свободный выживший с лучшими
    /// меткостью и выносливостью, через N часов реального времени (и пока игра закрыта) возвращается с добычей на склад;
    /// может вернуться раненым. Одновременно — до maxExpeditions.
    /// </summary>
    [DefaultExecutionOrder(25)]
    public class ExpeditionController : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private ExpeditionSettings settings;

        private float nextCheck;

        /// <summary>Вернулся с вылазки.</summary>
        public event Action<ExpeditionReport> Returned;
        /// <summary>Кто-то ушёл, вернулся, поправился.</summary>
        public event Action Changed;

        public ExpeditionSettings Settings => settings;
        private GameSession Session => GameSession.Instance;
        private List<SurvivorState> Survivors => Session.Camp.survivors;

        public int MaxExpeditions => settings != null ? settings.maxExpeditions : 0;
        /// <summary>На вылазках (без ушедших по сигналу вышки — у них своё окно).</summary>
        public List<SurvivorState> Away => Survivors.FindAll(s => s.IsTrip);

        /// <summary>Маршруты по порядку локаций.</summary>
        public IReadOnlyList<ExpeditionRoute> Routes => settings != null ? settings.routes : new List<ExpeditionRoute>();

        private void Awake()
        {
            if (camp == null)
            {
                camp = GetComponent<CampController>();
            }
        }

        private void Start()
        {
            Process(); // вернувшиеся, пока игра была закрыта
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                Process();
            }
        }

        // ---------- Отправка ----------

        public bool CanSendTo(ExpeditionRoute route) => Check(route) == null;

        /// <summary>Почему нельзя отправить (ключ Loc) или null.</summary>
        public string Check(ExpeditionRoute route)
        {
            if (route == null || route.location == null)
            {
                return "ui.expeditions.no_route";
            }
            if (!Session.IsBossDefeated(route.location.id))
            {
                return "ui.expeditions.boss_alive";
            }
            if (Away.Count >= MaxExpeditions)
            {
                return "ui.expeditions.full";
            }
            return BestCandidate() == null ? "ui.expeditions.nobody" : null;
        }

        /// <summary>Кого посоветовать: свободный с лучшей суммой двух статов, а если все заняты — лучший из тех, кто в лагере и здоров.</summary>
        public SurvivorState BestCandidate() => SurvivorPick.Best(Survivors, s => PickScore(s), true);

        private int PickScore(SurvivorState survivor) =>
            camp.StatWithGear(survivor, settings.pickStatA) + camp.StatWithGear(survivor, settings.pickStatB);

        /// <summary>Отправить того, кого выбрал игрок. Работал или был в охране — уходит со своего места.</summary>
        public bool TrySend(ExpeditionRoute route, SurvivorState survivor)
        {
            if (!CanSendTo(route) || !SurvivorPick.CanLeave(survivor) || !Survivors.Contains(survivor))
            {
                return false;
            }
            camp.ClearJob(survivor);
            survivor.job = SurvivorState.ExpeditionJobPrefix + route.location.id;
            survivor.expeditionStartUtcTicks = DateTime.UtcNow.Ticks;
            survivor.byTruck = camp.TryFuelTruck(); // грузовик деда: быстрее и больше добычи, за топливо
            Debug.Log($"[Camp] {survivor.name} ушёл(ла) на вылазку: {route.location.id} ({TripHours(survivor, route):0.#} ч)" +
                      (survivor.byTruck ? " на грузовике" : string.Empty));
            Session.AddStat(GameSession.StatExpeditionsSent, 1, false);
            Session.NotifySurvivorsChanged();
            Session.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Шанс ранения выжившего на маршруте.</summary>
        public float InjuryChance(SurvivorState survivor, ExpeditionRoute route)
        {
            int stats = camp.StatWithGear(survivor, SurvivorStat.Aim) + camp.StatWithGear(survivor, SurvivorStat.Strength);
            return Mathf.Max(settings.minInjuryChance, route.injuryChance - settings.injuryPerStat * stats);
        }

        /// <summary>Шанс ранения, если отправить сейчас: с грузовиком деда, когда на него есть топливо.</summary>
        public float RiskNow(SurvivorState survivor, ExpeditionRoute route) =>
            InjuryChance(survivor, route) * (camp.CanUseTruck ? 1f - camp.TruckLevel.tripInjuryReduction : 1f);

        /// <summary>На сколько больше лута принесёт благодаря выносливости (0.35 = +35%).</summary>
        public float LootBonus(SurvivorState survivor) => settings.lootPerEndurance * camp.StatWithGear(survivor, SurvivorStat.Endurance);

        public CampController Camp => camp;

        /// <summary>Сколько часов идёт вылазка: на грузовике — короче.</summary>
        public float TripHours(SurvivorState survivor, ExpeditionRoute route)
        {
            if (route == null)
            {
                return 0f;
            }
            BuildingLevel truck = survivor != null && survivor.byTruck ? camp.TruckLevel : null;
            return route.hours * (truck != null ? 1f - truck.tripSpeedBonus : 1f);
        }

        public float SecondsToReturn(SurvivorState survivor)
        {
            if (survivor.IsRadioTrip)
            {
                RadioEventController radio = GetComponent<RadioEventController>();
                return radio != null ? radio.SecondsToReturn : 0f;
            }
            if (survivor.IsOutpost)
            {
                return 0f; // держит точку, пока не снимут
            }
            if (survivor.IsHelper)
            {
                OutpostController outposts = GetComponent<OutpostController>();
                return outposts?.At(survivor.HelpLocationId) is { } helped ? outposts.SecondsTo(helped.nextAttackUtcTicks) : 0f;
            }
            if (survivor.IsMessenger)
            {
                LegacyController legacy = GetComponent<LegacyController>();
                return legacy != null ? legacy.SecondsToReturn(survivor) : 0f;
            }
            ExpeditionRoute route = settings != null ? settings.RouteTo(survivor.ExpeditionLocationId) : null;
            if (route == null)
            {
                return 0f;
            }
            long end = survivor.expeditionStartUtcTicks + (long)(TripHours(survivor, route) * TimeSpan.TicksPerHour);
            return Mathf.Max(0f, (float)TimeSpan.FromTicks(end - DateTime.UtcNow.Ticks).TotalSeconds);
        }

        public string LocationName(string locationId)
        {
            if (locationId != null && locationId.StartsWith("ally:"))
            {
                return Loc.Get("ally." + locationId.Substring("ally:".Length) + ".name");
            }
            if (locationId != null && locationId.StartsWith("help:"))
            {
                locationId = locationId.Substring("help:".Length);
            }
            if (locationId != null && locationId.StartsWith("outpost:"))
            {
                locationId = locationId.Substring("outpost:".Length);
            }
            if (locationId != null && locationId.StartsWith("radio:"))
            {
                RadioEventController radio = GetComponent<RadioEventController>();
                return radio != null ? radio.TripName : locationId;
            }
            LocationData location = Session.Locations != null ? Session.Locations.GetById(locationId) : null;
            return location != null ? Loc.Get(location.nameKey) : locationId;
        }

        // ---------- Возвращение ----------

        private void Process()
        {
            if (settings == null)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            bool changed = false;
            foreach (SurvivorState survivor in Survivors.ToArray())
            {
                // Поправился
                if (survivor.injuredUntilUtcTicks != 0 && !survivor.IsInjuredAt(now))
                {
                    survivor.injuredUntilUtcTicks = 0;
                    Debug.Log($"[Camp] {survivor.name} поправился(ась)");
                    changed = true;
                }
                // по сигналу вышки — возвращает RadioEventController, с аванпоста и отряд — OutpostController, гонца — LegacyController
                if (!survivor.IsTrip)
                {
                    continue;
                }
                ExpeditionRoute route = settings.RouteTo(survivor.ExpeditionLocationId);
                long end = route != null ? survivor.expeditionStartUtcTicks + (long)(TripHours(survivor, route) * TimeSpan.TicksPerHour) : now;
                if (now >= end)
                {
                    Return(survivor, route, end, now);
                    changed = true;
                }
            }
            if (changed)
            {
                Session.NotifySurvivorsChanged();
                Session.Save();
                Changed?.Invoke();
            }
        }

        private void Return(SurvivorState survivor, ExpeditionRoute route, long endTicks, long now)
        {
            var report = new ExpeditionReport { SurvivorName = survivor.DisplayName, Survivor = survivor, LocationId = survivor.ExpeditionLocationId };
            survivor.job = string.Empty;
            survivor.expeditionStartUtcTicks = 0;
            BuildingLevel truck = survivor.byTruck ? camp.TruckLevel : null;
            survivor.byTruck = false;
            if (route != null && route.loot != null)
            {
                float injury = InjuryChance(survivor, route) * (truck != null ? 1f - truck.tripInjuryReduction : 1f);
                report.Injured = UnityEngine.Random.value < injury;
                float factor = (1f + settings.lootPerEndurance * camp.StatWithGear(survivor, SurvivorStat.Endurance)) *
                               (truck != null ? 1f + truck.tripLootBonus : 1f);
                if (report.Injured)
                {
                    factor *= settings.injuredLootFactor;
                }
                foreach (ItemStack stack in route.loot.Roll())
                {
                    int count = Mathf.Max(report.Injured ? 0 : 1, Mathf.RoundToInt(stack.count * factor));
                    if (count <= 0)
                    {
                        continue;
                    }
                    int added = Session.AddToStash(stack.item, count);
                    report.Lost += count - added;
                    if (added > 0)
                    {
                        report.Loot.Add(new ItemStack(stack.item, added));
                    }
                }
            }
            if (report.Injured)
            {
                // Раненый лежит с момента возвращения (пока игра была закрыта — тоже)
                survivor.injuredUntilUtcTicks = endTicks + camp.InjuryTicks(settings.injuryHours);
                survivor.mood = Mathf.Max(0f, survivor.mood - settings.injuryMood);
                if (!survivor.IsInjuredAt(now))
                {
                    survivor.injuredUntilUtcTicks = 0;
                }
            }
            Debug.Log($"[Camp] {survivor.name} вернулся(ась) с вылазки {report.LocationId}: {report.Loot.Count} видов добычи" +
                      (report.Injured ? ", ранен(а)" : string.Empty) + (report.Lost > 0 ? $", не влезло {report.Lost}" : string.Empty));
            Returned?.Invoke(report);
        }

        /// <summary>Текст отчёта: «Имя вернулся(лась) с вылазки (Автосвалка): металл +4, детали +2».</summary>
        public string ReportText(ExpeditionReport report)
        {
            var parts = new List<string>();
            foreach (ItemStack stack in report.Loot)
            {
                parts.Add(Loc.Get(stack.item.nameKey) + " +" + stack.count);
            }
            string text = Loc.Format("ui.expeditions.returned", report.SurvivorName, LocationName(report.LocationId),
                parts.Count > 0 ? string.Join(", ", parts) : Loc.Get("ui.expeditions.nothing"));
            if (report.Injured)
            {
                text += " " + Loc.Get("ui.expeditions.injured");
            }
            if (report.Lost > 0)
            {
                text += " " + Loc.Format("ui.expeditions.lost", report.Lost);
            }
            return text;
        }

        // ---------- Отладка ----------

        public void DebugSkipHours(float hours)
        {
            long shift = (long)(hours * TimeSpan.TicksPerHour);
            foreach (SurvivorState survivor in Survivors)
            {
                if (survivor.IsAway)
                {
                    survivor.expeditionStartUtcTicks -= shift;
                }
                if (survivor.injuredUntilUtcTicks != 0)
                {
                    survivor.injuredUntilUtcTicks -= shift;
                }
            }
            Process();
        }

        /// <summary>Отладка: отметить босса локации побеждённым (пока рейд не вызывает MarkBossDefeated сам).</summary>
        public void DebugDefeatBoss(LocationData location)
        {
            if (location != null)
            {
                Session.MarkBossDefeated(location.id);
                Changed?.Invoke();
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, ExpeditionSettings expeditionSettings)
        {
            camp = controller;
            settings = expeditionSettings;
        }
#endif
    }
}
