using SurvivalLife.Core;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Кнопка «Действие» на базе: видна, когда герой стоит у участка.
    /// Нажатие (кнопка на экране, E, кнопка A геймпада) — открыть/закрыть окно участка;
    /// у склада с неразгруженным рюкзаком — «Разгрузить»; в режиме выбора участка — «Построить здесь».
    /// </summary>
    public class InteractButton : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private GameObject root;
        [SerializeField] private Button button;
        [SerializeField] private Text label;

        private InputAction interactAction;
        private GameSession session;

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            interactAction = new InputAction("Interact", InputActionType.Button);
            interactAction.AddBinding("<Keyboard>/e");
            interactAction.AddBinding("<Gamepad>/buttonSouth");
            KeyBindings.Track(interactAction);
        }

        private void OnEnable()
        {
            interactAction.Enable();
            if (camp != null)
            {
                camp.NearbyLotChanged += OnChanged;
                camp.SelectionChanged += OnChanged;
                camp.PlacementChanged += OnPlacementChanged;
                camp.LotChanged += OnChanged;
            }
            session = GameSession.Instance;
            session.CarriedChanged += Refresh;
            session.StashChanged += Refresh;
        }

        private void OnDisable()
        {
            interactAction.Disable();
            if (camp != null)
            {
                camp.NearbyLotChanged -= OnChanged;
                camp.SelectionChanged -= OnChanged;
                camp.PlacementChanged -= OnPlacementChanged;
                camp.LotChanged -= OnChanged;
            }
            if (session != null)
            {
                session.CarriedChanged -= Refresh;
                session.StashChanged -= Refresh;
            }
        }

        private void OnDestroy() => interactAction.Dispose();

        private void Start()
        {
            if (button != null)
            {
                button.onClick.AddListener(Press);
            }
            Refresh();
        }

        private void Update()
        {
            if (Time.timeScale > 0f && interactAction.WasPressedThisFrame()) // на паузе набирают код, в нём есть буква E
            {
                Press();
            }
        }

        public void Press()
        {
            if (camp != null && camp.NearbyLot != null)
            {
                camp.Interact();
            }
        }

        private void OnChanged(BuildingLot _) => Refresh();

        private void OnPlacementChanged(BuildingData _) => Refresh();

        private void Refresh()
        {
            BuildingLot lot = camp != null && !camp.IsYardPlacing ? camp.NearbyLot : null; // место во дворе подтверждает PlacementBar
            if (root != null)
            {
                root.SetActive(lot != null);
            }
            if (lot == null || label == null)
            {
                return;
            }

            string name = lot.IsEmpty ? Loc.Get(UiFormat.LotNameKey(lot.Size)) : Loc.Get(lot.Building.nameKey);
            if (camp.CanUnloadAtNearby)
            {
                label.text = Loc.Format("ui.base.interact_unload", GameSession.Instance.LootTotal);
            }
            else if (camp.CanPlaceAtNearby)
            {
                string what = Loc.Get(camp.Placing.nameKey);
                label.text = camp.Moving == null ? Loc.Format("ui.base.interact_build", what)
                    : lot.IsEmpty ? Loc.Format("ui.base.interact_move", what)
                    : Loc.Format("ui.base.interact_swap", what, name);
            }
            else if (camp.Selected == lot)
            {
                label.text = Loc.Format("ui.base.interact_close", name);
            }
            else
            {
                label.text = Loc.Format("ui.base.interact_open", name);
            }
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(CampController controller, GameObject buttonRoot, Button pressButton, Text buttonLabel)
        {
            camp = controller;
            root = buttonRoot;
            button = pressButton;
            label = buttonLabel;
        }
#endif
    }
}
