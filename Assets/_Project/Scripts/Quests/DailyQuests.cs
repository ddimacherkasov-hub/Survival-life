using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Quests
{
    /// <summary>
    /// Квесты на день: каждый день (полночь по часам устройства) три случайных задания — бой, рейд, база, только из того,
    /// что игроку уже открыто. За все три — ящик дня, за каждые несколько полных дней — большой ящик. Пропуск ничего не
    /// отнимает, а несобранная награда приходит сама. Само задание ведёт <see cref="QuestController"/>, он же вешает этот
    /// компонент рядом с собой: пересоздавать сцену базы не нужно. Состояние — <c>CampState.daily</c>.
    /// </summary>
    [DefaultExecutionOrder(31)] // после QuestController: сначала засчитать вчерашнее, потом менять день
    public class DailyQuests : MonoBehaviour
    {
        private DailyQuestSettings settings;
        private QuestController quests;
        private CampController camp;
        private ExpeditionController expeditions;
        private float nextCheck;

        public DailyQuestSettings Settings => settings;
        private GameSession Session => GameSession.Instance;
        private DailyState State => Session.Camp.daily;

        /// <summary>Отладка и тесты: на сколько дней вперёд ушли часы.</summary>
        public int DebugDays { get; set; }

        /// <summary>Задания на сегодня по порядку: бой, рейд, база.</summary>
        public List<QuestData> Today
        {
            get
            {
                var list = new List<QuestData>();
                foreach (string id in State.quests)
                {
                    QuestData quest = settings != null ? settings.GetById(id) : null;
                    if (quest != null)
                    {
                        list.Add(quest);
                    }
                }
                return list;
            }
        }

        public bool Unlocked => settings != null && (settings.unlockAfter == null || quests.IsClaimed(settings.unlockAfter));

        /// <summary>Сколько из сегодняшних выполнено.</summary>
        public int DoneToday => Today.FindAll(q => !quests.IsActive(q)).Count;

        public bool BoxReady => State.closed && !State.boxClaimed;
        public bool BoxClaimed => State.boxClaimed;
        public bool BigBoxReady => State.bigBoxes > 0;
        /// <summary>Сколько ящиков ждёт (для значка на кнопке «Задания»).</summary>
        public int ReadyBoxes => (BoxReady ? 1 : 0) + (BigBoxReady ? 1 : 0);

        /// <summary>Полных дней до большого ящика: 0…bigBoxDays (готовый ящик — полная шкала).</summary>
        public int BigBoxProgress => BigBoxReady ? settings.bigBoxDays : State.fullDays % settings.bigBoxDays;

        /// <summary>Сколько секунд до полуночи.</summary>
        public float SecondsToMidnight => (float)(DateTime.Today.AddDays(1) - DateTime.Now).TotalSeconds;

        private int DayNow => (int)(DateTime.Today.Ticks / TimeSpan.TicksPerDay) + DebugDays;

        private void Awake()
        {
            settings = DailyQuestSettings.Load();
            quests = GetComponent<QuestController>();
            camp = GetComponent<CampController>();
            expeditions = GetComponent<ExpeditionController>();
        }

        private void Start() => Process();

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                Process();
            }
        }

        public void Process()
        {
            nextCheck = Time.unscaledTime + 1f;
            if (Session == null || quests == null || !Unlocked)
            {
                return;
            }
            CountDay();
            if (State.day == 0 || DayNow > State.day)
            {
                NewDay(DayNow);
            }
            else if (State.day > DayNow + 1)
            {
                // Часы убежали вперёд, а потом их вернули: не ждать месяцами. Сегодня — прежние задания, завтра новые.
                // Разница в один день бывает и у честного игрока (перелёт на запад) — её не трогаем
                State.day = DayNow;
                Session.Save();
            }
        }

        // ---------- Новый день ----------

        private void NewDay(int today)
        {
            quests.Check(); // рейд мог закончиться после полуночи — он ещё вчерашний
            CountDay();
            bool delivered = DeliverLeftovers();

            var yesterday = new List<string>(State.quests);
            quests.RemoveDaily();
            State.quests.Clear();
            State.day = today;
            State.closed = false;
            State.boxClaimed = false;
            State.rare = PickRare(1);
            bool easy = Session.Camp.defeatedBosses.Count == 0; // новичок — пока не победил ни одного босса: цели поменьше
            foreach (DailySlot slot in new[] { DailySlot.Fight, DailySlot.Raid, DailySlot.Base })
            {
                QuestData quest = Pick(slot, yesterday);
                if (quest != null)
                {
                    State.quests.Add(quest.id);
                    quests.StartDaily(quest, easy);
                }
            }
            Debug.Log($"[Daily] Новый день {today}: {string.Join(", ", State.quests)}{(easy ? " (новичок)" : string.Empty)}");
            Session.Save();
            quests.NotifyDay(delivered);
        }

        /// <summary>Выполнил, но не забрал до полуночи — награда приходит сама. Не влезла на склад — в рюкзак героя.</summary>
        private bool DeliverLeftovers()
        {
            bool any = false;
            foreach (QuestData quest in Today)
            {
                if (quests.IsCompleted(quest))
                {
                    Deliver(quest.rewards);
                    any = true;
                }
            }
            if (BoxReady)
            {
                Deliver(BoxRewards());
                any = true;
            }
            return any; // большой ящик не сгорает: он ждёт в окне, пока не заберут
        }

        private void Deliver(List<ItemStack> rewards)
        {
            foreach (ItemStack stack in rewards)
            {
                if (stack == null || stack.item == null || stack.count <= 0)
                {
                    continue;
                }
                int added = Session.AddToStash(stack.item, stack.count);
                Session.AddToCarried(stack.item, stack.count - added);
            }
        }

        /// <summary>Случайное доступное задание этого вида, по возможности не вчерашнее.</summary>
        private QuestData Pick(DailySlot slot, List<string> yesterday)
        {
            List<QuestData> available = settings.pool.FindAll(q => q != null && q.dailySlot == slot && IsAvailable(q));
            List<QuestData> fresh = available.FindAll(q => !yesterday.Contains(q.id));
            if (fresh.Count > 0)
            {
                available = fresh;
            }
            float total = 0f;
            foreach (QuestData quest in available)
            {
                total += quest.dailyWeight;
            }
            float roll = UnityEngine.Random.value * total;
            foreach (QuestData quest in available)
            {
                roll -= quest.dailyWeight;
                if (roll <= 0f)
                {
                    return quest;
                }
            }
            return available.Count > 0 ? available[available.Count - 1] : null;
        }

        /// <summary>Можно ли выполнить сегодня: локация открыта, постройка стоит, есть кого послать.</summary>
        public bool IsAvailable(QuestData quest)
        {
            if (!string.IsNullOrEmpty(quest.contractLocationId))
            {
                LocationData location = Session.Locations != null ? Session.Locations.GetById(quest.contractLocationId) : null;
                if (location == null || !Session.CanStartRaid(location))
                {
                    return false;
                }
            }
            switch (quest.dailyNeed)
            {
                case DailyNeed.AnyBossDefeated:
                    foreach (LocationData location in Session.Locations.Locations)
                    {
                        // Главарь рейдеров зализывает раны — его сегодня может и не быть
                        if (location != null && location.HasBoss && location.id != GameSession.RaiderCampId &&
                            Session.CanStartRaid(location) && Session.IsBossDefeated(location.id))
                        {
                            return true;
                        }
                    }
                    return false;
                case DailyNeed.Craft:
                    foreach (BuildingLot lot in camp.Lots)
                    {
                        foreach (CraftRecipe recipe in camp.RecipesOf(lot))
                        {
                            if (lot.Level >= recipe.minLevel)
                            {
                                return true;
                            }
                        }
                    }
                    return false;
                case DailyNeed.Production:
                    foreach (BuildingLot lot in camp.Lots)
                    {
                        if (camp.GetProduction(lot).Active)
                        {
                            return true;
                        }
                    }
                    return false;
                case DailyNeed.Expedition:
                    if (expeditions == null || expeditions.MaxExpeditions <= 0 ||
                        !Session.Camp.survivors.Exists(s => s != null && !s.IsGrandpa && !s.IsOutpost))
                    {
                        return false;
                    }
                    foreach (ExpeditionRoute route in expeditions.Routes)
                    {
                        if (route != null && route.location != null && Session.IsBossDefeated(route.location.id))
                        {
                            return true;
                        }
                    }
                    return false;
                default:
                    return true;
            }
        }

        // ---------- Ящики ----------

        /// <summary>Все три выполнены — день полный: ящик дня готов, счёт большого ящика вырос.</summary>
        private void CountDay()
        {
            if (State.closed || State.quests.Count == 0 || DoneToday < State.quests.Count)
            {
                return;
            }
            State.closed = true;
            State.fullDays++;
            if (State.fullDays % settings.bigBoxDays == 0)
            {
                State.bigBoxes++;
                if (string.IsNullOrEmpty(State.bigRare))
                {
                    State.bigRare = PickRare(settings.bigBoxRares); // показать заранее, что внутри
                }
            }
            Debug.Log($"[Daily] Все задания дня выполнены, полных дней {State.fullDays}");
            Session.Save();
            quests.NotifyBox();
        }

        /// <summary>Редкая вещь: «id:штук».</summary>
        private string PickRare(int times)
        {
            List<DailyQuestSettings.RareItem> open = settings.RaresFor(Session);
            if (open.Count == 0)
            {
                return null;
            }
            DailyQuestSettings.RareItem rare = open[UnityEngine.Random.Range(0, open.Count)];
            return rare.item.id + ":" + rare.count * times;
        }

        public List<ItemStack> BoxRewards() => WithRare(settings.box, State.rare);

        public List<ItemStack> BigBoxRewards() => WithRare(settings.bigBox, State.bigRare);

        private List<ItemStack> WithRare(List<ItemStack> fixedPart, string rare)
        {
            var list = new List<ItemStack>(fixedPart);
            string[] parts = string.IsNullOrEmpty(rare) ? new string[0] : rare.Split(':');
            ItemData item = parts.Length == 2 ? Session.Items.GetById(parts[0]) : null;
            if (item != null && int.TryParse(parts[1], out int count))
            {
                list.Add(new ItemStack(item, count));
            }
            return list;
        }

        /// <summary>Забрать ящик на склад. false — не готов или не влезает (склад полон).</summary>
        public bool ClaimBox(bool big)
        {
            if (big ? !BigBoxReady : !BoxReady)
            {
                return false;
            }
            List<ItemStack> rewards = big ? BigBoxRewards() : BoxRewards();
            if (!Session.Fits(rewards))
            {
                return false;
            }
            foreach (ItemStack stack in rewards)
            {
                Session.AddToStash(stack.item, stack.count);
            }
            if (big)
            {
                State.bigBoxes--;
                State.bigRare = State.bigBoxes > 0 ? PickRare(settings.bigBoxRares) : null;
            }
            else
            {
                State.boxClaimed = true;
            }
            Debug.Log("[Daily] Забран " + (big ? "большой ящик" : "ящик дня"));
            Session.Save();
            quests.NotifyChanged();
            return true;
        }
    }
}
