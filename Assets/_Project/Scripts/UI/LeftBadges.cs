using System;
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
    /// Бейджи на кнопках слева (плейтест 17.12, пункт 9): красный «!» — беда сейчас, жёлтый «!» — скоро беда,
    /// зелёный с числом — приятное. Бейдж по условию гаснет, когда разобрался (починил, накормил, дал оружие);
    /// по событию (ушёл выживший, вернулась вылазка, приехал торговец) — когда открыл окно.
    /// Плюс тосты о беде: ушёл выживший, кончились еда или вода, оборона почти сломана.
    /// </summary>
    public class LeftBadges : MonoBehaviour
    {
        public enum Level { None, Good, Soon, Now }

        [Serializable]
        public class Badge
        {
            public GameObject root;
            public Image circle;
            public Text label;
        }

        [SerializeField] private CampController camp;
        [SerializeField] private QuestToast toast;
        [SerializeField] private Badge trader = new Badge();
        [SerializeField] private Badge quests = new Badge();
        [SerializeField] private Badge survivors = new Badge();
        [SerializeField] private Badge stash = new Badge();
        [SerializeField] private Badge build = new Badge();
        [SerializeField] private Color nowColor = new Color(0.86f, 0.2f, 0.16f);
        [SerializeField] private Color soonColor = new Color(0.94f, 0.7f, 0.12f);
        [SerializeField] private Color goodColor = new Color(0.24f, 0.67f, 0.31f);
        [Tooltip("Оборона ниже этой доли — красный бейдж и тост")]
        [SerializeField, Range(0f, 1f)] private float defenseNow = 0.25f;
        [Tooltip("Оборона ниже этой доли — жёлтый бейдж")]
        [SerializeField, Range(0f, 1f)] private float defenseSoon = 0.5f;

        private SurvivorController survivorController;
        private ExpeditionController expeditions;
        private TraderController traderController;
        private QuestController questController;
        private SurvivorStories stories;
        private RadioBroadcast radio;
        private SurvivorsWindow survivorsWindow;
        private TraderWindow traderWindow;
        private float nextRefresh;

        // По событию: гаснут, когда открыл окно
        private bool survivorLeftUnseen;
        private bool expeditionUnseen;
        private long traderSeenLeaveTicks;
        // Для тостов — только при переходе в беду
        private bool wasNoFood;
        private bool wasNoWater;
        private bool wasDefenseLow;
        private bool firstRefresh = true;

        private GameSession Session => GameSession.Instance;

        public Level TraderLevel { get; private set; }
        public Level QuestsLevel { get; private set; }
        public Level SurvivorsLevel { get; private set; }
        public Level StashLevel { get; private set; }
        public Level BuildLevel { get; private set; }

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (camp != null)
            {
                survivorController = camp.GetComponent<SurvivorController>();
                expeditions = camp.GetComponent<ExpeditionController>();
                traderController = camp.GetComponent<TraderController>();
                questController = camp.GetComponent<QuestController>();
                stories = camp.GetComponent<SurvivorStories>();
                radio = camp.GetComponent<RadioBroadcast>();
            }
            survivorsWindow = FindAnyObjectByType<SurvivorsWindow>(FindObjectsInactive.Include);
            traderWindow = FindAnyObjectByType<TraderWindow>(FindObjectsInactive.Include);
            if (toast == null)
            {
                toast = FindAnyObjectByType<QuestToast>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            if (survivorController != null) survivorController.SurvivorLeft += OnSurvivorLeft;
            if (expeditions != null) expeditions.Returned += OnExpeditionReturned;
        }

        private void OnDisable()
        {
            if (survivorController != null) survivorController.SurvivorLeft -= OnSurvivorLeft;
            if (expeditions != null) expeditions.Returned -= OnExpeditionReturned;
        }

        private void OnSurvivorLeft(string survivorName)
        {
            survivorLeftUnseen = true;
            toast?.Show(Loc.Format("ui.badges.toast_left", survivorName), OpenSurvivors);
            Refresh();
        }

        private void OnExpeditionReturned(ExpeditionReport report)
        {
            expeditionUnseen = true;
            Refresh();
        }

        private void OpenSurvivors()
        {
            if (survivorsWindow != null)
            {
                survivorsWindow.Open();
            }
        }

        private void Update()
        {
            // Открыл окно — событие увидено
            if (survivorsWindow != null && survivorsWindow.IsOpen)
            {
                survivorLeftUnseen = false;
                expeditionUnseen = false;
            }
            if (traderWindow != null && traderWindow.IsOpen && traderController != null && traderController.IsHere)
            {
                traderSeenLeaveTicks = Session.Camp.trader.leaveUtcTicks;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
        }

        public void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;
            if (Session == null || camp == null)
            {
                return;
            }

            // Торговец: приехал, а ты ещё не заглядывал
            bool traderNew = traderController != null && traderController.IsHere
                && Session.Camp.trader.leaveUtcTicks != traderSeenLeaveTicks;
            TraderLevel = traderNew ? Level.Good : Level.None;
            Show(trader, TraderLevel, "1");

            // Задания: выполнено — забери награду
            int ready = questController != null ? questController.ReadyCount : 0;
            QuestsLevel = ready > 0 ? Level.Good : Level.None;
            Show(quests, QuestsLevel, ready.ToString());

            // Выжившие
            SurvivorsLevel = SurvivorsState(out int good);
            Show(survivors, SurvivorsLevel, SurvivorsLevel == Level.Good ? good.ToString() : "!");

            // Склад: еда, вода, дрова на обогрев; полный склад или любой из его ящиков
            StashLevel = StashState(out bool noFood, out bool noWater);
            Show(stash, StashLevel, "!");

            // Постройки: оборона ломается
            BuildLevel = DefenseState(out string weakest, out int percent);
            Show(build, BuildLevel, "!");

            // Тосты — только при переходе в беду (и не при входе в игру: там своя сводка)
            if (!firstRefresh)
            {
                if (noFood && !wasNoFood)
                {
                    toast?.Show(Loc.Get("ui.badges.toast_no_food"), null);
                }
                if (noWater && !wasNoWater)
                {
                    toast?.Show(Loc.Get("ui.badges.toast_no_water"), null);
                }
                bool defenseLow = BuildLevel == Level.Now;
                if (defenseLow && !wasDefenseLow)
                {
                    toast?.Show(camp.BrokenSections > 0
                        ? Loc.Format("ui.badges.toast_holes", camp.BrokenSections)
                        : Loc.Format("ui.badges.toast_defense", weakest, percent), null);
                }
            }
            wasNoFood = noFood;
            wasNoWater = noWater;
            wasDefenseLow = BuildLevel == Level.Now;
            firstRefresh = false;
        }

        private Level SurvivorsState(out int good)
        {
            good = 0;
            Level level = Level.None;
            if (survivorLeftUnseen || stories != null && stories.HasConflict)
            {
                level = Level.Now;
            }
            foreach (SurvivorState survivor in Session.Camp.survivors)
            {
                if (survivor == null || survivor.IsAway)
                {
                    continue;
                }
                if (survivor.IsGuard && !camp.HasWeapon(survivor))
                {
                    level = Level.Now; // на посту с пустыми руками
                }
                else if (survivor.IsGuard && survivor.IsInjuredNow && level < Level.Soon)
                {
                    level = Level.Soon; // охранник ранен — на пост не выйдет, огонь ниже (плейтест 18.12)
                }
                else if (survivorController != null && survivorController.IsUnhappy(survivor) && level < Level.Soon)
                {
                    level = Level.Soon; // вот-вот уйдёт
                }
            }
            if (level != Level.None)
            {
                return level;
            }
            // Приятное: вернулась вылазка, новенький ждёт места, гость у ворот
            good = (expeditionUnseen ? 1 : 0) + (survivorController != null ? survivorController.Pending : 0)
                + (radio != null ? radio.Visitors.Count : 0);
            return good > 0 ? Level.Good : Level.None;
        }

        private Level StashState(out bool noFood, out bool noWater)
        {
            noFood = false;
            noWater = false;
            SurvivorSettings settings = survivorController != null ? survivorController.Settings : null;
            if (settings == null)
            {
                return Level.None;
            }
            float soon = settings.mealIntervalHours * 2f; // как красные цифры в полосе ресурсов
            float food = survivorController.SupplyHours(settings.food, settings.foodPerMeal);
            float water = survivorController.SupplyHours(settings.water, settings.waterPerMeal);
            float heat = survivorController.HeatingHours();
            noFood = food == 0f;
            noWater = water == 0f;
            if (noFood || noWater || heat == 0f)
            {
                return Level.Now;
            }
            bool low = food >= 0f && food < soon || water >= 0f && water < soon || heat >= 0f && heat < soon;
            bool full = Session.StashFree <= 0 || Session.IsBoxFull(StashBox.Food) || Session.IsBoxFull(StashBox.Water)
                || Session.IsBoxFull(StashBox.Ammo);
            return low || full ? Level.Soon : Level.None;
        }

        private Level DefenseState(out string weakest, out int percent)
        {
            weakest = string.Empty;
            percent = 100;
            float worst = 1f;
            if (camp.FenceDamageFraction > 0f)
            {
                worst = camp.BrokenSections > 0 ? 0f : 1f - camp.FenceDamageFraction; // дыра в заборе — важнее всего
                weakest = Loc.Get("building.fence.name");
            }
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot == null || !camp.HasDurability(lot))
                {
                    continue;
                }
                float fraction = camp.Durability(lot) / camp.MaxDurability(lot);
                if (fraction < worst)
                {
                    worst = fraction;
                    LotState state = camp.GetState(lot);
                    BuildingData data = state != null ? camp.Buildings.GetById(state.buildingId) : null;
                    weakest = data != null ? Loc.Get(data.nameKey) : string.Empty;
                }
            }
            percent = Mathf.FloorToInt(worst * 100f);
            return worst < defenseNow ? Level.Now : worst < defenseSoon ? Level.Soon : Level.None;
        }

        private void Show(Badge badge, Level level, string text)
        {
            if (badge == null || badge.root == null)
            {
                return;
            }
            bool on = level != Level.None;
            if (badge.root.activeSelf != on)
            {
                badge.root.SetActive(on);
            }
            if (!on)
            {
                return;
            }
            if (badge.circle != null)
            {
                badge.circle.color = level == Level.Now ? nowColor : level == Level.Soon ? soonColor : goodColor;
            }
            if (badge.label != null)
            {
                badge.label.text = text;
                badge.label.color = level == Level.Soon ? new Color(0.15f, 0.1f, 0f) : Color.white;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController campController, QuestToast questToast, Badge traderBadge, Badge questsBadge,
            Badge survivorsBadge, Badge stashBadge, Badge buildBadge)
        {
            camp = campController;
            toast = questToast;
            trader = traderBadge;
            quests = questsBadge;
            survivors = survivorsBadge;
            stash = stashBadge;
            build = buildBadge;
        }
#endif
    }
}
