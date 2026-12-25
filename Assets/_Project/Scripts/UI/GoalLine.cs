using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Строка цели под часами (плейтест 18.12): первое идущее задание сюжета — «Цель: Частокол — Построить: Частокол 2/4»,
    /// второй строкой — чего не хватает и где искать («Не хватает: Дерево 12 · дерево: Окрестности фермы»).
    /// Раньше это было видно только в меню построек, и игрок не понимал, что мешает расти. Тап — журнал заданий.
    /// Если над ней предупреждение об орде — опускается под него.
    /// </summary>
    public class GoalLine : MonoBehaviour
    {
        [SerializeField] private QuestController quests;
        [SerializeField] private ExpeditionController expeditions;
        [SerializeField] private QuestWindow window;
        [SerializeField] private GameObject root;
        [SerializeField] private Button button;
        [SerializeField] private Text label;
        [SerializeField] private RectTransform warning;
        [SerializeField] private float gap = 6f;

        private RectTransform rect;
        private float baseY;
        private float nextRefresh;

        private bool quiet;

        private GameSession Session => GameSession.Instance;

        /// <summary>Уступить место: сверху висит задача обучения.</summary>
        public bool Quiet
        {
            get => quiet;
            set
            {
                if (quiet != value)
                {
                    quiet = value;
                    Refresh();
                }
            }
        }

        private void Start()
        {
            rect = root != null ? root.GetComponent<RectTransform>() : null;
            baseY = rect != null ? rect.anchoredPosition.y : 0f;
            if (button != null)
            {
                button.onClick.AddListener(() =>
                {
                    if (window != null)
                    {
                        window.Open();
                    }
                });
            }
            Refresh();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
            Place();
        }

        /// <summary>Под предупреждением об орде, если оно видно; иначе — на своём месте под часами.</summary>
        private void Place()
        {
            if (rect == null)
            {
                return;
            }
            float y = baseY;
            if (warning != null && warning.gameObject.activeInHierarchy)
            {
                y = Mathf.Min(baseY, warning.anchoredPosition.y - warning.rect.height - gap);
            }
            if (!Mathf.Approximately(rect.anchoredPosition.y, y))
            {
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
            }
        }

        public void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;
            string text = Session != null && quests != null && !quiet ? GoalText() : string.Empty;
            if (root != null && root.activeSelf != !string.IsNullOrEmpty(text))
            {
                root.SetActive(!string.IsNullOrEmpty(text));
            }
            if (label != null && !string.IsNullOrEmpty(text))
            {
                label.text = text;
            }
        }

        /// <summary>Текст цели или пусто (нет сюжетного задания).</summary>
        public string GoalText()
        {
            QuestData quest = MainQuest();
            if (quest == null)
            {
                return string.Empty;
            }
            for (int i = 0; i < quest.goals.Count; i++)
            {
                if (quests.GoalDone(quest, i))
                {
                    continue;
                }
                string line = Loc.Format("ui.goal.line", quests.Title(quest), quests.GoalText(quest, i));
                string missing = MissingFor(quest.goals[i]);
                return string.IsNullOrEmpty(missing) ? line : line + "\n" + UiFormat.Warning(missing);
            }
            return string.Empty; // всё выполнено — ждёт награду, об этом бейдж «Задания»
        }

        /// <summary>Первое идущее задание сюжета или личной истории (не сезонное, не просьба, не заказ).</summary>
        private QuestData MainQuest()
        {
            foreach (QuestData quest in quests.Journal())
            {
                if (quest == null || quest.seasonal || quest.IsTemplate || quest.hiddenUntilDone || !quests.IsActive(quest))
                {
                    continue;
                }
                if (quest.kind == QuestKind.Story || quest.kind == QuestKind.Personal)
                {
                    return quest;
                }
            }
            return null;
        }

        /// <summary>Чего не хватает на ближайший шаг цели: следующий уровень постройки или предметы.</summary>
        private string MissingFor(QuestGoal goal)
        {
            List<ItemStack> cost = null;
            if (goal.type == QuestGoalType.Build && goal.building != null)
            {
                // Ближайший шаг: поднять лучший участок этой постройки, что ещё ниже нужного уровня (или поставить новую)
                int best = 0;
                foreach (LotState lot in Session.Camp.lots)
                {
                    if (lot.buildingId != goal.building.id || lot.level >= goal.level)
                    {
                        continue;
                    }
                    if (lot.targetLevel > lot.level)
                    {
                        return string.Empty; // уже строится
                    }
                    best = Mathf.Max(best, lot.level);
                }
                cost = goal.building.GetLevel(best + 1)?.cost;
            }
            else if (goal.type == QuestGoalType.HaveItems && goal.item != null)
            {
                cost = new List<ItemStack> { new ItemStack(goal.item, goal.count) };
            }
            return cost != null ? UiFormat.Missing(cost, Session, expeditions != null ? expeditions.Settings : null) : string.Empty;
        }

        public void SetupInEditor(QuestController questController, ExpeditionController expeditionController,
            QuestWindow questWindow, GameObject panel, Button tapButton, Text text, RectTransform attackWarning)
        {
            quests = questController;
            expeditions = expeditionController;
            window = questWindow;
            root = panel;
            button = tapButton;
            label = text;
            warning = attackWarning;
        }
    }
}
