using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// «Дневник деда» (этап 8.2а): лист бумаги с записью задания — страница дневника, пометки, перехват эфира.
    /// Открывается сам, когда получена награда за задание с записью; из журнала — все записи по порядку (‹ ›).
    /// </summary>
    public class QuestRecordWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private QuestController quests;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [SerializeField] private Text pageText;
        [SerializeField] private Button prevButton;
        [SerializeField] private Text prevLabel;
        [SerializeField] private Button nextButton;
        [SerializeField] private Text nextLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;

        private List<QuestData> records = new List<QuestData>();
        private const float ScreenMargin = 40f;
        private const float WidthStep = 60f;
        private const float MaxScreenShare = 0.85f;

        private float paperWidth;
        private int index;
        private InputAction cancelAction;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();

        /// <summary>Что открыто (для тестов).</summary>
        public QuestData Current => IsOpen && index < records.Count ? records[index] : null;

        private void Awake()
        {
            if (quests == null)
            {
                quests = FindAnyObjectByType<QuestController>();
            }
            cancelAction = new InputAction("CloseRecord", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            if (quests != null)
            {
                quests.Claimed += OnClaimed;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (quests != null)
            {
                quests.Claimed -= OnClaimed;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            prevButton?.onClick.AddListener(() => Show(index - 1));
            nextButton?.onClick.AddListener(() => Show(index + 1));
            closeButton?.onClick.AddListener(Close);
            SetText(prevLabel, Loc.Get("ui.quests.record_prev"));
            SetText(nextLabel, Loc.Get("ui.quests.record_next"));
            SetText(closeLabel, Loc.Get("ui.common.close"));
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        private void Update()
        {
            if (IsOpen && cancelAction.WasPressedThisFrame())
            {
                Close();
            }
        }

        private void OnClaimed(QuestData quest)
        {
            if (!string.IsNullOrEmpty(quest.recordKey))
            {
                OpenDiary(quest);
            }
        }

        /// <summary>Дневник: все полученные записи, открыт на странице quest (по умолчанию — последней).</summary>
        public void OpenDiary(QuestData quest = null)
        {
            records = quests != null ? quests.Records() : new List<QuestData>();
            if (records.Count == 0)
            {
                return;
            }
            int at = quest != null ? records.IndexOf(quest) : -1;
            if (root != null)
            {
                root.SetActive(true);
                root.transform.SetAsLastSibling(); // поверх журнала
            }
            Show(at >= 0 ? at : records.Count - 1);
        }

        /// <summary>Открыть запись задания по его id; такой записи ещё нет — ничего не делает.</summary>
        public void OpenRecord(string questId)
        {
            QuestData quest = quests != null ? quests.Records().Find(q => q.id == questId) : null;
            if (quest != null)
            {
                OpenDiary(quest);
            }
        }

        public void Close()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        private void Show(int at)
        {
            if (records.Count == 0)
            {
                return;
            }
            index = Mathf.Clamp(at, 0, records.Count - 1);
            QuestData quest = records[index];
            SetText(titleText, quests.Title(quest));
            SetText(bodyText, Loc.Get(quest.RecordText));
            SetText(pageText, Loc.Format("ui.quests.record_page", index + 1, records.Count));
            if (prevButton != null)
            {
                prevButton.interactable = index > 0;
            }
            if (nextButton != null)
            {
                nextButton.interactable = index < records.Count - 1;
            }
            if (paperWidth <= 0f)
            {
                paperWidth = ((RectTransform)root.transform).sizeDelta.x;
            }
            SetWidth(paperWidth);
        }

        private void SetWidth(float width)
        {
            var paper = (RectTransform)root.transform;
            paper.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            LayoutRebuilder.ForceRebuildLayoutImmediate(paper);
        }

        /// <summary>Длинная запись с крупным текстом выше экрана — лист расширяется, пока кнопки не поместятся.
        /// Каждый кадр: <see cref="UiText"/> увеличивает надписи уже после открытия.</summary>
        private void LateUpdate()
        {
            if (!IsOpen || root.transform.parent is not RectTransform screen)
            {
                return;
            }
            var paper = (RectTransform)root.transform;
            float room = screen.rect.height - ScreenMargin * 2f;
            float widest = screen.rect.width * MaxScreenShare;
            while (paper.rect.height > room && paper.rect.width < widest)
            {
                SetWidth(Mathf.Min(paper.rect.width + WidthStep, widest));
            }
        }

        private static void SetText(Text text, string value)
        {
            if (text != null)
            {
                text.text = value;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(QuestController controller, GameObject window, Text title, Text body, Text page,
            Button prev, Text prevText, Button next, Text nextText, Button close, Text closeText)
        {
            quests = controller;
            root = window;
            titleText = title;
            bodyText = body;
            pageText = page;
            prevButton = prev;
            prevLabel = prevText;
            nextButton = next;
            nextLabel = nextText;
            closeButton = close;
            closeLabel = closeText;
        }
#endif
    }
}
