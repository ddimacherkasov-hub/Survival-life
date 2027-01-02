using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Раскопки и стройка в бункере на экране: метки «Копать», полоска и время над делом, карточка нажатого места, выбор людей,
    /// список комнат, улучшение, ток, рассказ «?» и плашка «готово». Правила и время — <see cref="BunkerWork"/>. Ставит <see cref="BunkerHud"/>.
    /// </summary>
    public class BunkerWorkUi : MonoBehaviour
    {
        private const float CardWidth = 1120f, CardHeight = 178f, Width = 1180f, RowHeight = 100f, RowGap = 10f, ToastTime = 7f;
        private static Color Picked => new Color(0.24f, 0.5f, 0.2f);

        private BunkerProbe probe;
        private BunkerWork work;
        private Camera cam;
        private RectTransform board;
        private Canvas under;
        private GameObject card, window;
        private Text title, line, toast, power;
        private Button act, help;
        private BunkerCell cell;  // нажатая клетка
        private bool shaft;       // нажата шахта
        private float toastUntil;
        private readonly List<SurvivorState> crew = new List<SurvivorState>();
        private readonly Dictionary<string, Mark> marks = new Dictionary<string, Mark>();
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
        }

        public bool IsOpen => window != null;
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
            title = MenuUi.Heading(card.transform, "Title", string.Empty, 36, TextAnchor.MiddleLeft, new Vector2(-170f, 46f), new Vector2(700f, 50f), MenuUi.TitleColor);
            line = MenuUi.Label(card.transform, "Line", string.Empty, 26, TextAnchor.UpperLeft, new Vector2(-170f, -28f), new Vector2(700f, 92f));
            act = MenuUi.Button(card.transform, "Act", string.Empty, new Vector2(330f, 0f), new Vector2(270f, 96f), Act, MenuUi.AccentColor, 34);
            help = MenuUi.Button(card.transform, "Help", "?", new Vector2(506f, 0f), new Vector2(72f, 96f), Explain, null, 44);
            card.SetActive(false);
            power = MenuUi.Heading(root, "Power", string.Empty, 32, TextAnchor.UpperLeft, Vector2.zero, new Vector2(760f, 44f), MenuUi.TitleColor);
            Pin(power.gameObject, new Vector2(0f, 1f), new Vector2(28f, -62f));
            toast = MenuUi.Heading(root, "Done", string.Empty, 32, TextAnchor.UpperCenter, Vector2.zero, new Vector2(1000f, 110f), MenuUi.TitleColor);
            Pin(toast.gameObject, new Vector2(0.5f, 1f), new Vector2(0f, -130f));
            work.Changed += OnChanged;
            work.Finished += OnFinished;
            probe.Changed += Hide;
            probe.Rebuilt += OnChanged;
        }

        private void OnDestroy()
        {
            work.Changed -= OnChanged;
            work.Finished -= OnFinished;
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
            Choose(probe.Grid.Cell(floor, at.x < 0f ? BunkerSize.Places / 2 - place : BunkerSize.Places / 2 + 1 + place), false);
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
                Close();
                return true;
            }
            bool had = HasCard;
            Hide();
            return had;
        }

        private void Close()
        {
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
            if (job != null)
            {
                string room = job.Building ? Loc.Get(RoomKey(job.kind)) : null;
                title.text = job.Building ? Loc.Format(job.upgrade ? "ui.bunker.up.now" : "ui.bunker.build.now", room) : shaft ? Loc.Format("ui.bunker.dig.shaft", probe.Grid.Depth + 1) : Loc.Get("ui.bunker.dig.rock");
                string left = Loc.Format("ui.bunker.dig.left", UiFormat.Duration(job.Left(work.Now)), Mathf.FloorToInt(job.Share(work.Now) * 100f));
                line.text = job.Building ? left : left + "\n" + Loc.Format("ui.bunker.dig.now", string.Join(", ", job.crew.Select(id => probe.WalkerOf(id)?.Title)));
                MenuUi.SetButtonText(act, Loc.Get("ui.bunker.dig.recall"));
                can = !job.Building;
            }
            else if (Room)
            {
                title.text = Loc.Format("ui.bunker.up.title", Loc.Get(RoomKey(cell.kind)), cell.level);
                List<BunkerCell> group = probe.Grid.Group(cell);
                string current = cell.kind == "generator" ? Loc.Format("ui.bunker.power.gives", work.Rules.PowerOf(cell.level, group.Count)) : Loc.Format("ui.bunker.power.uses", work.UseOf(cell.kind) * group.Count);
                current += work.IsTop(cell) ? " · " + Loc.Get("ui.bunker.up.top") : string.Empty;
                string more = !probe.Grid.Kit.merging.Contains(cell.kind) ? string.Empty
                    : group.Count == 1 && probe.Grid.HasTwin(cell, cell.kind) ? Loc.Get("ui.bunker.merge.level")
                    : group.Count > 1 ? Loc.Format("ui.bunker.merge.have", group.Count, MergeText(cell.kind, group.Count)) : Loc.Format("ui.bunker.merge.tip", MergeText(cell.kind, 2));
                line.text = current + "\n" + more;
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

        private void Act()
        {
            BunkerJob job = JobHere();
            if (job != null)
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
        private string MergeText(string kind, int count) => Loc.Format("ui.bunker.merge." + kind, Mathf.RoundToInt(work.Rules.Merge(count) * 100f));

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

        private static void RowButton(Transform row, string text, Color color, UnityEngine.Events.UnityAction click)
        {
            Button button = MenuUi.Button(row, "Choose", text, Vector2.zero, new Vector2(236f, 78f), click, color, 30);
            MenuUi.Rect(button.gameObject, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(236f, 78f));
        }

        private Color Plate(bool can, bool good) => !can ? new Color(0.15f, 0.145f, 0.135f, 1f) : good ? new Color(0.2f, 0.29f, 0.2f, 1f) : new Color(0.22f, 0.25f, 0.27f, 1f);

        /// <summary>Кто будет копать: выбирает игрок, самых сильных игра только советует.</summary>
        private void OpenCrew()
        {
            int least = shaft ? work.Rules.shaftCrew : 1, most = work.Rules.mostCrew;
            List<BunkerWalker> people = probe.People.OrderBy(w => !w.CanDig || work.Digs(w.Who)).ThenByDescending(w => w.Who.strength).ToList();
            float view = Mathf.Min(people.Count, 5.4f) * (RowHeight + RowGap), height = view + 290f;
            float shown = window != null ? window.GetComponentInChildren<ScrollRect>().content.anchoredPosition.y : 0f;
            Transform panel = Open(Loc.Get("ui.bunker.dig.crew_title"), Loc.Format("ui.bunker.dig.crew_hint", least, most), height, out float top);
            RectTransform list = List(panel, top, view, people.Count, RowHeight);
            for (int i = 0; i < people.Count; i++)
            {
                SurvivorState who = people[i].Who;
                bool busy = work.Digs(who), can = people[i].CanDig && !busy, taken = crew.Contains(who), advised = can && i < least;
                string name = "<size=30><b>" + people[i].Title + "</b></size>" + (advised ? "   <color=#9EE08A>" + Loc.Get("ui.bunker.dig.advice") + "</color>" : string.Empty);
                string state = busy ? Loc.Get("ui.bunker.dig.busy") : !can ? Loc.Get("ui.bunker.dig.cannot") : Loc.Format("ui.bunker.dig.value", who.strength, Mathf.RoundToInt(work.Rules.SpeedOf(who) * 100f));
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
                bool can = why == null;
                string name = "<size=30><b>" + Loc.Get(RoomKey(rule.kind)) + "</b></size>" + (have > 0 ? "   " + Loc.Format("ui.bunker.build.have", have) : string.Empty);
                bool source = rule.kind == "generator";
                string price = can ? Loc.Format(source ? "ui.bunker.build.cost_gives" : "ui.bunker.build.cost", Things(rule.cost), UiFormat.Duration(rule.minutes * 60f), source ? work.Rules.PowerOf(work.LevelOf(rule.kind), 1) : rule.power)
                    : "<color=#E8A06A>" + Loc.Format(why, need, free) + "</color>";
                Row(list, i, row, Plate(can, false), name + "\n" + Loc.Get("ui.bunker.what." + rule.kind) + "\n" + price, out Transform at);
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

        /// <summary>Улучшить комнату: что станет лучше, цена и время. Объединённые улучшаются вместе.</summary>
        private void OpenUpgrade()
        {
            const float height = 560f;
            int next = cell.level + 1, count = probe.Grid.Group(cell).Count;
            Transform panel = Open(Loc.Format("ui.bunker.up.window", Loc.Get(RoomKey(cell.kind))), Probe().Trim(), height, out float top);
            string gain = cell.kind == "generator" ? Loc.Format("ui.bunker.up.power", work.PowerHave, work.PowerWith(cell, next)) : Loc.Get("ui.bunker.up." + cell.kind);
            int opens = cell.kind == "generator" ? work.Rules.FloorFor(next) : 0;
            gain += opens > 0 ? "\n" + Loc.Format("ui.bunker.up.floor", opens) : string.Empty;
            string text = "<size=34><b>" + Loc.Format("ui.bunker.up.levels", cell.level, next) + "</b></size>\n" + gain + "\n" + (count > 1 ? Loc.Format("ui.bunker.up.group", count) + "\n" : string.Empty)
                + "\n" + Things(work.Rules.UpgradeCost(cell.kind, next, count)) + " · " + UiFormat.Duration(work.Rules.UpgradeMinutes(cell.kind, next) * 60f);
            MenuUi.Label(panel, "Text", text, 30, TextAnchor.UpperCenter, new Vector2(0f, top - 120f), new Vector2(Width - 130f, 240f)).supportRichText = true;
            float bottom = -height * 0.5f + 68f;
            MenuUi.Button(panel, "Go", Loc.Get("ui.bunker.up.start"), new Vector2(-180f, bottom), new Vector2(330f, 84f), () =>
            {
                if (work.Upgrade(cell))
                {
                    Close();
                }
            }, MenuUi.AccentColor, 34);
            MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(180f, bottom), new Vector2(330f, 84f), Close, null, 34);
        }

        /// <summary>«?»: у породы — про раскопки, у комнаты — про ток, объединение и улучшение.</summary>
        private void Explain()
        {
            bool rooms = cell != null && cell.Open;
            string topic = rooms ? "ui.bunker.build.help" : "ui.bunker.dig.help";
            float height = rooms ? 640f : 720f;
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
            toast.text = job.upgrade ? Loc.Format("ui.bunker.up.done", Loc.Get(RoomKey(job.kind)), done.level)
                : together > 1 ? Loc.Format("ui.bunker.merge.done", Loc.Get(RoomKey(job.kind)), MergeText(job.kind, together))
                : job.Building ? Loc.Format("ui.bunker.build.done", Loc.Get(RoomKey(job.kind)))
                : job.Shaft ? Loc.Format("ui.bunker.dig.done_shaft", probe.Grid.Depth, loot) : Loc.Format("ui.bunker.dig.done", loot);
            toastUntil = Time.unscaledTime + ToastTime;
        }

        /// <summary>Где сейчас копают, строят и можно копать.</summary>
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
            var wanted = new Dictionary<string, (Vector3 at, BunkerJob job)>();
            foreach (BunkerCell one in probe.Grid.Cells)
            {
                BunkerJob job = work.At(one.Id);
                if (job != null || !one.Open && work.WhyNot(one, out _) == null)
                {
                    wanted[one.Id] = (new Vector3(BunkerSize.X(one.place), BunkerSize.Y(one.floor) + BunkerSize.RoomH - (one.Open ? 0.7f : 0.05f), 0f), job);
                }
            }
            string shaftId = BunkerWork.ShaftId(probe.Grid.Depth + 1);
            BunkerJob down = work.At(shaftId);
            if (probe.Grid.Depth < BunkerSize.Floors && (down != null || work.WhyNotShaft(out _, out _) == null))
            {
                wanted[shaftId] = (new Vector3(0f, BunkerSize.Y(probe.Grid.Depth + 1) + (down != null ? -0.35f : 2.2f), 0f), down);
            }
            foreach (string id in marks.Keys.ToList())
            {
                if (!wanted.TryGetValue(id, out var still) || still.job != marks[id].Job)
                {
                    Destroy(marks[id].Root.gameObject);
                    marks.Remove(id);
                }
            }
            foreach (var pair in wanted)
            {
                if (!marks.TryGetValue(pair.Key, out Mark mark))
                {
                    marks[pair.Key] = mark = NewMark(pair.Value.job);
                }
                mark.At = pair.Value.at;
            }
        }

        private Mark NewMark(BunkerJob job)
        {
            var mark = new Mark { Job = job };
            mark.Label = MenuUi.Heading(board, "Mark", Loc.Get("ui.bunker.dig.start"), 27, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(300f, 40f), job != null ? Color.white : MenuUi.TitleColor);
            mark.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            mark.Root = mark.Label.rectTransform;
            mark.Root.anchorMin = mark.Root.anchorMax = Vector2.zero;
            if (job != null)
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
            bool modal = IsOpen;
            card.SetActive(Chosen && !modal);
            if (Chosen && tick)
            {
                Fill();
            }
            foreach (Mark mark in marks.Values)
            {
                Vector3 screen = cam.WorldToScreenPoint(mark.At);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(board, screen, under.renderMode == RenderMode.ScreenSpaceOverlay ? null : cam, out Vector2 at);
                mark.Root.localPosition = at;
                // Метка не шире клетки: на «всей базе» они стоят рядом
                float metre = Mathf.Abs(cam.WorldToScreenPoint(mark.At + Vector3.right).x - screen.x) / under.scaleFactor;
                mark.Root.localScale = Vector3.one * Mathf.Clamp(metre * 4.5f / 240f, 0.5f, 1.15f);
                if (mark.Job != null && tick)
                {
                    mark.Label.text = UiFormat.Duration(mark.Job.Left(work.Now));
                    mark.Bar.rectTransform.sizeDelta = new Vector2(234f * mark.Job.Share(work.Now), 12f);
                }
            }
            toast.gameObject.SetActive(!modal && Time.unscaledTime < toastUntil);
        }
    }
}
