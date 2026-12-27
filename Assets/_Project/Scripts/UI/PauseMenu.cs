using System.Linq;
using System.Collections.Generic;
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
    /// Пауза: кнопка «II» на экране, Esc (когда нет открытых окон, <see cref="EscapeKey"/>) и Start геймпада.
    /// На базе — «Продолжить / Сохранить / Настройки / Ввести код / В главное меню», при выходе игра сохраняется сама.
    /// В рейде — ещё «Дневник» (на базе у него своя кнопка). Сохраниться там нельзя: «Покинуть рейд» (назад на базу, там окно «Рейд провален») и «В главное меню» —
    /// провал рейда, как гибель, с предупреждением. Иначе выходом спасались бы от смерти.
    /// Стройки, еда и сезоны идут в реальном времени, пауза останавливает только картинку.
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

        private bool fighting;

        /// <summary>Бой с ордой на базе: кнопка «II» встаёт туда же, где в рейде, а свёрнутая игра ставится на паузу.</summary>
        public bool Fighting
        {
            get => fighting;
            set
            {
                fighting = value;
                PlaceButton();
            }
        }

        private GameObject root;
        private RectTransform panelRect;
        private GameObject today;   // квесты на день — справа от кнопок, только в рейде
        private Text todayText;
        private InputAction pauseAction;
        private SettingsWindow settings;
        private GameObject confirm;
        private PromoWindow promo;       // только на базе
        private Button saveButton;       // только на базе
        private float savedUntil;        // до какого времени на кнопке ответ «Сохранено» (настоящее время, пауза его не держит)
        private const float SavedShown = 2.5f;

        /// <summary>В рейде — левее счётчика патронов и значка их смены: на вытянутом экране пауза ложилась на переключатель гранат.</summary>
        private static Vector2 RaidButtonOffset => new Vector2(-372f, -16f);

        /// <summary>База на планшете 4:3: полоса ресурсов занимает всю ширину, кнопка — под ней.</summary>
        private static Vector2 TabletBaseOffset => new Vector2(-330f, -96f);
        private const float TabletBaseSize = 76f; // ровно между полосой ресурсов и кнопкой «Дневник»

        private void PlaceButton()
        {
            bool inBattle = isRaid || fighting, tablet = !inBattle && LowOnBase;
            MenuUi.Rect(pauseButton.gameObject, Vector2.one, Vector2.one,
                inBattle ? RaidButtonOffset : tablet ? TabletBaseOffset : buttonOffset, Vector2.one * (tablet ? TabletBaseSize : 90f));
        }

        private RaidInventoryScreen bag;
        private DiaryWindow diary; // в рейде открывается отсюда, лежит поверх паузы и закрывается сам
        private bool bagOpenLastFrame;
        private bool covered;
        private float nextCoverCheck;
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
            PlaceButton();

            root = new GameObject("Pause", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            Stretch(root.GetComponent<RectTransform>());
            MenuUi.Dim(root.transform, 0.6f);
            GameObject panel = MenuUi.Panel(root.transform, "Panel", new Vector2(760f, PanelHeight));
            panelRect = (RectTransform)panel.transform;
            if (isRaid)
            {
                today = MenuUi.Panel(root.transform, "Today", new Vector2(520f, PanelHeight), new Vector2(390f, 0f));
                MenuUi.Title(today.transform, Loc.Get("ui.quests.tab.today"), 360f);
                todayText = MenuUi.Label(today.transform, "List", string.Empty, 30, TextAnchor.UpperLeft, new Vector2(0f, -30f),
                    new Vector2(440f, PanelHeight - 150f));
                todayText.supportRichText = true;
            }
            MenuUi.Title(panel.transform, Loc.Get("ui.pause.title"), 480f);
            AddButton(panel, 0, "Resume", "ui.pause.resume", Close, MenuUi.AccentColor);
            if (isRaid)
            {
                AddButton(panel, 1, "Diary", "ui.pause.diary", OpenDiary, MenuUi.ButtonColor);
                AddButton(panel, 2, "Settings", "ui.pause.settings", OpenSettings, MenuUi.ButtonColor);
                AddButton(panel, 3, "Exit", "ui.pause.exit_raid", () => AskExit(false), MenuUi.DangerColor);
                AddButton(panel, 4, "MainMenu", "ui.pause.exit", () => AskExit(true), MenuUi.DangerColor);
            }
            else
            {
                saveButton = AddButton(panel, 1, "Save", "ui.pause.save", SaveByHand, MenuUi.ButtonColor);
                AddButton(panel, 2, "Settings", "ui.pause.settings", OpenSettings, MenuUi.ButtonColor);
                AddButton(panel, 3, "Promo", "ui.pause.promo", OpenPromo, MenuUi.ButtonColor);
                AddButton(panel, 4, "MainMenu", "ui.pause.exit", () => AskExit(true), MenuUi.ButtonColor);
            }
            root.SetActive(false);

            pauseAction = new InputAction("Pause", InputActionType.Button);
            pauseAction.AddBinding("<Gamepad>/start");
            gameObject.AddComponent<EscapeKey>();
        }

        private const float PanelHeight = 908f;
        private const float RowStep = 144f;

        private Button AddButton(GameObject panel, int row, string name, string key, UnityEngine.Events.UnityAction onClick, Color color) =>
            MenuUi.Button(panel.transform, name, Loc.Get(key), new Vector2(0f, 274f - row * RowStep), new Vector2(600f, 116f), onClick, color);

        /// <summary>Настройки и вопрос о выходе — часть паузы: Esc в них шагает назад, а не закрывает паузу.</summary>
        bool IEscapeWindow.IsOpen => IsOpen || settings != null || confirm != null || promo != null;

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
            else if (promo != null)
            {
                promo.Close();
            }
            else
            {
                Close();
            }
        }

        private void Start()
        {
            bag = FindAnyObjectByType<RaidInventoryScreen>();
            diary = FindAnyObjectByType<DiaryWindow>();
        }

        private void OpenDiary()
        {
            if (diary != null)
            {
                diary.Open();
            }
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
            if (!isRaid && Time.unscaledTime >= nextCoverCheck)
            {
                nextCoverCheck = Time.unscaledTime + 0.1f;
                covered = UiWindowFit.Covers((RectTransform)pauseButton.transform, transform); // планшет: кнопка легла бы на окно
            }
            bool hidden = bagOpen || HideButton || covered;
            if (pauseButton.gameObject.activeSelf == hidden)
            {
                pauseButton.gameObject.SetActive(!hidden); // под ней «X» рюкзака
            }
            if (pauseAction.WasPressedThisFrame() && !bagOpen && !bagOpenLastFrame && settings == null && confirm == null && promo == null &&
                (diary == null || !diary.IsOpen))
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
            if (savedUntil > 0f && Time.unscaledTime >= savedUntil)
            {
                ResetSaveButton();
            }
            bagOpenLastFrame = bagOpen; // кнопка, закрывшая рюкзак, не открывает паузу в том же кадре
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && (isRaid || fighting) && !IsOpen)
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
            ResetSaveButton();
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

        private void OpenPromo()
        {
            root.SetActive(false);
            promo = PromoWindow.Open(canvas.transform, () =>
            {
                promo = null;
                root.SetActive(true);
            });
        }

        // ---------- Сохранить ----------

        private void SaveByHand()
        {
            MenuUi.SetButtonText(saveButton, Loc.Get(SaveAll() ? "ui.pause.saved" : "ui.pause.save_failed"));
            savedUntil = Time.unscaledTime + SavedShown;
        }

        private void ResetSaveButton()
        {
            savedUntil = 0f;
            if (saveButton != null)
            {
                MenuUi.SetButtonText(saveButton, Loc.Get("ui.pause.save"));
            }
        }

        /// <summary>Лагерь и герой лежат в разных файлах: сохранено, только когда записались оба.</summary>
        private static bool SaveAll()
        {
            bool camp = GameSession.Instance.Save();
            bool hero = HeroProgress.Instance.Save();
            return camp && hero;
        }

        // ---------- Выйти ----------

        /// <param name="toMenu">В главное меню; иначе из рейда в лагерь.</param>
        private void AskExit(bool toMenu)
        {
            string message = Loc.Get(!isRaid ? "ui.pause.exit_confirm"
                : toMenu ? "ui.pause.exit_raid_menu_confirm" : "ui.pause.exit_raid_confirm");
            string losses = isRaid ? Losses() : null;
            if (losses != null)
            {
                message += "\n\n" + losses;
            }
            Ask(message, () =>
            {
                if (isRaid)
                {
                    FailRaid();
                }
                else if (!SaveAll())
                {
                    Ask(Loc.Get("ui.pause.exit_unsaved_confirm"), () => Leave(true), true);
                    return;
                }
                Leave(toMenu);
            }, isRaid);
        }

        private void Ask(string message, System.Action onYes, bool danger)
        {
            confirm = MenuUi.Confirm(canvas.transform, message, Loc.Get("ui.pause.exit_yes"), Loc.Get("ui.settings.cancel"),
                () => { confirm = null; onYes(); }, () => confirm = null, danger, isRaid ? 180f : 0f);
        }

        /// <summary>Две строки: какие вещи останутся у Вилли и какие пропадут, если уйти прямо сейчас.</summary>
        private static string Losses()
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null || !player.TryGetComponent(out Inventory pack))
            {
                return null;
            }
            GameSession.Instance.PreviewLoss(pack, out List<ItemStack> kept, out List<ItemStack> lost);
            return "<color=#8FD18A>" + Loc.Format("ui.pause.exit_kept", Names(kept)) + "</color>\n<color=#FF8C73>"
                   + Loc.Format("ui.pause.exit_lost", Names(lost)) + "</color>";
        }

        private const int NamesShown = 7;

        /// <summary>Сначала то, чего жальче: оружие, броня, потом остальное.</summary>
        private static string Names(List<ItemStack> items)
        {
            if (items.Count == 0)
            {
                return Loc.Get("ui.pause.exit_nothing");
            }
            List<string> names = items
                .OrderBy(s => s.item.category == ItemCategory.Weapon ? 0 : s.item.category == ItemCategory.Equipment ? 1 : 2)
                .ThenByDescending(s => s.item.rarity).Take(NamesShown)
                .Select(s => Loc.Get(s.item.nameKey) + (s.count > 1 ? "\u00A0×" + s.count : string.Empty)).ToList();
            string text = string.Join(", ", names);
            return items.Count > NamesShown ? Loc.Format("ui.pause.exit_more", text, items.Count - NamesShown) : text;
        }

        /// <summary>Как гибель: рюкзак рейда и неразгруженное пропадают, опыт за рейд сгорает.</summary>
        private static void FailRaid()
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null && player.TryGetComponent(out Health health) && !health.IsAlive)
            {
                return; // уже погиб (PlayerDeath закончил рейд): второй раз патроны и сейв-слоты вернулись бы вдвойне
            }
            if (player != null && player.TryGetComponent(out RaidXp raidXp))
            {
                raidXp.Discard();
            }
            GameSession.Instance.CompleteRaid(false, player != null ? player.GetComponent<Inventory>() : null);
        }

        private static void Leave(bool toMenu)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (toMenu)
            {
                SceneManager.LoadScene(SceneNames.MainMenu); // прохождение закроет само меню
            }
            else
            {
                GameSession.Instance.ReturnToBase(); // сбежал из рейда — в лагерь, там итог «Рейд провален»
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
