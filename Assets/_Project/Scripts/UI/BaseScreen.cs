using System.Collections.Generic;
using System.Text;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Экран базы (прототип): итог рейда (всплывающее окно), окно склада, сборы в рейд, кнопка «В рейд»,
    /// кнопка «Рюкзак» (<see cref="BackpackWindow"/>). «В рейд» открывает экран сборов (<see cref="LoadoutWindow"/>).
    /// Ресурсы сверху — <see cref="ResourceBar"/>, постройки — <see cref="BuildMenu"/> и <see cref="LotInfoPanel"/>.
    /// </summary>
    public class BaseScreen : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private Text titleText;

        [Header("Итог рейда / приветствие")]
        [SerializeField] private GameObject resultRoot;
        [SerializeField] private Text resultText;
        [SerializeField] private Button resultOkButton;
        [SerializeField] private Text resultOkLabel;

        [Header("Окно склада")]
        [SerializeField] private Button stashButton;
        [SerializeField] private Text stashButtonLabel;
        [SerializeField] private GameObject stashRoot;
        [SerializeField] private Text stashText;
        [SerializeField] private Button stashCloseButton;
        [SerializeField] private Text stashCloseLabel;

        [Header("Рейд")]
        [SerializeField] private Text loadoutText;
        [SerializeField] private Button raidButton;
        [SerializeField] private Text raidButtonLabel;
        [Tooltip("Экран сборов. Пусто — «В рейд» запускает рейд сразу")]
        [SerializeField] private LoadoutWindow loadoutWindow;

        [Header("Рюкзак героя")]
        [Tooltip("Кнопка «Рюкзак»: сколько ячеек занято и есть ли добыча для склада")]
        [SerializeField] private GameObject backpackRoot;
        [SerializeField] private Text backpackText;

        [Header("Отладка")]
        [SerializeField] private Button resetButton;
        [SerializeField] private Text resetButtonLabel;
        [Tooltip("Только в отладочных сборках и редакторе")]
        [SerializeField] private Button debugResourcesButton;
        [SerializeField] private Text debugResourcesLabel;
        [SerializeField] private int debugResourcesAmount = 20;

        private readonly StringBuilder builder = new StringBuilder();
        private ItemListView stashList;
        private GameSession session;
        private HeroProgress hero;
        private BackpackWindow backpackWindow;
        private Image backpackImage;

        private void OnEnable()
        {
            session = GameSession.Instance;
            session.StashChanged += Refresh;
            session.CarriedChanged += Refresh;
            session.LocationsChanged += Refresh;
            hero = HeroProgress.Instance;
            hero.Changed += Refresh; // «Грузоподъёмность» меняет число ячеек
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.CarriedChanged -= Refresh;
                session.LocationsChanged -= Refresh;
            }
            if (hero != null)
            {
                hero.Changed -= Refresh;
            }
        }

        private void Start()
        {
            AddListener(raidButton, OnRaidClicked);
            AddListener(resetButton, OnResetClicked);
            AddListener(resultOkButton, () => SetActive(resultRoot, false));
            AddListener(stashButton, () =>
            {
                SetActive(stashRoot, stashRoot != null && !stashRoot.activeSelf);
                if (stashRoot != null && stashRoot.activeSelf && stashText != null)
                {
                    RefreshStash(GameSession.Instance);
                }
            });
            AddListener(stashCloseButton, () => SetActive(stashRoot, false));
            if (debugResourcesButton != null)
            {
                debugResourcesButton.gameObject.SetActive(Debug.isDebugBuild);
                debugResourcesButton.onClick.AddListener(OnDebugResourcesClicked);
            }

            SetText(titleText, Loc.Get("ui.base.title"));
            SetText(raidButtonLabel, Loc.Get("ui.base.to_raid"));
            SetText(resetButtonLabel, Loc.Get("ui.base.reset_save"));
            SetText(debugResourcesLabel, Loc.Format("ui.base.debug_resources", debugResourcesAmount));
            SetText(resultOkLabel, Loc.Get("ui.common.ok"));
            SetText(stashButtonLabel, Loc.Get("ui.base.stash"));
            SetText(stashCloseLabel, Loc.Get("ui.common.close"));

            // Окно и кнопка рюкзака ставятся кодом: сцену базы пересоздавать не нужно
            backpackWindow = gameObject.AddComponent<BackpackWindow>();
            gameObject.AddComponent<HeroWoundPanel>();
            gameObject.AddComponent<WeaponCard>();
            if (backpackRoot != null)
            {
                backpackImage = backpackRoot.GetComponent<Image>();
                backpackImage.raycastTarget = true;
                if (backpackText != null)
                {
                    backpackText.alignment = TextAnchor.MiddleCenter; // теперь это кнопка, как «Герой» над ней
                }
                backpackRoot.AddComponent<Button>().onClick.AddListener(backpackWindow.Open);
                backpackRoot.SetActive(true);
            }

            SetActive(stashRoot, false);
            ShowResult();
            Refresh();
        }

        bool IEscapeWindow.IsOpen => IsActive(resultRoot) || IsActive(stashRoot);

        /// <summary>Esc: итог рейда, под ним — список склада.</summary>
        void IEscapeWindow.Escape() => SetActive(IsActive(resultRoot) ? resultRoot : stashRoot, false);

        private static bool IsActive(GameObject root) => root != null && root.activeSelf;

        private void OnRaidClicked()
        {
            if (loadoutWindow != null)
            {
                loadoutWindow.Open();
            }
            else
            {
                GameSession.Instance.StartRaid();
            }
        }

        private void OnResetClicked()
        {
            GameSession.Instance.ResetSave();
            // Перезагружаем базу, чтобы постройки вернулись к началу игры
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void OnDebugResourcesClicked()
        {
            GameSession.Instance.DebugAddResources(debugResourcesAmount);
        }

        /// <summary>Итог последнего рейда; без рейда и с пустым складом — приветствие. Иначе окно не показываем.</summary>
        private void ShowResult()
        {
            GameSession current = GameSession.Instance;
            RaidResult last = current.LastRaid;
            if (last == null)
            {
                bool firstVisit = current.StashTotal == 0 && current.CarriedTotal == 0;
                SetActive(resultRoot, firstVisit);
                SetText(resultText, Loc.Get("ui.base.first_visit"));
                if (resultText != null)
                {
                    resultText.color = Color.white;
                }
                return;
            }

            if (resultText == null)
            {
                return;
            }
            resultText.text = Loc.Get(last.Survived ? "ui.base.raid_success"
                : last.Items.Count > 0 ? "ui.base.raid_failed" : "ui.base.raid_failed_nothing");
            resultText.color = last.Survived ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.55f, 0.5f);
            var loot = new ItemListView(resultText);
            loot.Begin();
            // Новая локация — первой строкой: добычи бывает больше, чем видно без прокрутки
            AddOpened(loot, current, last.FirstPassed);
            foreach (KeyValuePair<string, int> danger in last.OpenedDanger)
            {
                LocationData place = current.Locations != null ? current.Locations.GetById(danger.Key) : null;
                if (place != null)
                {
                    loot.AddRow("<color=#FF9F45>" + Loc.Format("ui.base.danger_opened", Loc.Get(place.nameKey), RaidDangerText.Number(danger.Value)) + "</color>");
                }
            }
            AddTrophies(loot);
            AddDiary(loot);
            if (!last.Survived)
            {
                loot.AddRow(Loc.Get("ui.base.raid_failed_kept")); // тоже сверху, пока не прокрутил список потерь
            }
            if (current.IsHeroWounded)
            {
                loot.AddRow("<color=#FF9A80>" + Loc.Format("ui.wound.result", Mathf.FloorToInt(current.HeroHealth),
                    Mathf.RoundToInt(current.HeroMaxHealth)) + "</color>");
            }
            // Снаряжение и так остаётся при герое: в итоге — только то, что он принёс нового
            loot.AddItems(last.Survived ? NewLoot(current, last.Items) : last.Items);
            if (last.Survived && current.LootTotal > 0)
            {
                loot.AddRow(Loc.Get("ui.base.raid_unload_hint"));
            }
            builder.Clear();
            if (last.Rescued > 0)
            {
                builder.Append("\n\n<color=#8CD9FF>").Append(Loc.Format("ui.base.raid_rescued",
                    string.Join(", ", last.RescuedNames.ConvertAll(Camp.SurvivorNames.Show)))).Append("</color>");
            }
            AppendHeroXp(last.Survived);
            if (builder.Length > 0)
            {
                loot.AddRow(builder.ToString().TrimStart());
            }
            loot.End();
            SetActive(resultRoot, true);
        }

        /// <summary>В дневнике есть записи, которых ещё не читали.</summary>
        private static void AddDiary(ItemListView loot)
        {
            Quests.DiaryBook book = Quests.DiaryBook.Load();
            List<Quests.DiaryEntry> fresh = book != null ? book.NewOnes : null;
            if (fresh != null && fresh.Count > 0)
            {
                loot.AddRow("<color=#FFC75C>" + Loc.Format("ui.base.diary_new",
                    string.Join(", ", fresh.ConvertAll(e => Loc.Get(e.NameKey)))) + "</color>");
            }
        }

        /// <summary>В доме деда висит трофей, который ещё не рассмотрели.</summary>
        private static void AddTrophies(ItemListView loot)
        {
            Camp.TrophySet set = Camp.TrophySet.Load();
            List<Camp.Trophy> fresh = set != null ? set.NewOnes : null;
            if (fresh != null && fresh.Count > 0)
            {
                loot.AddRow("<color=#FFC75C>" + Loc.Format("ui.base.trophy_new",
                    string.Join(", ", fresh.ConvertAll(t => Loc.Get(t.nameKey)))) + "</color>");
            }
        }

        private static List<ItemStack> NewLoot(GameSession current, List<ItemStack> raidItems)
        {
            var loot = new List<ItemStack>();
            foreach (ItemStack stack in raidItems)
            {
                int count = Mathf.Min(stack.count, current.LootCount(stack.item));
                if (count > 0)
                {
                    loot.Add(new ItemStack(stack.item, count));
                }
            }
            return loot;
        }

        /// <summary>Впервые победил босса (или впервые вернулся с фермы) — какая локация открылась.</summary>
        private static void AddOpened(ItemListView loot, GameSession current, string passedId)
        {
            if (string.IsNullOrEmpty(passedId) || current.Locations == null)
            {
                return;
            }
            foreach (LocationData location in current.Locations.Locations)
            {
                if (location != null && location.requiredLocationId == passedId && current.IsLocationUnlocked(location))
                {
                    loot.AddRow("<color=#FFD54F>" + Loc.Format("ui.base.location_opened", Loc.Get(location.nameKey)) + "</color>");
                    BaseUnlocks.MarkSeen(location);
                }
            }
        }

        public void Refresh()
        {
            GameSession current = GameSession.Instance;

            if (stashText != null && stashRoot != null && stashRoot.activeSelf)
            {
                RefreshStash(current);
            }

            RefreshSummary(current);
        }

        private void RefreshStash(GameSession current)
        {
            stashList ??= new ItemListView(stashText);
            stashList.Begin();
            builder.Clear();
            builder.Append(current.StashCapacity > 0
                ? Loc.Format("ui.base.stash_capacity", current.StashUsed, current.StashCapacity)
                : Loc.Get("ui.base.stash"));
            // Ящики: еда, вода, патроны — свои места, не занимают общий склад
            if (current.BoxCapacity(StashBox.Food) > 0)
            {
                builder.Append('\n').Append(Loc.Format("ui.stash.boxes",
                    BoxFill(current, StashBox.Food), BoxFill(current, StashBox.Water), BoxFill(current, StashBox.Ammo)));
            }
            if (current.Stash.Count == 0)
            {
                builder.Append('\n').Append(Loc.Get("ui.base.stash_empty"));
            }
            else
            {
                stashList.AddItems(current.Stash);
            }
            if (current.CarriedTotal > 0)
            {
                stashList.AddRow(UiFormat.Warning(Loc.Get("ui.base.carried")));
                stashList.AddItems(current.Carried);
            }
            SetText(stashText, builder.ToString());
            stashList.End();
        }

        private void RefreshSummary(GameSession current)
        {
            GameSession.PackUse use = current.GetPackUse();
            int loot = current.LootTotal;
            // Склад или ящик полон — сказать, какой именно и что делать (а не просто «есть добыча»)
            SetText(backpackText, loot <= 0 ? Loc.Format("ui.base.backpack", use.Backpack, current.RaidBackpackCapacity)
                : current.CanUnloadLoot ? Loc.Format("ui.base.backpack_banner", loot)
                : Loc.Format("ui.base.backpack_full", loot, UiFormat.BoxNames(current.FullForLoot())));
            if (backpackImage != null)
            {
                backpackImage.color = loot > 0 ? new Color(0.75f, 0.45f, 0.1f, 0.92f) : new Color(0.30f, 0.33f, 0.31f, 0.95f);
            }

            // Сборы — коротко (подробно — на экране сборов по кнопке «В рейд»)
            LocationData location = current.SelectedLocation;
            string where = location == null ? "—"
                : current.CanStartRaid(location) ? Loc.Get(location.nameKey)
                : UiFormat.Warning(Loc.Format("ui.base.location_closed", Loc.Get(location.nameKey)));
            SetText(loadoutText, Loc.Format("ui.base.loadout_summary", current.CarriedTotal, use.Backpack, current.RaidBackpackCapacity,
                use.Throwables, PocketLimits.Load().ThrowableTotal, where));
        }

        /// <summary>Опыт героя за рейд (прокачка напарника): при выходе — сколько и новые уровни, погиб — сгорел.</summary>
        private void AppendHeroXp(bool survived)
        {
            HeroProgress progress = HeroProgress.Instance;
            if (!survived)
            {
                builder.Append("\n\n").Append(Loc.Get("ui.base.raid_xp_lost"));
            }
            else if (progress.LastRaidXp > 0)
            {
                builder.Append("\n\n").Append(Loc.Format("ui.base.raid_xp", progress.LastRaidXp));
            }
            if (survived && progress.LastRaidXp > 0 && progress.LastRaidLevels > 0)
            {
                int points = progress.LastRaidLevels * (progress.Settings != null ? progress.Settings.pointsPerLevel : 0);
                builder.Append('\n').Append(Loc.Format("ui.base.raid_level_up", progress.Level, points));
            }
            else if (progress.PointsToSpend > 0)
            {
                builder.Append('\n').Append(Loc.Format("ui.base.raid_points", progress.PointsToSpend)); // остались с прошлых раз
            }
        }

        /// <summary>«40/60», полный ящик — красным.</summary>
        private static string BoxFill(GameSession session, StashBox box)
        {
            string text = session.BoxTotal(box) + "/" + session.BoxCapacity(box);
            return session.IsBoxFull(box) ? UiFormat.Warning(text) : text;
        }

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void SetActive(GameObject target, bool value)
        {
            if (target != null)
            {
                target.SetActive(value);
            }
        }

        private static void SetText(Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }
    }
}
