using System.Collections.Generic;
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
    /// «Дневник Вилли»: раскрытая тетрадь, слева карточки или список, справа запись. Вкладки: записки, враги, боссы.
    /// Ставит себя сам на базе и в рейде, сцены пересоздавать не нужно. На базе открывается кнопкой слева от «Героя» и из окна
    /// заданий, в рейде — из паузы. Замечает первого убитого каждого вида и пишет об этом строкой в ленте находок:
    /// бой она не останавливает и ничего не закрывает. Не путать с журналом лагеря (<see cref="AwayWindow"/>): там события.
    /// </summary>
    public class DiaryWindow : MonoBehaviour, IEscapeWindow
    {
        public enum Tab { Notes, Enemies, Bosses }

        private const int Order = 65; // над паузой (60): в рейде открывается из неё
        private const float PageWidth = 760f;

        private static Color InkColor => new Color(0.17f, 0.12f, 0.08f);
        private static Color DimInkColor => new Color(0.40f, 0.31f, 0.21f);
        private static Color RedInkColor => new Color(0.60f, 0.12f, 0.07f);
        private static Color GreenInkColor => new Color(0.13f, 0.36f, 0.14f);
        private static Color PhotoColor => new Color(0.95f, 0.92f, 0.84f);
        private static Color ChosenPhotoColor => new Color(1f, 0.79f, 0.36f);
        private static Color BackdropColor => new Color(0.36f, 0.40f, 0.36f);
        private static Color UnknownBackdropColor => new Color(0.50f, 0.47f, 0.40f);
        private static Color SilhouetteColor => new Color(0.10f, 0.08f, 0.06f, 0.82f);
        private static Color ChosenTabColor => new Color(0.36f, 0.42f, 0.36f, 1f);

        private readonly List<Image> cells = new List<Image>();
        private readonly List<string> known = new List<string>();
        private DiaryBook book;
        private GameSession session;
        private InputAction cancelAction;
        private Button openButton;
        private GameObject openMark;
        private bool newsDirty;
        private float nextCoverCheck;
        private Canvas canvas;
        private RectTransform spread;
        private RectTransform left;
        private RectTransform right;
        private readonly Button[] tabs = new Button[3];

        public DiaryBook Book => book;
        public bool IsOpen => canvas != null;
        public Tab Current { get; private set; } = Tab.Enemies;

        void IEscapeWindow.Escape() => Close();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Герой есть и на базе, и в рейде; в главном меню дневника нет
            DiaryBook book = GameObject.FindWithTag("Player") != null ? DiaryBook.Load() : null;
            if (book != null)
            {
                new GameObject("Diary").AddComponent<DiaryWindow>().book = book;
            }
        }

        private void Awake()
        {
            cancelAction = new InputAction("CloseDiary", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable() => cancelAction.Enable();

        private void OnDisable() => cancelAction.Disable();

        private void Start()
        {
            session = GameSession.Instance;
            book.Begin();
            foreach (DiaryEntry entry in book.Entries)
            {
                if (entry.IsOpen)
                {
                    known.Add(entry.Id);
                }
            }
            session.StatChanged += OnStatChanged;
            PutButton();
        }

        private void OnDestroy()
        {
            cancelAction.Dispose();
            if (session != null)
            {
                session.StatChanged -= OnStatChanged;
            }
        }

        private void Update()
        {
            if (IsOpen && cancelAction.WasPressedThisFrame())
            {
                Close();
            }
            if (newsDirty)
            {
                newsDirty = false;
                RefreshMark();
            }
            if (openButton != null && Time.unscaledTime >= nextCoverCheck)
            {
                nextCoverCheck = Time.unscaledTime + 0.1f;
                bool free = !UiWindowFit.Covers((RectTransform)openButton.transform, transform);
                if (openButton.gameObject.activeSelf != free)
                {
                    openButton.gameObject.SetActive(free); // планшет: иначе лежит поверх окна сборов
                }
            }
        }

        // ---------- Новая запись ----------

        private void OnStatChanged(string key)
        {
            newsDirty = true;
            if (key == null || !key.StartsWith(Raid.RaidStats.KillsByTypePrefix))
            {
                return;
            }
            string id = key.Substring(Raid.RaidStats.KillsByTypePrefix.Length);
            foreach (DiaryEntry entry in book.Entries)
            {
                if (entry.Id == id && !known.Contains(id))
                {
                    known.Add(id);
                    var feed = FindAnyObjectByType<PickupFeed>();
                    if (feed != null)
                    {
                        feed.Note(book.icon, Loc.Format("ui.diary.new_entry", Loc.Get(entry.NameKey)));
                    }
                    return;
                }
            }
        }

        // ---------- Кнопка на базе ----------

        /// <summary>Кнопка — ребёнок «Героя»: видна и спрятана вместе с ней (обучение, бой с ордой).</summary>
        private void PutButton()
        {
            var hero = FindAnyObjectByType<HeroButton>();
            Button anchor = hero != null ? hero.Button : null;
            if (anchor == null)
            {
                return;
            }
            float height = ((RectTransform)anchor.transform).rect.height;
            var size = new Vector2(196f, height);
            openButton = MenuUi.Button(anchor.transform, "DiaryButton", string.Empty, Vector2.zero, size, () => Open(), new Color(0.46f, 0.33f, 0.20f, 1f));
            MenuUi.Rect(openButton.gameObject, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), size);
            var icon = Box(openButton.transform, "Icon", new Vector2(-68f, 0f), Vector2.one * (height - 6f)).gameObject.AddComponent<Image>();
            icon.sprite = book.icon;
            icon.raycastTarget = false;
            MenuUi.Heading(openButton.transform, "Label", Loc.Get("ui.quests.diary"), UiText.BaseSize(anchor.GetComponentInChildren<Text>()), TextAnchor.MiddleCenter, new Vector2(20f, 0f), new Vector2(136f, height));
            openMark = Mark(openButton.transform, "!", new Vector2(-4f, 8f), 30f, 30f, 22);
            RefreshMark();
        }

        private void RefreshMark()
        {
            if (openMark != null)
            {
                openMark.SetActive(book.HasNews);
            }
        }

        /// <summary>Рыжая метка в правом верхнем углу.</summary>
        private static GameObject Mark(Transform parent, string text, Vector2 offset, float width, float height, int size)
        {
            var go = new GameObject("NewMark", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            MenuUi.Rect(go, Vector2.one, Vector2.one, offset, new Vector2(width, height));
            var image = go.GetComponent<Image>();
            image.color = MenuUi.AccentColor;
            image.raycastTarget = false;
            UiSkin.Set(image, UiPlate.Kind.Button, 7f, false);
            MenuUi.Heading(go.transform, "Text", text, size, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(width, height));
            return go;
        }

        // ---------- Окно ----------

        /// <summary>Открыть там, где есть новое; нет нового — где закрыли.</summary>
        public void Open()
        {
            DiaryEntry fresh = book.NewOnes.Find(e => true);
            Open(fresh == null ? Current : fresh.IsBoss ? Tab.Bosses : Tab.Enemies);
        }

        public void Open(Tab tab)
        {
            if (!IsOpen)
            {
                canvas = MenuUi.CreateCanvas(transform, "DiaryWindow", Order);
                MenuUi.Dim(canvas.transform, 0.72f);
                Transform panel = Box(canvas.transform, "Panel", Vector2.zero, new Vector2(1800f, 1046f));
                panel.gameObject.AddComponent<UiWindowFit>().Wide = true;
                string[] keys = { "notes", "enemies", "bosses" };
                for (int i = 0; i < tabs.Length; i++)
                {
                    var target = (Tab)i;
                    tabs[i] = MenuUi.Button(panel, "Tab" + target, Loc.Get("ui.diary." + keys[i]), new Vector2(-735f + i * 312f, 472f), new Vector2(300f, 92f), () => Turn(target));
                }
                Image plate = Block(panel, "TitlePlate", new Vector2(311f, 472f), new Vector2(520f, 92f), new Color(0.36f, 0.12f, 0.08f, 1f));
                UiSkin.Set(plate, UiPlate.Kind.Button, 12f, true);
                MenuUi.Heading(plate.transform, "Title", Loc.Get("ui.diary.title"), 46, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(500f, 80f), MenuUi.TitleColor);
                MenuUi.Button(panel, "Close", Loc.Get("ui.common.close"), new Vector2(735f, 472f), new Vector2(300f, 92f), Close, MenuUi.AccentColor);
                var paper = Box(panel, "Book", new Vector2(0f, -52f), new Vector2(1800f, 936f)).gameObject.AddComponent<RawImage>();
                paper.texture = book.page;
                spread = paper.rectTransform;
            }
            Turn(tab);
            book.MarkOpened();
            newsDirty = true;
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            Destroy(canvas.gameObject);
            canvas = null;
            cells.Clear();
            newsDirty = true;
        }

        /// <summary>Открыть вкладку.</summary>
        public void Turn(Tab tab)
        {
            Current = tab;
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].image.color = i == (int)tab ? ChosenTabColor : MenuUi.ButtonColor;
            }
            cells.Clear();
            Page(ref left, "Left", -440f);
            Page(ref right, "Right", 445f);
            if (tab == Tab.Notes)
            {
                ShowNotes();
            }
            else
            {
                ShowEntries(tab == Tab.Enemies ? book.enemies : book.bosses);
            }
        }

        private void Page(ref RectTransform page, string name, float x)
        {
            if (page != null)
            {
                page.gameObject.SetActive(false); // Destroy сработает только в конце кадра
                Destroy(page.gameObject);
            }
            page = Box(spread, name, new Vector2(x, 0f), new Vector2(PageWidth, 860f));
        }

        private static RectTransform Box(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return MenuUi.Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
        }

        private static Image Block(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var image = Box(parent, name, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Надпись чернилами. Не помещается (длинный перевод, крупный текст в настройках) — ужимается.</summary>
        private static Text Ink(Transform parent, string name, string text, int size, TextAnchor anchor, Vector2 position, Vector2 box, Color color, bool heavy = false)
        {
            Text label = MenuUi.Label(parent, name, text, size, anchor, position, box, color);
            if (heavy)
            {
                label.font = UiSkin.Heavy;
            }
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = size;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        // ---------- Зомби, рейдеры, боссы ----------

        private void ShowEntries(List<DiaryEntry> list)
        {
            // Врагов много — сетка 4×4, 5×4, 5×5 или 6×5, боссов мало — 3×3 крупнее. Свободное место в конце — счёт
            int columns = list.Count > 24 ? 6 : list.Count > 15 ? 5 : list.Count > 9 ? 4 : 3;
            Vector2 step = new Vector2(PageWidth / columns, list.Count > 19 ? 171f : columns > 3 ? 214f : 285f);
            Vector2 At(int i) => new Vector2((i % columns - (columns - 1) * 0.5f) * step.x, 430f - (i / columns + 0.5f) * step.y);
            int first = -1, open = 0;
            for (int i = 0; i < list.Count; i++)
            {
                DiaryEntry entry = list[i];
                Card(list, i, At(i), step - new Vector2(16f, 14f));
                open += entry.IsOpen ? 1 : 0;
                if (entry.IsOpen && (first < 0 || (entry.IsNew && !list[first].IsNew)))
                {
                    first = i; // сразу показать новую запись, а нет новых — первую открытую
                }
            }
            int free = columns - list.Count % columns;
            Vector2 count = (At(list.Count) + At(list.Count + free - 1)) * 0.5f;
            Ink(left, "Count", open + " / " + list.Count, 78, TextAnchor.MiddleCenter, count + new Vector2(0f, 26f), new Vector2(step.x * free - 20f, 100f), RedInkColor, true);
            Ink(left, "CountLabel", Loc.Get("ui.diary.count"), 28, TextAnchor.MiddleCenter, count + new Vector2(0f, -44f), new Vector2(step.x * free - 20f, 44f), DimInkColor);
            Choose(list, Mathf.Max(0, first));
        }

        /// <summary>Карточка — фотография с подписью на белом поле.</summary>
        private void Card(List<DiaryEntry> list, int index, Vector2 position, Vector2 size)
        {
            DiaryEntry entry = list[index];
            Image card = Block(left, "Card_" + entry.Id, position, size, PhotoColor);
            card.raycastTarget = true;
            card.transform.localRotation = Quaternion.Euler(0f, 0f, (index * 7 % 5 - 2) * 0.6f); // приклеены не по линейке
            card.gameObject.AddComponent<Shadow>().effectColor = new Color(0.15f, 0.08f, 0.02f, 0.55f);
            card.GetComponent<Shadow>().effectDistance = new Vector2(3f, -4f);
            var button = card.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => Choose(list, index));
            const float caption = 44f;
            Photo(card.transform, entry, new Vector2(0f, caption * 0.5f - 2f), new Vector2(size.x - 16f, size.y - caption - 12f));
            Ink(card.transform, "Name", entry.IsOpen ? Loc.Get(entry.NameKey) : "???", 26, TextAnchor.MiddleCenter,
                new Vector2(0f, -size.y * 0.5f + caption * 0.5f + 2f), new Vector2(size.x - 12f, caption - 4f), entry.IsOpen ? InkColor : DimInkColor, true);
            if (entry.IsNew)
            {
                Mark(card.transform, Loc.Get("ui.diary.new"), new Vector2(8f, 8f), Mathf.Min(112f, size.x - 8f), 38f, 24);
            }
            cells.Add(card);
        }

        /// <summary>Портрет во всю рамку, лишнее срезано снизу; не встреченный — тёмный силуэт.</summary>
        private static void Photo(Transform parent, DiaryEntry entry, Vector2 position, Vector2 size)
        {
            Image back = Block(parent, "Backdrop", position, size, entry.IsOpen ? BackdropColor : UnknownBackdropColor);
            var picture = Box(back.transform, "Picture", Vector2.zero, size).gameObject.AddComponent<RawImage>();
            picture.texture = entry.picture;
            float seen = Mathf.Min(1f, size.y / size.x * entry.picture.width / entry.picture.height); // широкая рамка — видно верх портрета
            picture.uvRect = new Rect(0f, (1f - seen) * 0.92f, 1f, seen);
            picture.color = entry.IsOpen ? Color.white : SilhouetteColor;
            picture.raycastTarget = false;
        }

        public void Choose(List<DiaryEntry> list, int index)
        {
            DiaryEntry entry = list[index];
            for (int i = 0; i < cells.Count; i++)
            {
                cells[i].color = i == index ? ChosenPhotoColor : PhotoColor;
            }
            Page(ref right, "Right", 445f);
            bool open = entry.IsOpen;

            Image photo = Block(right, "Photo", new Vector2(-228f, 232f), new Vector2(300f, 384f), PhotoColor);
            photo.transform.localRotation = Quaternion.Euler(0f, 0f, 1.6f);
            photo.gameObject.AddComponent<Shadow>().effectColor = new Color(0.15f, 0.08f, 0.02f, 0.55f);
            photo.GetComponent<Shadow>().effectDistance = new Vector2(4f, -5f);
            Photo(photo.transform, entry, new Vector2(0f, 0f), new Vector2(276f, 360f));
            Image tape = Block(photo.transform, "Tape", new Vector2(0f, 190f), new Vector2(120f, 34f), new Color(0.86f, 0.78f, 0.52f, 0.78f));
            tape.transform.localRotation = Quaternion.Euler(0f, 0f, -4f);

            const float x = 158f, width = 430f;
            Ink(right, "Name", open ? Loc.Get(entry.NameKey) : "???", 50, TextAnchor.MiddleLeft, new Vector2(x, 394f), new Vector2(width, 64f), RedInkColor, true);
            if (!open)
            {
                Ink(right, "Unknown", Loc.Get(entry.IsBoss ? "ui.diary.unknown_boss" : "ui.diary.unknown"), 32, TextAnchor.UpperLeft,
                    new Vector2(x, 230f), new Vector2(width, 220f), DimInkColor);
                return;
            }
            string kills = Loc.Format(entry.IsBoss ? "ui.diary.wins" : "ui.diary.kills", entry.Kills);
            LocationData place = entry.IsBoss && GameSession.Instance.Locations != null ? GameSession.Instance.Locations.GetById(entry.bossLocationId) : null;
            Ink(right, "Kills", place != null ? kills + " · " + Loc.Get(place.nameKey) : kills, 28, TextAnchor.MiddleLeft, new Vector2(x, 344f), new Vector2(width, 40f), DimInkColor);

            List<DiaryText.Row> rows = DiaryText.Stats(entry);
            for (int i = 0; i < rows.Count; i++)
            {
                float y = 292f - i * 52f;
                Ink(right, "Label" + i, rows[i].Label, 28, TextAnchor.MiddleLeft, new Vector2(x - 122f, y), new Vector2(186f, 46f), InkColor);
                Ink(right, "Value" + i, rows[i].Value, 32, TextAnchor.MiddleRight, new Vector2(x + 94f, y), new Vector2(242f, 46f), InkColor, true);
                Block(right, "Line" + i, new Vector2(x, y - 25f), new Vector2(width, 2f), new Color(0.3f, 0.2f, 0.1f, 0.28f));
            }

            List<string> weak = DiaryText.Weak(entry), strong = DiaryText.Strong(entry);
            Facts("Weak", "ui.diary.weak", weak.Count > 0 ? string.Join(" · ", weak) : Loc.Get("ui.diary.weak_none"), 4f, GreenInkColor);
            if (strong.Count > 0)
            {
                Facts("Strong", "ui.diary.strong", string.Join(" · ", strong), -92f, RedInkColor);
            }
            string burn = DiaryText.Burn(entry), text = Loc.Get(entry.TextKey);
            float top = strong.Count > 0 ? -178f : -82f;
            Ink(right, "NotesTitle", Loc.Get("ui.diary.remarks"), 26, TextAnchor.MiddleLeft, new Vector2(0f, top - 20f), new Vector2(PageWidth - 20f, 36f), DimInkColor);
            Ink(right, "Notes", burn.Length > 0 ? text + "\n<color=#991F12>" + burn + "</color>" : text, 32, TextAnchor.UpperLeft,
                new Vector2(0f, (top - 44f - 424f) * 0.5f), new Vector2(PageWidth - 20f, 424f + top - 44f), InkColor).lineSpacing = 1.08f;

            if (entry.IsNew)
            {
                entry.MarkSeen();
                Transform mark = cells[index].transform.Find("NewMark");
                if (mark != null)
                {
                    Destroy(mark.gameObject);
                }
            }
        }

        /// <summary>Заголовок и под ним список: «Слабости», «Держит удар».</summary>
        private void Facts(string name, string key, string text, float y, Color color)
        {
            Ink(right, name + "Title", Loc.Get(key), 26, TextAnchor.MiddleLeft, new Vector2(0f, y), new Vector2(PageWidth - 20f, 36f), DimInkColor);
            Ink(right, name, text, 34, TextAnchor.MiddleLeft, new Vector2(0f, y - 40f), new Vector2(PageWidth - 20f, 46f), color, true);
        }

        // ---------- Записки ----------

        private void ShowNotes()
        {
            List<QuestData> notes = book.Notes(out int total);
            const float step = 88f;
            for (int i = 0; i < Mathf.Max(total, notes.Count); i++)
            {
                bool found = i < notes.Count;
                Image row = Block(left, "Note" + i, new Vector2(0f, 386f - i * step), new Vector2(PageWidth - 20f, step - 12f), found ? PhotoColor : new Color(0.5f, 0.42f, 0.3f, 0.16f));
                Ink(row.transform, "Name", (i + 1) + ".  " + (found ? Loc.Get(notes[i].titleKey) : "???"), 32, TextAnchor.MiddleLeft,
                    Vector2.zero, new Vector2(PageWidth - 70f, step - 16f), found ? InkColor : DimInkColor, true);
                if (found)
                {
                    int index = i;
                    row.raycastTarget = true;
                    row.gameObject.AddComponent<Button>().onClick.AddListener(() => Read(notes, index));
                    cells.Add(row);
                }
            }
            if (notes.Count > 0)
            {
                Read(notes, notes.Count - 1);
            }
            else
            {
                Ink(right, "Empty", Loc.Get("ui.diary.no_notes"), 34, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(620f, 300f), DimInkColor);
            }
        }

        private void Read(List<QuestData> notes, int index)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                cells[i].color = i == index ? ChosenPhotoColor : PhotoColor;
            }
            Page(ref right, "Right", 445f);
            Ink(right, "Title", Loc.Get(notes[index].titleKey), 46, TextAnchor.MiddleLeft, new Vector2(0f, 392f), new Vector2(PageWidth - 20f, 64f), RedInkColor, true);
            Ink(right, "Text", Loc.Get(notes[index].RecordText), 32, TextAnchor.UpperLeft, new Vector2(0f, -34f), new Vector2(PageWidth - 20f, 770f), InkColor).lineSpacing = 1.08f;
        }
    }
}
