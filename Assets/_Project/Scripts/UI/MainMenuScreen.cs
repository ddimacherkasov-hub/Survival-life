using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Главное меню (сцена MainMenu): название, «Продолжить» (если есть сохранение — с короткой сводкой),
    /// «Новая игра» (стирает старую — с подтверждением), «Настройки», «Об игре», «Выход» (только ПК).
    /// Интерфейс строится кодом; фон — живая сцена фермы (генератор Create Main Menu Scene).
    /// </summary>
    public class MainMenuScreen : MonoBehaviour
    {
        private const float ColumnX = -560f;
        private const float ButtonWidth = 560f;
        private const float ButtonHeight = 104f;

        private Canvas canvas;
        private GameObject main;
        private Button continueButton;
        private Text continueInfo;
        private GameObject about;
        private string builtLanguage;

        private void Start()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            canvas = MenuUi.CreateCanvas(transform, "MainMenuCanvas", 10);
            BuildMain();
            Refresh();
            GameSettings.Changed += OnSettingsChanged;
        }

        private void OnDestroy() => GameSettings.Changed -= OnSettingsChanged;

        /// <summary>Сменили язык в настройках — перестроить меню (за окном настроек его не видно, но вернуться — уже на новом).</summary>
        private void OnSettingsChanged()
        {
            if (builtLanguage == GameSettings.Language || main == null)
            {
                return;
            }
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

            // Лёгкое затемнение слева, чтобы текст читался поверх сцены
            var shade = new GameObject("Shade", typeof(RectTransform), typeof(Image));
            shade.transform.SetParent(main.transform, false);
            var shadeRect = shade.GetComponent<RectTransform>();
            shadeRect.anchorMin = new Vector2(0f, 0f);
            shadeRect.anchorMax = new Vector2(0.45f, 1f);
            shadeRect.offsetMin = Vector2.zero;
            shadeRect.offsetMax = Vector2.zero;
            shade.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            shade.GetComponent<Image>().raycastTarget = false;

            MenuUi.Label(main.transform, "Title", Loc.Get("ui.menu.title"), 110, TextAnchor.MiddleCenter,
                new Vector2(ColumnX, 380f), new Vector2(900f, 150f), new Color(0.95f, 0.78f, 0.45f));
            MenuUi.Label(main.transform, "Subtitle", Loc.Format("ui.menu.subtitle", Application.version), 30,
                TextAnchor.MiddleCenter, new Vector2(ColumnX, 290f), new Vector2(900f, 50f), MenuUi.DimTextColor);

            float y = 160f;
            continueButton = MenuUi.Button(main.transform, "Continue", Loc.Get("ui.menu.continue"), new Vector2(ColumnX, y),
                new Vector2(ButtonWidth, ButtonHeight), OnContinue, MenuUi.AccentColor, 44);
            continueInfo = MenuUi.Label(main.transform, "ContinueInfo", string.Empty, 26, TextAnchor.MiddleCenter,
                new Vector2(ColumnX, y - 74f), new Vector2(800f, 40f), MenuUi.DimTextColor);
            y -= 170f;
            MenuUi.Button(main.transform, "NewGame", Loc.Get("ui.menu.new_game"), new Vector2(ColumnX, y),
                new Vector2(ButtonWidth, ButtonHeight), OnNewGame, null, 44);
            y -= 125f;
            MenuUi.Button(main.transform, "Settings", Loc.Get("ui.menu.settings"), new Vector2(ColumnX, y),
                new Vector2(ButtonWidth, ButtonHeight), OnSettings, null, 44);
            y -= 125f;
            MenuUi.Button(main.transform, "About", Loc.Get("ui.menu.about"), new Vector2(ColumnX, y),
                new Vector2(ButtonWidth, ButtonHeight), OnAbout, null, 44);
            if (GameSettings.IsDesktop)
            {
                y -= 125f;
                MenuUi.Button(main.transform, "Quit", Loc.Get("ui.menu.quit"), new Vector2(ColumnX, y),
                    new Vector2(ButtonWidth, ButtonHeight), OnQuit, null, 44);
            }
        }

        private void Refresh()
        {
            bool hasSave = GameSession.HasSaveFile;
            continueButton.gameObject.SetActive(hasSave);
            continueInfo.text = hasSave ? SaveSummary() : string.Empty;
        }

        private static string SaveSummary()
        {
            GameSession session = GameSession.Instance; // база предметов уже передана SessionBootstrap
            return Loc.Format("ui.menu.continue_info", HeroProgress.Instance.Level, session.SurvivorCount,
                session.GetStat(GameSession.StatRaids));
        }

        // ---------- Кнопки ----------

        private void OnContinue()
        {
            SceneManager.LoadScene(SceneNames.Base);
        }

        private void OnNewGame()
        {
            if (!GameSession.HasSaveFile)
            {
                StartNewGame();
                return;
            }
            MenuUi.Confirm(canvas.transform, Loc.Get("ui.menu.new_game_confirm"), Loc.Get("ui.menu.new_game_yes"),
                Loc.Get("ui.settings.cancel"), StartNewGame);
        }

        /// <summary>Новая игра: стереть прогресс, показать вступление (если есть Resources/Intro), потом — база.</summary>
        private void StartNewGame()
        {
            WipeProgress();
            var intro = Resources.Load<IntroData>(IntroData.ResourcePath);
            if (intro == null || intro.slides.Count == 0)
            {
                SceneManager.LoadScene(SceneNames.Base);
                return;
            }
            main.SetActive(false);
            IntroScreen.Play(canvas.transform, intro, () => SceneManager.LoadScene(SceneNames.Base));
        }

        /// <summary>Стереть всё: лагерь, склад, рюкзак, задания (GameSession) и прогресс героя.</summary>
        private static void WipeProgress()
        {
            GameSession.Instance.ResetSave();
            HeroProgress.Instance.ResetProgress();
        }

        private void OnSettings()
        {
            main.SetActive(false);
            SettingsWindow.Open(canvas.transform, () =>
            {
                main.SetActive(true);
                Refresh();
            }, () =>
            {
                WipeProgress();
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
            MenuUi.Label(panel.transform, "Title", Loc.Get("ui.menu.about"), 56, TextAnchor.MiddleCenter,
                new Vector2(0f, 330f), new Vector2(1100f, 90f));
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
    }
}
