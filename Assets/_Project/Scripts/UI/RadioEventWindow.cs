using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно «Эфир» радиовышки (этап 8.3): пойманный сигнал (перехват, награда, сколько осталось ответить) и ответ —
    /// «Отправить: имя» (бедствие, караван) или «Записать координаты» (тайник), «Не отвечать»; пока выполняется —
    /// кто ушёл и когда вернётся / где тайник. Ниже — чем кончился прошлый сигнал. Открывается кнопкой на вышке
    /// и нажатием на плашку «Вышка поймала сигнал».
    /// </summary>
    public class RadioEventWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private RadioEventController radio;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [Tooltip("Кнопки ответа по порядку: основная, «не отвечать», отладка")]
        [SerializeField] private Button[] buttons = new Button[0];
        [SerializeField] private Text[] buttonLabels = new Text[0];
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Tooltip("Плашка сверху: «Вышка поймала сигнал», «вернулся» — нажатие открывает это окно")]
        [SerializeField] private QuestToast toast;

        private readonly StringBuilder builder = new StringBuilder();
        private InputAction cancelAction;
        private float nextRefresh;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();

        /// <summary>Текст окна (для тестов).</summary>
        public string Body => bodyText != null ? bodyText.text : string.Empty;

        private void Awake()
        {
            if (radio == null)
            {
                radio = FindAnyObjectByType<RadioEventController>();
            }
            cancelAction = new InputAction("CloseRadioEvent", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            if (radio != null)
            {
                radio.Changed += Refresh;
                radio.Signal += OnSignal;
                radio.Finished += OnFinished;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (radio != null)
            {
                radio.Changed -= Refresh;
                radio.Signal -= OnSignal;
                radio.Finished -= OnFinished;
            }
        }

        private void OnSignal(RadioEventData data)
        {
            if (toast != null)
            {
                toast.Show(Loc.Format("ui.radio_event.toast_signal", radio.Title(data)), Open);
            }
        }

        private void OnFinished(RadioEventLog log)
        {
            // Пропущенный сигнал — без плашки (видно в окне), остальное — коротко
            if (toast != null && !log.missed)
            {
                toast.Show(Loc.Format("ui.radio_event.toast_done", radio.Title(radio.Settings.GetById(log.id))), Open);
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            closeButton?.onClick.AddListener(Close);
            SetText(closeLabel, Loc.Get("ui.common.close"));
            SetText(titleText, Loc.Get("ui.radio_event.title"));
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }
            if (cancelAction.WasPressedThisFrame() && !(FindAnyObjectByType<PersonPicker>()?.Catches ?? false))
            {
                Close();
                return;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
        }

        public void Open()
        {
            if (root != null)
            {
                root.SetActive(true);
                root.transform.SetAsLastSibling();
            }
            Refresh();
        }

        public void Close()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        /// <summary>Нажать кнопку ответа по номеру (для тестов): 0 — основная, 1 — «не отвечать».</summary>
        public void Press(int index)
        {
            if (index >= 0 && index < buttons.Length && buttons[index] != null && buttons[index].gameObject.activeSelf &&
                buttons[index].interactable)
            {
                buttons[index].onClick.Invoke();
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;
            if (!IsOpen || radio == null)
            {
                return;
            }
            var actions = new List<(string label, bool enabled, System.Action action)>();
            RadioEventData data = radio.Current;
            builder.Clear();
            if (radio.TowerLevel <= 0 && data == null)
            {
                builder.Append(Loc.Get("ui.radio_event.no_tower"));
            }
            else if (data == null)
            {
                builder.Append(Loc.Format("ui.radio_event.quiet", UiFormat.Time(radio.SecondsToNextSignal)));
                if (Debug.isDebugBuild)
                {
                    actions.Add((Loc.Get("ui.radio_event.debug_signal"), true, () => radio.DebugSignalNow()));
                }
            }
            else
            {
                builder.Append("<b><size=32>").Append(radio.Title(data)).Append("</size></b>\n");
                builder.Append("<i>").Append(radio.Transcript(data)).Append("</i>\n\n");
                string reward = radio.RewardText(data);
                if (!string.IsNullOrEmpty(reward))
                {
                    builder.Append("<color=#ffd54f>").Append(Loc.Format("ui.radio_event.reward", reward)).Append("</color>\n");
                }
                if (radio.IsOffered)
                {
                    AppendOffer(data, actions);
                }
                else if (radio.IsSurvivorAway)
                {
                    builder.Append(Loc.Format("ui.radio_event.away", UiFormat.Time(radio.SecondsToReturn)));
                    if (Debug.isDebugBuild)
                    {
                        actions.Add((Loc.Get("ui.radio_event.debug_skip"), true, () => radio.DebugSkipHours(3f)));
                    }
                }
                else if (radio.IsCacheAccepted)
                {
                    builder.Append(Loc.Format("ui.radio_event.cache_accepted", radio.LocationName(radio.CacheLocationId),
                        UiFormat.Time(radio.SecondsToAnswer)));
                    actions.Add((Loc.Get("ui.radio_event.forget"), true, radio.Decline));
                }
            }
            string last = radio.LogText(radio.LastLog);
            if (!string.IsNullOrEmpty(last))
            {
                builder.Append("\n\n<size=22>").Append(Loc.Format("ui.radio_event.last", last)).Append("</size>");
            }
            SetText(bodyText, builder.ToString());

            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null)
                {
                    continue;
                }
                bool used = i < actions.Count;
                buttons[i].gameObject.SetActive(used);
                buttons[i].onClick.RemoveAllListeners();
                if (!used)
                {
                    continue;
                }
                var (label, enabled, action) = actions[i];
                buttons[i].interactable = enabled;
                buttons[i].onClick.AddListener(() => action());
                if (i < buttonLabels.Length)
                {
                    SetText(buttonLabels[i], label);
                }
            }
        }

        private void AppendOffer(RadioEventData data, List<(string, bool, System.Action)> actions)
        {
            builder.Append(Loc.Format("ui.radio_event.answer_in", UiFormat.Time(radio.SecondsToAnswer)));
            if (data.type == RadioEventType.Cache)
            {
                builder.Append('\n').Append(Loc.Format("ui.radio_event.cache_hint", radio.LocationName(radio.CacheLocationIdOffered)));
                actions.Add((Loc.Get("ui.radio_event.accept_cache"), true, () => radio.AcceptCache()));
            }
            else
            {
                SurvivorState who = radio.Candidate();
                if (who == null)
                {
                    builder.Append('\n').Append(UiFormat.Warning(Loc.Get("ui.radio_event.nobody")));
                    actions.Add((Loc.Get("ui.radio_event.send_nobody"), false, null));
                }
                else
                {
                    int risk = Mathf.RoundToInt(radio.InjuryChance(who, data) * 100f);
                    builder.Append('\n').Append(Loc.Format("ui.radio_event.send_hint", who.DisplayName,
                        data.tripHours.ToString("0.#"), risk));
                    actions.Add((Loc.Get("ui.radio_event.send"), true, () => FindAnyObjectByType<PersonPicker>()?.OpenSignal()));
                }
            }
            actions.Add((Loc.Get("ui.radio_event.decline"), true, radio.Decline));
        }

        private static void SetText(Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(RadioEventController controller, GameObject window, Text title, Text body,
            Button[] answerButtons, Text[] answerLabels, Button close, Text closeText, QuestToast questToast)
        {
            toast = questToast;
            radio = controller;
            root = window;
            titleText = title;
            bodyText = body;
            buttons = answerButtons;
            buttonLabels = answerLabels;
            closeButton = close;
            closeLabel = closeText;
        }
#endif
    }
}
