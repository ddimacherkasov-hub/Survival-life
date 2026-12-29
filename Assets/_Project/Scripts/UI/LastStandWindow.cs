using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// «Последний рубеж»: предупреждение по радио и список подготовки. Первый раз открывается само, когда началось задание
    /// <see cref="LastStandSettings.QuestId"/>, дальше — из Штаба и по плашке при входе на базу. Бой начинает только игрок.
    /// Ставит себя само на базе, в сцене его нет.
    /// </summary>
    public class LastStandWindow : MonoBehaviour, IEscapeWindow
    {
        private const int Order = 39; // над окном Штаба (38)
        private const float Width = 1420f, Height = 900f, Inner = Width - 80f;
        private const float RowWidth = (Inner - 16f) / 2f, RowHeight = 108f, RowGap = 8f, RowsTop = 262f;

        private class Cell
        {
            public Image Plate;
            public Image Fill;
            public Text Info;
            public Text Mark;
        }

        private CampController camp;
        private NightAttackController attacks;
        private GameSession session;
        private LastStandSettings settings;
        private InputAction cancelAction;
        private Canvas canvas;
        private readonly List<Cell> cells = new List<Cell>();
        private Image totalFill;
        private Text totalText;
        private Text problemText;
        private Button fight;
        private Button refill;
        private GameObject confirm;
        private float nextRefresh;
        private float nextCheck;
        private bool reminded;

        public bool IsOpen => canvas != null;
        public Button FightButton => fight;

        void IEscapeWindow.Escape()
        {
            if (confirm != null)
            {
                Destroy(confirm);
                confirm = null;
                return;
            }
            Close();
        }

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
                new GameObject("LastStandWindow").AddComponent<LastStandWindow>();
            }
        }

        private void Awake() => cancelAction = new InputAction("CloseLastStand", InputActionType.Button, "<Gamepad>/buttonEast");

        private void Start()
        {
            session = GameSession.Instance;
            settings = LastStandSettings.Load();
            camp = FindAnyObjectByType<CampController>();
            attacks = camp.GetComponent<NightAttackController>();
            nextCheck = Time.unscaledTime + 3f;
            FindAnyObjectByType<DebugFold>()?.Add(Loc.Get("ui.stand.debug_open"), DebugOpen);
        }

        /// <summary>Отладка: выдать задание, не проходя «Наследие», и открыть окно. Уже отбитый рубеж — заново.</summary>
        private void DebugOpen()
        {
            State.won = false;
            if (!IsWaiting)
            {
                session.Camp.quests.RemoveAll(q => q.id == LastStandSettings.QuestId);
                session.Camp.quests.Add(new QuestState
                {
                    id = LastStandSettings.QuestId, status = QuestState.Active, startUtcTicks = System.DateTime.UtcNow.Ticks,
                    baseline = new List<int> { session.GetStat(GameSession.StatLastStand) },
                });
            }
            State.announced = true;
            session.Save();
            Open();
        }

        private void OnEnable() => cancelAction.Enable();

        private void OnDisable() => cancelAction.Disable();

        private void OnDestroy() => cancelAction.Dispose();

        private LastStandState State => session.Camp.legacy.stand;

        /// <summary>Задание идёт, рубеж ещё не отбит.</summary>
        public bool IsWaiting => settings != null && session != null && !State.won &&
                                 session.Camp.quests.Exists(q => q.id == LastStandSettings.QuestId && q.status == QuestState.Active);

        private void Update()
        {
            if (IsOpen)
            {
                if (cancelAction.WasPressedThisFrame())
                {
                    ((IEscapeWindow)this).Escape();
                }
                else if (Time.unscaledTime >= nextRefresh)
                {
                    Refresh();
                }
                return;
            }
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + 1f;
            if (reminded || !IsWaiting || !Quiet())
            {
                return;
            }
            reminded = true;
            if (State.announced)
            {
                FindAnyObjectByType<QuestToast>()?.Show(Loc.Get(State.battle.fighting ? "ui.stand.toast_resume" : "ui.stand.toast"), Open);
                return;
            }
            State.announced = true;
            session.Save();
            Open();
        }

        /// <summary>Ни боя, ни чужого окна.</summary>
        private bool Quiet()
        {
            if (Time.timeScale <= 0f || attacks.HoldsHero)
            {
                return false;
            }
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>())
            {
                if (behaviour is IEscapeWindow window && window.IsOpen)
                {
                    return false;
                }
            }
            return true;
        }

        public static void Show() => FindAnyObjectByType<LastStandWindow>()?.Open();

        public void Open()
        {
            if (!IsWaiting || attacks.IsBattle)
            {
                return;
            }
            Close();
            Build();
            Refresh();
            string lang = "stand_radio_voice_" + GameSettings.Language;
            SoundPlayer.PlayUi(SoundPlayer.First(lang, "stand_radio_voice", "radio"));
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
            confirm = null;
            cells.Clear();
        }

        // ---------- Окно ----------

        private void Build()
        {
            canvas = MenuUi.CreateCanvas(transform, "LastStandCanvas", Order);
            MenuUi.Dim(canvas.transform, 0.65f);
            GameObject panel = MenuUi.Panel(canvas.transform, "Panel", new Vector2(Width, Height));
            panel.GetComponent<UiWindowFit>().Wide = true;
            Transform root = panel.transform;

            Image radio = Plate(root, "Radio", new Color(0.11f, 0.16f, 0.12f, 1f), UiPlate.Kind.Groove, 72f, new Vector2(Inner, 118f), 0f);
            Text voice = MenuUi.Label(radio.transform, "Voice", Loc.Get("ui.stand.radio"), 25, TextAnchor.MiddleLeft, Vector2.zero,
                new Vector2(Inner - 44f, 106f), new Color(0.72f, 0.93f, 0.66f));
            Fit(voice, 17, 25);

            Image bar = Plate(root, "Total", new Color(0.085f, 0.075f, 0.065f, 1f), UiPlate.Kind.Groove, 200f, new Vector2(Inner, 50f), 0f);
            totalFill = Fill(bar.transform, new Vector2(Inner, 50f));
            totalText = MenuUi.Heading(bar.transform, "Text", string.Empty, 27, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(Inner - 20f, 50f));
            Fit(totalText, 18, 27);

            LastStandReadiness ready = LastStandReadiness.Of(camp, session, settings);
            for (int i = 0; i < ready.Rows.Count; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (RowWidth + 16f) / 2f;
                Image plate = Plate(root, "Row_" + ready.Rows[i].Id, Color.gray, UiPlate.Kind.Row, RowsTop + i / 2 * (RowHeight + RowGap), new Vector2(RowWidth, RowHeight), x);
                var cell = new Cell { Plate = plate };
                cell.Mark = MenuUi.Heading(plate.transform, "Mark", string.Empty, 28, TextAnchor.MiddleCenter, new Vector2(RowWidth / 2f - 62f, 8f), new Vector2(110f, 60f));
                cell.Info = MenuUi.Label(plate.transform, "Info", string.Empty, 22, TextAnchor.MiddleLeft, new Vector2(-50f, 6f), new Vector2(RowWidth - 136f, RowHeight - 18f));
                cell.Info.supportRichText = true;
                Fit(cell.Info, 15, 22);
                var groove = new GameObject("Bar", typeof(RectTransform), typeof(Image));
                groove.transform.SetParent(plate.transform, false);
                MenuUi.Rect(groove, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(RowWidth - 24f, 8f));
                groove.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
                groove.GetComponent<Image>().raycastTarget = false;
                cell.Fill = Fill(groove.transform, new Vector2(RowWidth - 24f, 8f));
                cells.Add(cell);
            }

            float bottom = RowsTop + (ready.Rows.Count + 1) / 2 * (RowHeight + RowGap) + 2f;
            problemText = MenuUi.Label(root, "Problem", string.Empty, 23, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(Inner, 56f));
            problemText.supportRichText = true;
            Fit(problemText, 16, 23);
            Place(problemText.rectTransform, bottom, new Vector2(Inner, 56f), 0f);
            float y = Height - 100f;
            Button later = MenuUi.Button(root, "Later", Loc.Get("ui.stand.later"), Vector2.zero, new Vector2(330f, 82f), Close, null, 32);
            Place((RectTransform)later.transform, y, new Vector2(330f, 82f), -Inner / 2f + 165f);
            refill = MenuUi.Button(root, "Refill", Loc.Get("ui.pack.refill"), Vector2.zero, new Vector2(330f, 82f), () =>
            {
                session.Refill();
                Refresh();
            }, null, 32);
            Place((RectTransform)refill.transform, y, new Vector2(330f, 82f), -Inner / 2f + 165f + 350f);
            fight = MenuUi.Button(root, "Fight", Loc.Get(State.battle.fighting ? "ui.stand.resume" : "ui.stand.fight"), Vector2.zero,
                new Vector2(560f, 82f), AskFight, MenuUi.AccentColor, 36);
            Place((RectTransform)fight.transform, y, new Vector2(560f, 82f), Inner / 2f - 280f);
            MenuUi.Title(root, Loc.Get("quest.legacy_last_stand.title"), 700f);
            GuideMark.OnTopic(panel, "last_stand", new Vector2(-14f, -12f));
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;
            LastStandReadiness ready = LastStandReadiness.Of(camp, session, settings);
            for (int i = 0; i < cells.Count && i < ready.Rows.Count; i++)
            {
                LastStandReadiness.Row row = ready.Rows[i];
                Cell cell = cells[i];
                Color mood = Mood(row.Share);
                cell.Plate.color = row.Done ? new Color(0.2f, 0.29f, 0.2f, 1f) : new Color(0.22f, 0.25f, 0.27f, 1f);
                cell.Info.text = "<size=27><b>" + Loc.Get("ui.stand.row." + row.Id) + "</b></size>  " + row.Have + "\n" + (row.Done ? Loc.Get("ui.stand.row.done") : row.Tip);
                cell.Mark.text = Mathf.FloorToInt(row.Share * 100f + 0.5f) + "%";
                cell.Mark.color = mood;
                cell.Fill.fillAmount = row.Share;
                cell.Fill.color = mood;
            }
            float total = ready.Total;
            totalFill.fillAmount = total;
            totalFill.color = Mood(total >= settings.goodReadiness ? 1f : total >= settings.fairReadiness ? 0.6f : 0.2f) * 0.75f + Color.black * 0.25f;
            totalText.text = Loc.Format("ui.stand.total", Mathf.FloorToInt(total * 100f + 0.5f), Loc.Get(total >= settings.goodReadiness ? "ui.stand.total_good"
                : total >= settings.fairReadiness ? "ui.stand.total_fair" : "ui.stand.total_weak"));
            string problem = attacks.CheckStand();
            fight.interactable = problem == null;
            refill.interactable = session.CanRefill;
            problemText.text = problem != null ? UiFormat.Warning(Loc.Get(problem))
                : State.battle.fighting ? Loc.Format("ui.stand.note_resume", State.wave, settings.waves.Count)
                : State.tries > 0 ? Loc.Get("ui.stand.note_retry") : Loc.Get("ui.stand.note");
        }

        private void AskFight()
        {
            float total = LastStandReadiness.Of(camp, session, settings).Total;
            if (total >= settings.goodReadiness || State.battle.fighting)
            {
                Fight();
                return;
            }
            confirm = MenuUi.Confirm(canvas.transform, Loc.Get(total >= settings.fairReadiness ? "ui.stand.confirm_fair" : "ui.stand.confirm_weak"),
                Loc.Get("ui.stand.confirm_yes"), Loc.Get("ui.stand.confirm_no"), Fight, null, true, 40f);
        }

        private void Fight()
        {
            if (attacks.CheckStand() != null)
            {
                Refresh();
                return;
            }
            Close();
            attacks.StartLastStand(settings);
        }

        // ---------- Мелочи ----------

        private static Color Mood(float share) => share >= 0.995f ? new Color(0.55f, 0.85f, 0.42f)
            : share >= 0.5f ? new Color(0.98f, 0.78f, 0.36f) : new Color(0.95f, 0.42f, 0.28f);

        private static void Fit(Text text, int min, int max)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = min;
            text.resizeTextMaxSize = max;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static Image Plate(Transform root, string name, Color color, UiPlate.Kind kind, float y, Vector2 size, float x)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            UiSkin.Set(image, kind, 5f, false);
            Place((RectTransform)go.transform, y, size, x);
            return image;
        }

        private static Image Fill(Transform root, Vector2 size)
        {
            var go = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            MenuUi.Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            UiSkin.Set(image, UiPlate.Kind.Fill, 0f, false);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            return image;
        }

        private static void Place(RectTransform rect, float y, Vector2 size, float x)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = size;
        }
    }
}
