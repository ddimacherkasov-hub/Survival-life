using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Обучение на базе (10А): мягкие подсказки поверх игры. Крупные шаги — записками деда, мелкие — мыслями Вилли.
    /// Шаг показывается, когда выполнено его условие начала, и проходит сам, когда игрок сделал действие
    /// (или нажал «Понятно»). Нужная кнопка подсвечивается пульсирующей рамкой, участок на ферме — стрелкой сверху.
    /// Ничего не блокирует. «Пропустить обучение» — выключить совсем. Состояние — CampState.tutorial.
    /// </summary>
    public class TutorialGuide : MonoBehaviour
    {
        private enum Voice
        {
            Thought,
            Note,
        }

        /// <summary>Что подсветить: кнопку интерфейса или участок на ферме.</summary>
        private struct Target
        {
            public RectTransform ui;
            public Transform world;
        }

        private class Step
        {
            public string id;
            public Voice voice;
            /// <summary>Когда показывать.</summary>
            public Func<bool> start;
            /// <summary>Когда шаг пройден сам; null — только кнопкой «Понятно».</summary>
            public Func<bool> done;
            public Func<Target> target;
        }

        private static readonly Color NoteColor = new Color(0.87f, 0.81f, 0.66f, 0.98f);
        private static readonly Color NoteTextColor = new Color(0.22f, 0.16f, 0.1f);
        private static readonly Color ThoughtColor = new Color(0.14f, 0.15f, 0.22f, 0.95f);
        private static readonly Color ThoughtTextColor = new Color(0.92f, 0.92f, 0.96f);

        [SerializeField] private CampController camp;
        [SerializeField] private LotInfoPanel lotPanel;
        [Header("Карточка подсказки")]
        [SerializeField] private GameObject card;
        [SerializeField] private Image cardImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [SerializeField] private Button okButton;
        [SerializeField] private Text okLabel;
        [SerializeField] private Button skipButton;
        [SerializeField] private Text skipLabel;
        [Header("Подсветка")]
        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private RectTransform highlight;
        [SerializeField] private RectTransform arrow;
        [Header("Кнопки и окна экрана базы")]
        [SerializeField] private RectTransform raidButton;
        [SerializeField] private RectTransform interactButton;
        [SerializeField] private GameObject loadoutWindow;
        [SerializeField] private GameObject radioEventWindow;
        [Tooltip("Пока открыто что-то из этого (итог рейда, отчёт о ночи, записка задания), подсказка ждёт")]
        [SerializeField] private GameObject[] waitWhileActive = new GameObject[0];

        private readonly List<Step> steps = new List<Step>();
        private readonly HashSet<string> shown = new HashSet<string>();
        private readonly Vector3[] corners = new Vector3[4];
        private Step current;
        private Target target;
        private CanvasGroup highlightGroup;
        private float nextCheck;
        private NightAttackController attacks;
        private RadioBroadcast radio;
        private RadioEventController radioEvents;
        private SurvivorsWindow survivorsWindow;
        private SurvivorGearWindow gearWindow;
        private BackpackWindow backpackWindow;

        private GameSession Session => GameSession.Instance;
        private TutorialState State => Session.Camp.tutorial;

        /// <summary>id показанного шага (null — ничего). Для тестов.</summary>
        public string CurrentStep => current != null && card != null && card.activeSelf ? current.id : null;
        /// <summary>Что подсвечено: имя кнопки или участка (для тестов).</summary>
        public string TargetName => target.ui != null ? target.ui.name : target.world != null ? target.world.name : null;
        public string Body => bodyText != null ? bodyText.text : string.Empty;
        public bool IsDone(string id) => Session != null && State.done.Contains(id);

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (camp != null)
            {
                attacks = camp.GetComponent<NightAttackController>();
                radio = camp.GetComponent<RadioBroadcast>();
                radioEvents = camp.GetComponent<RadioEventController>();
            }
            if (highlight != null)
            {
                highlightGroup = highlight.GetComponent<CanvasGroup>();
            }
            survivorsWindow = FindAnyObjectByType<SurvivorsWindow>();
            gearWindow = FindAnyObjectByType<SurvivorGearWindow>();
            BuildSteps();
        }

        private void Start()
        {
            okButton?.onClick.AddListener(PressOk);
            skipButton?.onClick.AddListener(PressSkip);
            SetText(okLabel, Loc.Get("ui.tutorial.ok"));
            SetText(skipLabel, Loc.Get("ui.tutorial.skip"));
            Hide();
        }

        // ---------- Шаги ----------

        private void BuildSteps()
        {
            // 3. Возврат в лагерь, первая постройка
            Add("first_raid", Voice.Thought,
                () => Raids == 0 && Session.StashTotal == 0 && Session.CarriedTotal == 0,
                () => Raids > 0 || Session.StashTotal > 0,
                () => Ui(loadoutWindow != null && loadoutWindow.activeInHierarchy ? FindIn(loadoutWindow, "StartButton") : raidButton));
            Add("unload", Voice.Thought,
                () => Session.LootTotal > 0,
                () => Session.LootTotal <= 0,
                () => camp.CanUnloadAtNearby ? Ui(interactButton) : GoTo(camp.IsStorage, "unload"));
            Add("build_garden", Voice.Note,
                () => Raids > 0 && Session.LootTotal <= 0,
                () => Has("garden"),
                () => GoTo(lot => lot.IsEmpty && lot.Size == LotSize.Small && camp.IsLotOpen(lot), "build:garden"));
            Add("collect", Voice.Thought,
                () => FindLot(HasHarvest) != null,
                () => FindLot(HasHarvest) == null,
                () => GoTo(HasHarvest, "collect"));

            // 4. Первый выживший и назначение в здание
            Add("survivor_work", Voice.Thought,
                () => Session.Camp.survivors.Exists(s => s != null && !s.IsAway),
                () => Session.Camp.survivors.Exists(s => s != null && s.WorkLotId != null),
                () => GoTo(IsWorkplace, "assign"));

            // 4б. Вещи выжившего: примерить (18.12, после плейтеста) — заодно видно, кого можно поставить в охрану
            Add("survivor_gear", Voice.Thought,
                () => Session.Camp.survivors.Exists(s => s != null && !s.IsAway && !s.IsGrandpa),
                () => gearWindow == null || gearWindow.IsOpen,
                () => survivorsWindow == null ? default
                    : Ui(survivorsWindow.FirstGearButton != null ? survivorsWindow.FirstGearButton : survivorsWindow.OpenButtonRect));

            // 5. Первая ночь: оборона
            Add("night_prepare", Voice.Note,
                () => attacks != null && attacks.Attacks == 0 && Has("garden"),
                () => attacks == null || attacks.Attacks > 0 || Has("wall"),
                () => GoTo(lot => lot.IsEmpty && lot.Size == LotSize.Perimeter && camp.IsLotOpen(lot), "build:wall"));
            Add("night_report", Voice.Thought,
                () => attacks != null && attacks.Attacks > 0 && !attacks.HasReport,
                null,
                () => GoTo(lot => !lot.IsEmpty && camp.CanRepair(lot) != RepairCheck.NotDamaged, "repair"));

            // 6. Радио и первый сигнал
            Add("radio_tower", Voice.Note,
                () => Built("radio_tower"),
                () => radio == null || radio.IsOn || radioEvents != null && radioEvents.IsOffered,
                () => GoTo(lot => IsBuilding(lot, "radio_tower"), "broadcast_on"));
            Add("radio_signal", Voice.Thought,
                () => radioEvents != null && radioEvents.IsOffered,
                () => radioEvents == null || !radioEvents.IsOffered,
                () => radioEventWindow != null && radioEventWindow.activeInHierarchy
                    ? default
                    : GoTo(lot => IsBuilding(lot, "radio_tower"), "radio_events"));
        }

        private void Add(string id, Voice voice, Func<bool> start, Func<bool> done, Func<Target> where) =>
            steps.Add(new Step { id = id, voice = voice, start = start, done = done, target = where });

        private int Raids => Session.GetStat(GameSession.StatRaids);

        private static bool IsBuilding(BuildingLot lot, string id) => !lot.IsEmpty && lot.Building.id == id;

        /// <summary>Постройка есть (хотя бы строится).</summary>
        private bool Has(string id) => FindLot(lot => IsBuilding(lot, id)) != null;

        /// <summary>Постройка достроена (уровень 1+).</summary>
        private bool Built(string id) => FindLot(lot => IsBuilding(lot, id) && lot.Level > 0) != null;

        private bool HasHarvest(BuildingLot lot)
        {
            if (lot.IsEmpty || lot.Level <= 0 || lot.Building.category != BuildingCategory.Production)
            {
                return false;
            }
            ProductionInfo info = camp.GetProduction(lot);
            return info.Active && info.Stored > 0;
        }

        /// <summary>Куда поставить работника: огород, иначе любое производство.</summary>
        private bool IsWorkplace(BuildingLot lot) =>
            IsBuilding(lot, "garden") && lot.Level > 0 ||
            FindLot(l => IsBuilding(l, "garden") && l.Level > 0) == null &&
            !lot.IsEmpty && lot.Level > 0 && lot.Building.category == BuildingCategory.Production;

        private BuildingLot FindLot(Predicate<BuildingLot> match)
        {
            if (camp == null)
            {
                return null;
            }
            BuildingLot best = null;
            float bestDistance = float.MaxValue;
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot == null || !match(lot))
                {
                    continue;
                }
                float distance = camp.DistanceToHero(lot);
                if (distance < bestDistance)
                {
                    best = lot;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>
        /// Подсветка «сделай на участке»: кнопка на открытой панели участка; герой рядом с подходящим участком —
        /// большая кнопка действия; иначе — стрелка над ближайшим подходящим участком.
        /// </summary>
        private Target GoTo(Predicate<BuildingLot> match, string option)
        {
            RectTransform button = lotPanel != null ? lotPanel.Option(option) : null;
            if (button != null)
            {
                return Ui(button);
            }
            BuildingLot near = camp.NearbyLot;
            if (near != null && match(near) && camp.Selected != near && interactButton != null &&
                interactButton.gameObject.activeInHierarchy)
            {
                return Ui(interactButton);
            }
            BuildingLot lot = FindLot(match);
            return lot != null ? new Target { world = lot.transform } : default;
        }

        private static Target Ui(RectTransform rect) => new Target { ui = rect };

        private static RectTransform FindIn(GameObject root, string name)
        {
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>())
            {
                if (rect.name == name)
                {
                    return rect;
                }
            }
            return null;
        }

        // ---------- Проверка и вид ----------

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.25f;
                Evaluate();
            }
            Follow();
        }

        /// <summary>Пересчитать шаг сейчас (для тестов).</summary>
        public void Evaluate()
        {
            if (Session == null || camp == null || State.skipped)
            {
                current = null;
                Hide();
                return;
            }
            Step next = null;
            foreach (Step step in steps)
            {
                if (State.done.Contains(step.id) || !shown.Contains(step.id) && !step.start())
                {
                    continue;
                }
                if (step.done != null && step.done())
                {
                    MarkDone(step.id); // сделано — молча (или уже было сделано, когда шаг начался)
                    continue;
                }
                next = step;
                break;
            }
            if (next != current)
            {
                current = next;
                if (current != null)
                {
                    shown.Add(current.id);
                    ShowCard(current);
                }
            }
            if (current == null || Blocked())
            {
                Hide();
                return;
            }
            if (card != null && !card.activeSelf)
            {
                card.SetActive(true);
            }
            target = current.target != null ? current.target() : default;
        }

        private bool Blocked()
        {
            foreach (GameObject window in waitWhileActive)
            {
                if (window != null && window.activeInHierarchy)
                {
                    return true;
                }
            }
            // Сборы в рейд карточка закрывала: ждёт, пока окно закроют (кроме шага, который ведёт в само окно)
            if (loadoutWindow != null && loadoutWindow.activeInHierarchy && current.id != "first_raid")
            {
                return true;
            }
            // Окно рюкзака ставит код (BaseScreen), в списке сцены его нет
            if (backpackWindow == null)
            {
                backpackWindow = FindAnyObjectByType<BackpackWindow>();
            }
            return backpackWindow != null && backpackWindow.IsOpen;
        }

        private void ShowCard(Step step)
        {
            bool note = step.voice == Voice.Note;
            if (cardImage != null)
            {
                cardImage.color = note ? NoteColor : ThoughtColor;
            }
            SetText(titleText, note ? Loc.Get("ui.tutorial.note_title") : Loc.Get("hero.name"));
            SetText(bodyText, Loc.Get("tutorial." + step.id));
            if (titleText != null)
            {
                titleText.color = note ? NoteTextColor : new Color(1f, 0.8f, 0.45f);
                titleText.fontStyle = note ? FontStyle.BoldAndItalic : FontStyle.Bold;
            }
            if (bodyText != null)
            {
                bodyText.color = note ? NoteTextColor : ThoughtTextColor;
                bodyText.fontStyle = note ? FontStyle.Italic : FontStyle.Normal;
            }
            if (skipLabel != null)
            {
                skipLabel.color = note ? new Color(0.4f, 0.3f, 0.2f) : new Color(0.7f, 0.7f, 0.75f);
            }
        }

        private void Hide()
        {
            target = default;
            if (card != null && card.activeSelf)
            {
                card.SetActive(false);
            }
            SetActive(highlight, false);
            SetActive(arrow, false);
        }

        /// <summary>Рамка и стрелка — каждый кадр за целью (окна двигаются, камера едет за героем). Публично — для тестов.</summary>
        public void Follow()
        {
            Canvas canvas = canvasRect != null ? canvasRect.GetComponent<Canvas>() : null;
            Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            bool showHighlight = card != null && card.activeSelf && target.ui != null && target.ui.gameObject.activeInHierarchy;
            SetActive(highlight, showHighlight);
            if (showHighlight)
            {
                target.ui.GetWorldCorners(corners);
                var layer = (RectTransform)highlight.parent;
                Vector3 min = layer.InverseTransformPoint(corners[0]);
                Vector3 max = layer.InverseTransformPoint(corners[2]);
                float pad = 10f + 4f * Mathf.Sin(Time.unscaledTime * 5f);
                highlight.localPosition = (min + max) * 0.5f;
                highlight.sizeDelta = new Vector2(max.x - min.x + pad * 2f, max.y - min.y + pad * 2f);
                if (highlightGroup != null)
                {
                    highlightGroup.alpha = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f);
                }
            }

            bool showArrow = false;
            if (card != null && card.activeSelf && target.world != null && Camera.main != null)
            {
                Vector3 screen = Camera.main.WorldToScreenPoint(target.world.position + Vector3.up * 2.2f);
                if (screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)arrow.parent, screen, uiCamera, out Vector2 local))
                {
                    showArrow = true;
                    arrow.localPosition = local + Vector2.up * (18f + 12f * Mathf.Sin(Time.unscaledTime * 4f));
                    // Участок под карточкой — карточка уходит на другую сторону от центра
                    var cardRect = (RectTransform)card.transform;
                    if (RectTransformUtility.RectangleContainsScreenPoint(cardRect, screen, uiCamera))
                    {
                        Vector2 position = cardRect.anchoredPosition;
                        position.x = -position.x;
                        cardRect.anchoredPosition = position;
                    }
                }
            }
            SetActive(arrow, showArrow);
            // Слой обучения (карточка, поверх неё рамка и стрелка) — поверх всех окон
            if (card != null && card.activeSelf)
            {
                KeepOnTop(card.transform.parent);
            }
        }

        private static void KeepOnTop(Transform child)
        {
            if (child.parent != null && child.GetSiblingIndex() != child.parent.childCount - 1)
            {
                child.SetAsLastSibling();
            }
        }

        // ---------- Кнопки ----------

        /// <summary>«Понятно» — шаг пройден.</summary>
        public void PressOk()
        {
            if (current != null)
            {
                MarkDone(current.id);
                current = null;
                Hide();
                Evaluate();
            }
        }

        /// <summary>«Пропустить обучение» — больше не показывать.</summary>
        public void PressSkip()
        {
            if (Session == null)
            {
                return;
            }
            State.skipped = true;
            Session.Save();
            current = null;
            Hide();
        }

        private void MarkDone(string id)
        {
            if (!State.done.Contains(id))
            {
                State.done.Add(id);
                Session.Save();
            }
        }

        private static void SetActive(Component component, bool active)
        {
            if (component != null && component.gameObject.activeSelf != active)
            {
                component.gameObject.SetActive(active);
            }
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value)
            {
                text.text = value;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, LotInfoPanel panel, GameObject cardRoot, Text title, Text body,
            Button ok, Text okText, Button skip, Text skipText, RectTransform canvas, RectTransform frame, RectTransform marker,
            RectTransform raid, RectTransform interact, GameObject loadout, GameObject radioEventsWindow, GameObject[] wait)
        {
            camp = controller;
            lotPanel = panel;
            card = cardRoot;
            cardImage = cardRoot.GetComponent<Image>();
            titleText = title;
            bodyText = body;
            okButton = ok;
            okLabel = okText;
            skipButton = skip;
            skipLabel = skipText;
            canvasRect = canvas;
            highlight = frame;
            arrow = marker;
            raidButton = raid;
            interactButton = interact;
            loadoutWindow = loadout;
            radioEventWindow = radioEventsWindow;
            waitWhileActive = wait;
        }
#endif
    }
}
