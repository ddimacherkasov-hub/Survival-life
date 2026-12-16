using System.Collections.Generic;
using System.Text;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Экран сборов в рейд: что взять со склада (оружие, патроны, броски, медицина), кнопки −/+,
    /// сколько ячеек рюкзака и подсумка занято. «В РЕЙД» — старт; если рюкзак героя не разгружен —
    /// сначала переспрашивает (неразгруженное уйдёт с героем и пропадёт, если он погибнет).
    /// </summary>
    public class LoadoutWindow : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text slotsText;
        [Tooltip("Неактивный образец строки: дети Name (Text), Minus (Button), Count (Text), Plus (Button)")]
        [SerializeField] private GameObject rowTemplate;
        [SerializeField] private Text emptyText;
        [SerializeField] private Button startButton;
        [SerializeField] private Text startLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Tooltip("Шаг кнопок −/+ для патронов (остальное — по 1)")]
        [SerializeField] private int ammoStep = 10;
        [SerializeField] private float confirmSeconds = 4f;

        private class Row
        {
            public GameObject Root;
            public Text Name;
            public Text Count;
            public Button Minus;
            public Button Plus;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly List<ItemData> shownItems = new List<ItemData>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private ItemDatabase database;
        private InputAction cancelAction;
        private float confirmUntil;
        private int startFontSize;

        public bool IsOpen => root != null && root.activeSelf;

        private void Awake()
        {
            if (rowTemplate != null)
            {
                rowTemplate.SetActive(false);
            }
            cancelAction = new InputAction("CloseLoadout", InputActionType.Button, "<Keyboard>/escape");
            cancelAction.AddBinding("<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            session = GameSession.Instance;
            session.StashChanged += Refresh;
            session.LoadoutChanged += Refresh;
            session.CarriedChanged += Refresh;
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.LoadoutChanged -= Refresh;
                session.CarriedChanged -= Refresh;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            database = session.Items;
            if (startButton != null)
            {
                startButton.onClick.AddListener(OnStartClicked);
            }
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
            if (startLabel != null)
            {
                startFontSize = startLabel.fontSize;
            }
            SetText(titleText, Loc.Get("ui.loadout.title"));
            SetText(closeLabel, Loc.Get("ui.loadout.cancel"));
            SetText(emptyText, Loc.Get("ui.loadout.empty"));
            ResetConfirm();
            Close();
        }

        private void Update()
        {
            if (confirmUntil > 0f && Time.unscaledTime > confirmUntil)
            {
                ResetConfirm();
            }
            if (IsOpen && cancelAction.WasPressedThisFrame())
            {
                Close();
            }
        }

        public void Open()
        {
            if (root != null)
            {
                root.SetActive(true);
            }
            ResetConfirm();
            Refresh();
        }

        public void Close()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        private void OnStartClicked()
        {
            if (session.CarriedTotal > 0 && confirmUntil <= 0f)
            {
                confirmUntil = Time.unscaledTime + confirmSeconds;
                SetText(startLabel, Loc.Get("ui.base.raid_confirm"));
                if (startLabel != null)
                {
                    startLabel.fontSize = Mathf.RoundToInt(startFontSize * 0.6f);
                }
                return;
            }
            session.StartRaid();
        }

        private void ResetConfirm()
        {
            confirmUntil = 0f;
            SetText(startLabel, Loc.Get("ui.base.to_raid"));
            if (startLabel != null && startFontSize > 0)
            {
                startLabel.fontSize = startFontSize;
            }
        }

        // ---------- Список ----------

        private void Refresh()
        {
            if (!IsOpen || session == null)
            {
                return;
            }
            CollectItems();

            for (int i = 0; i < shownItems.Count; i++)
            {
                FillRow(GetRow(i), shownItems[i]);
            }
            for (int i = shownItems.Count; i < rows.Count; i++)
            {
                rows[i].Root.SetActive(false);
            }
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(shownItems.Count == 0);
            }

            session.PlannedSlots(out int backpack, out int pouch);
            builder.Clear();
            builder.Append(Loc.Format("ui.loadout.slots", backpack, GameSession.RaidBackpackSlots,
                pouch, GameSession.RaidPouchSlots));
            if (backpack >= GameSession.RaidBackpackSlots)
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Get("ui.loadout.no_room_for_loot")));
            }
            if (session.PlannedCount(database != null ? database.GetById("ammo_pistol") : null) < 12)
            {
                builder.Append('\n').Append(Loc.Get("ui.loadout.emergency_ammo"));
            }
            SetText(slotsText, builder.ToString());
        }

        /// <summary>Что показываем: всё, что можно взять в рейд и что есть на складе. Оружие → патроны → броски → медицина.</summary>
        private void CollectItems()
        {
            shownItems.Clear();
            if (database == null)
            {
                return;
            }
            var order = new[] { ItemCategory.Weapon, ItemCategory.Ammo, ItemCategory.Throwable, ItemCategory.Medical };
            foreach (ItemCategory category in order)
            {
                foreach (ItemData item in database.Items)
                {
                    if (item != null && item.category == category && GameSession.IsRaidItem(item) &&
                        session.CountInStash(item) > 0)
                    {
                        shownItems.Add(item);
                    }
                }
            }
        }

        private void FillRow(Row row, ItemData item)
        {
            row.Root.SetActive(true);
            int stash = session.CountInStash(item);
            int planned = session.PlannedCount(item);
            SetText(row.Name, Loc.Format("ui.loadout.row", Loc.Get(item.nameKey), stash));
            SetText(row.Count, planned.ToString());

            int step = item.category == ItemCategory.Ammo ? Mathf.Max(1, ammoStep) : 1;
            row.Minus.interactable = planned > 0;
            // «+» выключен, если на складе больше нет или ячейки кончились
            int canHave = planned < stash ? PreviewSet(item, planned + 1) : planned;
            row.Plus.interactable = canHave > planned;

            row.Minus.onClick.RemoveAllListeners();
            row.Plus.onClick.RemoveAllListeners();
            row.Minus.onClick.AddListener(() => session.SetPlanned(item, session.PlannedCount(item) - step));
            row.Plus.onClick.AddListener(() => session.SetPlanned(item, session.PlannedCount(item) + step));
        }

        /// <summary>Сколько получится, если попросить count (без изменения плана).</summary>
        private int PreviewSet(ItemData item, int count)
        {
            session.PlannedSlots(out int backpack, out int pouch);
            int mine = GameSession.SlotsFor(item, session.PlannedCount(item));
            int free = item.category == ItemCategory.Ammo
                ? GameSession.RaidPouchSlots - (pouch - mine)
                : GameSession.RaidBackpackSlots - (backpack - mine);
            return Mathf.Min(count, Mathf.Max(0, free) * Mathf.Max(1, item.maxStack));
        }

        private Row GetRow(int index)
        {
            while (rows.Count <= index)
            {
                GameObject go = Instantiate(rowTemplate, rowTemplate.transform.parent);
                go.name = "Row_" + rows.Count;
                rows.Add(new Row
                {
                    Root = go,
                    Name = go.transform.Find("Name").GetComponent<Text>(),
                    Count = go.transform.Find("Count").GetComponent<Text>(),
                    Minus = go.transform.Find("Minus").GetComponent<Button>(),
                    Plus = go.transform.Find("Plus").GetComponent<Button>(),
                });
            }
            return rows[index];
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
        public void SetupInEditor(GameObject windowRoot, Text title, Text slots, GameObject template, Text empty,
            Button start, Text startText, Button close, Text closeText)
        {
            root = windowRoot;
            titleText = title;
            slotsText = slots;
            rowTemplate = template;
            emptyText = empty;
            startButton = start;
            startLabel = startText;
            closeButton = close;
            closeLabel = closeText;
        }
#endif
    }
}
