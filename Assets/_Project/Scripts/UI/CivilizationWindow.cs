using System.Collections.Generic;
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
    /// «Новая цивилизация»: пока идёт задание — пять условий и кнопка «Основать поселение» с вопросом об имени; потом — само
    /// поселение: имя, жители и курс (<see cref="CourseData"/>). Первый раз открывается само, дальше — из Штаба и касанием знака
    /// у ворот. Ставит себя само на базе, в сцене его нет.
    /// </summary>
    public class CivilizationWindow : MonoBehaviour, IEscapeWindow
    {
        private const int Order = 39; // над окном Штаба (38)
        private const float Width = 1320f, Inner = Width - 90f;
        private const float RowHeight = 96f, RowGap = 8f;
        private const float CardWidth = (Inner - 16f) / 2f, CardHeight = 196f;

        private class Cell
        {
            public Image Plate;
            public Image Fill;
            public Text Info;
            public Text Mark;
        }

        private class Card
        {
            public CourseData Course;
            public Image Plate;
            public Button Button;
        }

        private CampController camp;
        private GameSession session;
        private NightAttackController attacks;
        private InputAction cancelAction;
        private Canvas canvas;
        private readonly List<Cell> cells = new List<Cell>();
        private readonly List<Card> cards = new List<Card>();
        private Image totalFill;
        private Text totalText;
        private Text noteText;
        private Button found;
        private GameObject dialog;
        private float nextRefresh;
        private float nextCheck;
        private bool shownFounded;

        public bool IsOpen => canvas != null;

        /// <summary>Есть что показать: задание идёт или поселение уже основано.</summary>
        public bool IsAvailable => camp != null && (camp.IsSettlement || camp.IsFoundingSettlement);

        void IEscapeWindow.Escape()
        {
            if (dialog != null)
            {
                CloseDialog();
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
                new GameObject("CivilizationWindow").AddComponent<CivilizationWindow>();
            }
        }

        public static void Show() => FindAnyObjectByType<CivilizationWindow>()?.Open();

        private void Awake() => cancelAction = new InputAction("CloseCivilization", InputActionType.Button, "<Gamepad>/buttonEast");

        private void Start()
        {
            session = GameSession.Instance;
            camp = FindAnyObjectByType<CampController>();
            attacks = camp.GetComponent<NightAttackController>();
            nextCheck = Time.unscaledTime + 3f;
            FindAnyObjectByType<DebugFold>()?.Add(Loc.Get("ui.civ.debug_open"), DebugOpen);
        }

        private void OnEnable() => cancelAction.Enable();

        private void OnDisable() => cancelAction.Disable();

        private void OnDestroy() => cancelAction.Dispose();

        private CivilizationState State => session.Camp.legacy.civ;

        /// <summary>
        /// Отладка: первый раз — выдать задание, не проходя «Наследие»; второй — считать условия выполненными;
        /// когда поселение есть — разрешить сменить курс сразу.
        /// </summary>
        private void DebugOpen()
        {
            if (camp.IsSettlement)
            {
                camp.DebugFreeCourse();
            }
            else if (camp.IsFoundingSettlement)
            {
                camp.DebugCivilizationReady = true;
            }
            else
            {
                session.Camp.quests.RemoveAll(q => q.id == CivilizationSettings.QuestId);
                session.Camp.quests.Add(new QuestState
                {
                    id = CivilizationSettings.QuestId, status = QuestState.Active, startUtcTicks = System.DateTime.UtcNow.Ticks,
                    baseline = new List<int> { 0, session.GetStat(GameSession.StatCivilization) },
                });
            }
            State.announced = true;
            session.Save();
            Open();
        }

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
            nextCheck = Time.unscaledTime + 2f;
            if (State.announced && State.readyTold || !camp.IsFoundingSettlement || !Quiet())
            {
                return;
            }
            if (!State.announced)
            {
                State.announced = true;
                session.Save();
                Open();
            }
            else if (camp.CanFound)
            {
                State.readyTold = true;
                session.Save();
                FindAnyObjectByType<QuestToast>()?.Show(Loc.Get("ui.civ.toast_ready"), Open);
            }
        }

        /// <summary>Ни боя, ни чужого окна.</summary>
        private bool Quiet()
        {
            if (Time.timeScale <= 0f || attacks != null && attacks.HoldsHero)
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

        public void Open()
        {
            if (!IsAvailable || attacks != null && attacks.IsBattle)
            {
                return;
            }
            Close();
            shownFounded = camp.IsSettlement;
            if (shownFounded)
            {
                BuildSettlement();
            }
            else
            {
                BuildGoals();
            }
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
            dialog = null;
            cells.Clear();
            cards.Clear();
        }

        private Transform Frame(float height, string title)
        {
            canvas = MenuUi.CreateCanvas(transform, "CivilizationCanvas", Order);
            MenuUi.Dim(canvas.transform, 0.65f);
            GameObject panel = MenuUi.Panel(canvas.transform, "Panel", new Vector2(Width, height));
            panel.GetComponent<UiWindowFit>().Wide = true;
            MenuUi.Title(panel.transform, title, 760f);
            GuideMark.OnTopic(panel, "civilization", new Vector2(-14f, -12f));
            return panel.transform;
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;
            if (shownFounded)
            {
                RefreshSettlement();
            }
            else
            {
                RefreshGoals();
            }
        }

        // ---------- Условия ----------

        private void BuildGoals()
        {
            const float barTop = 164f, rowsTop = barTop + 60f;
            float gainTop = rowsTop + CivilizationGoals.Count * (RowHeight + RowGap) + 4f;
            float height = gainTop + 92f + 14f + 82f + 26f;
            Transform root = Frame(height, Loc.Get("quest.legacy_civilization.title"));

            Text intro = MenuUi.Label(root, "Intro", Loc.Get("ui.civ.intro"), 25, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(Inner, 84f));
            Fit(intro, 17, 25);
            Place(intro.rectTransform, 74f, new Vector2(Inner, 84f), 0f);

            Image bar = Plate(root, "Total", new Color(0.085f, 0.075f, 0.065f, 1f), UiPlate.Kind.Groove, barTop, new Vector2(Inner, 50f), 0f);
            totalFill = Fill(bar.transform, new Vector2(Inner, 50f));
            totalText = MenuUi.Heading(bar.transform, "Text", string.Empty, 28, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(Inner - 20f, 50f));

            for (int i = 0; i < CivilizationGoals.Count; i++)
            {
                Image plate = Plate(root, "Row" + i, Color.gray, UiPlate.Kind.Row, rowsTop + i * (RowHeight + RowGap), new Vector2(Inner, RowHeight), 0f);
                var cell = new Cell { Plate = plate };
                cell.Mark = MenuUi.Heading(plate.transform, "Mark", string.Empty, 28, TextAnchor.MiddleCenter, new Vector2(Inner / 2f - 90f, 6f), new Vector2(160f, 60f));
                cell.Info = MenuUi.Label(plate.transform, "Info", string.Empty, 23, TextAnchor.MiddleLeft, new Vector2(-80f, 5f), new Vector2(Inner - 200f, RowHeight - 16f));
                cell.Info.supportRichText = true;
                Fit(cell.Info, 15, 23);
                var groove = new GameObject("Bar", typeof(RectTransform), typeof(Image));
                groove.transform.SetParent(plate.transform, false);
                MenuUi.Rect(groove, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(Inner - 24f, 8f));
                groove.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
                groove.GetComponent<Image>().raycastTarget = false;
                cell.Fill = Fill(groove.transform, new Vector2(Inner - 24f, 8f));
                cells.Add(cell);
            }

            noteText = MenuUi.Label(root, "Note", string.Empty, 24, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(Inner, 92f), MenuUi.TitleColor);
            Fit(noteText, 16, 24);
            Place(noteText.rectTransform, gainTop, new Vector2(Inner, 92f), 0f);
            float y = height - 108f;
            Button later = MenuUi.Button(root, "Later", Loc.Get("ui.expeditions.close"), Vector2.zero, new Vector2(330f, 82f), Close, null, 32);
            Place((RectTransform)later.transform, y, new Vector2(330f, 82f), -Inner / 2f + 165f);
            Button hq = MenuUi.Button(root, "Hq", Loc.Get("ui.hq.open"), Vector2.zero, new Vector2(330f, 82f), OpenHq, null, 32);
            Place((RectTransform)hq.transform, y, new Vector2(330f, 82f), -Inner / 2f + 165f + 346f);
            hq.interactable = camp.OutpostSlots > 0;
            found = MenuUi.Button(root, "Found", Loc.Get("ui.civ.found"), Vector2.zero, new Vector2(520f, 82f), () => AskName(false), MenuUi.AccentColor, 36);
            Place((RectTransform)found.transform, y, new Vector2(520f, 82f), Inner / 2f - 260f);
        }

        private void OpenHq()
        {
            Close();
            HqWindow.Show();
        }

        private void RefreshGoals()
        {
            List<CivilizationGoals.Row> rows = CivilizationGoals.Rows(camp);
            int done = 0;
            for (int i = 0; i < cells.Count && i < rows.Count; i++)
            {
                CivilizationGoals.Row row = rows[i];
                Cell cell = cells[i];
                Color mood = Mood(row.Share);
                done += row.Done ? 1 : 0;
                cell.Plate.color = row.Done ? new Color(0.2f, 0.29f, 0.2f, 1f) : new Color(0.22f, 0.25f, 0.27f, 1f);
                cell.Info.text = "<size=28><b>" + Loc.Get("ui.civ.row." + row.Id) + "</b></size>  " + row.Have + (row.Done ? string.Empty : "\n" + row.Tip);
                cell.Mark.text = row.Done ? Loc.Get("ui.civ.row.done") : Mathf.FloorToInt(row.Share * 100f) + "%";
                cell.Mark.color = mood;
                cell.Fill.fillAmount = row.Share;
                cell.Fill.color = mood;
            }
            totalFill.fillAmount = done / (float)CivilizationGoals.Count;
            totalFill.color = Mood(done >= CivilizationGoals.Count ? 1f : 0.6f) * 0.75f + Color.black * 0.25f;
            totalText.text = Loc.Format("ui.civ.total", done, CivilizationGoals.Count);
            found.interactable = camp.CanFound;
            found.targetGraphic.color = camp.CanFound ? MenuUi.AccentColor : new Color(0.27f, 0.25f, 0.23f, 1f); // рано — не зовёт нажать
            noteText.text = Loc.Get(camp.CanFound ? "ui.civ.ready" : "ui.civ.gain");
        }

        // ---------- Поселение ----------

        private void BuildSettlement()
        {
            const float cardsTop = 288f;
            int half = (camp.Civilization.courses.Count + 1) / 2;
            float noteTop = cardsTop + half * (CardHeight + 14f);
            float height = noteTop + 52f + 82f + 34f;
            Transform root = Frame(height, camp.SettlementName);

            Image plate = Plate(root, "About", new Color(0.2f, 0.29f, 0.2f, 1f), UiPlate.Kind.Row, 80f, new Vector2(Inner, 112f), 0f);
            totalText = MenuUi.Label(plate.transform, "Info", string.Empty, 25, TextAnchor.MiddleLeft, new Vector2(-140f, 0f), new Vector2(Inner - 320f, 100f));
            totalText.supportRichText = true;
            Fit(totalText, 17, 25);
            Button rename = MenuUi.Button(plate.transform, "Rename", Loc.Get("ui.civ.rename"), new Vector2(Inner / 2f - 148f, 0f), new Vector2(264f, 76f), () => AskName(true), null, 28);
            rename.interactable = true;

            Text head = MenuUi.Heading(root, "Head", Loc.Get("ui.civ.course_head"), 34, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(Inner, 46f), MenuUi.TitleColor);
            Place(head.rectTransform, 202f, new Vector2(Inner - 12f, 44f), 0f);
            Text hint = MenuUi.Label(root, "Hint", Loc.Format("ui.civ.course_hint", UiFormat.Tenth(camp.Civilization.courseHours)), 23, TextAnchor.MiddleLeft, Vector2.zero,
                new Vector2(Inner, 34f), MenuUi.DimTextColor);
            Fit(hint, 16, 23);
            Place(hint.rectTransform, 246f, new Vector2(Inner - 12f, 34f), 0f);

            for (int i = 0; i < camp.Civilization.courses.Count; i++)
            {
                CourseData course = camp.Civilization.courses[i];
                float x = (i % 2 == 0 ? -1f : 1f) * (CardWidth + 16f) / 2f;
                Image card = Plate(root, "Course_" + course.id, Color.gray, UiPlate.Kind.Row, cardsTop + i / 2 * (CardHeight + 14f), new Vector2(CardWidth, CardHeight), x);
                Text text = MenuUi.Label(card.transform, "Info", "<size=31><b>" + Loc.Get("civ.course." + course.id + ".name") + "</b></size>\n" + Effect(course), 24,
                    TextAnchor.UpperLeft, new Vector2(0f, 38f), new Vector2(CardWidth - 44f, 100f));
                text.supportRichText = true;
                Fit(text, 16, 24);
                Button button = MenuUi.Button(card.transform, "Set", string.Empty, new Vector2(0f, -56f), new Vector2(CardWidth - 40f, 66f), () => Ask(course), null, 28);
                cards.Add(new Card { Course = course, Plate = card, Button = button });
            }

            noteText = MenuUi.Label(root, "Note", string.Empty, 24, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(Inner, 44f), MenuUi.TitleColor);
            Fit(noteText, 16, 24);
            Place(noteText.rectTransform, noteTop, new Vector2(Inner, 40f), 0f);
            Button hq = MenuUi.Button(root, "Hq", Loc.Get("ui.hq.open"), Vector2.zero, new Vector2(400f, 82f), OpenHq, null, 32);
            Place((RectTransform)hq.transform, height - 108f, new Vector2(400f, 82f), -212f);
            hq.interactable = camp.OutpostSlots > 0;
            Button close = MenuUi.Button(root, "Close", Loc.Get("ui.expeditions.close"), Vector2.zero, new Vector2(400f, 82f), Close, null, 32);
            Place((RectTransform)close.transform, height - 108f, new Vector2(400f, 82f), 212f);
        }

        private static string Effect(CourseData course) =>
            Loc.Format("civ.course." + course.id + ".effect", Mathf.RoundToInt(course.bonus * 100f), course.outpostPower);

        private void RefreshSettlement()
        {
            var outposts = camp.GetComponent<OutpostController>();
            totalText.text = "<size=30><b>" + Loc.Format("ui.civ.people", camp.Population) + "</b></size>\n" +
                             Loc.Format("ui.hq.outposts", outposts.All.Count, outposts.Slots) + "\n" + Loc.Get("ui.civ.status");
            float wait = camp.SecondsToCourse;
            CourseData now = camp.Course;
            foreach (Card card in cards)
            {
                bool mine = card.Course == now;
                card.Plate.color = mine ? new Color(0.2f, 0.29f, 0.2f, 1f) : new Color(0.22f, 0.25f, 0.27f, 1f);
                card.Button.interactable = !mine && wait <= 0f;
                MenuUi.SetButtonText(card.Button, Loc.Get(mine ? "ui.civ.course_now" : "ui.civ.course_set"));
            }
            noteText.text = now == null ? Loc.Get("ui.civ.course_none") : wait > 0f ? Loc.Format("ui.civ.course_wait", UiFormat.Time(wait)) : Loc.Get("ui.civ.course_free");
        }

        private void Ask(CourseData course)
        {
            dialog = MenuUi.Confirm(canvas.transform, Loc.Format("ui.civ.course_confirm", Loc.Get("civ.course." + course.id + ".name"),
                    UiFormat.Tenth(camp.Civilization.courseHours)), Loc.Get("ui.civ.course_set"), Loc.Get("ui.settings.cancel"), () =>
            {
                dialog = null;
                if (camp.TrySetCourse(course))
                {
                    Audio.SoundPlayer.PlayUi("quest_new");
                }
                Refresh();
            }, () => dialog = null, true, 34f);
        }

        // ---------- Имя ----------

        private void AskName(bool rename)
        {
            if (!rename && !camp.CanFound)
            {
                Refresh();
                return;
            }
            dialog = new GameObject("NameDialog", typeof(RectTransform));
            dialog.transform.SetParent(canvas.transform, false);
            var rect = dialog.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            MenuUi.Dim(dialog.transform, 0.7f);
            Transform box = MenuUi.Panel(dialog.transform, "Panel", new Vector2(1040f, 470f)).transform;
            MenuUi.Title(box, Loc.Get(rename ? "ui.civ.rename" : "ui.civ.name_title"));
            Text hint = MenuUi.Label(box, "Hint", Loc.Format("ui.civ.name_hint", Loc.Get("civ.default_name")), 30, TextAnchor.MiddleCenter, new Vector2(0f, 112f), new Vector2(940f, 84f));
            Fit(hint, 20, 30);
            InputField field = MenuUi.Input(box, "Name", rename ? State.name : string.Empty, Loc.Get("civ.default_name"),
                CivilizationSettings.MaxNameLength, new Vector2(0f, 14f), new Vector2(760f, 92f));
            field.onValidateInput = (text, index, c) => SaveSlots.IsTitleChar(c) ? c : '\0';
            MenuUi.Button(box, "Yes", Loc.Get(rename ? "ui.slots.save" : "ui.civ.found_yes"), new Vector2(-230f, -140f), new Vector2(400f, 100f),
                () => ApplyName(rename, field.text), MenuUi.AccentColor);
            MenuUi.Button(box, "No", Loc.Get("ui.settings.cancel"), new Vector2(230f, -140f), new Vector2(400f, 100f), CloseDialog);
            field.onSubmit.AddListener(value => ApplyName(rename, value));
            if (!TouchScreenKeyboard.isSupported)
            {
                field.ActivateInputField(); // на телефоне клавиатура закрыла бы пол-экрана, хотя имя не обязательно
            }
        }

        private void CloseDialog()
        {
            if (dialog != null)
            {
                dialog.SetActive(false);
                Destroy(dialog);
                dialog = null;
            }
        }

        private void ApplyName(bool rename, string value)
        {
            if (dialog == null)
            {
                return; // Enter и кнопка в одном кадре
            }
            CloseDialog();
            if (rename)
            {
                camp.RenameSettlement(value);
                Open();
                return;
            }
            if (!camp.TryFoundSettlement(value))
            {
                Refresh();
                return;
            }
            Close();
            FindAnyObjectByType<SettlementSign>()?.Celebrate();
            FindAnyObjectByType<QuestToast>()?.Show(Loc.Format("ui.civ.toast_founded", camp.SettlementName), Open);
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
