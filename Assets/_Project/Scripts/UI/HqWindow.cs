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
    /// Окно Штаба («Наследие выживших»): управляющий фермой, старые союзники (послать гонца, что присылают) и аванпосты
    /// (оборона, натиск, отряд на помощь). Кого послать, выбирает игрок в <see cref="PersonPicker"/>.
    /// Ставит себя само на базе, в сцене его нет. Открывается кнопкой в панели Штаба.
    /// </summary>
    public class HqWindow : MonoBehaviour, IEscapeWindow
    {
        private const int Order = 38; // под выбором человека (40) и обучением (45)
        private const float Width = 1280f;
        private const float Inner = Width - 90f;
        private const float RowHeight = 124f, RowGap = 10f, HeadHeight = 50f;
        private const float Top = 78f, Bottom = 116f, MaxView = 740f;
        private const float ButtonWidth = 244f, ButtonWidthSmall = 192f;

        /// <summary>Строка окна: заголовок раздела (Info = null) или дело с кнопками.</summary>
        private class Line
        {
            public string Head;
            public Func<string> Info;
            public bool Lit;
            public readonly List<(string text, Action act, bool on)> Buttons = new List<(string, Action, bool)>();
        }

        private readonly List<(Text text, Func<string> info)> live = new List<(Text, Func<string>)>();
        private CampController camp;
        private OutpostController outposts;
        private LegacyController legacy;
        private GameSession session;
        private PersonPicker picker;
        private InputAction cancelAction;
        private Canvas canvas;
        private RectTransform list;
        private string shownKey;
        private float nextRefresh;
        private bool pickerOpen;

        public bool IsOpen => canvas != null;

        void IEscapeWindow.Escape() => Close();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<CampController>() != null)
            {
                new GameObject("HqWindow").AddComponent<HqWindow>();
            }
        }

        public static void Show() => FindAnyObjectByType<HqWindow>()?.Open();

        private void Awake() => cancelAction = new InputAction("CloseHq", InputActionType.Button, "<Gamepad>/buttonEast");

        private void Start()
        {
            session = GameSession.Instance;
            camp = FindAnyObjectByType<CampController>();
            outposts = camp.GetComponent<OutpostController>();
            legacy = camp.GetComponent<LegacyController>();
            legacy.Contacted += OnContacted;
        }

        private void OnEnable() => cancelAction.Enable();

        private void OnDisable() => cancelAction.Disable();

        private void OnDestroy()
        {
            if (legacy != null)
            {
                legacy.Contacted -= OnContacted;
            }
            cancelAction.Dispose();
        }

        private void OnContacted(string text)
        {
            if (!IsOpen)
            {
                FindAnyObjectByType<QuestToast>()?.Show(text, Open);
            }
        }

        private PersonPicker Picker => picker != null ? picker : picker = FindAnyObjectByType<PersonPicker>();

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }
            if (cancelAction.WasPressedThisFrame() && !Picker.Catches)
            {
                Close();
            }
            else if (Time.unscaledTime >= nextRefresh || (pickerOpen && !Picker.IsOpen)) // выбрали человека — показать сразу
            {
                Refresh();
            }
            pickerOpen = Picker.IsOpen;
        }

        // ---------- Что в окне ----------

        private List<Line> Lines()
        {
            var lines = new List<Line>();
            AddSettlement(lines);
            var stand = FindAnyObjectByType<LastStandWindow>();
            if (stand != null && stand.IsWaiting)
            {
                var fight = new Line { Lit = true, Info = () => Loc.Get("ui.stand.hq_info") };
                fight.Buttons.Add((Loc.Get("ui.stand.hq_button"), stand.Open, true));
                lines.Add(new Line { Head = Loc.Get("ui.stand.hq_head") });
                lines.Add(fight);
            }
            lines.Add(new Line { Head = Loc.Get("ui.hq.manager") });
            lines.Add(ManagerLine());
            lines.Add(new Line { Head = Loc.Get("ui.hq.allies") });
            foreach (AllyData ally in legacy.Allies)
            {
                lines.Add(AllyLine(ally));
            }
            lines.Add(new Line { Head = Loc.Format("ui.hq.outposts", outposts.All.Count, outposts.Slots) });
            foreach (OutpostState outpost in outposts.All)
            {
                lines.Add(OutpostLine(outpost));
            }
            var more = new Line { Info = () => Loc.Get(outposts.All.Count == 0 ? "ui.hq.outposts_none" : "ui.hq.outposts_more") };
            more.Buttons.Add((Loc.Get("ui.hq.to_trips"), OpenTrips, true));
            lines.Add(more);
            return lines;
        }

        /// <summary>«Новая цивилизация»: пока основываем — сколько условий готово, потом — поселение и его курс.</summary>
        private void AddSettlement(List<Line> lines)
        {
            var window = FindAnyObjectByType<CivilizationWindow>();
            if (window == null || !window.IsAvailable)
            {
                return;
            }
            bool founded = camp.IsSettlement;
            lines.Add(new Line { Head = founded ? Loc.Format("ui.civ.hq_head", camp.SettlementName) : Loc.Get("quest.legacy_civilization.title") });
            var line = new Line
            {
                Lit = true,
                Info = () => founded
                    ? Big(camp.Course != null ? Loc.Format("ui.civ.hq_course", Loc.Get("civ.course." + camp.Course.id + ".name")) : Loc.Get("ui.civ.hq_no_course")) +
                      "\n" + Loc.Format("ui.civ.people", camp.Population)
                    : Big(Loc.Format("ui.civ.total", CivilizationGoals.CountDone(), CivilizationGoals.Count)) + "\n" + Loc.Get("ui.civ.hq_info"),
            };
            line.Buttons.Add((Loc.Get(founded ? "ui.civ.hq_open" : "ui.civ.hq_button"), window.Open, true));
            lines.Add(line);
        }

        private Line ManagerLine()
        {
            SurvivorState manager = camp.Manager;
            if (!camp.ManagerOpen)
            {
                return new Line { Info = () => Big(Loc.Get("ui.hq.manager_none")) + "\n" + Loc.Get("ui.hq.manager_locked") };
            }
            if (manager == null)
            {
                var empty = new Line { Info = () => Big(Loc.Get("ui.hq.manager_none")) + "\n" + Loc.Get("ui.hq.manager_hint") };
                empty.Buttons.Add((Loc.Get("ui.pick.assign"), () => Picker.OpenManager(), session.Camp.survivors.Count > 0));
                return empty;
            }
            var line = new Line
            {
                Lit = true,
                Info = () => Big(manager.DisplayName) + "\n" + UiFormat.ManagerGain(camp, manager) +
                             (manager.IsInjuredNow ? "\n" + UiFormat.Warning(Loc.Get("ui.hq.manager_injured")) : string.Empty),
            };
            line.Buttons.Add((Loc.Get("ui.pick.replace"), () => Picker.OpenManager(), true));
            line.Buttons.Add((Loc.Get("ui.pick.remove"), () => camp.DismissManager(), true));
            return line;
        }

        private Line AllyLine(AllyData ally)
        {
            string name = Big(legacy.AllyName(ally.id));
            string sends = UiFormat.Cost(ally.supply, null);
            string every = UiFormat.Tenth(ally.supplyHours);
            if (legacy.IsInTouch(ally))
            {
                return new Line
                {
                    Lit = true,
                    Info = () => name + "\n" + Loc.Format("ui.hq.ally_sends", every, sends) + "\n" +
                                 Loc.Format("ui.hq.ally_next", UiFormat.Time(legacy.SecondsToSupply(ally))),
                };
            }
            SurvivorState messenger = legacy.Messenger(ally);
            if (messenger != null)
            {
                return new Line
                {
                    Info = () => name + "\n" + Loc.Get(ally.AboutKey) + "\n" +
                                 Loc.Format("ui.hq.ally_way", messenger.DisplayName, UiFormat.Time(legacy.SecondsToReturn(messenger))),
                };
            }
            string problem = legacy.CheckSend(ally);
            var line = new Line
            {
                Info = () => name + "  <size=21>" + Loc.Get(ally.AboutKey) + "</size>\n" +
                             Loc.Format("ui.hq.ally_gift", UiFormat.Cost(ally.gift, session), UiFormat.Tenth(ally.hours)) + "\n" +
                             (problem == "ui.expeditions.nobody" ? UiFormat.Warning(Loc.Get(problem)) : Loc.Format("ui.hq.ally_sends", every, sends)),
            };
            line.Buttons.Add((Loc.Get("ui.hq.ally_send"), () => Picker.OpenAlly(legacy, ally), problem == null));
            return line;
        }

        private Line OutpostLine(OutpostState outpost)
        {
            List<SurvivorState> helpers = outposts.Helpers(outpost);
            var line = new Line
            {
                Info = () =>
                {
                    SurvivorState garrison = outposts.Garrison(outpost);
                    int threat = outposts.Threat(outpost), defense = outposts.Defense(outpost);
                    string fight = Loc.Format("ui.hq.outpost_fight", defense, threat, UiFormat.Time(outposts.SecondsTo(outpost.nextAttackUtcTicks)));
                    string who = Loc.Format("ui.hq.outpost_who", garrison != null ? garrison.DisplayName : "?", outpost.fort, outposts.MaxFort);
                    if (helpers.Count > 0)
                    {
                        who += " · " + Loc.Format("ui.hq.outpost_help", string.Join(", ", helpers.ConvertAll(h => h.DisplayName)));
                    }
                    if (outpost.fort < outposts.MaxFort)
                    {
                        who += "\n" + Loc.Format("ui.hq.outpost_fort", UiFormat.Cost(outposts.FortCost(outpost), session, true));
                    }
                    return Big(outposts.LocationName(outpost)) + "\n" + (defense >= threat ? fight : UiFormat.Warning(fight + ". " + Loc.Get("ui.hq.outpost_weak"))) + "\n" + who;
                },
            };
            if (outpost.fort < outposts.MaxFort)
            {
                line.Buttons.Add((Loc.Get("ui.outposts.fortify"), () => outposts.TryFortify(outpost), outposts.CheckFortify(outpost) == null));
            }
            if (helpers.Count < outposts.MaxHelpers)
            {
                line.Buttons.Add((Loc.Get("ui.hq.help"), () => Picker.OpenHelp(outpost), outposts.CheckHelp(outpost) == null));
            }
            if (helpers.Count > 0)
            {
                line.Buttons.Add((Loc.Get("ui.hq.help_return"), () => outposts.RecallHelp(outpost), true));
            }
            return line;
        }

        private void OpenTrips()
        {
            Close();
            FindAnyObjectByType<ExpeditionsWindow>()?.Open();
        }

        private static string Big(string text) => "<size=30><b>" + text + "</b></size>";

        // ---------- Окно ----------

        public void Open()
        {
            if (camp == null || outposts == null || legacy == null || outposts.Slots <= 0)
            {
                return;
            }
            Close();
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
            shownKey = null;
            live.Clear();
        }

        private static float HeightOf(List<Line> lines)
        {
            float height = 0f;
            lines.ForEach(l => height += l.Head != null ? HeadHeight : RowHeight + RowGap);
            return height;
        }

        /// <summary>Раз в секунду: те же строки и кнопки — меняем только текст, иначе перекладываем список.</summary>
        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;
            List<Line> lines = Lines();
            string key = string.Empty;
            foreach (Line line in lines)
            {
                key += line.Head + "|" + line.Lit;
                line.Buttons.ForEach(b => key += "|" + b.text + b.on);
                key += "\n";
            }
            if (canvas == null)
            {
                BuildFrame(Mathf.Min(MaxView, HeightOf(lines)));
            }
            if (key != shownKey)
            {
                shownKey = key;
                Fill(lines);
            }
            else
            {
                for (int i = 0, row = 0; i < lines.Count; i++)
                {
                    if (lines[i].Head == null)
                    {
                        live[row] = (live[row].text, lines[i].Info);
                        row++;
                    }
                }
            }
            foreach (var (text, info) in live)
            {
                text.text = info();
            }
        }

        private void BuildFrame(float view)
        {
            float height = Top + view + Bottom;
            canvas = MenuUi.CreateCanvas(transform, "HqWindowCanvas", Order);
            MenuUi.Dim(canvas.transform, 0.6f);
            GameObject panel = MenuUi.Panel(canvas.transform, "Panel", new Vector2(Width, height));
            panel.GetComponent<UiWindowFit>().Wide = true;
            Transform root = panel.transform;
            var scrollView = new GameObject("Lines", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollView.transform.SetParent(root, false);
            scrollView.GetComponent<Image>().color = Color.clear; // принимает прокрутку и свайпы
            Place((RectTransform)scrollView.transform, Top, new Vector2(Inner, view));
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
            MenuUi.Title(root, Loc.Get("building.hq.name"), 640f);
            GuideMark.OnTopic(panel, CampController.HqId, new Vector2(-14f, -12f));
        }

        private void Fill(List<Line> lines)
        {
            foreach (Transform old in list)
            {
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            live.Clear();
            float y = 0f;
            foreach (Line line in lines)
            {
                if (line.Head != null)
                {
                    Text head = MenuUi.Heading(list, "Head", line.Head, 32, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(Inner, HeadHeight), MenuUi.TitleColor);
                    Place(head.rectTransform, y, new Vector2(Inner - 20f, HeadHeight));
                    y += HeadHeight;
                    continue;
                }
                var go = new GameObject("Row", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(list, false);
                var plate = go.GetComponent<Image>();
                plate.color = line.Lit ? new Color(0.2f, 0.29f, 0.2f, 1f) : new Color(0.22f, 0.25f, 0.27f, 1f);
                plate.raycastTarget = false;
                UiSkin.Set(plate, UiPlate.Kind.Row, 5f, false);
                Place((RectTransform)go.transform, y, new Vector2(Inner, RowHeight));
                y += RowHeight + RowGap;
                float buttonWidth = line.Buttons.Count > 2 ? ButtonWidthSmall : ButtonWidth;
                for (int i = 0; i < line.Buttons.Count; i++)
                {
                    var (text, act, on) = line.Buttons[i];
                    Button button = MenuUi.Button(go.transform, "Button" + i, text, Vector2.zero, new Vector2(buttonWidth, 80f), () =>
                    {
                        act();
                        if (IsOpen)
                        {
                            Refresh();
                        }
                    }, null, 26);
                    button.interactable = on;
                    MenuUi.Rect(button.gameObject, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                        new Vector2(-14f - (line.Buttons.Count - 1 - i) * (buttonWidth + 10f), 0f), new Vector2(buttonWidth, 80f));
                }
                Text info = MenuUi.Label(go.transform, "Info", string.Empty, 23, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one);
                info.supportRichText = true;
                info.resizeTextForBestFit = true; // длинные переводы — мельче, но целиком
                info.resizeTextMinSize = 16;
                info.resizeTextMaxSize = 23;
                float width = Inner - 40f - line.Buttons.Count * (buttonWidth + 12f);
                MenuUi.Rect(info.gameObject, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(width, RowHeight - 8f));
                live.Add((info, line.Info));
            }
            list.sizeDelta = new Vector2(0f, y);
        }

        private static void Place(RectTransform rect, float y, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            rect.sizeDelta = size;
        }
    }
}
