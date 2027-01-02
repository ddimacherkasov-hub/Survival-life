using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Раскопки и стройка в бункере на экране: метки «Копать», полоска и время над делом, карточка нажатого места, выбор людей,
    /// список комнат, улучшение, ток, склад, значки «можно забрать», рассказ «?» и плашка «готово». Правила и время — <see cref="BunkerWork"/>. Ставит <see cref="BunkerHud"/>.
    /// </summary>
    public class BunkerWorkUi : MonoBehaviour
    {
        private const float CardWidth = 1120f, CardHeight = 196f, Width = 1180f, RowHeight = 100f, RowGap = 10f, ToastTime = 7f, FlyTime = 1.3f;
        private static Color Picked => new Color(0.24f, 0.5f, 0.2f);

        private BunkerProbe probe;
        private BunkerWork work;
        private Camera cam;
        private RectTransform board;
        private Canvas under;
        private GameObject card, window;
        private Text title, line, toast, power, stock, folk;
        private Button act, help, people, make, extra; // люди, «делать вещи» и своё дело (раненые, уроки, торговля) есть не у всех комнат
        private PersonPicker picker;
        private CraftWindow bench;
        private TraderWindow shop;
        private RadioEventWindow air;
        private readonly Text[] callers = new Text[3]; // «Торговец здесь», «Сигнал», «Гость у двери»
        private readonly List<(Text label, System.Func<string> text)> live = new List<(Text, System.Func<string>)>(); // строки открытого окна, где идёт время
        private bool airs;         // открыто окно рубки связи
        private PersonPicker Picker => picker != null ? picker : picker = FindAnyObjectByType<PersonPicker>(); // ставит себя само после нас
        private BunkerCell cell;  // нажатая клетка
        private bool shaft;       // нажата шахта
        private float toastUntil;
        private readonly List<SurvivorState> crew = new List<SurvivorState>();
        private readonly Dictionary<string, Mark> marks = new Dictionary<string, Mark>();
        private readonly Dictionary<string, Bubble> bubbles = new Dictionary<string, Bubble>();
        private readonly List<Bubble> flying = new List<Bubble>();
        private bool stale = true;
        private float nextText; // время и проценты обновляются четыре раза в секунду

        /// <summary>Метка над клеткой: «Копать» или полоска с временем.</summary>
        private class Mark
        {
            public RectTransform Root;
            public Text Label;
            public Image Bar;
            public Vector3 At;
            public BunkerJob Job;
            public BunkerCell Bench; // здесь делают вещь
            public BunkerLesson Lesson;
        }

        /// <summary>Значок еды или воды над комнатой; забрали — улетает вверх с надписью «+5».</summary>
        private class Bubble
        {
            public RectTransform Root;
            public CanvasGroup Fade;
            public Image Icon;
            public Text Count;
            public Vector3 At;
            public float Born;
        }

        public bool IsOpen => window != null || Picks || Makes || Trades || Signals;
        private bool Signals => air != null && air.IsOpen;
        private bool Picks => picker != null && picker.IsOpen;
        private bool Makes => bench != null && bench.IsOpen;
        private bool Trades => shop != null && shop.IsOpen;
        public bool HasCard => Chosen;
        private bool Chosen => shaft || cell != null;
        private string Place => shaft ? BunkerWork.ShaftId(probe.Grid.Depth + 1) : cell?.Id;

        public void Begin(BunkerProbe owner, Camera eye, Transform root, Canvas signs)
        {
            probe = owner;
            work = owner.Work;
            cam = eye;
            under = signs;
            board = (RectTransform)signs.transform;
            card = MenuUi.Panel(root, "WorkCard", new Vector2(CardWidth, CardHeight));
            Destroy(card.GetComponent<UiWindowFit>());
            Pin(card, new Vector2(0.5f, 0f), new Vector2(0f, 24f));
            title = MenuUi.Heading(card.transform, "Title", string.Empty, 36, TextAnchor.MiddleLeft, new Vector2(-170f, 62f), new Vector2(700f, 50f), MenuUi.TitleColor);
            line = MenuUi.Label(card.transform, "Line", string.Empty, 26, TextAnchor.UpperLeft, new Vector2(-170f, -22f), new Vector2(700f, 112f));
            act = MenuUi.Button(card.transform, "Act", string.Empty, new Vector2(330f, 0f), new Vector2(270f, 96f), Act, MenuUi.AccentColor, 34);
            help = MenuUi.Button(card.transform, "Help", "?", new Vector2(506f, 0f), new Vector2(72f, 96f), Explain, null, 44);
            people = MenuUi.Button(card.transform, "People", string.Empty, Vector2.zero, new Vector2(250f, 84f), () => Picker.OpenWork(cell), null, 30);
            make = MenuUi.Button(card.transform, "Make", Loc.Get("ui.bunker.craft.open"), Vector2.zero, new Vector2(250f, 84f), () => bench.Open(work.BenchOf(cell)), null, 30);
            extra = MenuUi.Button(card.transform, "Extra", string.Empty, Vector2.zero, new Vector2(270f, 84f), Special, null, 30);
            line.supportRichText = true;
            line.resizeTextMaxSize = line.fontSize;
            line.resizeTextMinSize = 20;
            line.resizeTextForBestFit = true; // четыре строки с переносом иначе вылезают за карточку
            line.verticalOverflow = VerticalWrapMode.Truncate;
            card.SetActive(false);
            bench = FindAnyObjectByType<CraftWindow>();
            shop = FindAnyObjectByType<TraderWindow>();
            air = FindAnyObjectByType<RadioEventWindow>();
            for (int i = 0; i < callers.Length; i++)
            {
                callers[i] = MenuUi.Heading(board, "Caller", string.Empty, 30, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(420f, 44f), MenuUi.TitleColor);
                callers[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                callers[i].rectTransform.anchorMin = callers[i].rectTransform.anchorMax = Vector2.zero;
            }
            power = MenuUi.Heading(root, "Power", string.Empty, 32, TextAnchor.UpperLeft, Vector2.zero, new Vector2(760f, 44f), MenuUi.TitleColor);
            Pin(power.gameObject, new Vector2(0f, 1f), new Vector2(28f, -62f));
            stock = MenuUi.Heading(root, "Stock", string.Empty, 28, TextAnchor.UpperLeft, Vector2.zero, new Vector2(860f, 44f), Color.white);
            Pin(stock.gameObject, new Vector2(0f, 1f), new Vector2(28f, -104f));
            folk = MenuUi.Heading(root, "Folk", string.Empty, 28, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1000f, 44f), Color.white);
            Pin(folk.gameObject, new Vector2(0f, 1f), new Vector2(28f, -144f));
            folk.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f); // белые лампы под потолком
            toast = MenuUi.Heading(root, "Done", string.Empty, 32, TextAnchor.UpperCenter, Vector2.zero, new Vector2(1000f, 110f), MenuUi.TitleColor);
            Pin(toast.gameObject, new Vector2(0.5f, 1f), new Vector2(0f, -206f));
            work.Changed += OnChanged;
            work.Finished += OnFinished;
            work.Crafted += OnCrafted;
            work.Healed += OnHealed;
            work.Learned += OnLearned;
            probe.Trader.Arrived += OnTrader;
            probe.Broadcast.VisitorArrived += OnVisitor;
            probe.Broadcast.VisitorLeft += OnVisitorLeft;
            probe.Broadcast.BroadcastStopped += OnSilence;
            probe.Broadcast.Changed += OnAir;
            probe.Radio.Changed += OnAir;
            probe.Radio.Signal += OnSignal;
            probe.Radio.Finished += OnSignalDone;
            probe.Survivors.SurvivorLeft += OnLeft;
            probe.Changed += Hide;
            probe.Rebuilt += OnChanged;
        }

        private void OnDestroy()
        {
            work.Changed -= OnChanged;
            work.Finished -= OnFinished;
            work.Crafted -= OnCrafted;
            work.Healed -= OnHealed;
            work.Learned -= OnLearned;
            probe.Trader.Arrived -= OnTrader;
            probe.Broadcast.VisitorArrived -= OnVisitor;
            probe.Broadcast.VisitorLeft -= OnVisitorLeft;
            probe.Broadcast.BroadcastStopped -= OnSilence;
            probe.Broadcast.Changed -= OnAir;
            probe.Radio.Changed -= OnAir;
            probe.Radio.Signal -= OnSignal;
            probe.Radio.Finished -= OnSignalDone;
            probe.Survivors.SurvivorLeft -= OnLeft;
            probe.Changed -= Hide;
            probe.Rebuilt -= OnChanged;
        }

        private static void Pin(GameObject go, Vector2 corner, Vector2 at)
        {
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = at;
        }

        private void OnChanged() => stale = true;

        // ---------- Нажатие ----------

        /// <summary>Нажали не на человека: порода, шахта, раскопка или комната.</summary>
        public void Tap(Vector2 screen)
        {
            Ray ray = cam.ScreenPointToRay(screen);
            Vector3 at = ray.origin + ray.direction * (-ray.origin.z / ray.direction.z); // передний срез, z = 0
            int floor = Mathf.CeilToInt(-at.y / BunkerSize.Storey);
            if (floor < 1 || floor > BunkerSize.Floors || Mathf.Abs(at.x) > BunkerSize.Reach)
            {
                Hide();
                return;
            }
            if (Mathf.Abs(at.x) < BunkerSize.LiftHalf + 0.3f)
            {
                if (floor > probe.Grid.Depth)
                {
                    Choose(null, true);
                }
                else
                {
                    Hide();
                }
                return;
            }
            int place = Mathf.Clamp(Mathf.FloorToInt((Mathf.Abs(at.x) - BunkerSize.LiftHalf) / BunkerSize.Step), 0, BunkerSize.Places / 2 - 1);
            BunkerCell room = probe.Grid.Cell(floor, at.x < 0f ? BunkerSize.Places / 2 - place : BunkerSize.Places / 2 + 1 + place);
            Collect(room);
            Choose(room, false);
        }

        /// <summary>Накопилась еда или вода — забрать сразу, подходить никому не нужно.</summary>
        private void Collect(BunkerCell room)
        {
            foreach ((CraftRecipe recipe, int count) in work.CollectCrafts(room))
            {
                Fly(room, recipe.output, count);
                toastUntil = 0f; // «нажми, чтобы забрать» больше не нужно
            }
            if (work.CraftsOf(room).Find(c => c.Ready) is { Active: true } left) // на складе нет места
            {
                Say(UiFormat.FullText(left.Recipe.output).Replace('\n', ' '));
            }
            BunkerYield yield = work.YieldOf(room);
            if (yield.Ready <= 0)
            {
                return;
            }
            int added = work.Collect(room);
            if (added <= 0)
            {
                Say(UiFormat.FullText(yield.Item).Replace('\n', ' '));
                return;
            }
            Fly(room, yield.Item, added);
        }

        /// <summary>Значок «+N» улетает вверх: забрали.</summary>
        private void Fly(BunkerCell room, ItemData item, int count)
        {
            Bubble fly = NewBubble(item);
            fly.At = BubbleAt(room) + Vector3.down * (0.55f * flying.Count(f => Time.unscaledTime - f.Born < 0.1f)); // забрали сразу два — один под другим
            fly.Count.text = "+" + count;
            fly.Born = Time.unscaledTime;
            flying.Add(fly);
            nextText = 0f;
        }

        private void Say(string text)
        {
            toast.text = text;
            toastUntil = Time.unscaledTime + ToastTime;
        }

        public void Choose(BunkerCell one, bool lift)
        {
            cell = one;
            shaft = lift;
            card.SetActive(Chosen);
            stale = true;
        }

        public void Hide()
        {
            Choose(null, false);
            Close();
        }

        /// <summary>Закрыть верхнее: сначала окно, потом карточку. false — закрывать нечего.</summary>
        public bool Back()
        {
            if (IsOpen)
            {
                if (Picks)
                {
                    picker.Close();
                }
                else if (Signals)
                {
                    air.Close();
                }
                else if (Trades)
                {
                    ((IEscapeWindow)shop).Escape();
                }
                else if (Makes)
                {
                    ((IEscapeWindow)bench).Escape(); // сначала вопрос о разборке, потом само окно
                }
                Close();
                return true;
            }
            bool had = HasCard;
            Hide();
            return had;
        }

        private void Close()
        {
            live.Clear();
            airs = false;
            if (window != null)
            {
                window.SetActive(false);
                Destroy(window);
                window = null;
            }
        }

        // ---------- Карточка ----------

        private void Fill()
        {
            BunkerJob job = JobHere();
            bool can;
            int places = Room ? work.PlacesOf(cell) : 0;
            Arrange(places > 0, Room && work.Crafts(cell.kind), Room && job == null ? ExtraText() : null);
            if (places > 0)
            {
                MenuUi.SetButtonText(people, Loc.Format("ui.bunker.work.people", work.WorkersOf(cell).Count, places));
            }
            if (job != null)
            {
                string room = job.Building ? Loc.Get(RoomKey(job.kind)) : null;
                title.text = job.Building ? Loc.Format(job.upgrade ? "ui.bunker.up.now" : "ui.bunker.build.now", room) : shaft ? Loc.Format("ui.bunker.dig.shaft", probe.Grid.Depth + 1) : Loc.Get("ui.bunker.dig.rock");
                string left = Loc.Format("ui.bunker.dig.left", UiFormat.Duration(work.Left(job)), Mathf.FloorToInt(work.Share(job) * 100f));
                line.text = job.Building ? left : left + "\n" + Loc.Format("ui.bunker.dig.now", string.Join(", ", job.crew.Select(id => probe.WalkerOf(id)?.Title)));
                MenuUi.SetButtonText(act, Loc.Get(job.Building ? "ui.bunker.cancel.start" : "ui.bunker.dig.recall"));
                can = true;
            }
            else if (Room)
            {
                title.text = Loc.Format("ui.bunker.up.title", Loc.Get(RoomKey(cell.kind)), cell.level);
                List<BunkerCell> group = probe.Grid.Group(cell);
                string current = cell.kind == "generator" ? Loc.Format("ui.bunker.power.gives", work.Rules.PowerOf(cell.level, group.Count)) : Loc.Format("ui.bunker.power.uses", work.UseOf(cell.kind) * group.Count);
                float helped = places > 0 ? work.WorkBonus(cell) : 0f;
                current += helped > 0f ? " · " + Loc.Format("ui.bunker.work.bonus", Mathf.RoundToInt(helped * 100f)) : string.Empty;
                current += work.IsTop(cell) ? " · " + Loc.Get("ui.bunker.up.top") : string.Empty;
                string more = !probe.Grid.Kit.merging.Contains(cell.kind) ? string.Empty
                    : group.Count == 1 && probe.Grid.HasTwin(cell, cell.kind) ? Loc.Get("ui.bunker.merge.level")
                    : group.Count > 1 ? Loc.Format("ui.bunker.merge.have", group.Count, MergeText(cell.kind, group.Count)) : Loc.Format("ui.bunker.merge.tip", MergeText(cell.kind, 2));
                BunkerYield yield = work.YieldOf(cell);
                (int things, int food, int water, int ammo) = work.StoreRoom();
                string use = cell.kind == "infirmary" ? Ward(ref more)
                    : work.Teaches(cell.kind) ? Lessons(ref more)
                    : cell.kind == "trade" ? Visit()
                    : cell.kind == "radio" ? Air()
                    : cell.kind is "living" or "command" ? Beds()
                    : yield.Active ? Loc.Format("ui.bunker.yield.now", Loc.Get(yield.Item.nameKey), UiFormat.Tenth(yield.PerHour), yield.Ready, yield.Room) + "\n"
                    : work.Crafts(cell.kind) ? Orders(ref more)
                    : cell.kind == "storage" ? Loc.Format("ui.bunker.yield.store", things, food, water, ammo) + "\n" : string.Empty;
                line.text = use + current + "\n" + more;
                MenuUi.SetButtonText(act, Loc.Get("ui.bunker.up.start"));
                can = work.CanUpgrade(cell);
            }
            else if (cell != null && cell.Open)
            {
                title.text = Loc.Get("ui.bunker.build.free");
                line.text = Loc.Get("ui.bunker.build.free_hint");
                MenuUi.SetButtonText(act, Loc.Get("ui.bunker.build.start"));
                can = true;
            }
            else
            {
                int floor, power = 0;
                string why = shaft ? work.WhyNotShaft(out floor, out power) : work.WhyNot(cell, out floor);
                title.text = shaft ? Loc.Format("ui.bunker.dig.shaft", probe.Grid.Depth + 1) : Loc.Get("ui.bunker.dig.rock");
                line.text = why != null ? Loc.Format(why, floor, power)
                    : shaft ? Loc.Format("ui.bunker.dig.shaft_hint", floor, work.Rules.shaftCrew, UiFormat.Duration(work.ShaftMinutes * 60f))
                    : Loc.Format("ui.bunker.dig.rock_hint", UiFormat.Duration(work.Minutes(cell) * 60f));
                MenuUi.SetButtonText(act, Loc.Get("ui.bunker.dig.start"));
                can = why == null;
            }
            act.gameObject.SetActive(can);
        }

        /// <summary>Что делают в комнате: строка на заказ. Два заказа — рассказ об объединении уступает им место.</summary>
        private string Orders(ref string more)
        {
            List<CraftInfo> crafts = work.CraftsOf(cell);
            more = crafts.Count > 1 ? string.Empty : more;
            return crafts.Count == 0 ? Loc.Get("ui.craft.idle") + "\n" : string.Concat(crafts.Select(c => UiFormat.CraftState(c) + "\n"));
        }

        /// <summary>Лазарет: сколько кроватей занято и кому вставать первым, потом заказ.</summary>
        private string Ward(ref string more)
        {
            List<SurvivorState> wounded = work.Wounded;
            int beds = work.BedsOf(cell, cell.level);
            string text = wounded.Count == 0 ? Loc.Format("ui.bunker.care.free", beds)
                : Loc.Format("ui.bunker.care.taken", Mathf.Min(beds, wounded.Count), beds, wounded[0].DisplayName, UiFormat.Time(work.CareLeft(wounded[0])));
            if (work.CraftsOf(cell).Count > 0)
            {
                text += "\n" + Orders(ref more).TrimEnd('\n');
                more = string.Empty;
            }
            return text + "\n";
        }

        private string Lessons(ref string more)
        {
            List<BunkerLesson> lessons = work.LessonsOf(cell);
            more = lessons.Count > 1 ? string.Empty : more;
            if (lessons.Count == 0)
            {
                return Loc.Format("ui.bunker.range.idle", work.Rules.LevelOf(cell.kind, cell.level).trainMaxAim) + "\n";
            }
            return string.Concat(lessons.Select(l => work.Folk.Find(w => w.id == l.who) is { } who
                ? Loc.Format("ui.bunker.range.now", who.DisplayName, who.aim, who.aim + 1, UiFormat.Time(work.LessonLeft(l))) + "\n" : string.Empty));
        }

        private string Visit() => (probe.TraderHere ? Loc.Format(probe.Trades ? "ui.trader.here_bunker" : "ui.bunker.trade.comes", UiFormat.Time(probe.Trader.SecondsToLeave))
            : Loc.Format("ui.trader.away", UiFormat.Time(probe.Trader.SecondsToArrival))) + "\n";

        /// <summary>Надпись на кнопке своего дела комнаты; null — его нет.</summary>
        private string ExtraText() => cell.kind == "infirmary" ? Loc.Format("ui.bunker.care.open", work.Wounded.Count + (GameSession.Instance.IsHeroWounded ? 1 : 0))
            : work.Teaches(cell.kind) ? Loc.Get("ui.bunker.range.teach")
            : cell.kind == "trade" ? Loc.Get("ui.bunker.trade.open")
            : cell.kind == "radio" ? Loc.Get("ui.bunker.air.open") : null;

        private void Special()
        {
            if (cell.kind == "infirmary")
            {
                OpenCare();
            }
            else if (cell.kind == "trade")
            {
                OpenTrade();
            }
            else if (cell.kind == "radio")
            {
                OpenAir();
            }
            else if (work.FreeLane(cell) != null)
            {
                Picker.OpenTrain(cell);
            }
            else
            {
                Say(Loc.Get("ui.bunker.range.full"));
            }
        }

        private string Air()
        {
            RadioEventController radio = probe.Radio;
            string signal = radio.Current != null ? Loc.Format("ui.bunker.air.signal", radio.Title(radio.Current)) : Loc.Format("ui.bunker.air.quiet", UiFormat.Time(radio.SecondsToNextSignal));
            return signal + "\n" + (probe.Broadcast.IsOn ? Loc.Format("ui.bunker.air.calls", UiFormat.Time(probe.Broadcast.SecondsToSignal)) : Loc.Get("ui.bunker.air.silent")) + "\n";
        }

        /// <summary>Сколько кроватей здесь и во всём бункере и всем ли хватает.</summary>
        private string Beds() => Loc.Format("ui.bunker.sleep.room", work.BedsOf(cell, cell.level), work.SleepPlaces, work.Heads) + "\n"
            + (work.OnMats > 0 ? "<color=#E8A06A>" + Loc.Format("ui.bunker.sleep.mats", work.OnMats) + "</color>" : Loc.Format("ui.bunker.sleep.free", work.FreeBeds)) + "\n";

        /// <summary>Рубка связи: вещание, сигналы и гости у гермодвери.</summary>
        public void OpenAir()
        {
            const float row = 124f;
            RadioBroadcast cast = probe.Broadcast;
            RadioEventController radio = probe.Radio;
            SurvivorSettings rules = work.Settings;
            List<SurvivorState> guests = new List<SurvivorState>(cast.Visitors);
            int count = 2 + Mathf.Max(1, guests.Count);
            float view = Mathf.Min(count, 4.5f) * (row + RowGap), height = view + 290f;
            Transform panel = Open(Loc.Get("ui.bunker.room.radio"), Loc.Format(work.FreeBeds > 0 ? "ui.bunker.air.hint" : "ui.bunker.air.no_beds", work.FreeBeds), height, out float top);
            airs = true;
            RectTransform list = List(panel, top, view, count, row);
            string Name(string text) => "<size=30><b>" + text + "</b></size>\n";
            Text Live(int index, bool good, System.Func<string> text, out Transform at)
            {
                Text label = Row(list, index, row, Plate(true, good), text(), out at);
                live.Add((label, text));
                return label;
            }

            int chance = Mathf.RoundToInt(cast.ArrivalChance * 100f);
            string price = Loc.Format("ui.bunker.air.price", rules.fuelPerBroadcast, UiFormat.Tenth(rules.broadcastIntervalHours), GameSession.Instance.CountInStash(rules.fuel));
            Live(0, cast.IsOn, () => Name(Loc.Get("ui.bunker.air.cast")) + (cast.IsOn ? Loc.Format("ui.broadcast.on", UiFormat.Time(cast.SecondsToSignal), chance) : Loc.Format("ui.broadcast.off", chance)) + "\n"
                + (cast.IsOn || cast.HasFuelForBroadcast ? price : "<color=#E8A06A>" + Loc.Get("ui.broadcast.no_fuel") + "</color>"), out Transform first);
            if (cast.IsOn || cast.CanTurnOn)
            {
                RowButton(first, Loc.Get(cast.IsOn ? "ui.bunker.air.off" : "ui.bunker.air.on"), cast.IsOn ? MenuUi.ButtonColor : MenuUi.AccentColor, () =>
                {
                    if (cast.IsOn)
                    {
                        cast.TurnOff();
                    }
                    else
                    {
                        cast.TurnOn();
                    }
                });
            }
            Live(1, radio.IsOffered, () => radio.Current == null ? Name(Loc.Get("ui.bunker.air.signals")) + Loc.Format("ui.radio_event.quiet", UiFormat.Time(radio.SecondsToNextSignal))
                : Name(radio.Title(radio.Current)) + (radio.IsSurvivorAway ? Loc.Format("ui.radio_event.away", UiFormat.Time(radio.SecondsToReturn)) : Loc.Format("ui.radio_event.answer_in", UiFormat.Time(radio.SecondsToAnswer))), out Transform second);
            RowButton(second, Loc.Get(radio.IsOffered ? "ui.bunker.air.answer" : "ui.bunker.air.listen"), radio.IsOffered ? MenuUi.AccentColor : MenuUi.ButtonColor, () =>
            {
                Close();
                air.Open();
            });
            if (guests.Count == 0)
            {
                Row(list, 2, row, Plate(false, false), Name(Loc.Get("ui.bunker.air.door")) + Loc.Get("ui.bunker.air.nobody"), out _);
            }
            for (int i = 0; i < guests.Count; i++)
            {
                SurvivorState who = guests[i];
                Text info = Live(i + 2, work.FreeBeds > 0, () => Name(Loc.Format("ui.bunker.air.guest", who.DisplayName, UiFormat.Time(cast.HoursToLeave(who) * 3600f)))
                    + Loc.Format("ui.survivors.stats", who.strength, who.aim, who.wits, who.endurance), out Transform at);
                info.rectTransform.sizeDelta = new Vector2(Width - 90f - 530f, row - 8f);
                RowButton(at, Loc.Get("ui.survivors.decline"), MenuUi.ButtonColor, () => cast.Decline(who));
                if (cast.CanAccept(who))
                {
                    RowButton(at, Loc.Get("ui.survivors.accept"), MenuUi.AccentColor, () => cast.Accept(who), 250f);
                }
            }
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(0f, -height * 0.5f + 68f), new Vector2(360f, 84f), Close, null, 34);
        }

        /// <summary>Торговля: из карточки поста или нажатием на самого торговца.</summary>
        public void OpenTrade()
        {
            if (probe.Trades)
            {
                shop.Open();
            }
            else
            {
                Say(Visit().Trim());
            }
        }

        /// <summary>Раненые: Вилли лечат сразу за бинт, остальные лежат.</summary>
        private void OpenCare()
        {
            List<SurvivorState> wounded = work.Wounded;
            GameSession session = GameSession.Instance;
            bool hero = session.IsHeroWounded;
            int count = wounded.Count + 1;
            float view = Mathf.Min(count, 5.4f) * (RowHeight + RowGap), height = view + 290f;
            BunkerCell ward = cell;
            Transform panel = Open(Loc.Get("ui.bunker.care.title"), Loc.Format("ui.bunker.care.hint", work.BedsOf(ward, ward.level), UiFormat.Tenth(1f / work.HealFactor)), height, out float top);
            RectTransform list = List(panel, top, view, count, RowHeight);
            string Name(string who) => "<size=30><b>" + who + "</b></size>\n";
            HealCheck check = work.CanHealHero;
            List<ItemStack> cost = work.Rules.LevelOf(ward.kind, ward.level).heroHealCost;
            string state = !hero ? Loc.Get("ui.bunker.care.hero_fine")
                : Loc.Format("ui.wound.infirmary", Mathf.RoundToInt(session.HeroHealth), Mathf.RoundToInt(session.HeroMaxHealth), UiFormat.Time(session.HeroRecoverySeconds(work.HealFactor)))
                    + "\n" + (check == HealCheck.NotEnoughResources ? "<color=#E8A06A>" + Lack(cost) + "</color>" : UiFormat.Cost(cost, session));
            Row(list, 0, RowHeight, Plate(hero, hero), hero ? state : Name(Loc.Get("ui.bunker.care.hero")) + state, out Transform first);
            if (check == HealCheck.Ok)
            {
                RowButton(first, Loc.Get("ui.bunker.care.heal"), MenuUi.AccentColor, () =>
                {
                    work.HealHero();
                    OpenCare();
                });
            }
            for (int i = 0; i < wounded.Count; i++)
            {
                string job = UiFormat.BunkerJob(work, wounded[i]);
                Row(list, i + 1, RowHeight, Plate(true, work.InBed(wounded[i])), Name(wounded[i].DisplayName) + char.ToUpper(job[0]) + job.Substring(1), out _);
            }
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(0f, -height * 0.5f + 68f), new Vector2(360f, 84f), Close, null, 34);
        }

        /// <summary>
        /// Карточка шире, когда у комнаты есть люди; «Люди» и «Делать» стоят друг над другом, своё дело комнаты — под «Улучшить».
        /// </summary>
        private void Arrange(bool staff, bool crafts, string special)
        {
            extra.gameObject.SetActive(special != null);
            if (special != null)
            {
                MenuUi.SetButtonText(extra, special);
            }
            people.gameObject.SetActive(staff);
            make.gameObject.SetActive(crafts);
            MenuUi.SetButtonText(make, Loc.Get("ui.bunker.craft.open"));
            float wide = staff || crafts ? 140f : 0f;
            ((RectTransform)card.transform).sizeDelta = new Vector2(CardWidth + wide * 2f, CardHeight);
            void Put(Component what, float x, float y) => ((RectTransform)what.transform).anchoredPosition = new Vector2(x, y);
            Put(title, -170f - wide, 62f);
            Put(line, -170f - wide, -22f);
            Put(act, 330f + wide, special != null ? 48f : 0f);
            ((RectTransform)act.transform).sizeDelta = new Vector2(270f, special != null ? 84f : 96f);
            Put(extra, 330f + wide, -48f);
            Put(help, 506f + wide, 0f);
            Put(people, 195f, staff && crafts ? 45f : 0f);
            Put(make, 195f, staff && crafts ? -45f : 0f);
        }

        private void Act()
        {
            BunkerJob job = JobHere();
            if (job is { Building: true })
            {
                OpenCancel(job);
            }
            else if (job != null)
            {
                work.Recall(job);
            }
            else if (Room)
            {
                OpenUpgrade();
            }
            else if (cell != null && cell.Open)
            {
                OpenRooms();
            }
            else
            {
                crew.Clear();
                OpenCrew();
            }
        }

        private bool Room => cell != null && cell.Open && !string.IsNullOrEmpty(cell.kind);
        private BunkerJob JobHere() => shaft || cell == null ? work.At(Place) : work.At(cell);
        private string MergeText(string kind, int count) => Loc.Format("ui.bunker.merge." + kind, Mathf.RoundToInt(kind == "living" ? work.BedroomMood(count) : work.Rules.Merge(count) * 100f));

        // ---------- Окна ----------

        private Transform Open(string heading, string hint, float height, out float top)
        {
            Close();
            Canvas canvas = MenuUi.CreateCanvas(transform, "BunkerWindow", 40);
            window = canvas.gameObject;
            MenuUi.Dim(canvas.transform);
            GameObject panel = MenuUi.Panel(canvas.transform, "Panel", new Vector2(Width, height));
            panel.GetComponent<UiWindowFit>().Wide = true;
            MenuUi.Title(panel.transform, heading, 800f);
            top = height * 0.5f - 74f;
            Text note = MenuUi.Label(panel.transform, "Hint", hint, 26, TextAnchor.UpperCenter, new Vector2(0f, top - 32f), new Vector2(Width - 90f, 64f), MenuUi.DimTextColor);
            note.verticalOverflow = VerticalWrapMode.Overflow;
            top -= 76f;
            return panel.transform;
        }

        private static RectTransform List(Transform panel, float top, float height, int count, float row)
        {
            var go = new GameObject("List", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            go.transform.SetParent(panel, false);
            go.GetComponent<Image>().color = Color.clear; // принимает прокрутку и свайпы
            MenuUi.Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, top), new Vector2(Width - 90f, height));
            var list = (RectTransform)new GameObject("Rows", typeof(RectTransform)).transform;
            list.SetParent(go.transform, false);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.sizeDelta = new Vector2(0f, count * (row + RowGap));
            list.anchoredPosition = Vector2.zero;
            var scroll = go.GetComponent<ScrollRect>();
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42f;
            return list;
        }

        private static Text Row(RectTransform list, int index, float height, Color color, string text, out Transform row)
        {
            var go = new GameObject("Row_" + index, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(list, false);
            var plate = go.GetComponent<Image>();
            plate.color = color;
            plate.raycastTarget = false;
            UiSkin.Set(plate, UiPlate.Kind.Row, 5f, false);
            MenuUi.Rect(go, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -index * (height + RowGap)), new Vector2(Width - 90f, height));
            Text info = MenuUi.Label(go.transform, "Info", text, 24, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one);
            info.supportRichText = true;
            MenuUi.Rect(info.gameObject, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(Width - 90f - 290f, height - 8f));
            row = go.transform;
            return info;
        }

        private static void RowButton(Transform row, string text, Color color, UnityEngine.Events.UnityAction click, float shift = 0f)
        {
            Button button = MenuUi.Button(row, "Choose", text, Vector2.zero, new Vector2(236f, 78f), click, color, 30);
            MenuUi.Rect(button.gameObject, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f - shift, 0f), new Vector2(236f, 78f));
        }

        private Color Plate(bool can, bool good) => !can ? new Color(0.15f, 0.145f, 0.135f, 1f) : good ? new Color(0.2f, 0.29f, 0.2f, 1f) : new Color(0.22f, 0.25f, 0.27f, 1f);

        /// <summary>Кто будет копать: выбирает игрок, самых сильных игра только советует.</summary>
        private void OpenCrew()
        {
            int least = shaft ? work.Rules.shaftCrew : 1, most = work.Rules.mostCrew;
            List<BunkerWalker> people = probe.People.Where(w => probe.IsResident(w) && !w.Who.IsAway).OrderBy(w => !w.CanDig || work.Digs(w.Who) || work.Learns(w.Who)).ThenByDescending(w => w.Who.strength).ToList();
            float view = Mathf.Min(people.Count, 5.4f) * (RowHeight + RowGap), height = view + 290f;
            float shown = window != null ? window.GetComponentInChildren<ScrollRect>().content.anchoredPosition.y : 0f;
            Transform panel = Open(Loc.Get("ui.bunker.dig.crew_title"), Loc.Format("ui.bunker.dig.crew_hint", least, most), height, out float top);
            RectTransform list = List(panel, top, view, people.Count, RowHeight);
            for (int i = 0; i < people.Count; i++)
            {
                SurvivorState who = people[i].Who;
                bool learns = work.Learns(who), busy = work.Digs(who) || learns, can = people[i].CanDig && !busy, taken = crew.Contains(who), advised = can && i < least;
                string name = "<size=30><b>" + people[i].Title + "</b></size>" + (advised ? "   <color=#9EE08A>" + Loc.Get("ui.bunker.dig.advice") + "</color>" : string.Empty);
                string works = work.WorkCell(who) is { } place ? " · " + Loc.Format("ui.bunker.dig.returns", Loc.Get(work.TitleOf(place))) : string.Empty;
                string state = busy ? Loc.Get(learns ? "ui.bunker.range.busy" : "ui.bunker.dig.busy") : who.IsInjuredNow ? UiFormat.BunkerJob(work, who) : !can ? Loc.Get("ui.bunker.dig.cannot") : Loc.Format("ui.bunker.dig.value", who.strength, Mathf.RoundToInt(work.Rules.SpeedOf(who) * 100f)) + works;
                Row(list, i, RowHeight, Plate(can, taken), name + "\n" + state, out Transform row);
                if (can && (taken || crew.Count < most))
                {
                    RowButton(row, Loc.Get(taken ? "ui.bunker.dig.picked" : "ui.bunker.dig.pick"), taken ? Picked : MenuUi.ButtonColor, () =>
                    {
                        if (!crew.Remove(who))
                        {
                            crew.Add(who);
                        }
                        OpenCrew();
                    });
                }
            }
            list.anchoredPosition = new Vector2(0f, shown);
            float bottom = -height * 0.5f + 68f;
            bool ready = crew.Count >= least;
            float minutes = shaft ? work.ShaftMinutes : cell != null ? work.Minutes(cell) : 0f;
            MenuUi.Label(panel, "Time", ready ? Loc.Format("ui.bunker.dig.time", UiFormat.Duration(minutes * 60f / work.Rules.SpeedOf(crew))) : Loc.Format("ui.bunker.dig.more", least - crew.Count),
                28, TextAnchor.MiddleLeft, new Vector2(-285f, bottom), new Vector2(520f, 80f));
            Button go = MenuUi.Button(panel, "Go", Loc.Get("ui.bunker.dig.start"), new Vector2(130f, bottom), new Vector2(270f, 84f), () =>
            {
                if (shaft ? work.DigShaft(crew) : work.Dig(cell, crew))
                {
                    Close();
                }
            }, MenuUi.AccentColor, 34);
            go.interactable = ready;
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(425f, bottom), new Vector2(270f, 84f), Close, null, 34);
        }

        /// <summary>Что построить на свободном месте.</summary>
        private void OpenRooms()
        {
            const float row = 124f;
            List<BunkerRules.RoomRule> rooms = work.Rules.rooms.FindAll(r => !r.given);
            float view = Mathf.Min(rooms.Count, 4.5f) * (row + RowGap), height = view + 290f;
            Transform panel = Open(Loc.Get("ui.bunker.build.title"), Loc.Format("ui.bunker.build.hint", work.PowerHave - work.PowerUsed) + Probe(), height, out float top);
            RectTransform list = List(panel, top, view, rooms.Count, row);
            for (int i = 0; i < rooms.Count; i++)
            {
                BunkerRules.RoomRule rule = rooms[i];
                int have = work.CountOf(rule.kind);
                string why = work.WhyNotBuild(cell, rule.kind, out int need, out int free);
                List<ItemStack> cost = work.Stacks(rule.cost);
                string lack = why == null ? Lack(cost) : string.Empty;
                bool can = why == null && lack.Length == 0;
                string name = "<size=30><b>" + Loc.Get(RoomKey(rule.kind)) + "</b></size>" + (have > 0 ? "   " + Loc.Format("ui.bunker.build.have", have) : string.Empty);
                bool source = rule.kind == "generator";
                string price = why == null ? Loc.Format(source ? "ui.bunker.build.cost_gives" : "ui.bunker.build.cost", UiFormat.Cost(cost, GameSession.Instance), UiFormat.Duration(rule.minutes * 60f), source ? work.Rules.PowerOf(work.LevelOf(rule.kind), 1) : rule.power)
                    : "<color=#E8A06A>" + Loc.Format(why, need, free) + "</color>";
                // Чего не хватает и где искать, важнее рассказа о комнате
                string about = lack.Length > 0 ? "<color=#E8A06A>" + lack + "</color>" : Loc.Get("ui.bunker.what." + rule.kind);
                Row(list, i, row, Plate(can, false), name + "\n" + about + "\n" + price, out Transform at);
                if (can)
                {
                    RowButton(at, Loc.Get("ui.bunker.build.start"), MenuUi.AccentColor, () =>
                    {
                        if (work.Build(cell, rule.kind))
                        {
                            Close();
                        }
                    });
                }
            }
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(0f, -height * 0.5f + 68f), new Vector2(360f, 84f), Close, null, 34);
            MenuUi.Button(panel, "HelpRooms", "?", new Vector2(240f, -height * 0.5f + 68f), new Vector2(84f, 84f), Explain, null, 44);
        }

        private string Probe() => work.Hurry > 1f ? "\n" + Loc.Format("ui.bunker.build.probe", Mathf.RoundToInt(work.Hurry)) : string.Empty;

        /// <summary>Чего не хватает до цены и в каких рейдах это искать; пусто — всего хватает.</summary>
        private string Lack(List<ItemStack> cost) => UiFormat.Missing(cost, GameSession.Instance, probe.Sources);

        /// <summary>Отменить стройку: вещи вернутся, время пропадёт, поэтому переспрашиваем.</summary>
        private void OpenCancel(BunkerJob job)
        {
            const float height = 430f;
            Transform panel = Open(Loc.Get("ui.bunker.cancel.title"), string.Empty, height, out float top);
            MenuUi.Label(panel, "Text", Loc.Format("ui.bunker.cancel.text", Things(job.paid)), 30, TextAnchor.UpperCenter, new Vector2(0f, top - 20f), new Vector2(Width - 130f, 130f));
            float bottom = -height * 0.5f + 68f;
            MenuUi.Button(panel, "Go", Loc.Get("ui.bunker.cancel.start"), new Vector2(-180f, bottom), new Vector2(330f, 84f), () =>
            {
                work.Cancel(job);
                Close();
            }, MenuUi.AccentColor, 34);
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(180f, bottom), new Vector2(330f, 84f), Close, null, 34);
        }

        /// <summary>Улучшить комнату: что станет лучше, цена и время. Объединённые улучшаются вместе.</summary>
        private void OpenUpgrade()
        {
            const float height = 620f;
            int next = cell.level + 1, count = probe.Grid.Group(cell).Count;
            Transform panel = Open(Loc.Format("ui.bunker.up.window", Loc.Get(RoomKey(cell.kind))), Probe().Trim(), height, out float top);
            string gain = cell.kind == "generator" ? Loc.Format("ui.bunker.up.power", work.PowerHave, work.PowerWith(cell, next)) : Loc.Get("ui.bunker.up." + cell.kind);
            BunkerYield now = work.YieldOf(cell), then = work.YieldOf(cell, next);
            if (now.Active)
            {
                gain = Loc.Format("ui.bunker.up.yield", Loc.Get(now.Item.nameKey), UiFormat.Tenth(now.PerHour), UiFormat.Tenth(then.PerHour));
            }
            else if (cell.kind == "storage")
            {
                gain = Loc.Format("ui.bunker.up.store", work.StoreRoom().things, work.StoreRoom(cell, next).things);
            }
            else if (cell.kind == "workshop")
            {
                gain = Loc.Format("ui.bunker.up.recipes", work.Rules.Room(cell.kind).building.recipes.Count(r => r.minLevel == next));
            }
            else if (cell.kind == "infirmary")
            {
                gain = Loc.Format("ui.bunker.up.beds", work.BedsOf(cell, cell.level), work.BedsOf(cell, next), UiFormat.Tenth(1f / work.HealFactor), UiFormat.Tenth(1f / work.Rules.LevelOf(cell.kind, next).injuryTimeFactor));
            }
            else if (work.Teaches(cell.kind))
            {
                gain = Loc.Format("ui.bunker.up.aim", work.Rules.LevelOf(cell.kind, cell.level).trainMaxAim, work.Rules.LevelOf(cell.kind, next).trainMaxAim);
            }
            else if (cell.kind == "radio")
            {
                gain = Loc.Format("ui.bunker.up.air", Mathf.RoundToInt(work.Settings.ArrivalChance(cell.level) * 100f), Mathf.RoundToInt(work.Settings.ArrivalChance(next) * 100f));
            }
            List<ItemStack> cost = work.Stacks(work.Rules.UpgradeCost(cell.kind, next, count));
            string lack = Lack(cost);
            int opens = cell.kind == "generator" ? work.Rules.FloorFor(next) : 0;
            gain += opens > 0 ? "\n" + Loc.Format("ui.bunker.up.floor", opens) : string.Empty;
            string text = "<size=34><b>" + Loc.Format("ui.bunker.up.levels", cell.level, next) + "</b></size>\n" + gain + "\n" + (count > 1 ? Loc.Format("ui.bunker.up.group", count) + "\n" : string.Empty)
                + "\n" + UiFormat.Cost(cost, GameSession.Instance) + " · " + UiFormat.Duration(work.Rules.UpgradeMinutes(cell.kind, next) * 60f)
                + (lack.Length > 0 ? "\n<color=#E8A06A>" + lack + "</color>" : string.Empty);
            MenuUi.Label(panel, "Text", text, 30, TextAnchor.UpperCenter, new Vector2(0f, top - 140f), new Vector2(Width - 130f, 290f)).supportRichText = true;
            float bottom = -height * 0.5f + 68f;
            MenuUi.Button(panel, "Go", Loc.Get("ui.bunker.up.start"), new Vector2(-180f, bottom), new Vector2(330f, 84f), () =>
            {
                if (work.Upgrade(cell))
                {
                    Close();
                }
            }, MenuUi.AccentColor, 34).interactable = lack.Length == 0;
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(180f, bottom), new Vector2(330f, 84f), Close, null, 34);
        }

        /// <summary>«?»: у породы — про раскопки, у комнаты — про ток, объединение и улучшение.</summary>
        private void Explain()
        {
            if (Room && cell.kind is "infirmary" or "range" or "trade" or "radio" or "living" or "command")
            {
                ExplainRoom();
                return;
            }
            ExplainAll();
        }

        /// <summary>У этих комнат свой рассказ, про ток и объединение — следующей кнопкой.</summary>
        private void ExplainRoom()
        {
            const float height = 720f;
            Transform panel = Open(Loc.Get(RoomKey(cell.kind)), string.Empty, height, out float top);
            MenuUi.Label(panel, "Text", Loc.Get("ui.bunker.help." + (cell.kind == "command" ? "living" : cell.kind)), 28, TextAnchor.UpperLeft, new Vector2(0f, top + 30f - (height - 280f) * 0.5f), new Vector2(Width - 130f, height - 280f));
            float bottom = -height * 0.5f + 68f;
            MenuUi.Button(panel, "More", Loc.Get("ui.bunker.build.help_title"), new Vector2(-210f, bottom), new Vector2(390f, 84f), ExplainAll, null, 34);
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(210f, bottom), new Vector2(390f, 84f), Close, null, 34);
        }

        private void ExplainAll()
        {
            bool rooms = cell != null && cell.Open;
            string topic = rooms ? "ui.bunker.build.help" : "ui.bunker.dig.help";
            float height = rooms ? 960f : 720f;
            Transform panel = Open(Loc.Get(topic + "_title"), string.Empty, height, out float top);
            MenuUi.Label(panel, "Text", Loc.Get(topic), 28, TextAnchor.UpperLeft, new Vector2(0f, top + 30f - (height - 280f) * 0.5f), new Vector2(Width - 130f, height - 280f));
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(0f, -height * 0.5f + 68f), new Vector2(360f, 84f), Close, null, 34);
        }

        private string RoomKey(string kind) => probe.Grid.Kit.Find(kind, 1).title;

        private static string Things(List<BunkerRules.Price> list) => string.Join(", ", list.Select(p => Loc.Get("item." + p.item + ".name") + " " + p.count));

        // ---------- Метки и плашка ----------

        private void OnFinished(BunkerJob job)
        {
            string loot = Things(work.LootOf(job));
            BunkerCell done = probe.Grid.Cell(job.place);
            int together = job.Building ? probe.Grid.Group(done).Count : 1;
            Say(job.upgrade ? Loc.Format("ui.bunker.up.done", Loc.Get(RoomKey(job.kind)), done.level)
                : together > 1 ? Loc.Format("ui.bunker.merge.done", Loc.Get(RoomKey(job.kind)), MergeText(job.kind, together))
                : job.Building ? Loc.Format("ui.bunker.build.done", Loc.Get(RoomKey(job.kind)))
                : job.Shaft ? Loc.Format("ui.bunker.dig.done_shaft", probe.Grid.Depth, loot) : Loc.Format("ui.bunker.dig.done", loot));
        }

        private void OnCrafted(CraftInfo craft) => Say(Loc.Format("ui.bunker.craft.done", UiFormat.CraftName(craft.Recipe), craft.Count));

        private void OnHealed(SurvivorState who) => Say(Loc.Format("ui.bunker.care.healed", who.DisplayName));

        private void OnLearned(SurvivorState who) => Say(Loc.Format("ui.bunker.range.done", who.DisplayName, who.aim));

        private void OnTrader()
        {
            if (probe.TraderHere)
            {
                Say(Loc.Format("ui.bunker.trade.arrived", UiFormat.Time(probe.Trader.SecondsToLeave)));
            }
        }

        private void OnVisitor(string who) => Say(Loc.Format("ui.bunker.air.came", who));

        private void OnVisitorLeft(string who) => Say(Loc.Format("ui.survivors.visitor_left", who));

        private void OnSilence() => Say(Loc.Get("ui.bunker.air.stopped"));

        private void OnSignal(RadioEventData data) => Say(Loc.Format("ui.bunker.air.caught", probe.Radio.Title(data)));

        private void OnSignalDone(RadioEventLog log)
        {
            if (!log.missed)
            {
                Say(probe.Radio.LogText(log));
            }
        }

        private void OnLeft(string who) => Say(Loc.Format("ui.bunker.sleep.left", who));

        private void OnAir()
        {
            if (airs)
            {
                OpenAir();
            }
        }

        /// <summary>Где сейчас копают, строят, делают вещи и можно копать.</summary>
        private void Collect()
        {
            stale = false;
            int used = work.PowerUsed, have = work.PowerHave;
            power.text = Loc.Format("ui.bunker.power", used, have);
            power.color = used >= have ? new Color(1f, 0.55f, 0.35f) : MenuUi.TitleColor;
            if (Chosen)
            {
                Choose(cell, shaft); // клетка могла стать комнатой, шахта — опуститься
                stale = false;
            }
            var wanted = new Dictionary<string, (Vector3 at, BunkerJob job, BunkerCell bench, BunkerLesson lesson)>();
            foreach (BunkerCell one in probe.Grid.Cells)
            {
                BunkerJob job = work.At(one.Id);
                BunkerCell making = job == null && work.CraftAt(one) is { Active: true, Ready: false } ? one : null;
                BunkerLesson lesson = job == null ? work.LessonIn(one) : null;
                if (job != null || making != null || lesson != null || !one.Open && work.WhyNot(one, out _) == null)
                {
                    wanted[one.Id] = (new Vector3(BunkerSize.X(one.place), BunkerSize.Y(one.floor) + BunkerSize.RoomH - (one.Open ? 0.7f : 0.05f), 0f), job, making, lesson);
                }
            }
            string shaftId = BunkerWork.ShaftId(probe.Grid.Depth + 1);
            BunkerJob down = work.At(shaftId);
            if (probe.Grid.Depth < BunkerSize.Floors && (down != null || work.WhyNotShaft(out _, out _) == null))
            {
                wanted[shaftId] = (new Vector3(0f, BunkerSize.Y(probe.Grid.Depth + 1) + (down != null ? -0.35f : 2.2f), 0f), down, null, null);
            }
            foreach (string id in marks.Keys.ToList())
            {
                if (!wanted.TryGetValue(id, out var still) || still.job != marks[id].Job || still.bench != marks[id].Bench || still.lesson != marks[id].Lesson)
                {
                    Destroy(marks[id].Root.gameObject);
                    marks.Remove(id);
                }
            }
            foreach (var pair in wanted)
            {
                if (!marks.TryGetValue(pair.Key, out Mark mark))
                {
                    marks[pair.Key] = mark = NewMark(pair.Value.job, pair.Value.bench, pair.Value.lesson);
                }
                mark.At = pair.Value.at;
            }
        }

        private Mark NewMark(BunkerJob job, BunkerCell making, BunkerLesson lesson)
        {
            var mark = new Mark { Job = job, Bench = making, Lesson = lesson };
            bool timed = job != null || making != null || lesson != null;
            mark.Label = MenuUi.Heading(board, "Mark", Loc.Get("ui.bunker.dig.start"), 27, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(300f, 40f), timed ? Color.white : MenuUi.TitleColor);
            mark.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            mark.Root = mark.Label.rectTransform;
            mark.Root.anchorMin = mark.Root.anchorMax = Vector2.zero;
            if (timed)
            {
                foreach (bool full in new[] { false, true })
                {
                    var go = new GameObject(full ? "Bar" : "Groove", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(mark.Root, false);
                    MenuUi.Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(full ? -117f : -120f, -30f), full ? new Vector2(0f, 12f) : new Vector2(240f, 18f));
                    var image = go.GetComponent<Image>();
                    image.raycastTarget = false;
                    image.color = full ? new Color(0.95f, 0.66f, 0.20f) : new Color(0.06f, 0.05f, 0.05f, 0.85f);
                    mark.Bar = full ? image : mark.Bar;
                }
            }
            return mark;
        }

        // ---------- Склад и значки ----------

        private Vector3 BubbleAt(BunkerCell room)
        {
            List<BunkerCell> group = probe.Grid.Group(room);
            return new Vector3((BunkerSize.X(group[0].place) + BunkerSize.X(group[^1].place)) * 0.5f, BunkerSize.Y(room.floor) + 3f, 0f);
        }

        private Bubble NewBubble(ItemData item)
        {
            var go = new GameObject("Bubble", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(board, false);
            var plate = go.GetComponent<Image>();
            plate.color = new Color(0.16f, 0.15f, 0.13f, 0.94f);
            plate.raycastTarget = false;
            UiSkin.Set(plate, UiPlate.Kind.Row, 5f, false);
            var bubble = new Bubble { Root = (RectTransform)go.transform, Fade = go.GetComponent<CanvasGroup>() };
            MenuUi.Rect(go, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 76f));
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(go.transform, false);
            MenuUi.Rect(icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(60f, 60f));
            bubble.Icon = icon.GetComponent<Image>();
            bubble.Icon.sprite = item.icon;
            bubble.Icon.preserveAspect = true;
            bubble.Icon.raycastTarget = false;
            bubble.Count = MenuUi.Heading(go.transform, "Count", string.Empty, 36, TextAnchor.MiddleCenter, new Vector2(33f, 0f), new Vector2(80f, 60f), Color.white);
            return bubble;
        }

        /// <summary>Что лежит на складе и над какими комнатами есть что забрать.</summary>
        private void Count()
        {
            GameSession session = GameSession.Instance;
            string Box(StashBox box) => (session.IsBoxFull(box) ? "<color=#E8A06A>" : "<color=white>") + UiFormat.OfLimit(session.BoxTotal(box), session.BoxCapacity(box)) + "</color>";
            stock.text = Loc.Format("ui.bunker.stock", Box(StashBox.General), Box(StashBox.Food), Box(StashBox.Water));
            SurvivorController life = probe.Survivors;
            string Lasts(ItemData item, int each)
            {
                float hours = life.SupplyHours(item, each);
                return hours < 1f ? "<color=#E8A06A>0</color>" : (hours < 24f ? "<color=#E8A06A>" : "<color=white>") + UiFormat.Duration(hours * 3600f) + "</color>";
            }
            folk.text = work.ForShow ? probe.Clock.ClockText : Loc.Format("ui.bunker.folk", probe.Clock.ClockText, work.Heads, work.SleepPlaces, Lasts(life.Settings.food, life.Settings.foodPerMeal), Lasts(life.Settings.water, life.Settings.waterPerMeal));
            foreach ((Text label, System.Func<string> text) in live)
            {
                label.text = text();
            }
            var ready = new HashSet<string>();
            foreach (BunkerCell room in probe.Grid.Cells)
            {
                if (!room.Open || string.IsNullOrEmpty(room.kind) || probe.Grid.Group(room)[0] != room)
                {
                    continue;
                }
                BunkerYield yield = work.YieldOf(room);
                if (work.Crafts(room.kind) && work.CraftsOf(room).Find(c => c.Ready) is { Active: true } craft)
                {
                    yield = new BunkerYield { Item = craft.Recipe.output, Ready = craft.Count, Room = int.MaxValue };
                }
                if (yield.Ready <= 0)
                {
                    continue;
                }
                ready.Add(room.Id);
                if (!bubbles.TryGetValue(room.Id, out Bubble bubble))
                {
                    bubbles[room.Id] = bubble = NewBubble(yield.Item);
                }
                bubble.Icon.sprite = yield.Item.icon;
                bubble.At = BubbleAt(room);
                bubble.Count.text = yield.Ready.ToString();
                bubble.Count.color = yield.Ready >= yield.Room ? new Color(1f, 0.62f, 0.35f) : Color.white; // полно: дальше не копится
            }
            foreach (string id in bubbles.Keys.ToList())
            {
                if (!ready.Contains(id))
                {
                    Destroy(bubbles[id].Root.gameObject);
                    bubbles.Remove(id);
                }
            }
        }

        /// <summary>Поставить надпись над точкой мира; metres — ширина в метрах, чтобы издали соседние не слипались.</summary>
        private void Follow(RectTransform plate, Vector3 at, float metres, float width, float least, float most)
        {
            Vector3 screen = cam.WorldToScreenPoint(at);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(board, screen, under.renderMode == RenderMode.ScreenSpaceOverlay ? null : cam, out Vector2 to);
            plate.localPosition = to;
            float metre = Mathf.Abs(cam.WorldToScreenPoint(at + Vector3.right).x - screen.x) / under.scaleFactor;
            plate.localScale = Vector3.one * Mathf.Clamp(metre * metres / width, least, most);
        }

        /// <summary>Зовущая надпись: над комнатой или, если комнаты нет, над гермодверью.</summary>
        private void Call(int index, bool on, string key, string kind)
        {
            BunkerCell room = on && kind != null ? work.First(kind) : null;
            on &= kind == null || room != null;
            callers[index].gameObject.SetActive(on);
            if (on)
            {
                callers[index].text = Loc.Get(key);
                Follow(callers[index].rectTransform, room != null ? BubbleAt(room) : new Vector3(3.3f, 3.05f, 0f), 4.5f, 300f, 0.5f, 1.15f);
            }
        }

        private void LateUpdate()
        {
            bool tick = stale || Time.unscaledTime >= nextText;
            if (tick)
            {
                nextText = Time.unscaledTime + 0.25f;
            }
            if (stale)
            {
                Collect();
            }
            if (tick)
            {
                Count();
            }
            foreach (Bubble bubble in bubbles.Values)
            {
                Follow(bubble.Root, bubble.At, 1.9f, 150f, 0.42f, 1f);
            }
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                float age = (Time.unscaledTime - flying[i].Born) / FlyTime;
                if (age >= 1f)
                {
                    Destroy(flying[i].Root.gameObject);
                    flying.RemoveAt(i);
                    continue;
                }
                Follow(flying[i].Root, flying[i].At + Vector3.up * (age * 0.9f), 1.9f, 150f, 0.42f, 1f);
                flying[i].Fade.alpha = Mathf.Clamp01((1f - age) * 2f);
            }
            Call(0, probe.Trades, "ui.trader.button_here", "trade");
            Call(1, probe.Radio.IsOffered && !work.ForShow, "ui.bunker.air.here", "radio");
            Call(2, probe.Visitors.Count > 0, "ui.bunker.air.at_door", null);
            bool modal = IsOpen;
            card.SetActive(Chosen && !modal);
            if (Chosen && tick)
            {
                Fill();
            }
            foreach (Mark mark in marks.Values)
            {
                Follow(mark.Root, mark.At, 4.5f, 240f, 0.5f, 1.15f); // не шире клетки: на «всей базе» они стоят рядом
                if (mark.Bar != null && tick)
                {
                    CraftInfo craft = mark.Bench != null ? work.CraftAt(mark.Bench) : default;
                    mark.Label.text = mark.Job != null ? UiFormat.Duration(work.Left(mark.Job)) : mark.Lesson != null ? UiFormat.Time(work.LessonLeft(mark.Lesson)) : UiFormat.Time(craft.RemainingSeconds);
                    mark.Bar.rectTransform.sizeDelta = new Vector2(234f * (mark.Job != null ? work.Share(mark.Job) : mark.Lesson != null ? work.LessonShare(mark.Lesson) : craft.Progress), 12f);
                }
            }
            toast.gameObject.SetActive(!modal && Time.unscaledTime < toastUntil);
        }
    }
}
