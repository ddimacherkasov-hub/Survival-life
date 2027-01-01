using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Плашка сверху по центру (этап 8.1): «Новое задание: …» / «Задание выполнено: … — забери награду».
    /// По очереди, по несколько секунд; нажатие открывает окно заданий. Другие системы могут показать своё
    /// сообщение через <see cref="Show"/> (вышка: «Вышка поймала сигнал» — нажатие открывает окно эфира).
    /// </summary>
    public class QuestToast : MonoBehaviour
    {
        [SerializeField] private QuestController quests;
        [SerializeField] private QuestWindow window;
        [SerializeField] private GameObject root;
        [SerializeField] private Text text;
        [SerializeField] private Button button;
        [SerializeField] private float showSeconds = 4f;
        [Tooltip("Пока открыто что-то из этого (итог рейда, отчёт о ночи) — плашка ждёт")]
        [SerializeField] private GameObject[] waitWhileActive = new GameObject[0];

        private readonly Queue<(string text, System.Action tap)> queue = new Queue<(string, System.Action)>();
        private System.Action currentTap;
        private float hideAt;
        private float nextCoverCheck;
        private bool covered;

        /// <summary>Что показано сейчас (для тестов).</summary>
        public string Current => root != null && root.activeSelf && text != null ? text.text : string.Empty;

        /// <summary>Показано сейчас или ждёт в очереди сообщение с этим текстом (для тестов).</summary>
        public bool Has(string part)
        {
            if (Current.Contains(part))
            {
                return true;
            }
            foreach (var item in queue)
            {
                if (item.text.Contains(part))
                {
                    return true;
                }
            }
            return false;
        }

        private void Awake()
        {
            if (quests == null)
            {
                quests = FindAnyObjectByType<QuestController>();
            }
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (quests != null)
            {
                quests.Started += OnStarted;
                quests.Completed += OnCompleted;
                quests.Failed += OnFailed;
                quests.DayStarted += OnDayStarted;
                quests.BoxReady += OnBoxReady;
            }
        }

        private void OnDisable()
        {
            if (quests != null)
            {
                quests.Started -= OnStarted;
                quests.Completed -= OnCompleted;
                quests.Failed -= OnFailed;
                quests.DayStarted -= OnDayStarted;
                quests.BoxReady -= OnBoxReady;
            }
        }

        private void Start()
        {
            if (button != null)
            {
                button.onClick.AddListener(() =>
                {
                    System.Action tap = currentTap;
                    Hide();
                    if (tap != null)
                    {
                        tap();
                    }
                    else if (window != null)
                    {
                        window.Open();
                    }
                });
            }
        }

        private void OnStarted(QuestData quest)
        {
            string key = quest.kind == QuestKind.Personal ? "ui.quests.toast_new_personal"
                : quest.survivorRequest ? "ui.quests.toast_new_request"
                : quest.seasonal ? "ui.quests.toast_new_season"
                : quest.raidContract ? "ui.quests.toast_new_contract"
                : "ui.quests.toast_new";
            string name = quests.RequestSurvivor(quest)?.DisplayName ?? string.Empty;
            queue.Enqueue((Loc.Format(key, quests.Title(quest), name), null));
        }

        // Провал — показываем, только если есть последствия (настроение)
        private void OnFailed(QuestData quest)
        {
            if (quests.FailCostsMood(quest))
            {
                queue.Enqueue((quests.FailedText(quest), null));
            }
        }

        private void OnCompleted(QuestData quest) =>
            queue.Enqueue((Loc.Format("ui.quests.toast_done", quests.Title(quest)), null));

        private void OnDayStarted(bool delivered) =>
            queue.Enqueue((Loc.Get(delivered ? "ui.daily.toast_new_delivered" : "ui.daily.toast_new"), OpenToday));

        private void OnBoxReady()
        {
            if (window == null || !window.IsOpen) // в открытом журнале ящик и так виден
            {
                queue.Enqueue((Loc.Get("ui.daily.toast_box"), OpenToday));
            }
        }

        private void OpenToday()
        {
            if (window != null)
            {
                window.Open();
                window.SelectTab(QuestWindow.Tab.Today);
            }
        }

        /// <summary>Показать своё сообщение в очереди; tap — что сделать по нажатию (null — открыть журнал заданий).</summary>
        public void Show(string message, System.Action tap)
        {
            if (!string.IsNullOrEmpty(message))
            {
                queue.Enqueue((message, tap));
            }
        }

        private void Update()
        {
            // Журнал открыт — всё и так видно: плашку прячем, очередь сбрасываем
            if (window != null && window.IsOpen)
            {
                // Про задания — и так видно в журнале; чужие сообщения (вышка) ждут
                int count = queue.Count;
                for (int i = 0; i < count; i++)
                {
                    var item = queue.Dequeue();
                    if (item.tap != null && item.tap != (System.Action)OpenToday)
                    {
                        queue.Enqueue(item);
                    }
                }
                Hide();
                return;
            }
            bool shown = root != null && root.activeSelf;
            if (shown && Covered) // открыли окно: плашка ложилась на его название — покажем, когда закроют
            {
                queue.Enqueue((text.text, currentTap));
                Hide();
                shown = false;
            }
            if (shown && Time.unscaledTime >= hideAt)
            {
                Hide();
                shown = false;
            }
            if (!shown && queue.Count > 0 && root != null && !Blocked && !Covered)
            {
                (string message, System.Action tap) = queue.Dequeue();
                text.text = message;
                currentTap = tap;
                root.SetActive(true);
                hideAt = Time.unscaledTime + showSeconds;
            }
        }

        /// <summary>Место плашки занято открытым окном. Окна ищем не каждый кадр.</summary>
        private bool Covered
        {
            get
            {
                if (Time.unscaledTime >= nextCoverCheck)
                {
                    nextCoverCheck = Time.unscaledTime + 0.15f;
                    covered = UiWindowFit.Covers((RectTransform)root.transform, root.transform);
                }
                return covered;
            }
        }

        private bool Blocked
        {
            get
            {
                foreach (GameObject blocker in waitWhileActive)
                {
                    if (blocker != null && blocker.activeInHierarchy)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        private void Hide()
        {
            currentTap = null;
            if (root != null)
            {
                root.SetActive(false);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(QuestController controller, QuestWindow questWindow, GameObject panel, Text label,
            Button tap, GameObject[] blockers)
        {
            waitWhileActive = blockers;
            quests = controller;
            window = questWindow;
            root = panel;
            text = label;
            button = tap;
        }
#endif
    }
}
