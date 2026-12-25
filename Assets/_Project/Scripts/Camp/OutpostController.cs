using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Аванпосты (штаб на заставе, 18.12): выживший держит зачищенную локацию. Раз в outpostIncomeHours приносит долю
    /// добычи вылазки на склад, раз в outpostAttackHours на точку нападают — каждый раз сильнее. Оборона = сила гарнизона
    /// (как у охраны) + укрепления. Не отбились — укрепления −1, а без укреплений точка падает, гарнизон возвращается раненым.
    /// Снять гарнизон можно в любой момент — угроза сбрасывается, точку можно основать заново. Время — реальное (UTC).
    /// </summary>
    [DefaultExecutionOrder(26)]
    public class OutpostController : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private ExpeditionController expeditions;

        private float nextCheck;

        /// <summary>Что случилось на аванпосте: текст, важно ли (нападение — да, добыча — нет).</summary>
        public event Action<string, bool> Reported;
        /// <summary>Основали, укрепили, сняли, нападение.</summary>
        public event Action Changed;

        private GameSession Session => GameSession.Instance;
        public ExpeditionSettings Settings => expeditions != null ? expeditions.Settings : null;
        private List<OutpostState> Outposts => Session.Camp.outposts;

        public IReadOnlyList<OutpostState> All => Outposts;
        /// <summary>Сколько аванпостов можно держать (уровень штаба).</summary>
        public int Slots => camp != null ? camp.OutpostSlots : 0;
        public bool HasHq => Slots > 0;

        private void Awake()
        {
            if (camp == null)
            {
                camp = GetComponent<CampController>();
            }
            if (expeditions == null)
            {
                expeditions = GetComponent<ExpeditionController>();
            }
        }

        private void Start() => Process(); // пока игра была закрыта — добыча и нападения

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                Process();
            }
        }

        public OutpostState At(string locationId) => Outposts.Find(o => o != null && o.locationId == locationId);

        public SurvivorState Garrison(OutpostState outpost) =>
            outpost != null ? Session.Camp.survivors.Find(s => s != null && s.id == outpost.survivorId) : null;

        public string LocationName(OutpostState outpost) => expeditions != null ? expeditions.LocationName(outpost.locationId) : outpost.locationId;

        // ---------- Основать ----------

        /// <summary>Кто встанет гарнизоном: свободный (не дед) с лучшей силой охраны.</summary>
        public SurvivorState BestGarrison()
        {
            SurvivorState best = null;
            foreach (SurvivorState survivor in Session.Camp.survivors)
            {
                if (survivor != null && survivor.IsFree && !survivor.IsGrandpa &&
                    (best == null || camp.GuardPower(survivor) > camp.GuardPower(best)))
                {
                    best = survivor;
                }
            }
            return best;
        }

        /// <summary>Почему нельзя основать аванпост на маршруте (ключ Loc) или null.</summary>
        public string CheckFound(ExpeditionRoute route)
        {
            if (Settings == null || route == null || route.location == null)
            {
                return "ui.expeditions.no_route";
            }
            if (!HasHq)
            {
                return "ui.outposts.no_hq";
            }
            if (At(route.location.id) != null)
            {
                return "ui.outposts.already";
            }
            if (!Session.IsBossDefeated(route.location.id))
            {
                return "ui.expeditions.boss_alive";
            }
            if (Outposts.Count >= Slots)
            {
                return "ui.outposts.full";
            }
            if (BestGarrison() == null)
            {
                return "ui.expeditions.nobody";
            }
            return Session.HasInStash(Settings.outpostCost) ? null : "ui.outposts.no_resources";
        }

        public bool TryFound(ExpeditionRoute route)
        {
            if (CheckFound(route) != null || !Session.TryPayFromStash(Settings.outpostCost))
            {
                return false;
            }
            SurvivorState survivor = BestGarrison();
            long now = DateTime.UtcNow.Ticks;
            survivor.job = SurvivorState.OutpostJobPrefix + route.location.id;
            Outposts.Add(new OutpostState
            {
                locationId = route.location.id,
                survivorId = survivor.id,
                foundedUtcTicks = now,
                nextIncomeUtcTicks = now + Hours(Settings.outpostIncomeHours),
                nextAttackUtcTicks = now + Hours(Settings.outpostAttackHours),
            });
            Debug.Log($"[Camp] Аванпост: {route.location.id}, держит {survivor.DisplayName}");
            Commit();
            return true;
        }

        // ---------- Оборона ----------

        /// <summary>Сила следующего нападения.</summary>
        public int Threat(OutpostState outpost) =>
            Settings != null ? Settings.outpostBaseThreat + Settings.outpostThreatPerAttack * outpost.attacks : 0;

        /// <summary>Оборона: гарнизон (как охрана, с вещами) + укрепления.</summary>
        public int Defense(OutpostState outpost) =>
            camp.GuardPower(Garrison(outpost)) + (Settings != null ? Settings.outpostFortPower * outpost.fort : 0);

        public int MaxFort => Settings != null ? Settings.outpostMaxFort : 0;

        /// <summary>Цена следующего уровня укреплений: базовая × (уровень + 1).</summary>
        public List<ItemStack> FortCost(OutpostState outpost)
        {
            var cost = new List<ItemStack>();
            if (Settings != null)
            {
                foreach (ItemStack stack in Settings.outpostFortCost)
                {
                    if (stack.item != null)
                    {
                        cost.Add(new ItemStack(stack.item, stack.count * (outpost.fort + 1)));
                    }
                }
            }
            return cost;
        }

        /// <summary>Почему нельзя укрепить (ключ Loc) или null.</summary>
        public string CheckFortify(OutpostState outpost)
        {
            if (outpost == null || Settings == null)
            {
                return "ui.expeditions.no_route";
            }
            if (outpost.fort >= MaxFort)
            {
                return "ui.outposts.fort_max";
            }
            return Session.HasInStash(FortCost(outpost)) ? null : "ui.outposts.no_resources";
        }

        public bool TryFortify(OutpostState outpost)
        {
            if (CheckFortify(outpost) != null || !Session.TryPayFromStash(FortCost(outpost)))
            {
                return false;
            }
            outpost.fort++;
            Debug.Log($"[Camp] Аванпост {outpost.locationId}: укрепления {outpost.fort}");
            Commit();
            return true;
        }

        /// <summary>Снять гарнизон: выживший возвращается в лагерь, точка закрыта (угроза сбрасывается).</summary>
        public void Recall(OutpostState outpost)
        {
            if (outpost == null || !Outposts.Contains(outpost))
            {
                return;
            }
            SurvivorState survivor = Garrison(outpost);
            if (survivor != null)
            {
                survivor.job = string.Empty;
            }
            Outposts.Remove(outpost);
            Reported?.Invoke(Loc.Format("ui.outposts.recalled", survivor != null ? survivor.DisplayName : "?", LocationName(outpost)), false);
            Commit();
        }

        public float SecondsTo(long utcTicks) =>
            Mathf.Max(0f, (float)TimeSpan.FromTicks(utcTicks - DateTime.UtcNow.Ticks).TotalSeconds);

        // ---------- Время ----------

        private void Process()
        {
            if (Settings == null || Session == null)
            {
                return;
            }
            long now = DateTime.UtcNow.Ticks;
            bool changed = false;
            foreach (OutpostState outpost in Outposts.ToArray())
            {
                SurvivorState garrison = Garrison(outpost);
                if (garrison == null || garrison.OutpostLocationId != outpost.locationId)
                {
                    Outposts.Remove(outpost); // гарнизона нет (ушёл из лагеря) — точка пустая
                    changed = true;
                    continue;
                }
                var income = new Dictionary<ItemData, int>();
                var attacks = new List<(string text, bool important)>();
                int lost = 0;
                // По порядку событий: пока игра была закрыта, могло случиться несколько
                for (int guard = 0; guard < 1000 && Outposts.Contains(outpost) &&
                                    (outpost.nextIncomeUtcTicks <= now || outpost.nextAttackUtcTicks <= now); guard++)
                {
                    changed = true;
                    if (outpost.nextIncomeUtcTicks <= outpost.nextAttackUtcTicks)
                    {
                        lost += Income(outpost, garrison, income);
                        outpost.nextIncomeUtcTicks += Hours(Settings.outpostIncomeHours);
                    }
                    else
                    {
                        long at = outpost.nextAttackUtcTicks;
                        outpost.nextAttackUtcTicks += Hours(Settings.outpostAttackHours);
                        attacks.Add(Attack(outpost, garrison, at, now));
                    }
                }
                if (income.Count > 0 || lost > 0)
                {
                    var parts = new List<string>();
                    foreach (KeyValuePair<ItemData, int> pair in income)
                    {
                        parts.Add(Loc.Get(pair.Key.nameKey) + " +" + pair.Value);
                    }
                    string text = Loc.Format("ui.outposts.income", LocationName(outpost),
                        parts.Count > 0 ? string.Join(", ", parts) : Loc.Get("ui.expeditions.nothing"));
                    if (lost > 0)
                    {
                        text += " " + Loc.Format("ui.expeditions.lost", lost);
                    }
                    Reported?.Invoke(text, false);
                }
                foreach (var (text, important) in attacks)
                {
                    Reported?.Invoke(text, important); // нападения — после добычи: последнее, что видно
                }
            }
            if (changed)
            {
                Commit();
            }
        }

        /// <summary>Добыча с точки на склад. Возвращает, сколько не влезло.</summary>
        private int Income(OutpostState outpost, SurvivorState garrison, Dictionary<ItemData, int> income)
        {
            ExpeditionRoute route = Settings.RouteTo(outpost.locationId);
            if (route == null || route.loot == null)
            {
                return 0;
            }
            float factor = Settings.outpostLootFactor *
                           (1f + Settings.lootPerEndurance * camp.StatWithGear(garrison, SurvivorStat.Endurance));
            int lost = 0;
            foreach (ItemStack stack in route.loot.Roll())
            {
                int count = Mathf.Max(1, Mathf.RoundToInt(stack.count * factor));
                int added = Session.AddToStash(stack.item, count);
                lost += count - added;
                if (added > 0)
                {
                    income.TryGetValue(stack.item, out int had);
                    income[stack.item] = had + added;
                }
            }
            return lost;
        }

        /// <summary>Нападение: отбились, укрепления −1 или точка пала. Возвращает отчёт.</summary>
        private (string, bool) Attack(OutpostState outpost, SurvivorState garrison, long atTicks, long now)
        {
            int threat = Threat(outpost);
            int defense = Defense(outpost);
            string place = LocationName(outpost);
            outpost.attacks++;
            if (defense >= threat)
            {
                return (Loc.Format("ui.outposts.attack_held", place, threat, defense), false); // отбились — без плашки
            }
            if (outpost.fort > 0)
            {
                outpost.fort--;
                return (Loc.Format("ui.outposts.attack_breach", place, threat, defense), true);
            }
            // Точка пала: гарнизон возвращается раненым
            Outposts.Remove(outpost);
            garrison.job = string.Empty;
            garrison.injuredUntilUtcTicks = atTicks + camp.InjuryTicks(Settings.injuryHours);
            garrison.AddMood(-Settings.injuryMood);
            if (!garrison.IsInjuredAt(now))
            {
                garrison.injuredUntilUtcTicks = 0;
            }
            return (Loc.Format("ui.outposts.fallen", place, threat, defense, garrison.DisplayName), true);
        }

        private void Commit()
        {
            Session.NotifySurvivorsChanged();
            Session.Save();
            Changed?.Invoke();
        }

        private static long Hours(float hours) => (long)(hours * TimeSpan.TicksPerHour);

        // ---------- Отладка ----------

        public void DebugSkipHours(float hours)
        {
            long shift = Hours(hours);
            foreach (OutpostState outpost in Outposts)
            {
                outpost.nextIncomeUtcTicks -= shift;
                outpost.nextAttackUtcTicks -= shift;
            }
            Process();
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, ExpeditionController expeditionController)
        {
            camp = controller;
            expeditions = expeditionController;
        }
#endif
    }
}
