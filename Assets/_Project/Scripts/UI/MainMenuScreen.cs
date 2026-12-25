using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Главное меню (сцена MainMenu): логотип, «Продолжить» (последнее прохождение — с короткой сводкой),
    /// «Прохождения» (<see cref="SlotsWindow"/>: три слота; пока ни одного нет — «Новая игра»), «Настройки», «Об игре», «Выход» (только ПК).
    /// Интерфейс строится кодом; фон — живая сцена фермы (генератор Create Main Menu Scene).
    /// </summary>
    public class MainMenuScreen : MonoBehaviour, IEscapeWindow
    {
        // Столбик табличек слева; от левого края, поэтому на любом экране лагерь справа остаётся открытым
        private const float ColumnX = 96f;
        private const float ButtonWidth = 560f;
        private const float BigButton = 122f;
        private const float ButtonHeight = 92f;
        private const float Gap = 14f;

        [Header("Для карточек прохождений")]
        [SerializeField] private LocationDatabase locations;
        [SerializeField] private QuestDatabase quests;
        [SerializeField] private DayCycleSettings dayCycle;
        [SerializeField] private SeasonSettings seasons;

        private Canvas canvas;
        private GameObject main;
        private Button continueButton;
        private Button slotsButton;
        private Text continueInfo;
        private Texture2D shadeTexture;
        private GameObject about;
        private SlotsWindow slots;
        private SettingsWindow settings;
        private SlotInfo latest;
        private string builtLanguage;
        private float builtHeight;

        private void Start()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SaveSlots.CloseSession(); // пришли с базы: она уже сохранилась, дальше может открыться другое прохождение
            canvas = MenuUi.CreateCanvas(transform, "MainMenuCanvas", 10);
            BuildMain();
            Refresh();
            GameSettings.Changed += OnSettingsChanged;
            gameObject.AddComponent<EscapeKey>();
        }

        public bool IsOpen => settings != null || about != null || slots != null;

        void IEscapeWindow.Escape()
        {
            if (settings != null)
            {
                settings.Back();
            }
            else if (slots != null)
            {
                slots.Back();
            }
            else
            {
                CloseAbout();
            }
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= OnSettingsChanged;
            Destroy(shadeTexture);
        }

        /// <summary>Размер окна сменился (ПК, раскладной телефон) — разложить столбик заново.</summary>
        private void Update()
        {
            if (main != null && Mathf.Abs(CanvasHeight() - builtHeight) > 1f)
            {
                Rebuild();
            }
        }

        /// <summary>Высота холста по правилу CanvasScaler; сам холст узнаёт её только на следующем кадре.</summary>
        private static float CanvasHeight()
        {
            float scale = Mathf.Sqrt(Screen.width / 1920f * (Screen.height / 1080f));
            return Screen.height / Mathf.Max(0.01f, scale);
        }

        /// <summary>Сменили язык в настройках — перестроить меню (за окном настроек его не видно, но вернуться — уже на новом).</summary>
        private void OnSettingsChanged()
        {
            if (builtLanguage == GameSettings.Language || main == null)
            {
                return;
            }
            Rebuild();
        }

        private void Rebuild()
        {
            bool wasActive = main.activeSelf;
            Destroy(main);
            BuildMain();
            Refresh();
            main.SetActive(wasActive);
        }

        private void BuildMain()
        {
            builtLanguage = GameSettings.Language;
            main = new GameObject("Main", typeof(RectTransform));
            main.transform.SetParent(canvas.transform, false);
            Stretch(main.GetComponent<RectTransform>());

            BuildShade();
            bool quit = GameSettings.IsDesktop;
            int small = quit ? 4 : 3;
            float buttons = BigButton + small * (ButtonHeight + Gap);
            // Логотип занимает, что осталось над кнопками: на вытянутом экране холст ниже, чем на планшете
            float height = builtHeight = CanvasHeight();
            float logoHeight = Mathf.Clamp(height - buttons - 96f, 250f, 400f);
            float y = (height - buttons - logoHeight) * 0.5f;

            var logo = new GameObject("Title", typeof(RectTransform), typeof(Image));
            logo.transform.SetParent(main.transform, false);
            var picture = logo.GetComponent<Image>();
            picture.sprite = Resources.Load<Sprite>("UI/Skin/Logo");
            picture.raycastTarget = false;
            MenuUi.Rect(logo, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(ColumnX - 44f, -y), new Vector2(logoHeight * 2f, logoHeight));
            Text version = MenuUi.Label(logo.transform, "Subtitle", Loc.Format("ui.menu.subtitle", Application.version), 24,
                TextAnchor.UpperCenter, Vector2.zero, new Vector2(logoHeight * 0.74f, 70f), MenuUi.DimTextColor);
            Ink(version);
            MenuUi.Rect(version.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(logoHeight * 0.07f, -logoHeight * 0.73f),
                new Vector2(logoHeight * 0.74f, 70f));
            version.transform.localRotation = Quaternion.Euler(0f, 0f, 3.2f);
            y += logoHeight;

            continueButton = Sign("Continue", "ui.menu.continue", ref y, BigButton, OnContinue, MenuUi.AccentColor, 54, 0.7f);
            var label = (RectTransform)continueButton.transform.Find("Text");
            label.anchoredPosition = new Vector2(0f, 17f);
            continueInfo = MenuUi.Label(continueButton.transform, "ContinueInfo", string.Empty, 27, TextAnchor.MiddleCenter,
                new Vector2(0f, -33f), new Vector2(ButtonWidth - 50f, 38f), new Color(1f, 0.90f, 0.72f));
            continueInfo.resizeTextForBestFit = true; // длинная подпись прохождения — мельче, но в одну строку
            continueInfo.verticalOverflow = VerticalWrapMode.Truncate;
            continueInfo.resizeTextMinSize = 18;
            continueInfo.resizeTextMaxSize = 27;
            Ink(continueInfo);
            slotsButton = Sign("Slots", "ui.slots.title", ref y, ButtonHeight, OnSlots, null, 42, -0.6f);
            Sign("Settings", "ui.menu.settings", ref y, ButtonHeight, OnSettings, null, 42, 0.4f);
            Sign("About", "ui.menu.about", ref y, ButtonHeight, OnAbout, null, 42, -0.3f);
            if (quit)
            {
                Sign("Quit", "ui.menu.quit", ref y, ButtonHeight, OnQuit, new Color(0.36f, 0.15f, 0.11f), 42, 0.5f);
            }
        }

        /// <summary>Табличка столбика: прибита чуть криво, как вывеска. <paramref name="y"/> — верхний край, сдвигается вниз.</summary>
        private Button Sign(string name, string key, ref float y, float height, UnityEngine.Events.UnityAction action, Color? color,
            int fontSize, float tilt)
        {
            Button button = MenuUi.Button(main.transform, name, Loc.Get(key), Vector2.zero, new Vector2(ButtonWidth, height), action, color, fontSize);
            MenuUi.Rect(button.gameObject, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(ColumnX + ButtonWidth * 0.5f, -y - height * 0.5f), new Vector2(ButtonWidth, height));
            button.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            y += height + Gap;
            return button;
        }

        /// <summary>Мягкая тень от левого края: таблички не спорят с лагерем, а жёсткой границы нет.</summary>
        private void BuildShade()
        {
            var texture = new Texture2D(32, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "MenuShade" };
            for (int i = 0; i < 32; i++)
            {
                float t = 1f - i / 31f;
                texture.SetPixel(i, 0, new Color(0.05f, 0.03f, 0.05f, 0.72f * t * t * (3f - 2f * t)));
            }
            texture.Apply();
            var shade = new GameObject("Shade", typeof(RectTransform), typeof(RawImage));
            shade.transform.SetParent(main.transform, false);
            var rect = shade.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(-200f, 0f); // и под вырез экрана
            rect.offsetMax = Vector2.zero;
            var image = shade.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            Destroy(shadeTexture);
            shadeTexture = texture;
        }

        private static void Ink(Text text)
        {
            var ink = text.gameObject.AddComponent<Outline>();
            ink.effectColor = new Color(0.04f, 0.03f, 0.025f, 0.85f);
            ink.effectDistance = new Vector2(1.6f, -1.6f);
        }

        private void Refresh()
        {
            latest = SaveSlots.Latest(new[] { ReadSlot(0), ReadSlot(1), ReadSlot(2) });
            bool any = latest != null;
            continueButton.gameObject.SetActive(any);
            // Играть ещё не начинали — главная кнопка «Новая игра»
            slotsButton.image.color = any ? MenuUi.ButtonColor : MenuUi.AccentColor;
            MenuUi.SetButtonText(slotsButton, Loc.Get(any ? "ui.slots.title" : "ui.menu.new_game"));
            continueInfo.text = any
                ? Loc.Format("ui.menu.continue_info", SlotsWindow.TitleOf(latest), latest.HeroLevel, latest.Survivors)
                : string.Empty;
        }

        private SlotInfo ReadSlot(int slot) => SaveSlots.Read(slot, locations, quests, dayCycle);

        // ---------- Кнопки ----------

        private void OnContinue() => Continue(latest.Slot);

        private static void Continue(int slot)
        {
            SaveSlots.Select(slot);
            SceneManager.LoadScene(SceneNames.Base);
        }

        private void OnSlots()
        {
            main.SetActive(false);
            slots = SlotsWindow.Open(canvas.transform, ReadSlot, seasons, Continue, StartNewGame, () =>
            {
                slots = null;
                main.SetActive(true);
                Refresh();
            });
        }

        /// <summary>Новая игра в пустом слоте: комикс-вступление (если есть Resources/Comics/intro), потом — база.</summary>
        private void StartNewGame(int slot, string title)
        {
            SaveSlots.Delete(slot); // остатки: подпись без игры, если её закрыли на комиксе
            SaveSlots.Select(slot);
            SaveSlots.SetTitle(slot, title);
            var intro = Resources.Load<ComicData>(ComicData.Folder + ComicData.Intro);
            if (intro == null || intro.pages.Count == 0)
            {
                SceneManager.LoadScene(SceneNames.Base);
                return;
            }
            Destroy(slots.gameObject);
            slots = null;
            ComicScreen.Play(canvas.transform, intro, () => SceneManager.LoadScene(SceneNames.Base));
        }

        private void OnSettings()
        {
            main.SetActive(false);
            settings = SettingsWindow.Open(canvas.transform, () =>
            {
                main.SetActive(true);
                Refresh();
            });
        }

        private void OnAbout()
        {
            main.SetActive(false);
            about = new GameObject("About", typeof(RectTransform));
            about.transform.SetParent(canvas.transform, false);
            Stretch(about.GetComponent<RectTransform>());
            MenuUi.Dim(about.transform, 0.55f);
            GameObject panel = MenuUi.Panel(about.transform, "Panel", new Vector2(1200f, 820f));
            MenuUi.Title(panel.transform, Loc.Get("ui.menu.about"));
            MenuUi.Label(panel.transform, "Text", Loc.Format("ui.menu.about_text", Application.version), 32,
                TextAnchor.UpperCenter, new Vector2(0f, 20f), new Vector2(1050f, 500f));
            MenuUi.Button(panel.transform, "Close", Loc.Get("ui.settings.close"), new Vector2(0f, -330f),
                new Vector2(420f, 100f), CloseAbout, MenuUi.AccentColor);
        }

        private void CloseAbout()
        {
            if (about != null)
            {
                Destroy(about);
                about = null;
            }
            main.SetActive(true);
        }

        private static void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены меню.</summary>
        public void SetupInEditor(LocationDatabase locationDatabase, QuestDatabase questDatabase, DayCycleSettings cycle, SeasonSettings seasonSettings)
        {
            locations = locationDatabase;
            quests = questDatabase;
            dayCycle = cycle;
            seasons = seasonSettings;
        }
#endif
    }
}
