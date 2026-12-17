using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Плашка сверху по центру (этап 8.1): «Новое задание: …» / «Задание выполнено: … — забери награду».
    /// По очереди, по несколько секунд; нажатие открывает окно заданий.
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

        private readonly Queue<string> queue = new Queue<string>();
        private float hideAt;

        /// <summary>Что показано сейчас (для тестов).</summary>
        public string Current => root != null && root.activeSelf && text != null ? text.text : string.Empty;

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
            }
        }

        private void OnDisable()
        {
            if (quests != null)
            {
                quests.Started -= OnStarted;
                quests.Completed -= OnCompleted;
            }
        }

        private void Start()
        {
            if (button != null)
            {
                button.onClick.AddListener(() =>
                {
                    if (window != null)
                    {
                        window.Open();
                    }
                    Hide();
                });
            }
        }

        private void OnStarted(QuestData quest) => queue.Enqueue(Loc.Format(
            quest.kind == QuestKind.Personal ? "ui.quests.toast_new_personal" : "ui.quests.toast_new", quests.Title(quest)));

        private void OnCompleted(QuestData quest) =>
            queue.Enqueue(Loc.Format("ui.quests.toast_done", quests.Title(quest)));

        private void Update()
        {
            // Журнал открыт — всё и так видно: плашку прячем, очередь сбрасываем
            if (window != null && window.IsOpen)
            {
                queue.Clear();
                Hide();
                return;
            }
            bool shown = root != null && root.activeSelf;
            if (shown && Time.unscaledTime >= hideAt)
            {
                Hide();
                shown = false;
            }
            if (!shown && queue.Count > 0 && root != null && !Blocked)
            {
                text.text = queue.Dequeue();
                root.SetActive(true);
                hideAt = Time.unscaledTime + showSeconds;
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
