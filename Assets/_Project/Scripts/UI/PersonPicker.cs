using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// «Кого поставить / кого отправить»: выбирает игрок, игра только советует. Одно окно на работу в постройке, вылазку, сигнал
    /// вышки и аванпост. В списке все люди лагеря: сверху свободные, потом занятые (их тоже можно взять, они уйдут со своего места),
    /// внизу те, кого сейчас нельзя, с причиной. У лучшего из свободных — «Советую» и почему.
    /// Ставит себя само на базе, в сцене его нет.
    /// </summary>
    public class PersonPicker : MonoBehaviour, IEscapeWindow
    {
        private const int Order = 40; // над окнами базы, под обучением (45)
        private const float Width = 1180f;
        private const float Inner = Width - 90f;
        private const float RowHeight = 116f, RowGap = 10f;
        private const float VisibleRows = 5.4f; // половинка строки подсказывает, что список листается
        private const float Top = 78f, HintHeight = 72f, Bottom = 122f;
        private const string Good = "#9EE08A";

        /// <summary>Строка списка: кто, что даст на этом деле и что будет по кнопке.</summary>
        private class Entry
        {
            public SurvivorState Who;
            public string Value;   // «выносливость 7 · быстрее на 25%»
            public string Status;  // чем занят или почему нельзя
            public string Advice;  // «Советую: …», null — не советуем
            public string Button;  // null — выбрать нельзя
            public bool Remove;    // кнопка снимает с работы: окно остаётся открытым
            public Action Act;
        }

        private class Row
        {
            public string Key;
            public Text Info;
            public Button Button;
        }

        private readonly List<Row> rows = new List<Row>();
        private CampController camp;
        private SurvivorController survivors;
        private ExpeditionController expeditions;
        private OutpostController outposts;
        private RadioEventController radio;
        private BunkerWork bunker; // база в бункере: двора и его построек там нет
        private GameSession session;
        private InputAction cancelAction;
        private Canvas canvas;
        private RectTransform list;
        private Func<List<Entry>> source;
        private Func<bool> valid;
        private float nextRefresh;
        private int closedFrame = -1;

        public bool IsOpen => canvas != null;

        /// <summary>Открыто или закрылось в этом же кадре: окнам под ним не закрываться от той же кнопки геймпада.</summary>
        public bool Catches => IsOpen || closedFrame == Time.frameCount;

        /// <summary>Кнопка того, кого советуем (для обучения); null — закрыто или выбрать некого.</summary>
        public RectTransform AdvisedButton
        {
            get
            {
                Row row = IsOpen ? rows.Find(r => r.Button != null) : null;
                return row != null ? (RectTransform)row.Button.transform : null;
            }
        }

        void IEscapeWindow.Escape() => Close();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<CampController>() != null || FindAnyObjectByType<BunkerWork>() != null)
            {
                new GameObject("PersonPicker").AddComponent<PersonPicker>();
            }
        }

        private void Awake()
        {
            camp = FindAnyObjectByType<CampController>();
            bunker = FindAnyObjectByType<BunkerWork>();
            survivors = FindAnyObjectByType<SurvivorController>();
            if (camp != null)
            {
                expeditions = camp.GetComponent<ExpeditionController>();
                outposts = camp.GetComponent<OutpostController>();
                radio = camp.GetComponent<RadioEventController>();
            }
            else
            {
                radio = FindAnyObjectByType<RadioEventController>(); // рубка связи бункера
            }
            cancelAction = new InputAction("ClosePicker", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            Listen();
        }

        /// <summary>Следить за людьми открытого прохождения: в пробе бункера его меняют, не закрывая сцены.</summary>
        private void Listen()
        {
            if (session == GameSession.Instance)
            {
                return;
            }
            if (session != null)
            {
                session.SurvivorsChanged -= Refresh;
            }
            session = GameSession.Instance;
            session.SurvivorsChanged += Refresh;
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (session != null)
            {
                session.SurvivorsChanged -= Refresh;
                session = null;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }
            if (cancelAction.WasPressedThisFrame())
            {
                Close();
            }
            else if (Time.unscaledTime >= nextRefresh)
            {
                Refresh(); // «вернётся через» — раз в секунду
            }
        }

        // ---------- Что выбираем ----------

        /// <summary>Место для работников: постройка двора или комната бункера.</summary>
        private class Post
        {
            public string Title;
            public SurvivorStat Stat;
            public Func<int> Places;
            public Func<List<SurvivorState>> Workers;
            public Func<SurvivorState> Best;            // кого советуем: свободный с лучшим статом
            public Func<SurvivorState, int> Value;      // стат вместе с вещами
            public Func<SurvivorState, float> Bonus;    // на сколько быстрее с ним одним
            public Func<SurvivorState, string> Refuses; // почему его отсюда не взять; null — можно
            public Func<SurvivorState, bool> Hire;
            public Action<SurvivorState> Dismiss;
        }

        /// <summary>Кто будет работать в постройке: поставить, поменять, снять.</summary>
        public void OpenWork(BuildingLot lot)
        {
            if (lot == null || lot.IsEmpty)
            {
                return;
            }
            SurvivorStat stat = camp.WorkStatOf(lot);
            OpenPost(new Post
            {
                Title = Loc.Get(lot.Building.nameKey), Stat = stat, Places = () => lot.IsEmpty ? 0 : camp.WorkplacesOf(lot),
                Workers = () => camp.WorkersOf(lot), Best = () => camp.BestFreeWorker(lot), Value = s => camp.StatWithGear(s, stat),
                Bonus = s => camp.WorkerBonus(s, stat), Refuses = _ => null, Hire = s => camp.TryAssignWorker(lot, s), Dismiss = camp.ClearJob,
            });
        }

        /// <summary>То же для комнаты бункера: у объединённых комнат работники общие.</summary>
        public void OpenWork(BunkerCell cell)
        {
            SurvivorStat stat = bunker.WorkStatOf(cell.kind);
            OpenPost(new Post
            {
                Title = Loc.Get(bunker.TitleOf(cell)), Stat = stat, Places = () => bunker.PlacesOf(cell),
                Workers = () => bunker.WorkersOf(cell), Best = () => bunker.BestFreeWorker(cell), Value = s => bunker.Settings.StatWithGear(s, stat),
                Bonus = s => bunker.BonusOf(cell, s), Refuses = s => bunker.Digs(s) ? Loc.Get("ui.bunker.dig.busy") : bunker.Learns(s) ? Loc.Get("ui.bunker.range.busy") : null, Hire = s => bunker.Hire(cell, s), Dismiss = bunker.Dismiss,
            });
        }

        /// <summary>Кого учить в тире бункера.</summary>
        public void OpenTrain(BunkerCell cell)
        {
            BuildingLevel level = bunker.Rules.LevelOf(cell.kind, cell.level);
            Open(Loc.Get("ui.bunker.range.title"), Loc.Format("ui.bunker.range.hint", UiFormat.Duration(bunker.Rules.lessonMinutes * 60f), UiFormat.Cost(level.trainCost, GameSession.Instance), level.trainCooldownHours.ToString("0.#")),
                () => bunker.FreeLane(cell) != null, () => TrainEntries(cell, level));
        }

        private List<Entry> TrainEntries(BunkerCell cell, BuildingLevel level)
        {
            SurvivorState best = bunker.BestLearner(cell);
            string aim = Loc.Get(UiFormat.StatKey(SurvivorStat.Aim));
            List<Entry> entries = Entries(false, s => aim + " " + s.aim + (bunker.CanTrain(cell, s) == TrainCheck.MaxAim ? string.Empty : " → " + (s.aim + 1)),
                s => -s.aim, best, Loc.Get(best != null && best.IsGuard ? "ui.pick.why_guard" : "ui.bunker.range.why"), "ui.bunker.range.teach", s => bunker.Train(cell, s));
            foreach (Entry entry in entries)
            {
                string why = entry.Button == null ? null : bunker.CanTrain(cell, entry.Who) switch
                {
                    TrainCheck.Ok => null,
                    TrainCheck.MaxAim => entry.Who.IsGrandpa ? Loc.Get("ui.bunker.range.grandpa") : Loc.Format("ui.bunker.range.top", level.trainMaxAim),
                    TrainCheck.Cooldown => Loc.Format("ui.bunker.range.rest", UiFormat.Time(bunker.TrainCooldown(cell, entry.Who))),
                    TrainCheck.NotEnoughResources => UiFormat.Missing(level.trainCost, GameSession.Instance, null),
                    _ => Loc.Get(bunker.Digs(entry.Who) ? "ui.bunker.dig.busy" : "ui.bunker.range.busy"),
                };
                if (why == null && entry.Button != null && bunker.WorkCell(entry.Who) != null)
                {
                    entry.Status = UiFormat.Warning(Loc.Format("ui.bunker.range.returns", JobText(entry.Who)));
                }
                if (why != null)
                {
                    entry.Button = null;
                    entry.Status = UiFormat.Warning(why);
                }
            }
            return entries;
        }

        private void OpenPost(Post post) => Open(Loc.Format("ui.pick.title_work", post.Title),
            post.Stat == SurvivorStat.None ? Loc.Get("ui.pick.hint_any") : Loc.Format("ui.pick.hint_work", Loc.Get(UiFormat.StatKey(post.Stat))),
            () => post.Places() > 0, () => WorkEntries(post));

        /// <summary>Кого отправить на вылазку.</summary>
        public void OpenTrip(ExpeditionRoute route)
        {
            if (route == null || route.location == null)
            {
                return;
            }
            Open(Loc.Format("ui.pick.title_trip", expeditions.LocationName(route.location.id)), Loc.Get("ui.pick.hint_trip"),
                () => expeditions.CanSendTo(route), () => TripEntries(expeditions.BestCandidate(), s => expeditions.RiskNow(s, route),
                    expeditions.LootBonus, s => expeditions.TrySend(route, s)));
        }

        /// <summary>Кого отправить по сигналу вышки. Награда там одна для всех, поэтому о луте не пишем.</summary>
        public void OpenSignal()
        {
            RadioEventData data = radio != null ? radio.Current : null;
            if (data == null)
            {
                return;
            }
            Open(Loc.Format("ui.pick.title_trip", radio.Title(data)), Loc.Get("ui.pick.hint_signal"),
                () => radio.IsOffered && radio.Current == data && radio.Candidate() != null,
                () => TripEntries(radio.Candidate(), s => radio.InjuryChance(s, data), null, s => radio.SendSurvivor(s)));
        }

        /// <summary>Кто будет держать аванпост.</summary>
        public void OpenOutpost(ExpeditionRoute route)
        {
            if (outposts == null || route == null || route.location == null)
            {
                return;
            }
            Open(Loc.Format("ui.pick.title_outpost", expeditions.LocationName(route.location.id)), Loc.Get("ui.pick.hint_outpost"),
                () => outposts.CheckFound(route) == null, () =>
                {
                    SurvivorState best = outposts.BestGarrison();
                    return Entries(true, s => Loc.Format("ui.gear.guard_power", camp.GuardPower(s)), s => camp.GuardPower(s), best,
                        Loc.Get(IsTop(best, s => camp.GuardPower(s), true) ? "ui.pick.why_guard" : "ui.pick.why_free"), "ui.pick.post", s => outposts.TryFound(route, s));
                });
        }

        /// <summary>Кого послать на помощь аванпосту.</summary>
        public void OpenHelp(OutpostState outpost)
        {
            Open(Loc.Format("ui.pick.title_help", outposts.LocationName(outpost)), Loc.Get("ui.pick.hint_help"),
                () => outposts.CheckHelp(outpost) == null, () =>
                {
                    SurvivorState best = outposts.BestGarrison();
                    return Entries(true, s => Loc.Format("ui.gear.guard_power", camp.GuardPower(s)), s => camp.GuardPower(s), best,
                        Loc.Get(IsTop(best, s => camp.GuardPower(s), true) ? "ui.pick.why_guard" : "ui.pick.why_free"), "ui.expeditions.send",
                        s => outposts.TrySendHelp(outpost, s));
                });
        }

        /// <summary>Кого послать гонцом к старому союзнику.</summary>
        public void OpenAlly(LegacyController legacy, AllyData ally)
        {
            Open(Loc.Format("ui.pick.title_ally", legacy.AllyName(ally.id)), Loc.Get("ui.pick.hint_ally"),
                () => legacy.CheckSend(ally) == null,
                () => TripEntries(legacy.BestMessenger(ally), s => legacy.InjuryChance(s, ally), null, s => legacy.TrySend(ally, s)));
        }

        /// <summary>Кто будет управляющим: у каждого своя польза, по сильной стороне.</summary>
        public void OpenManager()
        {
            Open(Loc.Get("ui.pick.title_manager"), Loc.Get("ui.pick.hint_manager"), () => camp.ManagerOpen, () =>
            {
                SurvivorState best = camp.Manager == null ? SurvivorPick.Best(session.Camp.survivors, s => camp.ManagerBonusOf(s), false) : null;
                List<Entry> entries = Entries(false, s => UiFormat.ManagerGain(camp, s), s => camp.ManagerBonusOf(s), best,
                    Loc.Get(IsTop(best, s => camp.ManagerBonusOf(s), false) ? "ui.pick.why_manager" : "ui.pick.why_free"),
                    camp.Manager != null ? "ui.pick.replace" : "ui.pick.assign", s => camp.TryAppointManager(s));
                Entry now = entries.Find(e => e.Who.IsManager);
                if (now != null)
                {
                    now.Status = Colored(Loc.Get("ui.pick.manager_now"), Good);
                    now.Button = Loc.Get("ui.pick.remove");
                    now.Remove = true;
                    now.Act = () => camp.DismissManager();
                    entries.Remove(now);
                    entries.Insert(0, now);
                }
                return entries;
            });
        }

        private List<Entry> WorkEntries(Post post)
        {
            SurvivorStat stat = post.Stat;
            int places = post.Places();
            List<SurvivorState> workers = post.Workers();
            bool full = workers.Count >= places;
            SurvivorState best = stat != SurvivorStat.None && !full ? post.Best() : null;
            List<Entry> entries = Entries(false, s =>
                {
                    string faster = Loc.Format("ui.pick.faster", Mathf.RoundToInt(post.Bonus(s) * 100f));
                    return stat == SurvivorStat.None ? faster : Loc.Get(UiFormat.StatKey(stat)) + " " + post.Value(s) + " · " + faster;
                },
                s => post.Value(s), best, Loc.Get(IsTop(best, s => post.Value(s), false) ? "ui.pick.why_work" : "ui.pick.why_free"),
                full && places == 1 ? "ui.pick.replace" : "ui.pick.assign", s => post.Hire(s));
            foreach (Entry entry in entries)
            {
                SurvivorState who = entry.Who;
                if (workers.Contains(who))
                {
                    entry.Status = Colored(Loc.Get("ui.pick.works_here"), Good);
                    entry.Button = Loc.Get("ui.pick.remove");
                    entry.Remove = true;
                    entry.Act = () => post.Dismiss(who);
                }
                else if (entry.Button != null && (post.Refuses(who) ?? (full && places > 1 ? Loc.Get("ui.pick.no_place") : null)) is { } why)
                {
                    entry.Button = null;
                    entry.Status = UiFormat.Warning(why);
                }
            }
            // Кто уже работает здесь — первым: видно, кого меняем
            List<Entry> here = entries.FindAll(e => e.Remove);
            entries.RemoveAll(e => e.Remove);
            entries.InsertRange(0, here);
            return entries;
        }

        /// <summary>Дело за воротами: риск раны и сколько лута. loot = null — лут от человека не зависит.</summary>
        private List<Entry> TripEntries(SurvivorState best, Func<SurvivorState, float> risk, Func<SurvivorState, float> loot, Func<SurvivorState, bool> send)
        {
            string why = null;
            if (best != null)
            {
                bool safest = true, richest = loot != null;
                foreach (SurvivorState other in session.Camp.survivors)
                {
                    if (bunker != null ? bunker.CanSend(other) : SurvivorPick.CanLeave(other))
                    {
                        safest &= risk(best) <= risk(other) + 0.0001f;
                        richest &= loot == null || loot(best) >= loot(other) - 0.0001f;
                    }
                }
                why = Loc.Get(safest && richest ? "ui.pick.why_both" : safest ? "ui.pick.why_safe" : richest ? "ui.pick.why_loot" : best.IsFree && HasBusy() ? "ui.pick.why_free" : "ui.pick.why_mix");
            }
            List<Entry> entries = Entries(true, s =>
                {
                    string text = Loc.Format("ui.pick.risk", Mathf.RoundToInt(risk(s) * 100f));
                    return loot == null ? text : text + " · " + Loc.Format("ui.pick.loot", Mathf.RoundToInt(loot(s) * 100f));
                },
                s => survivors.Settings.StatWithGear(s, SurvivorStat.Aim) + survivors.Settings.StatWithGear(s, SurvivorStat.Endurance), best, why, "ui.expeditions.send", send);
            foreach (Entry entry in entries)
            {
                if (bunker != null && entry.Button != null && !bunker.CanSend(entry.Who))
                {
                    entry.Button = null;
                    entry.Status = UiFormat.Warning(Loc.Get(bunker.Digs(entry.Who) ? "ui.bunker.dig.busy" : "ui.bunker.range.busy"));
                }
            }
            return entries;
        }

        /// <summary>Лучше best нет никого, кого можно выбрать, даже среди занятых. Иначе хвалить его за это нельзя: советуем за то, что свободен.</summary>
        private bool IsTop(SurvivorState best, Func<SurvivorState, float> score, bool leaving) => best == null ||
            !People.Exists(s => s != null && s.IsAvailable && !(leaving && s.StaysHome) && score(s) > score(best));

        private bool HasBusy() => session.Camp.survivors.Exists(s => SurvivorPick.CanLeave(s) && !s.IsFree);

        private List<SurvivorState> People => bunker != null ? bunker.Folk : session.Camp.survivors;

        /// <summary>Чем человек занят сейчас.</summary>
        private string JobText(SurvivorState who) => bunker != null ? UiFormat.BunkerJob(bunker, who) : survivors != null ? survivors.JobText(who) : string.Empty;

        /// <summary>Все люди лагеря: советуемый, свободные, занятые, потом те, кого нельзя. leaving — дело за воротами.</summary>
        private List<Entry> Entries(bool leaving, Func<SurvivorState, string> value, Func<SurvivorState, float> score, SurvivorState best,
            string why, string buttonKey, Func<SurvivorState, bool> act)
        {
            var entries = new List<Entry>();
            int choices = 0;
            foreach (SurvivorState survivor in People)
            {
                if (survivor == null)
                {
                    continue;
                }
                SurvivorState who = survivor;
                var entry = new Entry { Who = who, Value = value(who), Status = JobText(who) };
                if (leaving && who.StaysHome)
                {
                    entry.Status = UiFormat.Warning(Loc.Get(who.IsNora ? "ui.pick.nora" : "ui.pick.grandpa"));
                }
                else if (who.IsAvailable)
                {
                    choices++;
                    entry.Button = Loc.Get(buttonKey);
                    entry.Act = () => act(who);
                    if (!who.IsFree)
                    {
                        entry.Status = UiFormat.Warning(Loc.Format("ui.pick.leaves", entry.Status));
                    }
                }
                else if (who.IsAway)
                {
                    entry.Status = UiFormat.Warning(entry.Status); // у раненого причина уже цветная
                }
                entries.Add(entry);
            }
            Entry advised = choices > 1 ? entries.Find(e => e.Who == best && e.Button != null) : null; // один — и советовать нечего
            if (advised != null)
            {
                advised.Advice = Loc.Format("ui.pick.advice", why);
            }
            int Group(Entry e) => e.Who == best && e.Button != null ? 0 : e.Button == null ? 3 : e.Who.IsFree ? 1 : 2;
            var order = new List<Entry>(entries);
            entries.Sort((a, b) => Group(a) != Group(b) ? Group(a).CompareTo(Group(b))
                : !Mathf.Approximately(score(a.Who), score(b.Who)) ? score(b.Who).CompareTo(score(a.Who))
                : order.IndexOf(a).CompareTo(order.IndexOf(b)));
            return entries;
        }

        // ---------- Окно ----------

        private void Open(string title, string hint, Func<bool> isValid, Func<List<Entry>> entries)
        {
            Close();
            Listen();
            source = entries;
            valid = isValid;
            float view = Mathf.Min(People.Count, VisibleRows) * (RowHeight + RowGap);
            float height = Top + HintHeight + view + Bottom;
            canvas = MenuUi.CreateCanvas(transform, "PersonPickerWindow", Order);
            MenuUi.Dim(canvas.transform, 0.6f);
            GameObject panel = MenuUi.Panel(canvas.transform, "Panel", new Vector2(Width, height));
            panel.GetComponent<UiWindowFit>().Wide = true;
            Transform root = panel.transform;
            Text note = MenuUi.Label(root, "Hint", hint, 26, TextAnchor.UpperCenter, Vector2.zero, Vector2.one, MenuUi.DimTextColor);
            Place(note.rectTransform, Top, new Vector2(Inner, HintHeight));

            var scrollView = new GameObject("People", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollView.transform.SetParent(root, false);
            scrollView.GetComponent<Image>().color = Color.clear; // принимает прокрутку и свайпы
            Place((RectTransform)scrollView.transform, Top + HintHeight, new Vector2(Inner, view));
            list = (RectTransform)new GameObject("List", typeof(RectTransform)).transform;
            list.SetParent(scrollView.transform, false);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = Vector2.zero;
            var scroll = scrollView.GetComponent<ScrollRect>();
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42f;

            Button close = MenuUi.Button(root, "Close", Loc.Get("ui.expeditions.close"), Vector2.zero, new Vector2(420f, 78f), Close, null, 36);
            Place((RectTransform)close.transform, height - Bottom + 14f, new Vector2(420f, 78f));
            MenuUi.Title(root, title, 860f);
            Refresh();
        }

        public void Close()
        {
            if (canvas == null)
            {
                return;
            }
            canvas.gameObject.SetActive(false);
            Destroy(canvas.gameObject);
            canvas = null;
            list = null;
            source = null;
            valid = null;
            rows.Clear();
            closedFrame = Time.frameCount;
        }

        private void Refresh()
        {
            if (!IsOpen)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + 1f;
            if (!valid())
            {
                Close(); // уже нельзя: постройку сносят, места на вылазках кончились
                return;
            }
            List<Entry> entries = source();
            if (!Same(entries))
            {
                foreach (Transform old in list)
                {
                    old.gameObject.SetActive(false);
                    Destroy(old.gameObject);
                }
                rows.Clear();
                for (int i = 0; i < entries.Count; i++)
                {
                    rows.Add(Build(entries[i], i));
                }
                list.sizeDelta = new Vector2(0f, entries.Count * (RowHeight + RowGap));
            }
            for (int i = 0; i < entries.Count; i++)
            {
                rows[i].Info.text = TextOf(entries[i]);
            }
        }

        /// <summary>Те же люди с теми же кнопками: меняем только текст, чтобы кнопка не пропала из-под пальца.</summary>
        private bool Same(List<Entry> entries)
        {
            if (entries.Count != rows.Count)
            {
                return false;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                if (rows[i].Key != KeyOf(entries[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private static string KeyOf(Entry entry) => entry.Who.id + "|" + entry.Button;

        private static string TextOf(Entry entry)
        {
            string name = "<size=30><b>" + entry.Who.DisplayName + "</b></size>";
            if (entry.Advice != null)
            {
                name += "   " + Colored(entry.Advice, Good);
            }
            return name + "\n" + entry.Value + "\n" + entry.Status;
        }

        private static string Colored(string text, string color) => "<color=" + color + ">" + text + "</color>";

        private Row Build(Entry entry, int index)
        {
            var go = new GameObject("Person_" + index, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(list, false);
            var plate = go.GetComponent<Image>();
            plate.color = entry.Button == null ? new Color(0.15f, 0.145f, 0.135f, 1f)
                : entry.Advice != null || entry.Remove ? new Color(0.2f, 0.29f, 0.2f, 1f) : new Color(0.22f, 0.25f, 0.27f, 1f);
            plate.raycastTarget = false;
            UiSkin.Set(plate, UiPlate.Kind.Row, 5f, false);
            Place((RectTransform)go.transform, index * (RowHeight + RowGap), new Vector2(Inner, RowHeight));

            const float buttonWidth = 236f;
            Text info = MenuUi.Label(go.transform, "Info", string.Empty, 23, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one,
                entry.Button == null ? MenuUi.DimTextColor : MenuUi.TextColor);
            info.supportRichText = true;
            float textWidth = Inner - 40f - (entry.Button != null ? buttonWidth + 16f : 0f);
            MenuUi.Rect(info.gameObject, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(textWidth, RowHeight - 8f));

            Button button = null;
            if (entry.Button != null)
            {
                Action act = entry.Act;
                bool stays = entry.Remove;
                button = MenuUi.Button(go.transform, "Choose", entry.Button, Vector2.zero, new Vector2(buttonWidth, 80f), () =>
                {
                    act();
                    if (!stays)
                    {
                        Close();
                    }
                }, stays ? MenuUi.DangerColor : entry.Advice != null ? new Color(0.24f, 0.5f, 0.2f) : MenuUi.ButtonColor, 30);
                MenuUi.Rect(button.gameObject, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(buttonWidth, 80f));
            }
            return new Row { Key = KeyOf(entry), Info = info, Button = button };
        }

        /// <summary>По центру, y — отступ от верха.</summary>
        private static void Place(RectTransform rect, float y, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            rect.sizeDelta = size;
        }
    }
}
