using System;
using System.Collections.Generic;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>Можно ли обменять / взять спецпредложение.</summary>
    public enum TradeCheck
    {
        Ok,
        NotHere,
        SoldOut,
        NotEnough,
        StashFull,
    }

    /// <summary>
    /// Торговец (этап 8.3, на объекте Camp). Раз в intervalHours реального времени (и пока игра закрыта) приезжает
    /// к воротам и стоит stayHours. Привозит несколько случайных обменов «ресурсы → расходка» (у каждого свой запас
    /// на приезд) и два спецпредложения — случайное оружие и случайную броню, которые отдаёт за просмотр рекламы
    /// (рекламу показывает окно торговца, сюда приходит уже «досмотрел»). Данные — <see cref="TraderSettings"/>.
    /// </summary>
    [DefaultExecutionOrder(27)]
    public class TraderController : MonoBehaviour
    {
        [SerializeField] private TraderSettings settings;
        [Tooltip("Фургон у ворот — виден, пока торговец здесь")]
        [SerializeField] private GameObject van;

        [Tooltip("Лагерь — где герой (подошёл к фургону — открыть торговлю)")]
        [SerializeField] private CampController camp;
        [SerializeField] private float visitDistance = 3.5f;
        [Tooltip("Бункер вместо лагеря: торговец приходит, только когда есть торговый пост")]
        [SerializeField] private BunkerWork bunker;

        private float nextCheck;
        private bool heroAtVan;

        /// <summary>Герой подошёл к фургону (торговец здесь) — окно торговли.</summary>
        public event Action HeroAtVan;

        public event Action Arrived;
        public event Action Left;
        /// <summary>Что-то изменилось (для окон).</summary>
        public event Action Changed;

        public TraderSettings Settings => settings;
        public bool InBunker => bunker != null;
        /// <summary>Приехал только что, а не пока игра была закрыта.</summary>
        public bool JustArrived => IsHere && DateTime.UtcNow.Ticks - State.arrivedUtcTicks < 3 * TimeSpan.TicksPerSecond;
        private float Faster => bunker != null ? bunker.Hurry : 1f; // проба бункера: часы спешат
        private GameSession Session => GameSession.Instance;
        private TraderState State => Session.Camp.trader;

        /// <summary>
        /// Торговец открыт: уже ездит (старая игра — тоже) или получена награда за задание из настроек.
        /// До этого его кнопки на базе нет (BaseUnlocks).
        /// </summary>
        public bool IsUnlocked
        {
            get
            {
                if (settings == null || Session == null)
                {
                    return false;
                }
                if (bunker != null)
                {
                    return bunker.HasTradeRoom;
                }
                if (State.nextUtcTicks != 0 || State.leaveUtcTicks != 0 || string.IsNullOrEmpty(settings.requiredQuestId))
                {
                    return true;
                }
                return Session.Camp.quests.Exists(q => q.id == settings.requiredQuestId && q.status == QuestState.Claimed);
            }
        }

        public bool IsHere => settings != null && State.leaveUtcTicks > DateTime.UtcNow.Ticks;
        public float SecondsToLeave => IsHere ? Seconds(State.leaveUtcTicks) : 0f;
        public float SecondsToArrival => !IsHere && State.nextUtcTicks > 0 ? Seconds(State.nextUtcTicks) : 0f;

        private void Start()
        {
            Process(); // приезжал ли, пока игра была закрыта
            UpdateVan();
        }

        private void Update()
        {
            CheckHeroAtVan();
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
            if (State.leaveUtcTicks > 0 && now >= State.leaveUtcTicks)
            {
                State.leaveUtcTicks = 0;
                State.barters.Clear();
                State.specials.Clear();
                UpdateVan();
                Left?.Invoke();
                Changed?.Invoke();
            }
            if (State.leaveUtcTicks > 0)
            {
                return;
            }
            if (State.nextUtcTicks == 0)
            {
                if (!IsUnlocked)
                {
                    return; // ещё не время: торговец начнёт ездить после задания settings.requiredQuestId
                }
                State.nextUtcTicks = now + Hours(settings.firstArrivalHours);
                Changed?.Invoke();
            }
            else if (now >= State.nextUtcTicks)
            {
                Arrive(now);
            }
        }

        /// <summary>Приезд: сейчас (если игра была закрыта дольше интервала — всё равно ждёт игрока полный срок).</summary>
        private void Arrive(long now)
        {
            State.arrivedUtcTicks = now;
            State.leaveUtcTicks = now + Hours(settings.stayHours);
            // Торговый пост на заставе: приезжает чаще и везёт больше обменов
            float interval = settings.intervalHours * (camp != null ? camp.TraderIntervalFactor : bunker != null ? bunker.TraderIntervalFactor : 1f);
            State.nextUtcTicks = now + Hours(interval);
            State.barters.Clear();
            State.specials.Clear();

            if (Raid.CityStory.IsKept)
            {
                Offer(settings.pierBarters, settings.pierSlots); // «Причал» остался на крышах и шлёт товар
            }
            Offer(settings.barters, settings.barterSlots + (camp != null ? camp.TraderExtraBarters : bunker != null ? bunker.TraderExtraBarters : 0));
            AddSpecial(settings.specialSupplies.ConvertAll(s => s?.item));
            AddSpecial(settings.specialArmor);

            UpdateVan();
            Arrived?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>Случайные обмены из списка.</summary>
        private void Offer(List<TraderBarter> from, int slots)
        {
            List<TraderBarter> pool = from.FindAll(b => b != null && !string.IsNullOrEmpty(b.id) && b.get != null && b.get.item != null);
            for (int i = 0; i < slots && pool.Count > 0; i++)
            {
                int index = UnityEngine.Random.Range(0, pool.Count);
                State.barters.Add(new ItemCount { id = pool[index].id, count = Mathf.Max(1, pool[index].stock) });
                pool.RemoveAt(index);
            }
        }

        private void AddSpecial(List<ItemData> pool)
        {
            var items = pool.FindAll(i => i != null && Session.CanBeFound(i));
            if (items.Count > 0)
            {
                State.specials.Add(new ItemCount { id = items[UnityEngine.Random.Range(0, items.Count)].id, count = 1 });
            }
        }

        private void CheckHeroAtVan()
        {
            bool near = false;
            if (camp != null && camp.Hero != null && van != null && van.activeInHierarchy)
            {
                Vector3 delta = camp.Hero.position - van.transform.position;
                delta.y = 0f;
                near = delta.magnitude <= visitDistance;
            }
            if (near && !heroAtVan)
            {
                HeroAtVan?.Invoke();
            }
            heroAtVan = near;
        }

        private void UpdateVan()
        {
            if (van != null && Session != null)
            {
                van.SetActive(IsHere);
            }
        }

        // ---------- Обмен ----------

        /// <summary>Обмены этого приезда: что и сколько раз ещё можно.</summary>
        public List<(TraderBarter barter, int left)> Barters
        {
            get
            {
                var list = new List<(TraderBarter, int)>();
                if (IsHere)
                {
                    foreach (ItemCount entry in State.barters)
                    {
                        TraderBarter barter = settings.GetBarter(entry.id);
                        if (barter != null)
                        {
                            list.Add((barter, entry.count));
                        }
                    }
                }
                return list;
            }
        }

        public TradeCheck CanBarter(string barterId)
        {
            ItemCount entry = IsHere ? State.barters.Find(b => b.id == barterId) : null;
            TraderBarter barter = entry != null ? settings.GetBarter(barterId) : null;
            if (barter == null)
            {
                return TradeCheck.NotHere;
            }
            if (entry.count <= 0)
            {
                return TradeCheck.SoldOut;
            }
            if (!Session.HasInStash(barter.give))
            {
                return TradeCheck.NotEnough;
            }
            return Session.Fits(new[] { barter.get }, barter.give) ? TradeCheck.Ok : TradeCheck.StashFull;
        }

        public bool Barter(string barterId)
        {
            if (CanBarter(barterId) != TradeCheck.Ok)
            {
                return false;
            }
            TraderBarter barter = settings.GetBarter(barterId);
            if (!Session.TryPayFromStash(barter.give))
            {
                return false;
            }
            Session.AddToStash(barter.get.item, barter.get.count);
            State.barters.Find(b => b.id == barterId).count--;
            Session.AddStat(GameSession.StatTrades);
            Changed?.Invoke();
            return true;
        }

        // ---------- Спецпредложения (за рекламу) ----------

        public int SpecialCount => IsHere ? State.specials.Count : 0;

        public ItemData Special(int index) =>
            index >= 0 && index < SpecialCount ? Session.Items.GetById(State.specials[index].id) : null;

        /// <summary>Сколько штук в спецпредложении (припасы — пачкой, снаряжение — одно).</summary>
        public int SpecialAmount(int index)
        {
            ItemData item = Special(index);
            ItemStack supply = settings != null ? settings.specialSupplies.Find(s => s != null && s.item == item) : null;
            return supply != null ? Mathf.Max(1, supply.count) : 1;
        }

        public bool IsSpecialTaken(int index) => index >= 0 && index < SpecialCount && State.specials[index].count <= 0;

        public TradeCheck CanTakeSpecial(int index)
        {
            if (Special(index) == null)
            {
                return TradeCheck.NotHere;
            }
            if (IsSpecialTaken(index))
            {
                return TradeCheck.SoldOut;
            }
            return Session.FreeFor(Special(index)) < SpecialAmount(index) ? TradeCheck.StashFull : TradeCheck.Ok;
        }

        /// <summary>Отдать спецпредложение — вызывать, когда реклама досмотрена.</summary>
        public bool TakeSpecial(int index)
        {
            if (CanTakeSpecial(index) != TradeCheck.Ok)
            {
                return false;
            }
            Session.AddToStash(Special(index), SpecialAmount(index));
            State.specials[index].count = 0;
            Session.AddStat(GameSession.StatTrades);
            Changed?.Invoke();
            return true;
        }

        // ---------- Время и отладка ----------

        private long Hours(float hours) => (long)(hours / Faster * TimeSpan.TicksPerHour);

        private float Seconds(long untilTicks) =>
            Mathf.Max(0f, (float)((untilTicks - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond)) * Faster;

        /// <summary>Отладка: приехать прямо сейчас (если уже здесь — привезти новый товар).</summary>
        public void DebugArriveNow()
        {
            if (settings != null)
            {
                Arrive(DateTime.UtcNow.Ticks);
            }
        }

        /// <summary>Отладка и тесты: сдвинуть расписание на часы вперёд.</summary>
        public void DebugSkipHours(float hours)
        {
            long shift = Hours(hours);
            if (State.nextUtcTicks > 0)
            {
                State.nextUtcTicks -= shift;
            }
            if (State.leaveUtcTicks > 0)
            {
                State.leaveUtcTicks -= shift;
                State.arrivedUtcTicks -= shift;
            }
            Process();
        }

#if UNITY_EDITOR
        public void SetupInEditor(TraderSettings traderSettings, GameObject traderVan)
        {
            settings = traderSettings;
            van = traderVan;
        }

        public void SetBunkerInEditor(BunkerWork work) => bunker = work;

        public void SetCampInEditor(CampController campController) => camp = campController;
#endif
    }
}
