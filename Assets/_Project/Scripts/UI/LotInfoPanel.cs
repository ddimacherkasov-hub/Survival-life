using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно выбранного участка: что стоит, эффекты, таймер стройки,
    /// кнопки «Построить» / «Улучшить» / «Собрать». Скрыто, пока ничего не выбрано.
    /// Смотреть можно издалека, но кнопки действий работают, только когда герой рядом («Подойди ближе»).
    /// </summary>
    public class LotInfoPanel : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private CampController camp;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text detailsText;
        [Tooltip("Неактивная кнопка-образец, из неё делаются кнопки вариантов")]
        [SerializeField] private Button buttonTemplate;
        [SerializeField] private float timerRefreshInterval = 0.2f;
        [SerializeField] private Button closeButton;
        [Tooltip("Полоса прогресса стройки (показывается только во время стройки)")]
        [SerializeField] private GameObject progressRoot;
        [Tooltip("Заполнение полосы: ширина задаётся через anchorMax.x")]
        [SerializeField] private RectTransform progressFill;
        [Tooltip("Окно крафта (Мастерская)")]
        [SerializeField] private CraftWindow craftWindow;
        [Tooltip("Плашка «Дом улучшен — открылись участки» (пусто — берётся с того же объекта)")]
        [SerializeField] private QuestToast toast;

        private readonly List<(Button button, Text label)> buttons = new List<(Button, Text)>();
        private readonly List<string> buttonTags = new List<string>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private RadioBroadcast radio;
        private RadioEventController radioEvents;
        private RadioEventWindow radioEventWindow;
        private DayCycle dayCycle;
        private InteriorWindow interiorWindow;
        private static Vector2 OptionMarkCorner => new Vector2(-6f, -6f);
        private LivingRooms livingRooms;
        private BuildingLot shown;
        private bool shownNear;
        private float nextTimerRefresh;

        private BackpackWindow backpackWindow;
        private PersonPicker picker;

        private PersonPicker Picker => picker != null ? picker : picker = FindAnyObjectByType<PersonPicker>();

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (buttonTemplate != null)
            {
                buttonTemplate.gameObject.SetActive(false);
            }
            radio = FindAnyObjectByType<RadioBroadcast>();
            radioEvents = FindAnyObjectByType<RadioEventController>();
            radioEventWindow = FindAnyObjectByType<RadioEventWindow>();
            interiorWindow = FindAnyObjectByType<InteriorWindow>();
            livingRooms = FindAnyObjectByType<LivingRooms>();
        }

        bool IEscapeWindow.IsOpen => camp != null && camp.Selected != null;

        void IEscapeWindow.Escape() => camp.ClearSelection();

        private void OnEnable()
        {
            if (camp != null)
            {
                camp.SelectionChanged += Show;
                camp.LotChanged += OnLotChanged;
                camp.FenceChanged += OnFenceChanged;
                camp.MinesChanged += OnMinesChanged;
                camp.YardGrew += OnYardGrew;
            }
            session = GameSession.Instance;
            session.StashChanged += Refresh;
            session.CarriedChanged += Refresh;
            session.SurvivorsChanged += Refresh;
            session.HeroWoundsChanged += Refresh;
            if (radio != null)
            {
                radio.Changed += Refresh;
            }
            if (radioEvents != null)
            {
                radioEvents.Changed += Refresh;
            }
        }

        private void OnDisable()
        {
            if (camp != null)
            {
                camp.SelectionChanged -= Show;
                camp.LotChanged -= OnLotChanged;
                camp.FenceChanged -= OnFenceChanged;
                camp.MinesChanged -= OnMinesChanged;
                camp.YardGrew -= OnYardGrew;
            }
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.CarriedChanged -= Refresh;
                session.SurvivorsChanged -= Refresh;
                session.HeroWoundsChanged -= Refresh;
            }
            if (radio != null)
            {
                radio.Changed -= Refresh;
            }
            if (radioEvents != null)
            {
                radioEvents.Changed -= Refresh;
            }
        }

        private void Start()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(() => camp.ClearSelection());
            }
            Show(camp != null ? camp.Selected : null);
        }

        /// <summary>Пока открыто окно крафта, панель постройки спрятана (иначе окна наезжают).</summary>
        private bool CraftOpen => craftWindow != null && craftWindow.IsOpen;

        /// <summary>Открыто окно крафта или интерьера — панель прячется.</summary>
        private bool OtherWindowOpen => CraftOpen || (interiorWindow != null && interiorWindow.IsOpen);

        private void Update()
        {
            if (root != null && root.activeSelf != (shown != null && !OtherWindowOpen))
            {
                root.SetActive(shown != null && !OtherWindowOpen);
            }
            // Герой подошёл / отошёл — включаем или выключаем кнопки
            if (shown != null && camp != null && camp.IsHeroNear(shown) != shownNear)
            {
                Refresh();
                return;
            }
            // Таймер стройки и накопление продукции меняются сами — обновляем плашку понемногу
            if (shown != null && !shown.IsEmpty && Time.unscaledTime >= nextTimerRefresh &&
                (shown.IsConstructing || camp.GetProduction(shown).Active || camp.GetCraft(shown).Active ||
                 BroadcastShown || (session.IsHeroWounded && camp.HealsHero(shown))))
            {
                nextTimerRefresh = Time.unscaledTime + timerRefreshInterval;
                Refresh();
            }
        }

        /// <summary>Открыта достроенная радиовышка — показываем вещание (таймер сигнала).</summary>
        private bool BroadcastShown => radio != null && shown != null && !shown.IsEmpty && camp.IsRadioTower(shown) &&
                                       shown.Level > 0;

        private void OnLotChanged(BuildingLot lot)
        {
            // Чужой участок тоже мог поменять счётчики (максимум построек, требования)
            Refresh();
        }

        private void OnFenceChanged()
        {
            if (shown != null && (CampController.IsFence(shown) || shown.Size == LotSize.Perimeter))
            {
                Refresh();
            }
        }

        private void OnMinesChanged(int side) => OnFenceChanged();

        private void OnYardGrew(int homeLevel, int limit)
        {
            if (toast == null)
            {
                toast = GetComponent<QuestToast>();
            }
            toast?.Show(Loc.Format(limit == int.MaxValue ? "ui.camp.toast_yard_any" : "ui.camp.toast_yard", homeLevel, limit), null);
        }

        private void Show(BuildingLot lot)
        {
            shown = lot;
            minesOpen = false;
            Refresh();
        }

        private void Refresh()
        {
            if (root != null)
            {
                root.SetActive(shown != null && !OtherWindowOpen);
            }
            int used = 0;
            shownNear = shown != null && camp != null && camp.IsHeroNear(shown);
            if (shown != null && camp != null)
            {
                used = minesOpen ? FillMines() : shown.IsEmpty ? FillEmptyLot(shown) : FillBuiltLot(shown);
            }
            if (mines == null)
            {
                mines = FindAnyObjectByType<FenceMines>();
            }
            if (mines != null)
            {
                mines.Choosing = minesOpen && shown != null && root != null && root.activeSelf;
            }
            // Полоса: стройка, а если её нет — идущий крафт
            bool constructing = shown != null && shown.IsConstructing && camp != null;
            CraftInfo craft = shown != null && camp != null ? camp.GetCraft(shown) : default;
            bool crafting = !constructing && craft.Active && !craft.Ready;
            if (progressRoot != null)
            {
                progressRoot.SetActive(constructing || crafting);
            }
            if ((constructing || crafting) && progressFill != null)
            {
                float progress = constructing ? camp.Progress(shown) : craft.Progress;
                progressFill.anchorMax = new Vector2(Mathf.Clamp01(progress), progressFill.anchorMax.y);
            }
            if (root != null)
            {
                GuideMark.On((RectTransform)root.transform, shown != null && !shown.IsEmpty ? shown.Building : null, new Vector2(-76f, -6f), 56f);
            }
            for (int i = used; i < buttons.Count; i++)
            {
                buttons[i].button.gameObject.SetActive(false);
            }
        }

        // ---------- Мины за забором ----------

        private bool minesOpen; // в окне забора открыт выбор стороны
        private FenceMines mines;

        /// <summary>Кнопка в окне забора: к выбору стороны. До Мастерской нужного уровня — видно, чего не хватает.</summary>
        private int AddMines(int index)
        {
            int laid = 0;
            for (int side = 0; side < 4; side++)
            {
                laid += camp.MinesLeft(side);
            }
            string label = Loc.Get("ui.mines.open") + "\n" + (camp.MinesUnlocked
                ? Loc.Format("ui.mines.count", laid, CampController.MinesPerSide * 4)
                : Loc.Format("ui.camp.reason_requires", Loc.Get("building.workshop.name"), camp.MineWorkshopLevel));
            SetButton(index++, label, camp.MinesUnlocked, () => OpenMines(true), "mines");
            return index;
        }

        private void OpenMines(bool open)
        {
            minesOpen = open;
            Refresh();
        }

        private int FillMines()
        {
            SetText(titleText, Loc.Get("ui.mines.title"));
            NightAttackController attacks = camp.GetComponent<NightAttackController>();
            string details = Loc.Get("ui.mines.about");
            int coming = attacks != null && attacks.RadioWarns ? attacks.ComingSide : -1;
            details += "\n" + (coming >= 0
                ? UiFormat.Warning(Loc.Format("ui.attack.warning_side", Loc.Get("ui.mines.from" + coming)))
                : Loc.Get(attacks != null && attacks.HasRadio ? "ui.mines.radio_later" : "ui.mines.radio_none"));
            if (!shownNear)
            {
                details += "\n" + UiFormat.Warning(Loc.Get("ui.camp.come_closer"));
            }
            SetText(detailsText, details);
            int index = 0;
            for (int i = 0; i < 4; i++)
            {
                int side = i;
                MineCheck check = camp.CanLayMines(side);
                int left = camp.MinesLeft(side);
                string name = Loc.Get("ui.mines.side" + side);
                string label = check == MineCheck.Full
                    ? Loc.Format("ui.mines.full", name, left)
                    : Loc.Format(left > 0 ? "ui.mines.refill" : "ui.mines.lay", name, UiFormat.Cost(camp.MinesCost(side), session), left,
                        CampController.MinesPerSide);
                SetButton(index++, side == coming ? UiFormat.Warning(label) : label, check == MineCheck.Ok, () => camp.TryLayMines(side), "mines:" + side);
            }
            SetButton(index++, Loc.Get("ui.mines.back"), true, () => OpenMines(false), "mines_back");
            return index;
        }

        // ---------- Пустой участок: варианты построек ----------

        private int FillEmptyLot(BuildingLot lot)
        {
            SetText(titleText, Loc.Get(UiFormat.LotNameKey(lot.Size)));
            if (!camp.IsLotOpen(lot))
            {
                // Закрыт: что откроет (кнопок стройки нет)
                SetText(detailsText, UiFormat.Warning(lot.RequiresFinale
                    ? Loc.Get("ui.camp.lot_locked_finale")
                    : Loc.Format("ui.camp.lot_locked", lot.HomeLevel, camp.HomeLevel)));
                return 0;
            }
            List<BuildingData> options = camp.BuildingsFor(lot);
            string details = Loc.Get(options.Count > 0 ? "ui.camp.lot_empty" : "ui.camp.no_options");
            if (options.Count > 0 && camp.BuildersBusy)
            {
                details += "\n" + UiFormat.Warning(Loc.Format("ui.camp.builders_busy", camp.ActiveConstructions, camp.BuildSlots));
            }
            if (options.Count > 0 && !shownNear)
            {
                details += "\n" + UiFormat.Warning(Loc.Get("ui.camp.come_closer"));
            }
            TrapData trap = camp.TrapOf(lot);
            if (trap != null)
            {
                details += "\n" + Loc.Format("ui.trap.placed", Loc.Get(trap.nameKey), trap.power);
            }
            SetText(detailsText, details);

            int index = AddFence(lot, 0);
            foreach (BuildingData data in options)
            {
                BuildCheckResult check = camp.CanBuild(lot, data);
                BuildingLevel first = data.GetLevel(1);
                string name = Loc.Get(data.nameKey);
                string label;
                switch (check.Code)
                {
                    case BuildCheck.MaxCount:
                        label = name + "\n" + UiFormat.MaxCount(data, camp);
                        break;
                    case BuildCheck.Requirement:
                        label = name + "\n" + UiFormat.Purpose(data) + "\n" + Loc.Format("ui.camp.reason_requires",
                            Loc.Get(check.MissingRequirement.building.nameKey), check.MissingRequirement.level);
                        break;
                    default:
                        // Строители заняты — цена всё равно видна, кнопка неактивна (причина — в тексте выше)
                        label = Loc.Format("ui.camp.build_option", name, UiFormat.Cost(first.cost, session),
                            UiFormat.Time(camp.BuildSeconds(first)), UiFormat.Purpose(data));
                        break;
                }

                BuildingData captured = data;
                SetButton(index++, label, check.Ok && shownNear, () => camp.TryBuild(lot, captured), "build:" + data.id);
                GuideMark.On((RectTransform)buttons[index - 1].button.transform, data, OptionMarkCorner, label: buttons[index - 1].label);
            }
            return AddTraps(lot, index);
        }

        /// <summary>С места у ограды — к забору: он весь прокачивается и чинится в своём окне.</summary>
        private int AddFence(BuildingLot lot, int index)
        {
            if (lot.Size == LotSize.Perimeter && camp.FenceLot != null)
            {
                string label = Loc.Format("ui.fence.open", camp.FenceLevel, FencePercent());
                SetButton(index++, camp.FenceDamageFraction > 0f ? UiFormat.Warning(label) : label, true, () => camp.Select(camp.FenceLot), "fence");
            }
            return index;
        }

        private int FencePercent() => Mathf.FloorToInt((1f - camp.FenceDamageFraction) * 100f);

        /// <summary>Ловушки за забором: по кнопке на вид (одна на место, сгорает за ночь).</summary>
        private int AddTraps(BuildingLot lot, int index)
        {
            if (!camp.CanHaveTrap(lot) || camp.TrapOf(lot) != null || lot.IsConstructing)
            {
                return index;
            }
            foreach (TrapData trap in camp.Traps)
            {
                RepairCheck check = camp.CanPlaceTrap(lot, trap);
                TrapData captured = trap;
                SetButton(index++, Loc.Format("ui.trap.place", Loc.Get(trap.nameKey), trap.power, UiFormat.Cost(trap.cost, session)),
                    check == RepairCheck.Ok, () => camp.TryPlaceTrap(lot, captured), "trap:" + trap.id);
            }
            return index;
        }

        // ---------- Постройка: уровень, стройка, улучшение ----------

        private int FillBuiltLot(BuildingLot lot)
        {
            BuildingBranch branch = lot.Building.GetBranch(lot.Branch);
            SetText(titleText, branch != null
                ? Loc.Format("ui.camp.title_branch", Loc.Get(lot.Building.nameKey), Loc.Get(branch.nameKey))
                : Loc.Get(lot.Building.nameKey));
            int index = 0;
            ProductionInfo production = camp.GetProduction(lot);
            BuildingLevel current = camp.LevelOf(lot);
            // Развилка (турель 2 → 3): следующий уровень — на выбор, по ветке
            bool fork = lot.Building.BranchesAfter(lot.Level);
            BuildingLevel next = fork ? null : lot.Building.GetLevel(lot.Level + 1, lot.Branch);

            // Текст: уровень или стройка, эффекты, что даст следующий уровень
            builder.Clear();
            builder.Append(UiFormat.Purpose(lot.Building, branch)).Append('\n');
            if (lot.IsConstructing)
            {
                builder.Append(ConstructionText(lot));
                builder.Append('\n').Append(Loc.Format("ui.camp.builders", camp.ActiveConstructions, camp.BuildSlots));
            }
            else
            {
                builder.Append(Loc.Format("ui.camp.lot_built", lot.Level,
                    branch != null ? lot.Building.MaxLevelOn(lot.Branch) : lot.Building.MaxLevel,
                    Loc.Get(UiFormat.LotNameKey(lot.Size))));
            }
            AppendEffects(current, production, false);
            AppendDefense(lot);
            bool healing = camp.HealsHero(lot) && session != null && session.IsHeroWounded;
            if (healing)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Format("ui.wound.infirmary", Mathf.FloorToInt(session.HeroHealth),
                    Mathf.RoundToInt(session.HeroMaxHealth), UiFormat.Duration(camp.HeroRecoverySeconds))));
            }
            // Что даст следующий уровень / ветка — внутри кнопок улучшения (экономим место)
            if (fork && !lot.IsConstructing)
            {
                builder.Append('\n').Append(Loc.Format("ui.camp.branch_choice", lot.Level + 1));
            }
            IReadOnlyList<CraftRecipe> recipes = camp.RecipesOf(lot);
            CraftInfo craft = camp.GetCraft(lot);
            if (craft.Active)
            {
                string item = UiFormat.CraftName(craft.Recipe);
                builder.Append('\n').Append(craft.Ready
                    ? Loc.Format("ui.camp.craft_ready", item, craft.Count)
                    : Loc.Format("ui.camp.craft_in_progress", item, craft.Count, UiFormat.Time(craft.RemainingSeconds),
                        Mathf.FloorToInt(craft.Progress * 100f)));
            }
            // Работники: сколько мест, кто работает, насколько быстрее
            int workplaces = camp.WorkplacesOf(lot);
            List<SurvivorState> workers = workplaces > 0 ? camp.WorkersOf(lot) : null;
            if (workplaces > 0)
            {
                SurvivorStat stat = camp.WorkStatOf(lot);
                // Никого нет — главное сказать, что постройка работает и так
                builder.Append('\n').Append(workers.Count == 0
                    ? Loc.Format("ui.camp.workers_none", workplaces)
                    : Loc.Format("ui.camp.workers", workers.Count, workplaces,
                        string.Join(", ", workers.ConvertAll(w => w.DisplayName)), Mathf.RoundToInt(camp.WorkBonus(lot) * 100f)));
                if (workers.Count > 0 && stat != SurvivorStat.None)
                {
                    builder.Append(' ').Append(Loc.Format("ui.camp.workers_stat", Loc.Get(UiFormat.StatKey(stat))));
                }
            }
            // Радиовышка: сколько деталей стоит и у какого босса следующая
            List<(ItemData part, LocationData from)> radio = camp.IsRadioTower(lot)
                ? camp.RadioPartsInOrder()
                : new List<(ItemData part, LocationData from)>();
            bool canInstall = false;
            if (radio.Count > 0 && session != null)
            {
                int installed = radio.FindAll(p => session.IsRadioPartInstalled(p.part)).Count;
                builder.Append('\n').Append(Loc.Format("ui.radio.status", installed, radio.Count));
                int nextIndex = radio.FindIndex(p => !session.IsRadioPartInstalled(p.part));
                if (nextIndex >= 0)
                {
                    builder.Append('\n').Append(Loc.Format("ui.radio.next", Loc.Get(radio[nextIndex].part.nameKey),
                        Loc.Get(radio[nextIndex].from.nameKey)));
                }
                else
                {
                    builder.Append('\n').Append(Loc.Get("ui.radio.all_installed"));
                }
                canInstall = radio.Exists(p => !session.IsRadioPartInstalled(p.part) && session.CountForCamp(p.part) > 0);
            }
            if (BroadcastShown)
            {
                AppendBroadcast();
            }
            if ((next != null || fork) && !lot.IsConstructing && camp.BuildersBusy)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Format("ui.camp.builders_busy", camp.ActiveConstructions,
                    camp.BuildSlots)));
            }
            bool hasAction = production.Active || ((next != null || fork) && !lot.IsConstructing) ||
                             (camp.IsStorage(lot) && session != null && session.LootTotal > 0) ||
                             recipes.Count > 0 || canInstall || camp.IsRange(lot) || healing ||
                             (camp.CanHaveTrap(lot) && camp.TrapOf(lot) == null);
            if (hasAction && !shownNear)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Get("ui.camp.come_closer")));
            }
            SetText(detailsText, builder.ToString());

            // Штаб: управляющий, старые союзники, аванпосты — смотреть и посылать людей можно издалека
            if (!lot.IsEmpty && lot.Level > 0 && lot.Building.id == CampController.HqId)
            {
                SetButton(index++, Loc.Get("ui.hq.open"), true, () => HqWindow.Show(), "hq");
            }
            // Кнопки. Радиовышка: «Установить» для каждой детали, что есть на складе или в рюкзаке
            foreach ((ItemData part, LocationData _) in radio)
            {
                if (session.IsRadioPartInstalled(part) || session.CountForCamp(part) <= 0)
                {
                    continue;
                }
                ItemData captured = part;
                SetButton(index++, Loc.Format("ui.radio.install", Loc.Get(part.nameKey)),
                    shownNear, () => camp.TryInstallRadioPart(lot, captured));
            }

            // Лазарет: первым делом — вылечить Вилли
            if (healing)
            {
                SetButton(index++, Loc.Format("ui.wound.heal", UiFormat.Cost(current.heroHealCost, session)),
                    camp.CanHealHero(lot) == HealCheck.Ok, () => camp.TryHealHero(lot), "heal");
            }

            // Склад: сначала «Сложить добычу»
            if (camp.IsStorage(lot) && session != null && session.LootTotal > 0)
            {
                bool full = !session.CanUnloadLoot;
                string label = full
                    ? UiFormat.NoPlace(session.FullForLoot()) + "\n" + Loc.Get("ui.stash.upgrade")
                    : Loc.Format("ui.camp.unload", session.LootTotal);
                SetButton(index++, label, !full && shownNear, () => camp.Unload(lot), "unload");
            }
            if (camp.IsStorage(lot))
            {
                if (backpackWindow == null)
                {
                    backpackWindow = FindAnyObjectByType<BackpackWindow>();
                }
                SetButton(index++, Loc.Get("ui.camp.open_pack"), backpackWindow != null, () => backpackWindow.Open());
            }

            if (production.Active)
            {
                bool stashFull = session != null && session.FreeFor(production.Item) <= 0;
                string label = stashFull
                    ? UiFormat.FullText(production.Item)
                    : Loc.Format("ui.camp.collect", production.Stored, Loc.Get(production.Item.nameKey));
                SetButton(index++, label, production.Stored > 0 && !stashFull && shownNear, () => camp.Collect(lot), "collect");
            }

            if (lot.IsConstructing)
            {
                // Отмена: всё, что заплатили, — обратно на склад
                SetButton(index++, Loc.Format("ui.camp.cancel_build", UiFormat.Cost(camp.CancelRefund(lot), null)),
                    shownNear || CampController.IsYardLot(lot), () => camp.TryCancelConstruction(lot), "cancel");
                if (Debug.isDebugBuild)
                {
                    SetButton(index++, Loc.Get("ui.camp.debug_finish"), true, () => camp.DebugFinishNow(lot));
                }
            }
            else if (fork)
            {
                // Развилка: по кнопке на ветку
                foreach (BuildingBranch option in lot.Building.branches)
                {
                    BuildingLevel first = option.levels.Count > 0 ? option.levels[0] : null;
                    if (first == null)
                    {
                        continue;
                    }
                    BuildCheckResult check = camp.CanUpgrade(lot, option.id);
                    string label = Loc.Format("ui.camp.upgrade_branch_with", lot.Level + 1, Loc.Get(option.nameKey),
                        BranchStats(first), BranchUpkeep(first), UiFormat.Cost(first.cost, session),
                        UiFormat.Time(camp.BuildSeconds(first)));
                    string id = option.id;
                    SetButton(index++, label, check.Ok && shownNear, () => camp.TryUpgrade(lot, id), "branch:" + id);
                }
            }
            else if (next == null)
            {
                SetButton(index++, Loc.Get("ui.camp.max_level"), false, null);
                // На ветке: переоборудовать в другую (цена и время её уровня)
                if (branch != null)
                {
                    foreach (BuildingBranch option in lot.Building.branches)
                    {
                        if (option.id == lot.Branch || option.levels.Count == 0)
                        {
                            continue;
                        }
                        BuildingLevel first = option.levels[0];
                        string label = Loc.Format("ui.camp.refit_with", Loc.Get(option.nameKey), BranchStats(first),
                            UiFormat.Cost(first.cost, session), UiFormat.Time(camp.BuildSeconds(first)));
                        string id = option.id;
                        SetButton(index++, label, camp.CanRefit(lot, id).Ok && shownNear, () => camp.TryRefit(lot, id), "refit:" + id);
                    }
                }
            }
            else
            {
                BuildCheckResult check = camp.CanUpgrade(lot);
                string gain = NextLevelGain(next, lot.Building.id == CampController.HouseId
                    && camp.YardLimitAt(lot.Level + 1) > camp.YardLimitAt(lot.Level) ? camp.YardLimitAt(lot.Level + 1) : 0);
                string label = string.IsNullOrEmpty(gain)
                    ? Loc.Format("ui.camp.upgrade", lot.Level + 1, UiFormat.Cost(next.cost, session),
                        UiFormat.Time(camp.BuildSeconds(next)))
                    : Loc.Format("ui.camp.upgrade_with", lot.Level + 1, gain, UiFormat.Cost(next.cost, session),
                        UiFormat.Time(camp.BuildSeconds(next)));
                if (check.Code == BuildCheck.Requirement && check.MissingRequirement?.building != null)
                {
                    // Улучшение закрыто уровнем Дома: «Ур. 4 — нужно: Дом ур. 3»
                    label = Loc.Format("ui.camp.upgrade_locked", lot.Level + 1, Loc.Format("ui.camp.reason_requires",
                        Loc.Get(check.MissingRequirement.building.nameKey), check.MissingRequirement.level));
                }
                SetButton(index++, label, check.Ok && shownNear, () => camp.TryUpgrade(lot), "upgrade");
            }

            if (production.Active && Debug.isDebugBuild)
            {
                SetButton(index++, Loc.Get("ui.camp.debug_skip_hour"), true, () => camp.DebugSkipProduction(lot, 1f));
            }

            // Крафт: «Забрать» (готово) / «Доделать» (отладка), потом все рецепты
            if (craft.Ready)
            {
                bool full = session != null && !camp.HasRoomForCraft(craft);
                string label = full
                    ? UiFormat.FullText(craft.Recipe.output)
                    : UiFormat.CraftCollect(craft);
                SetButton(index++, label, !full && shownNear, () => camp.CollectCraft(lot), "craft_collect");
            }
            else if (craft.Active && Debug.isDebugBuild)
            {
                SetButton(index++, Loc.Get("ui.camp.debug_finish_craft"), true, () => camp.DebugFinishCraft(lot));
            }
            // Рецепты — в отдельном окне с разделами (смотреть можно издалека, делать — подойдя)
            if (recipes.Count > 0 && craftWindow != null)
            {
                SetButton(index++, Loc.Get(recipes[0].category == CraftCategory.Medicine
                    ? "ui.camp.craft_open_medicine" : "ui.camp.craft_open"), true, () => craftWindow.Open(lot), "craft");
            }
            // Оборона: починка (подойдя), отладочное «Повредить»
            if (camp.HasDurability(lot) || CampController.IsFence(lot))
            {
                RepairCheck repair = camp.CanRepair(lot);
                if (repair != RepairCheck.NotDamaged)
                {
                    SetButton(index++, Loc.Format("ui.defense.repair", UiFormat.Cost(camp.RepairCost(lot), session)),
                        repair == RepairCheck.Ok, () => camp.TryRepair(lot), "repair");
                }
                if (CampController.IsFence(lot))
                {
                    index = AddMines(index);
                }
                if (Debug.isDebugBuild && !camp.IsBroken(lot))
                {
                    SetButton(index++, Loc.Get("ui.defense.debug_damage"), true, () => camp.DebugDamage(lot));
                }
                NightAttackController attacks = camp.GetComponent<NightAttackController>();
                if (Debug.isDebugBuild && attacks != null)
                {
                    SetButton(index++, Loc.Get("ui.attack.debug_now"), true, () => attacks.DebugAttackNow());
                    SetButton(index++, Loc.Get("ui.attack.debug_battle"), !attacks.IsBattle, () => attacks.DebugBattleNow());
                }
            }
            index = AddTraps(lot, index);
            index = AddFence(lot, index);
            // Тир: тренировать (охрана — первой), до трёх кнопок
            if (camp.IsRange(lot) && !lot.IsConstructing)
            {
                List<SurvivorState> trainees = camp.TrainCandidates(lot);
                if (trainees.Count == 0)
                {
                    SetButton(index++, Loc.Get("ui.range.nobody"), false, null);
                }
                for (int i = 0; i < trainees.Count && i < 3; i++)
                {
                    SurvivorState survivor = trainees[i];
                    TrainCheck check = camp.CanTrain(lot, survivor);
                    string label = check == TrainCheck.Cooldown
                        ? Loc.Format("ui.range.cooldown", survivor.DisplayName, survivor.aim,
                            UiFormat.Time(camp.TrainCooldownSeconds(lot, survivor)))
                        : check == TrainCheck.Busy
                            ? Loc.Format("ui.range.busy", survivor.DisplayName, survivor.aim)
                            : Loc.Format("ui.range.train", survivor.DisplayName, survivor.aim, survivor.aim + 1,
                                UiFormat.Cost(camp.LevelOf(lot).trainCost, session));
                    SetButton(index++, label, check == TrainCheck.Ok, () => camp.TryTrain(lot, survivor), "train");
                }
            }
            // Жильё: зайти внутрь (герой у постройки) — там отдыхают выжившие
            if (livingRooms != null && !lot.IsEmpty && lot.Level > 0 && lot.Building.category == BuildingCategory.Living)
            {
                SetButton(index++, Loc.Get("ui.room.enter"), livingRooms.CanEnter(lot), () => livingRooms.Enter(lot), "enter");
            }
            // Интерьер (Дом): схема с мебелью — смотреть можно издалека, расставлять — подойдя
            if (interiorWindow != null && camp.HasInterior(lot))
            {
                SetButton(index++, Loc.Get("ui.interior.open"), true, () => interiorWindow.Open(lot), "furniture");
            }
            // Эфир (события вышки, 8.3) — окно открывается издалека
            if (BroadcastShown && radioEventWindow != null && radioEvents != null)
            {
                SetButton(index++, Loc.Get(radioEvents.IsOffered ? "ui.radio_event.open_signal" : "ui.radio_event.open"),
                    true, radioEventWindow.Open, "radio_events");
            }
            // Вещание включается издалека
            if (BroadcastShown)
            {
                if (this.radio.IsOn)
                {
                    SetButton(index++, Loc.Get("ui.broadcast.turn_off"), true, () => this.radio.TurnOff());
                }
                else
                {
                    SurvivorSettings settings = camp.SurvivorSettings;
                    string label = !this.radio.HasFuelForBroadcast
                        ? Loc.Get("ui.broadcast.no_fuel")
                        : Loc.Format("ui.broadcast.turn_on", BroadcastCost(settings), settings.broadcastIntervalHours.ToString("0.#"));
                    SetButton(index++, label, this.radio.CanTurnOn, () => this.radio.TurnOn(), "broadcast_on");
                }
                if (Debug.isDebugBuild)
                {
                    SetButton(index++, Loc.Get("ui.broadcast.debug_signal"), true, () => this.radio.DebugSignalNow());
                }
            }
            // Работники назначаются издалека; кого поставить или снять, выбирает игрок
            if (workplaces > 0)
            {
                List<SurvivorState> people = session.Camp.survivors;
                string addLabel = people.Count == 0
                    ? Loc.Get("ui.camp.worker_none")
                    : workers.Count >= workplaces
                        ? Loc.Get("ui.camp.worker_change")
                        : Loc.Format("ui.camp.worker_add", people.FindAll(s => s != null && s.IsFree).Count);
                SetButton(index++, addLabel, people.Count > 0, () => Picker.OpenWork(lot), "assign");
                if (workers.Count > 0)
                {
                    SetButton(index++, Loc.Get("ui.camp.worker_remove"), true, () =>
                    {
                        if (workers.Count == 1)
                        {
                            camp.ClearJob(workers[0]);
                        }
                        else
                        {
                            Picker.OpenWork(lot);
                        }
                    });
                }
            }
            // Переставить: бесплатно, на свободное место или местами с другой постройкой. Мешает что-то — причина на кнопке
            MoveCheck move = camp.CanMove(lot);
            if (move != MoveCheck.Fixed)
            {
                string reason = MoveReasonKey(move);
                SetButton(index++, Loc.Get("ui.move.button") + (reason != null ? "\n" + Loc.Get(reason) : string.Empty),
                    move == MoveCheck.Ok, () =>
                    {
                        if (!camp.BeginMove(lot))
                        {
                            Refresh(); // начался бой, пока окно было открыто
                        }
                    }, "move");
            }
            return index;
        }

        private static string MoveReasonKey(MoveCheck check)
        {
            switch (check)
            {
                case MoveCheck.Constructing: return "ui.move.reason_building";
                case MoveCheck.Crafting: return "ui.move.reason_crafting";
                case MoveCheck.Battle: return "ui.move.reason_battle";
                case MoveCheck.NoPlace: return "ui.move.reason_no_place";
                case MoveCheck.TooFar: return "ui.move.reason_far";
                default: return null;
            }
        }

        private void AppendBroadcast()
        {
            if (radioEvents != null && radioEvents.IsOffered)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Format("ui.radio_event.panel_signal",
                    radioEvents.Title(radioEvents.Current))));
            }
            int chance = Mathf.RoundToInt(radio.ArrivalChance * 100f);
            if (radio.IsOn)
            {
                float fuelHours = radio.FuelHours;
                builder.Append('\n').Append(Loc.Format("ui.broadcast.on", UiFormat.Time(radio.SecondsToSignal), chance));
                if (fuelHours >= 0f)
                {
                    string fuel = Loc.Format("ui.broadcast.fuel_left", Mathf.FloorToInt(fuelHours + radio.SecondsToSignal / 3600f));
                    builder.Append(' ').Append(fuelHours < camp.SurvivorSettings.broadcastIntervalHours ? UiFormat.Warning(fuel) : fuel);
                }
            }
            else
            {
                builder.Append('\n').Append(Loc.Format("ui.broadcast.off", chance));
            }
            // Риск радио (6.4): эфир слышат и зомби — видно, пока вещание идёт или уже накопило силу орде
            NightAttackController attacks = camp.GetComponent<NightAttackController>();
            if (attacks != null && attacks.MaxRadioBonusPercent > 0 && (radio.IsOn || attacks.RadioBonusFraction > 0f))
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Format("ui.broadcast.horde_risk",
                    Mathf.RoundToInt(attacks.RadioBonusFraction * 100f), attacks.MaxRadioBonusPercent)));
            }
            else if (attacks != null && attacks.MaxRadioBonusPercent > 0)
            {
                // До включения: цена эфира видна заранее (плейтест 18.12 — орда выросла «без предупреждения»)
                builder.Append('\n').Append(Loc.Format("ui.broadcast.horde_risk_off", attacks.MaxRadioBonusPercent));
            }
            if (radio.Visitors.Count > 0)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Format("ui.broadcast.visitors", radio.Visitors.Count)));
            }
        }

        private string BroadcastCost(SurvivorSettings settings)
        {
            if (settings == null || settings.fuel == null || settings.fuelPerBroadcast <= 0)
            {
                return Loc.Get("ui.broadcast.free");
            }
            return settings.fuelPerBroadcast + " " + Loc.Get(settings.fuel.nameKey);
        }

        /// <summary>Забор: сколько держит секция, весь ли цел и есть ли дыры.</summary>
        private void AppendFence()
        {
            builder.Append('\n').Append(Loc.Format("ui.fence.section", Mathf.CeilToInt(camp.FenceHealth), camp.FenceSections.Count));
            int broken = camp.BrokenSections;
            string state = broken > 0 ? Loc.Format("ui.fence.holes", broken)
                : camp.FenceDamageFraction > 0f ? Loc.Format("ui.fence.damaged", FencePercent()) : Loc.Get("ui.fence.whole");
            builder.Append('\n').Append(camp.FenceDamageFraction > 0f ? UiFormat.Warning(state) : state);
        }

        /// <summary>Оборона: прочность (разрушена — предупреждение), огонь турели и патроны на нападение.</summary>
        private void AppendDefense(BuildingLot lot)
        {
            if (CampController.IsFence(lot))
            {
                AppendFence();
                return;
            }
            if (!camp.HasDurability(lot))
            {
                return;
            }
            float max = camp.MaxDurability(lot);
            string line = Loc.Format("ui.defense.durability", Mathf.CeilToInt(camp.Durability(lot)), Mathf.CeilToInt(max));
            builder.Append('\n').Append(camp.IsBroken(lot)
                ? UiFormat.Warning(line + " — " + Loc.Get("ui.defense.broken"))
                : camp.DamageFraction(lot) > 0f ? UiFormat.Warning(line) : line);
            BuildingLevel level = camp.LevelOf(lot);
            bool sameLine = true; // огонь — в той же строке, что прочность
            if (level != null && level.defensePower > 0)
            {
                string fire = level.ammoItem != null && level.ammoPerAttack > 0
                    ? Loc.Format("ui.defense.fire_ammo", level.defensePower, level.ammoPerAttack, Loc.Get(level.ammoItem.nameKey))
                    : Loc.Format("ui.defense.fire", level.defensePower);
                if (level.RaidFirePower != level.defensePower)
                {
                    fire += " · " + Loc.Format("ui.defense.fire_raid", level.RaidFirePower);
                }
                builder.Append(sameLine ? " · " : "\n")
                    .Append(camp.FirePower(lot) > 0 ? fire : UiFormat.Warning(fire + " — " + Loc.Get(level.ammoItem != null ? "ui.defense.silent" : "ui.defense.silent_broken")));
            }
            TrapData trap = camp.TrapOf(lot);
            if (trap != null)
            {
                builder.Append('\n').Append(Loc.Format("ui.trap.placed", Loc.Get(trap.nameKey), trap.power));
            }
            builder.Append('\n').Append(Loc.Format("ui.defense.total", camp.NightFirePower, camp.FenceLevel));
            int traps = camp.TrapsPower;
            if (traps > 0)
            {
                builder.Append(' ').Append(Loc.Format("ui.trap.total", traps));
            }
        }

        private static string BoxesText(int food, int water, int ammo) =>
            Loc.Format("ui.camp.effect_boxes", food, water, ammo);

        /// <summary>Строки эффектов уровня: вместимость склада, производство. nextLevel — «Ур. N+1: ...».</summary>
        private void AppendEffects(BuildingLevel level, ProductionInfo production, bool nextLevel)
        {
            if (level == null)
            {
                return;
            }
            string prefix = nextLevel ? Loc.Get("ui.camp.next_level") + " " : string.Empty;
            if (level.storageCapacity > 0)
            {
                builder.Append('\n').Append(prefix)
                    .Append(Loc.Format("ui.camp.effect_storage", level.storageCapacity));
            }
            if (level.foodCapacity > 0 || level.waterCapacity > 0 || level.ammoCapacity > 0)
            {
                builder.Append('\n').Append(prefix).Append(BoxesText(level.foodCapacity, level.waterCapacity, level.ammoCapacity));
            }
            if (level.trainMaxAim > 0)
            {
                builder.Append('\n').Append(prefix).Append(TrainText(level));
            }
            if (level.tripSpeedBonus > 0f || level.tripLootBonus > 0f)
            {
                builder.Append('\n').Append(prefix).Append(TruckText(level));
            }
            if (level.injuryTimeFactor > 0f && !nextLevel)
            {
                builder.Append('\n').Append(Loc.Format("ui.camp.effect_injury", (1f / level.injuryTimeFactor).ToString("0.#")));
            }
            if (level.healsHero && !nextLevel)
            {
                builder.Append(", ").Append(Loc.Format("ui.wound.effect", UiFormat.Cost(level.heroHealCost, null)));
            }
            string outpost = OutpostText(level);
            if (!string.IsNullOrEmpty(outpost))
            {
                builder.Append('\n').Append(prefix).Append(outpost);
            }
            if (nextLevel && level.defenseHealth > 0f)
            {
                builder.Append('\n').Append(prefix).Append(level.defensePower > 0
                    ? Loc.Format("ui.defense.effect_fire", Mathf.CeilToInt(level.defenseHealth), level.defensePower)
                    : Loc.Format("ui.defense.effect", Mathf.CeilToInt(level.defenseHealth)));
            }
            if (level.producedItem != null && level.producedPerHour > 0f)
            {
                // Текущий уровень — с работниками (production.PerHour), следующий — базовая скорость
                float perHour = !nextLevel && production.Active ? production.PerHour : level.producedPerHour;
                builder.Append('\n').Append(prefix).Append(Loc.Format("ui.camp.effect_production",
                    Loc.Get(level.producedItem.nameKey), perHour.ToString("0.#"),
                    level.productionCapacity));
                if (!nextLevel && production.Active)
                {
                    builder.Append(' ').Append(Loc.Format("ui.camp.stored", production.Stored, production.Capacity));
                    // Сезон: «Зима: не растёт» / «Осень: ×1.5»
                    if (dayCycle == null)
                    {
                        dayCycle = FindAnyObjectByType<DayCycle>();
                    }
                    if (!Mathf.Approximately(production.SeasonFactor, 1f) && dayCycle != null && dayCycle.CurrentSeasonData != null)
                    {
                        string season = Loc.Get(dayCycle.CurrentSeasonData.nameKey);
                        string line = production.SeasonFactor <= 0f
                            ? Loc.Format("ui.season.no_growth", season)
                            : Loc.Format("ui.season.production", season, production.SeasonFactor.ToString("0.##"));
                        builder.Append('\n').Append(production.SeasonFactor < 1f ? UiFormat.Warning(line) : line);
                    }
                }
            }
        }

        /// <summary>Застава: прожектор и обзор вышки, минное поле, торговый пост.</summary>
        private static string OutpostText(BuildingLevel level)
        {
            var parts = new List<string>();
            if (level.guardFireBonus > 0f)
            {
                parts.Add(Loc.Format("ui.outpost.guard_fire", Mathf.RoundToInt(level.guardFireBonus * 100f)));
            }
            if (level.warnBonusHours > 0f)
            {
                parts.Add(Loc.Format("ui.outpost.warn", Mathf.RoundToInt(level.warnBonusHours)));
            }
            if (level.hordeReduction > 0)
            {
                parts.Add(Loc.Format("ui.outpost.mines", level.hordeReduction, UiFormat.Cost(level.upkeepPerAttack, null)));
            }
            if (level.traderIntervalFactor > 0f && level.traderIntervalFactor < 1f)
            {
                parts.Add(Loc.Format("ui.outpost.trader_often", Mathf.RoundToInt((1f / level.traderIntervalFactor - 1f) * 100f)));
            }
            if (level.traderExtraBarters > 0)
            {
                parts.Add(Loc.Format("ui.outpost.trader_barters", level.traderExtraBarters));
            }
            if (level.outpostSlots > 0)
            {
                parts.Add(Loc.Format("ui.outpost.slots", level.outpostSlots));
            }
            if (level.outpostThreatCap > 0)
            {
                parts.Add(Loc.Format("ui.outpost.threat_cap", level.outpostThreatCap));
            }
            return string.Join(", ", parts);
        }

        private static string TrainText(BuildingLevel level) =>
            Loc.Format("ui.range.effect", level.trainMaxAim, UiFormat.Cost(level.trainCost, null),
                Mathf.RoundToInt(level.trainCooldownHours));

        /// <summary>Что даёт грузовик: «вылазки на грузовике: быстрее на 25%, добычи +50%, ранений −50%, 2 топлива за поездку».</summary>
        private static string TruckText(BuildingLevel level) =>
            Loc.Format("ui.truck.effect", TruckGain(level), level.tripFuel);

        private static string TruckGain(BuildingLevel level)
        {
            var parts = new List<string>();
            if (level.tripSpeedBonus > 0f)
            {
                parts.Add(Loc.Format("ui.truck.faster", Mathf.RoundToInt(level.tripSpeedBonus * 100f)));
            }
            if (level.tripLootBonus > 0f)
            {
                parts.Add(Loc.Format("ui.truck.loot", Mathf.RoundToInt(level.tripLootBonus * 100f)));
            }
            if (level.tripInjuryReduction > 0f)
            {
                parts.Add(Loc.Format("ui.truck.effect_injury", Mathf.RoundToInt(level.tripInjuryReduction * 100f)));
            }
            return string.Join(", ", parts);
        }

        private string ConstructionText(BuildingLot lot)
        {
            int target = lot.Level + 1;
            string text = Loc.Format("ui.camp.constructing", target, UiFormat.Time(camp.RemainingSeconds(lot)),
                Mathf.FloorToInt(camp.Progress(lot) * 100f));
            BuildingBranch targetBranch = lot.Building.GetBranch(camp.GetState(lot)?.targetBranch);
            return targetBranch != null ? text + " · " + Loc.Get(targetBranch.nameKey) : text;
        }

        /// <summary>Вариант на развилке: название, что даёт (огонь ночью и днём, патроны), короткое описание.</summary>
        private static string BranchStats(BuildingLevel level) =>
            Loc.Format("ui.camp.branch_stats", level.defensePower, level.RaidFirePower);

        private static string BranchUpkeep(BuildingLevel level) =>
            level.ammoItem != null && level.ammoPerAttack > 0
                ? Loc.Format("ui.camp.branch_upkeep", level.ammoPerAttack, Loc.Get(level.ammoItem.nameKey))
                : Loc.Format("ui.defense.effect", Mathf.CeilToInt(level.defenseHealth));

        /// <summary>Что даст следующий уровень — коротко, для кнопки «Улучшить» (прочность и огонь, склад, производство).</summary>
        private static string NextLevelGain(BuildingLevel level, int yardLimit = 0)
        {
            var parts = new List<string>();
            if (yardLimit > 0)
            {
                parts.Add(yardLimit == int.MaxValue ? Loc.Get("ui.camp.gain_yard_any") : Loc.Format("ui.camp.gain_yard", yardLimit)); // Дом
            }
            if (level.buildSlots > 0)
            {
                parts.Add(Loc.Format("ui.camp.gain_builders", level.buildSlots));
            }
            if (level.defenseHealth > 0f)
            {
                parts.Add(level.defensePower > 0
                    ? Loc.Format("ui.defense.effect_fire", Mathf.CeilToInt(level.defenseHealth), level.defensePower)
                    : Loc.Format("ui.defense.effect", Mathf.CeilToInt(level.defenseHealth)));
            }
            if (level.fenceHealth > 0f)
            {
                parts.Add(Loc.Format("ui.fence.gain", Mathf.CeilToInt(level.fenceHealth)));
            }
            if (level.storageCapacity > 0)
            {
                parts.Add(Loc.Format("ui.camp.effect_storage", level.storageCapacity));
            }
            if (level.foodCapacity > 0 || level.waterCapacity > 0 || level.ammoCapacity > 0)
            {
                parts.Add(BoxesText(level.foodCapacity, level.waterCapacity, level.ammoCapacity));
            }
            if (level.trainMaxAim > 0)
            {
                parts.Add(Loc.Format("ui.range.gain", level.trainMaxAim));
            }
            if (level.tripSpeedBonus > 0f || level.tripLootBonus > 0f)
            {
                parts.Add(TruckGain(level)); // коротко — в кнопке улучшения
            }
            if (level.injuryTimeFactor > 0f)
            {
                parts.Add(Loc.Format("ui.camp.effect_injury", (1f / level.injuryTimeFactor).ToString("0.#")));
            }
            string outpost = OutpostText(level);
            if (!string.IsNullOrEmpty(outpost))
            {
                parts.Add(outpost);
            }
            if (level.producedItem != null && level.producedPerHour > 0f)
            {
                parts.Add(Loc.Format("ui.camp.gain_production", level.producedPerHour.ToString("0.#"),
                    Loc.Get(level.producedItem.nameKey)));
            }
            return string.Join(", ", parts);
        }

        // ---------- Кнопки ----------

        /// <summary>
        /// Кнопка действия на открытой панели по метке (обучение подсвечивает её): build:&lt;id постройки&gt;, unload, heal,
        /// collect, repair, assign, enter, broadcast_on, radio_events. null — панель закрыта или такой кнопки нет.
        /// </summary>
        public RectTransform Option(string tag)
        {
            if (root == null || !root.activeInHierarchy)
            {
                return null;
            }
            for (int i = 0; i < buttons.Count && i < buttonTags.Count; i++)
            {
                if (buttonTags[i] == tag && buttons[i].button.gameObject.activeSelf)
                {
                    return (RectTransform)buttons[i].button.transform;
                }
            }
            return null;
        }

        private void SetButton(int index, string label, bool interactable, UnityEngine.Events.UnityAction onClick,
            string tag = null)
        {
            if (buttonTemplate == null)
            {
                return;
            }
            while (buttons.Count <= index)
            {
                Button created = Instantiate(buttonTemplate, buttonTemplate.transform.parent);
                created.name = "Option_" + buttons.Count;
                buttons.Add((created, created.GetComponentInChildren<Text>(true)));
            }
            while (buttonTags.Count <= index)
            {
                buttonTags.Add(null);
            }
            buttonTags[index] = tag;

            (Button button, Text text) = buttons[index];
            GuideMark.On((RectTransform)button.transform, null, OptionMarkCorner, label: text); // «?» — только у вариантов постройки
            if (text != null && !text.resizeTextForBestFit)
            {
                // Длинная цена (3 ресурса и время) — ужать шрифт, а не обрезать
                text.resizeTextMaxSize = UiText.BaseSize(text);
                text.resizeTextMinSize = Mathf.Min(14, text.resizeTextMaxSize);
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.resizeTextForBestFit = true;
            }
            button.gameObject.SetActive(true);
            button.interactable = interactable;
            button.onClick.RemoveAllListeners();
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }
            SetText(text, label);
        }

        private static void SetText(Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(CampController controller, GameObject panelRoot, Text title, Text details,
            Button template, Button close, GameObject progress, RectTransform fill, CraftWindow craft)
        {
            craftWindow = craft;
            closeButton = close;
            progressRoot = progress;
            progressFill = fill;
            camp = controller;
            root = panelRoot;
            titleText = title;
            detailsText = details;
            buttonTemplate = template;
        }
#endif
    }
}
