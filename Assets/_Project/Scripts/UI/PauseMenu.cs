using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Пауза: кнопка «II» на экране, Esc (когда нет открытых окон, <see cref="EscapeKey"/>) и Start геймпада. «Продолжить / Настройки / Выйти в меню».
    /// В рейде «Покинуть рейд» = провал рейда (рюкзак и опыт за рейд пропадают), с предупреждением — и назад на базу
    /// (там окно «Рейд провален»). На базе — сохранить и выйти в главное меню:
    /// стройки, еда и сезоны идут в реальном времени, пауза останавливает только картинку.
    /// Свернул игру на телефоне посреди рейда — при возврате открыта пауза.
    /// </summary>
    public class PauseMenu : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private bool isRaid = true;
        [Tooltip("Кнопка «II»: отступ от правого верхнего угла")]
        [SerializeField] private Vector2 buttonOffset = new Vector2(-60f, -300f);

        private Canvas canvas;
        private Button pauseButton;

        /// <summary>Спрятать кнопку «II»: открыта карта рейда на весь экран.</summary>
        public bool HideButton { get; set; }

        private GameObject root;
        private RectTransform panelRect;
        private GameObject today;   // квесты на день — справа от кнопок, только в рейде
        private Text todayText;
        private InputAction pauseAction;
        private SettingsWindow settings;
        private GameObject confirm;

        /// <summary>В рейде — левее счётчика патронов: на вытянутом экране пауза ложилась на переключатель гранат.</summary>
        private static Vector2 RaidButtonOffset => new Vector2(-300f, -16f);

        /// <summary>База на планшете 4:3: полоса ресурсов занимает всю ширину, кнопка — под ней.</summary>
        private static Vector2 TabletBaseOffset => new Vector2(-330f, -104f);

        private RaidInventoryScreen bag;
        private bool bagOpenLastFrame;
        private float previousTimeScale = 1f;
        private Behaviour[] disabled = new Behaviour[0];

        public bool IsOpen => root != null && root.activeSelf;
        /// <summary>Узкий экран (планшет): на базе кнопка паузы стоит под полосой ресурсов.</summary>
        public static bool LowOnBase => Screen.width < Screen.height * 1.6f;

        private void Awake()
        {
            canvas = MenuUi.CreateCanvas(transform, "PauseCanvas", 60);

            pauseButton = MenuUi.Button(canvas.transform, "PauseButton", "II", Vector2.zero, new Vector2(90f, 90f), Open,
                new Color(0.24f, 0.22f, 0.19f, 0.95f), 40);
            MenuUi.Rect(pauseButton.gameObject, new Vector2(1f, 1f), new Vector2(1f, 1f),
                isRaid ? RaidButtonOffset : LowOnBase ? TabletBaseOffset : buttonOffset, new Vector2(90f, 90f));

            root = new GameObject("Pause", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            Stretch(root.GetComponent<RectTransform>());
            MenuUi.Dim(root.transform, 0.6f);
            GameObject panel = MenuUi.Panel(root.transform, "Panel", new Vector2(760f, 620f));
            panelRect = (RectTransform)panel.transform;
            if (isRaid)
            {
                today = MenuUi.Panel(root.transform, "Today", new Vector2(520f, 620f), new Vector2(390f, 0f));
                MenuUi.Title(today.transform, Loc.Get("ui.quests.tab.today"), 360f);
                todayText = MenuUi.Label(today.transform, "List", string.Empty, 30, TextAnchor.UpperLeft, new Vector2(0f, -30f),
                    new Vector2(440f, 470f));
                todayText.supportRichText = true;
            }
            MenuUi.Title(panel.transform, Loc.Get("ui.pause.title"), 480f);
            MenuUi.Button(panel.transform, "Resume", Loc.Get("ui.pause.resume"), new Vector2(0f, 130f),
                new Vector2(600f, 116f), Close, MenuUi.AccentColor);
            MenuUi.Button(panel.transform, "Settings", Loc.Get("ui.pause.settings"), new Vector2(0f, -14f),
                new Vector2(600f, 116f), OpenSettings);
            MenuUi.Button(panel.transform, "Exit", Loc.Get(isRaid ? "ui.pause.exit_raid" : "ui.pause.exit"),
                new Vector2(0f, -158f), new Vector2(600f, 116f), AskExit, isRaid ? MenuUi.DangerColor : MenuUi.ButtonColor);
            root.SetActive(false);

            pauseAction = new InputAction("Pause", InputActionType.Button);
            pauseAction.AddBinding("<Gamepad>/start");
            gameObject.AddComponent<EscapeKey>();
        }

        /// <summary>Настройки и вопрос о выходе — часть паузы: Esc в них шагает назад, а не закрывает паузу.</summary>
        bool IEscapeWindow.IsOpen => IsOpen || settings != null || confirm != null;

        void IEscapeWindow.Escape()
        {
            if (settings != null)
            {
                settings.Back();
            }
            else if (confirm != null)
            {
                Destroy(confirm);
                confirm = null;
            }
            else
            {
                Close();
            }
        }

        private void Start()
        {
            bag = FindAnyObjectByType<RaidInventoryScreen>();
        }

        private void OnEnable() => pauseAction.Enable();

        private void OnDisable() => pauseAction.Disable();

        private void OnDestroy()
        {
            pauseAction.Dispose();
            if (IsOpen)
            {
                Time.timeScale = previousTimeScale;
                AudioListener.pause = false;
            }
        }

        private void Update()
        {
            bool bagOpen = bag != null && bag.IsOpen;
            bool hidden = bagOpen || HideButton;
            if (pauseButton.gameObject.activeSelf == hidden)
            {
                pauseButton.gameObject.SetActive(!hidden); // под ней «X» рюкзака
            }
            if (pauseAction.WasPressedThisFrame() && !bagOpen && !bagOpenLastFrame && settings == null && confirm == null)
            {
                if (IsOpen)
                {
                    Close();
                }
                else
                {
                    Open();
                }
            }
            bagOpenLastFrame = bagOpen; // кнопка, закрывшая рюкзак, не открывает паузу в том же кадре
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && isRaid && !IsOpen)
            {
                Open();
            }
        }

        public void Open()
        {
            if (IsOpen || !isActiveAndEnabled || (bag != null && bag.IsOpen)) // выключена — на экране комикс
            {
                return;
            }
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            disabled = DisableHero();
            ShowToday();
            root.SetActive(true);
        }

        /// <summary>Что сделано из квестов на день. Заданий нет — окно паузы по центру, как раньше.</summary>
        private void ShowToday()
        {
            if (today == null)
            {
                return;
            }
            string list = DailyText.RaidList(GameSession.Instance);
            today.SetActive(list.Length > 0);
            todayText.text = list;
            panelRect.anchoredPosition = new Vector2(list.Length > 0 ? -270f : 0f, 0f);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            root.SetActive(false);
            Time.timeScale = previousTimeScale;
            AudioListener.pause = false;
            EnableHero(disabled);
            disabled = new Behaviour[0];
        }

        /// <summary>Вернуть то, что выключил <see cref="DisableHero"/>.</summary>
        public static void EnableHero(Behaviour[] stopped)
        {
            foreach (Behaviour b in stopped)
            {
                if (b != null)
                {
                    b.enabled = true;
                }
            }
        }

        /// <summary>Герой не слушает кнопки. Возвращает, что выключено, — включить потом именно это.</summary>
        public static Behaviour[] DisableHero()
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null)
            {
                return new Behaviour[0];
            }
            Behaviour[] candidates =
            {
                player.GetComponent<PlayerShooter>(), player.GetComponent<GrenadeThrower>(), player.GetComponent<QuickHeal>(),
                player.GetComponent<PlayerMovement>(), player.GetComponent<LootSearcher>(),
            };
            var list = new System.Collections.Generic.List<Behaviour>();
            foreach (Behaviour b in candidates)
            {
                if (b != null && b.enabled)
                {
                    b.enabled = false;
                    list.Add(b);
                }
            }
            return list.ToArray();
        }

        private void OpenSettings()
        {
            root.SetActive(false);
            settings = SettingsWindow.Open(canvas.transform, () =>
            {
                settings = null;
                root.SetActive(true);
            });
        }

        private void AskExit()
        {
            string message = Loc.Get(isRaid ? "ui.pause.exit_raid_confirm" : "ui.pause.exit_confirm");
            confirm = MenuUi.Confirm(canvas.transform, message, Loc.Get("ui.pause.exit_yes"), Loc.Get("ui.settings.cancel"),
                () => { confirm = null; ExitToMenu(); }, () => confirm = null, isRaid);
        }

        private void ExitToMenu()
        {
            if (isRaid)
            {
                // Как гибель: рюкзак рейда и неразгруженное пропадают, опыт за рейд сгорает
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null && player.TryGetComponent(out RaidXp raidXp))
                {
                    raidXp.Discard();
                }
                Inventory inventory = player != null ? player.GetComponent<Inventory>() : null;
                GameSession.Instance.CompleteRaid(false, inventory);
            }
            else
            {
                GameSession.Instance.Save();
            }
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (isRaid)
            {
                GameSession.Instance.ReturnToBase(); // сбежал из рейда — в лагерь, там итог «Рейд провален»
            }
            else
            {
                SceneManager.LoadScene(SceneNames.MainMenu);
            }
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
