using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Save;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    public enum BunkerPose { Stand, Sleep, Dig, Repair, Heal, Aim, Sit }

    /// <summary>Место в комнате бункера: где стоять и что делать.</summary>
    [Serializable]
    public class BunkerSpot
    {
        public Vector3 At;
        public float Yaw;
        public int Floor;
        public BunkerPose Pose;
        public string RoomKey, DoingKey;
        [Tooltip("Чьё это дело: id постройки, как trade в SurvivorLooks")]
        public string Trade;
        [Tooltip("Обойти вещь: сначала к этой точке по ширине, потом к месту. 0 — прямо от прохода")]
        public float Around;
        [Tooltip("Кровать: середина матраса относительно места у кровати, голова вправо. Ноль — не кровать")]
        public Vector3 Lie;
        [Tooltip("Куда головой: 0 — вправо, −90 — к задней стене, 180 — влево")]
        public float Turn;
        /// <summary>Которое по счёту место в своей комнате.</summary>
        [NonSerialized] public int Order;
        [NonSerialized] public BunkerWalker Taken;
        /// <summary>Чьё это рабочее место: другие сюда не встанут, даже пока хозяин отошёл.</summary>
        [NonSerialized] public BunkerWalker Owner;
        /// <summary>Комнату перестроили, места больше нет.</summary>
        [NonSerialized] public bool Gone;
        /// <summary>Место на дне раскопанной шахты: сторона лестницы, −1 или 1; 0 — обычное место.</summary>
        [NonSerialized] public int Ladder;
        /// <summary>Куда идти по этажу: к месту или к лестнице у шахты.</summary>
        public float Way => Ladder != 0 ? Ladder * 1.9f : Around != 0f ? Around : At.x;
    }

    /// <summary>
    /// Проба базы в «Карьере-4»: вид сбоку, комнаты в разрезе, лифт, жители. Отдельная сцена, игра о ней не знает: проба играет
    /// на копии прохождения (<see cref="GameSession.OpenProbe"/>), само оно не меняется. Сначала этаж −1, как сразу после переезда,
    /// дальше — что построил игрок; «Вся база» — 24 комнаты и 30 человек, проверить телефон, она не сохраняется. Что в какой клетке — <see cref="BunkerGrid"/>.
    /// Сцену собирает Survival Life → Bunker → Build Probe Scene, план — Docs/05_Roadmap/Bunker_Base_Proposal.md.
    /// </summary>
    public partial class BunkerProbe : MonoBehaviour
    {
        private const int Few = 5, Many = 30; // 30 — предел жителей в концепции

        /// <summary>Табличка комнаты на экране.</summary>
        public class Sign
        {
            public string key;
            [Tooltip("Сколько комнат объединилось под этой табличкой")]
            public int count;
            public Vector3 at;
        }

        [SerializeField] private SurvivorLooks looks;
        [SerializeField] private CharacterSkin grandpa;
        [SerializeField] private BunkerLift lift;
        [SerializeField] private GameObject blob;
        [SerializeField] private BunkerGrid grid;
        [SerializeField] private BunkerWork work;
        [Tooltip("Что стоит сразу после переезда и на «всей базе»")]
        [SerializeField] private List<BunkerCell> first = new List<BunkerCell>(), whole = new List<BunkerCell>();
        [SerializeField] private ItemDatabase items;
        [SerializeField] private LocationDatabase locations;
        [Tooltip("Где искать вещи, которых не хватает")]
        [SerializeField] private ExpeditionSettings sources;
        [Tooltip("Если сохранения нет (проба на телефоне)")]
        [SerializeField] private string[] names = { "Walter", "Annie", "Eddie", "Helen", "Jack" };

        private static readonly int DarkId = Shader.PropertyToID("_SLDark"), FillId = Shader.PropertyToID("_SLFill"), SeasonId = Shader.PropertyToID("_SLSeason"),
            HazeId = Shader.PropertyToID("_SLHazeColor"), LampId = Shader.PropertyToID("_SLLampPos"), NightId = Shader.PropertyToID("_SLNightCount"), ShadeId = Shader.PropertyToID("_SLShadeCount");

        private readonly List<BunkerWalker> people = new List<BunkerWalker>();
        private readonly List<Sign> signs = new List<Sign>();
        private Transform crowd;
        private bool loading;

        public bool Whole { get; private set; }
        public BunkerGrid Grid => grid;
        public BunkerWork Work => work;
        public ExpeditionSettings Sources => sources;
        /// <summary>Кто сейчас на лестнице у шахты: лезут по одному.</summary>
        public BunkerWalker OnLadder { get; set; }
        public IReadOnlyList<Sign> Signs => signs;
        /// <summary>Что видно на экране целиком: поверхность, раскопанные этажи и порода под ними.</summary>
        public Rect View { get; private set; }
        public IReadOnlyList<BunkerWalker> People => people;
        /// <summary>Все жители. Своего бункера — те же, что в сохранении, «всей базы» — копии.</summary>
        public List<SurvivorState> Folk { get; private set; } = new List<SurvivorState>();
        public event Action Changed;
        /// <summary>Поменялась клетка: таблички другие, камера и люди на месте.</summary>
        public event Action Rebuilt;

        /// <summary>Жители расставлены, бункер загружен.</summary>
        public bool Ready => !loading;

        public float Level(int floor) => BunkerSize.Y(floor);

        private void Awake()
        {
            Dim();
            Shader.SetGlobalVector(SeasonId, Vector4.zero);
            Shader.SetGlobalColor(HazeId, Color.clear);
            Shader.SetGlobalVector(LampId, Vector4.zero);
            Shader.SetGlobalFloat(NightId, 0f);
            Shader.SetGlobalFloat(ShadeId, 0f);
            grid.Changed += Read;
            GameSession.OpenProbe(items, locations, false);
            Player.HeroProgress.Instance.SetSettings(heroSettings);
        }

        private void Start()
        {
            work.Calm();
            night = clock.IsNight;
            dusk = night ? 1f : 0f;
            Dim();
            Show(false);
        }

        private void OnDestroy()
        {
            grid.Changed -= Read;
            GameSession.CloseProbe();
            Shader.SetGlobalVector(DarkId, Vector4.zero);
            Shader.SetGlobalVector(FillId, Vector4.zero);
        }

        public void Show(bool all)
        {
            Whole = all;
            if (crowd != null)
            {
                foreach (BunkerWalker walker in people)
                {
                    lift.Leave(walker);
                }
                Destroy(crowd.gameObject);
                Guest = null;
            }
            people.Clear();
            visitors.Clear();
            gone.Clear();
            work.Store(); // пока ещё открыт свой бункер
            crowd = new GameObject("People").transform;
            loading = true;
            BunkerState state = all ? ForShow() : Settled();
            Folk = Residents(all ? Many : Mathf.Clamp(GameSession.Instance.Camp.survivors.Count, Few, Many), all);
            work.Load(state, !all); // людей считает первыми: с ними еда и вода копились быстрее
            loading = false;
            Welcome(trader.JustArrived); // раньше жителей: прилавок за ним
            List<SurvivorState> list = Folk.FindAll(w => !w.IsAway); // ушедшие по сигналу ещё не вернулись
            // Сначала те, у кого есть своё дело: им нужны свои места
            bool Idle(SurvivorState who) => all ? string.IsNullOrEmpty(looks.TradeOf(who)) : Post(who, null, out _) == null;
            list.Sort((a, b) => Idle(a).CompareTo(Idle(b)));
            for (int i = 0; i < list.Count; i++)
            {
                Settle(list[i], i);
            }
            work.Man();
            Folk.ForEach(Seat);
            nextCheck = 0f;
            night = clock.IsNight;
            Bed();
            people.ForEach(w => w.LieDown()); // игру открыли ночью: все уже спят
            Changed?.Invoke();
        }

        /// <summary>Снять копию прохождения заново и начать с первого дня в бункере.</summary>
        public void Restart()
        {
            GameSession.OpenProbe(items, locations, true);
            Show(false);
        }

        /// <summary>Подкинуть вещей на склад: чтобы было из чего строить. Только для пробы.</summary>
        public void Supply()
        {
            GameSession session = GameSession.Instance;
            foreach (string id in new[] { "wood", "metal", "parts", "cloth", "fuel" })
            {
                session.AddToStash(session.Items.GetById(id), id == "fuel" ? 10 : 40);
            }
            session.Save();
        }

        /// <summary>Ранить двоих и Вилли: чтобы было кого лечить. Только для пробы.</summary>
        public void Wound() => work.Wound(sources.injuryHours);

        /// <summary>Бункер из сохранения; в первый раз — этаж −1 с уровнями, которые были на ферме.</summary>
        private BunkerState Settled()
        {
            CampState camp = GameSession.Instance.Camp;
            BunkerState state = camp.bunker;
            if (state.settled)
            {
                return state;
            }
            camp.bunker = state = new BunkerState { settled = true };
            camp.trader = new TraderState(); // торговец ищет новую дорогу: придёт, когда будет торговый пост
            long now = DateTime.UtcNow.Ticks;
            foreach (SurvivorState who in camp.survivors)
            {
                who.lastMealUtcTicks = now;
                who.lowMoodSinceUtcTicks = 0;
            }
            camp.broadcastOn = false; // вышка осталась на ферме: эфир — когда построят рубку связи
            camp.radioEvent = new RadioEventState();
            camp.nextRadioEventUtcTicks = 0;
            camp.visitors.ForEach(v => v.arrivedUtcTicks = now);
            foreach (BunkerRules.RoomRule rule in work.Rules.rooms)
            {
                int level = rule.building != null ? camp.MaxBuiltLevel(rule.building.id) : 0;
                if (level > 0)
                {
                    state.levels.Add(new ItemCount { id = rule.building.id, count = level });
                }
            }
            foreach (BunkerCell cell in first)
            {
                BunkerCell own = cell.Copy();
                BuildingData farm = work.Rules.Room(cell.kind)?.building;
                own.level = Mathf.Clamp(farm != null ? state.Remembered(farm.id) : 1, 1, Mathf.Max(1, grid.Kit.Levels(cell.kind)));
                state.cells.Add(own);
            }
            // Кто на ферме работал в огороде, у колодца или в мастерской, берётся за то же дело здесь; лишних отпустит BunkerWork
            foreach (SurvivorState who in camp.survivors)
            {
                string farm = who?.WorkLotId != null ? camp.Get(who.WorkLotId)?.buildingId : null;
                BunkerCell room = farm != null ? state.cells.Find(c => work.Rules.Room(c.kind)?.building is { } b && b.id == farm) : null;
                if (room != null)
                {
                    who.job = BunkerWork.WorkJob + room.Id;
                }
            }
            return state;
        }

        private BunkerState ForShow()
        {
            var state = new BunkerState { settled = true };
            foreach (BunkerCell cell in whole)
            {
                state.cells.Add(cell.Copy());
                state.depth = Mathf.Max(state.depth, cell.floor);
            }
            return state;
        }

        public BunkerWalker WalkerOf(SurvivorState who) => who != null ? WalkerOf(who.id) : null;
        public BunkerWalker WalkerOf(string id) => people.Find(w => w.Who.id == id);

        private void Read()
        {
            // Этаж под шахтой тоже на экране: там следующая раскопка
            View = Rect.MinMaxRect(-BunkerSize.Reach - 1.2f, BunkerSize.Y(Mathf.Min(grid.Depth + 1, BunkerSize.Floors)) - BunkerSize.Slab - 0.9f, BunkerSize.Reach + 1.2f, 5.6f);
            signs.Clear();
            foreach (BunkerCell cell in grid.Cells)
            {
                string title = grid.TitleOf(cell);
                List<BunkerCell> group = title != null ? grid.Group(cell) : null;
                if (title != null && group[0] == cell)
                {
                    signs.Add(new Sign { key = title, count = group.Count, at = new Vector3(BunkerSize.X(cell.place) - BunkerSize.Half + 0.12f, BunkerSize.Y(cell.floor) + BunkerSize.RoomH + BunkerSize.Slab * 0.5f, 0f) });
                }
            }
            if (!loading)
            {
                foreach (BunkerWalker walker in people)
                {
                    if (walker.Evicted)
                    {
                        Seat(walker.Who); // комнату улучшили или она объединилась: место теперь другое
                    }
                }
                Bed();
                Rebuilt?.Invoke();
            }
        }

        /// <summary>Жители из копии сохранения; не хватает — добираем именами. show — для «всей базы»: копии людей, в сохранение не идут.</summary>
        private List<SurvivorState> Residents(int count, bool show)
        {
            List<SurvivorState> camp = GameSession.Instance.Camp.survivors;
            List<SurvivorState> result = show ? camp.ConvertAll(s => JsonUtility.FromJson<SurvivorState>(JsonUtility.ToJson(s))) : new List<SurvivorState>(camp);
            result.RemoveAll(s => s == null || string.IsNullOrEmpty(s.name) && !s.IsGrandpa);
            for (int i = 0; result.Count < count && i < 60; i++)
            {
                string title = i < names.Length ? names[i] : Spare(i - names.Length);
                if (title != null && !result.Exists(s => SurvivorNames.Key(s.name) == title))
                {
                    var extra = new SurvivorState { id = "probe_" + i, name = title, strength = 3 + i * 7 % 6, aim = 2 + i * 5 % 6, wits = 2 + i * 3 % 7, endurance = 3 + i * 4 % 5, mood = survivors.Settings.startMood, lastMealUtcTicks = DateTime.UtcNow.Ticks };
                    result.Add(extra);
                    if (!show)
                    {
                        camp.Add(extra); // проба и так играет на копии
                    }
                }
            }
            if (result.Count > count)
            {
                result.RemoveRange(count, result.Count - count);
            }
            foreach (SurvivorState who in result)
            {
                bool here = !show && who.job != null && (who.job.StartsWith(BunkerWork.WorkJob) || who.job.StartsWith(BunkerWork.DigJob) || who.job.StartsWith(BunkerWork.LearnJob) || who.IsRadioTrip);
                who.job = here ? who.job : string.Empty; // работы на ферме здесь нет
            }
            return result;
        }

        private string Spare(int index)
        {
            foreach (SurvivorLooks.Look look in looks.looks)
            {
                if (look.personal)
                {
                    continue;
                }
                if (index < look.names.Count)
                {
                    return look.names[index];
                }
                index -= look.names.Count;
            }
            return null;
        }

        private void Settle(SurvivorState who, int number)
        {
            string trade = who.IsGrandpa || !Whole ? null : looks.TradeOf(who); // в своём бункере людей ставит игрок
            BunkerSpot spot = string.IsNullOrEmpty(trade) ? null : Spot(s => s.Taken == null && s.Trade == trade && s.RoomKey.Contains(trade)) ?? Spot(s => s.Taken == null && s.Trade == trade); // сначала в своей комнате
            bool own = spot != null;
            spot ??= Post(who, null, out _); // работник сразу на своём месте, раненый на кровати
            for (int order = 0; order < 4 && spot == null; order++) // сначала по одному в каждую комнату, потом вторые
            {
                spot = Spot(s => s.Taken == null && s.Order == order && string.IsNullOrEmpty(s.Trade) && s.Pose != BunkerPose.Sleep);
            }
            spot ??= Spot(s => s.Taken == null && s.Pose != BunkerPose.Sleep) ?? Crowded(number);
            CharacterSkin skin = who.IsGrandpa ? grandpa : looks.SkinFor(who);
            if (spot == null || skin == null)
            {
                return;
            }
            Enter(who, skin, who.DisplayName, spot, own, number);
        }

        private BunkerWalker Enter(SurvivorState who, CharacterSkin skin, string title, BunkerSpot spot, bool own, int number)
        {
            var body = new GameObject(who.name);
            body.transform.SetParent(crowd, false);
            body.transform.position = spot.At;
            ResidentFigure figure = ResidentFigure.Attach(body, skin);
            looks.Dress(figure, who);
            Transform shade = Instantiate(blob, crowd).transform;
            shade.gameObject.SetActive(true);
            var walker = body.AddComponent<BunkerWalker>();
            walker.Setup(this, lift, who, figure, shade, title, skin.height, spot, own, number);
            people.Add(walker);
            return walker;
        }

        /// <summary>Мест в комнатах меньше, чем людей: лишний постоит посреди какой-нибудь комнаты.</summary>
        private BunkerSpot Crowded(int number)
        {
            List<BunkerSpot> all = Spots(s => s.Pose == BunkerPose.Stand);
            if (all.Count == 0)
            {
                return null;
            }
            BunkerSpot near = all[number % all.Count];
            return new BunkerSpot { At = new Vector3(near.At.x + (number % 2 == 0 ? 0.9f : -0.9f), near.At.y, 1.3f), Yaw = 180f, Floor = near.Floor, RoomKey = near.RoomKey, DoingKey = "ui.bunker.do.rest" };
        }

        /// <summary>Провести человека на рабочее место; места больше нет — живёт сам по себе.</summary>
        public void Seat(SurvivorState who)
        {
            BunkerWalker walker = WalkerOf(who);
            if (walker == null)
            {
                return;
            }
            bool stays = true;
            BunkerSpot spot = walker == Guest ? leaves ? Outside : Counter() : Post(who, walker, out stays);
            if (spot != null || !Whole || walker.Stays)
            {
                walker.Work(spot, stays);
            }
        }

        /// <summary>Куда человеку сейчас надо: раненому на кровать, ученику на линию тира, работнику к своему делу; null — никуда. stays — не отходит.</summary>
        private BunkerSpot Post(SurvivorState who, BunkerWalker walker, out bool stays)
        {
            stays = work.InBed(who) || work.Learns(who);
            return work.InBed(who) ? Mine(walker, work.First("infirmary"), BunkerPose.Sleep)
                : who.IsInjuredNow ? null
                : work.LessonOf(who) is { } lesson ? Mine(walker, grid.Cell(lesson.place), BunkerPose.Aim)
                : work.WorkCell(who) is { } cell ? Station(walker, cell)
                : who.IsGrandpa && !work.Digs(who) && work.First("radio") is { } air ? Station(walker, air) : null; // дед слушает эфир: сигналы ловятся чаще
        }

        /// <summary>Кровать или линия тира: своя, если уже там, иначе первая ничья.</summary>
        private BunkerSpot Mine(BunkerWalker walker, BunkerCell cell, BunkerPose pose)
        {
            List<BunkerCell> rooms = pose == BunkerPose.Sleep ? grid.Group(cell) : new List<BunkerCell> { cell };
            List<BunkerSpot> all = Spots(s => s.Pose == pose && !s.Gone && rooms.Exists(c => grid.Has(c, s)) && (s.Owner == null || s.Owner == walker));
            return all.Find(s => walker != null && (s.Owner == walker || s.Taken == walker)) ?? all.Find(s => s.Taken == null) ?? (all.Count > 0 ? all[0] : null);
        }

        /// <summary>Место в комнате: сначала где что-то делают руками, потом любое, которого не занял другой работник.</summary>
        private BunkerSpot Station(BunkerWalker walker, BunkerCell cell)
        {
            List<BunkerCell> group = grid.Group(cell);
            BunkerSpot best = null;
            int worth = -1;
            foreach (BunkerSpot spot in grid.Spots)
            {
                if (spot.Owner != null && spot.Owner != walker || walker == null && spot.Taken != null || spot.Gone || spot.Pose == BunkerPose.Sleep || spot.Pose == BunkerPose.Sit && walker != null && !walker.Figure.Sits || !group.Exists(c => grid.Has(c, spot)))
                {
                    continue;
                }
                int value = (grid.Has(cell, spot) ? 4 : 0) + (string.IsNullOrEmpty(spot.Trade) ? 0 : 2) + (walker != null && spot.Taken == walker ? 1 : 0);
                if (value > worth)
                {
                    (best, worth) = (spot, value);
                }
            }
            return best;
        }

        private BunkerSpot Spot(Predicate<BunkerSpot> match) => Spots(match) is { Count: > 0 } found ? found[0] : null;

        private List<BunkerSpot> Spots(Predicate<BunkerSpot> match)
        {
            var result = new List<BunkerSpot>();
            foreach (BunkerSpot spot in grid.Spots)
            {
                if (match(spot))
                {
                    result.Add(spot);
                }
            }
            return result;
        }

        /// <summary>Свободное место для прогулки: чужое рабочее не занимаем; каждый второй раз — рядом, без лифта.</summary>
        public BunkerSpot Free(BunkerWalker who, System.Random dice)
        {
            List<BunkerSpot> free = Spots(s => s.Taken == null && s.Owner == null && string.IsNullOrEmpty(s.Trade) && s.Pose != BunkerPose.Sleep);
            if (who.Who.IsInjuredNow && free.FindAll(s => s.DoingKey == "ui.bunker.do.rest") is { Count: > 0 } quiet)
            {
                free = quiet; // кровати не хватило: отдыхает, а не бродит по работам
            }
            List<BunkerSpot> near = free.FindAll(s => s.Floor == who.Goal && s.At.x * who.transform.position.x > 0f);
            free = near.Count > 0 && dice.Next(2) == 0 ? near : free;
            return free.Count > 0 ? free[dice.Next(free.Count)] : null;
        }

#if UNITY_EDITOR
        public void SetupInEditor(SurvivorLooks people3d, CharacterSkin old, BunkerLift cab, GameObject shade, BunkerGrid cells, BunkerWork digs, List<BunkerCell> start, List<BunkerCell> all, ItemDatabase things, LocationDatabase places, ExpeditionSettings where)
        {
            items = things;
            locations = places;
            sources = where;
            looks = people3d;
            grandpa = old;
            lift = cab;
            blob = shade;
            grid = cells;
            work = digs;
            first = start;
            whole = all;
        }
#endif
    }
}
