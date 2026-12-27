using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно вещей выжившего (кнопка «Вещи» в окне выживших): статы с бонусами, 5 мест (голова, тело, ноги, обувь, оружие) —
    /// «Надеть»/«Сменить» берёт со склада, «Снять» — на склад; «В охрану» / «Снять с охраны».
    /// </summary>
    public class SurvivorGearWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private CampController camp;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text statsText;
        [Tooltip("Неактивный образец строки места: дети Info, ChangeButton, RemoveButton")]
        [SerializeField] private GameObject slotTemplate;
        [SerializeField] private Button guardButton;
        [SerializeField] private Text guardLabel;
        [SerializeField] private Text messageText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;

        private readonly List<(Text info, Button change, Text changeLabel, Button remove)> slots =
            new List<(Text, Button, Text, Button)>();
        private readonly StringBuilder builder = new StringBuilder();
        private SurvivorState survivor;
        private GameSession session;
        private InputAction cancelAction;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();
        public SurvivorState Survivor => survivor;

        /// <summary>«Надеть» у места, для которого на складе что-то есть: сначала оружие (для обучения). null — нечего или окно закрыто.</summary>
        public RectTransform EquipButton
        {
            get
            {
                if (!IsOpen)
                {
                    return null;
                }
                for (int i = slots.Count - 1; i >= 0; i--)
                {
                    if (slots[i].change.interactable && camp.GearIn(survivor, SurvivorGear.Slots[i]) == null)
                    {
                        return (RectTransform)slots[i].change.transform;
                    }
                }
                return null;
            }
        }

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (slotTemplate != null)
            {
                slotTemplate.SetActive(false);
            }
            cancelAction = new InputAction("CloseGear", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            session = GameSession.Instance;
            session.SurvivorsChanged += Refresh;
            session.StashChanged += Refresh;
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (session != null)
            {
                session.SurvivorsChanged -= Refresh;
                session.StashChanged -= Refresh;
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            for (int i = 0; i < SurvivorGear.Slots.Length; i++)
            {
                CreateSlotRow(i);
            }
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
            if (guardButton != null)
            {
                guardButton.onClick.AddListener(ToggleGuard);
            }
            if (closeLabel != null)
            {
                closeLabel.text = Loc.Get("ui.gear.close");
            }
            GuideMark.OnTopic(root, BuildingGuideWindow.PeopleGear, new Vector2(-14f, -12f));
            if (root != null && survivor == null)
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

        public void Open(SurvivorState target)
        {
            survivor = target;
            if (slots.Count == 0)
            {
                for (int i = 0; i < SurvivorGear.Slots.Length; i++)
                {
                    CreateSlotRow(i);
                }
            }
            if (root != null)
            {
                root.SetActive(true);
                root.transform.SetAsLastSibling();
            }
            Message(string.Empty);
            Refresh();
        }

        public void Close()
        {
            survivor = null;
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        private void CreateSlotRow(int index)
        {
            if (slotTemplate == null || slots.Count > index)
            {
                return;
            }
            GameObject go = Instantiate(slotTemplate, slotTemplate.transform.parent);
            go.name = "Slot_" + SurvivorGear.Slots[index];
            go.transform.SetSiblingIndex(slotTemplate.transform.GetSiblingIndex() + 1 + index);
            go.SetActive(true);
            var change = go.transform.Find("ChangeButton").GetComponent<Button>();
            var remove = go.transform.Find("RemoveButton").GetComponent<Button>();
            remove.GetComponentInChildren<Text>().text = Loc.Get("ui.gear.remove");
            GearSlot slot = SurvivorGear.Slots[index];
            change.onClick.AddListener(() => Change(slot));
            remove.onClick.AddListener(() => Remove(slot));
            slots.Add((go.transform.Find("Info").GetComponent<Text>(), change, change.GetComponentInChildren<Text>(), remove));
        }

        // ---------- Действия ----------

        public void Change(GearSlot slot)
        {
            if (survivor == null)
            {
                return;
            }
            ItemData next = camp.NextGearOption(survivor, slot);
            if (next == null || !camp.TryEquip(survivor, next))
            {
                Message(Loc.Get("ui.gear.no_items"));
                return;
            }
            Message(Loc.Format("ui.gear.equipped", Loc.Get(next.nameKey)));
        }

        public void Remove(GearSlot slot)
        {
            if (survivor == null)
            {
                return;
            }
            bool wasGuard = survivor.IsGuard;
            if (!camp.TryUnequip(survivor, slot))
            {
                Message(Loc.Get("ui.gear.stash_full"));
                return;
            }
            Message(wasGuard && !survivor.IsGuard ? Loc.Get("ui.gear.guard_lost") : string.Empty);
        }

        public void ToggleGuard()
        {
            if (survivor == null)
            {
                return;
            }
            if (survivor.IsGuard)
            {
                camp.RemoveGuard(survivor);
                Message(string.Empty);
                return;
            }
            switch (camp.CanGuard(survivor))
            {
                case GuardCheck.NoWeapon:
                    // Первый раз — «кое-что завалялось на складе»: пистолет этому выжившему и патроны на склад
                    if (camp.TryGiveStarterWeapon(survivor))
                    {
                        string gift = Loc.Format("ui.gear.starter_gift", survivor.DisplayName, camp.StarterAmmoCount);
                        QuestToast toast = FindAnyObjectByType<QuestToast>();
                        if (toast != null)
                        {
                            toast.Show(gift, null);
                        }
                        ToggleGuard(); // оружие есть — ставим в охрану (если пост свободен)
                        return;
                    }
                    Message(Loc.Get("ui.gear.guard_no_weapon"));
                    return;
                case GuardCheck.Full:
                    Message(Loc.Format("ui.gear.guard_full", camp.MaxGuards));
                    return;
                case GuardCheck.Busy:
                    Message(Loc.Get("ui.gear.guard_busy"));
                    return;
            }
            camp.TryMakeGuard(survivor);
            Message(Loc.Get("ui.gear.guard_ok"));
        }

        // ---------- Показ ----------

        private void Refresh()
        {
            if (!IsOpen || survivor == null)
            {
                return;
            }
            if (!GameSession.Instance.Camp.survivors.Contains(survivor))
            {
                Close(); // ушёл из лагеря
                return;
            }
            if (titleText != null)
            {
                titleText.text = Loc.Format("ui.gear.title", survivor.DisplayName);
            }
            if (statsText != null)
            {
                builder.Clear();
                builder.Append(Stat(SurvivorStat.Strength)).Append(" · ").Append(Stat(SurvivorStat.Aim)).Append(" · ")
                    .Append(Stat(SurvivorStat.Wits)).Append(" · ").Append(Stat(SurvivorStat.Endurance));
                if (builder.Length > 0)
                {
                    builder[0] = char.ToUpperInvariant(builder[0]);
                }
                builder.Append('\n').Append(FindAnyObjectByType<SurvivorController>()?.JobText(survivor));
                if (survivor.IsGuard || camp.HasWeapon(survivor))
                {
                    builder.Append(" · ").Append(Loc.Format("ui.gear.guard_power", camp.GuardPower(survivor)));
                }
                statsText.text = builder.ToString();
            }
            for (int i = 0; i < slots.Count; i++)
            {
                GearSlot slot = SurvivorGear.Slots[i];
                ItemData worn = camp.GearIn(survivor, slot);
                var row = slots[i];
                ItemIcon.Beside(row.info, worn, 48f);
                string name = worn != null ? Loc.Get(worn.nameKey) + BonusText(worn) : "—";
                row.info.text = "<b>" + Loc.Get(SurvivorGear.SlotKey(slot)) + ":</b> " + name;
                ItemData next = camp.NextGearOption(survivor, slot);
                row.change.interactable = next != null && !survivor.IsAway; // на вылазке — вещи с собой
                row.changeLabel.text = Loc.Get(worn != null ? "ui.gear.change" : "ui.gear.equip");
                row.remove.gameObject.SetActive(worn != null);
                row.remove.interactable = camp.CanUnequip(survivor, slot);
            }
            if (guardLabel != null)
            {
                guardLabel.text = survivor.IsGuard
                    ? Loc.Get("ui.gear.guard_off")
                    : Loc.Format("ui.gear.guard_on", camp.Guards.Count, camp.MaxGuards);
            }
        }

        private string Stat(SurvivorStat stat)
        {
            int bonus = camp.GearBonus(survivor, stat);
            string text = Loc.Get(UiFormat.StatKey(stat)) + " " + camp.StatWithGear(survivor, stat);
            return bonus != 0 ? text + " <color=#7CD67C>(+" + bonus + ")</color>" : text;
        }

        private string BonusText(ItemData item)
        {
            SurvivorGearBonus bonus = camp.GearBonusOf(item);
            if (bonus == null || bonus.stat == SurvivorStat.None || bonus.bonus == 0)
            {
                return string.Empty;
            }
            return " <color=#7CD67C>(+" + bonus.bonus + " " + Loc.Get(UiFormat.StatKey(bonus.stat)).ToLowerInvariant() + ")</color>";
        }

        private void Message(string text)
        {
            if (messageText != null)
            {
                messageText.text = text;
            }
        }

        public string MessageText => messageText != null ? messageText.text : string.Empty;

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, GameObject windowRoot, Text title, Text stats, GameObject slotRow,
            Button guard, Text guardText, Text message, Button close, Text closeText)
        {
            camp = controller;
            root = windowRoot;
            titleText = title;
            statsText = stats;
            slotTemplate = slotRow;
            guardButton = guard;
            guardLabel = guardText;
            messageText = message;
            closeButton = close;
            closeLabel = closeText;
        }
#endif
    }
}
