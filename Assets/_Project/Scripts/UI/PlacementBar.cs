using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Полоса внизу, пока выбирают место во дворе (<see cref="YardPlacer"/>): что ставим, встанет ли здесь и почему нет,
    /// кнопки «Поставить» и «Отмена». Собирает себя сама, на базу её добавляет <see cref="BuildMenu"/>.
    /// </summary>
    public class PlacementBar : MonoBehaviour
    {
        private const int Order = 24; // над стиком и кнопками базы, под табличкой обучения

        private CampController camp;
        private bool touch;
        private YardPlacer placer;
        private Canvas canvas;
        private Text title;
        private Text status;
        private Button confirm;
        private InputAction confirmAction;
        private int shownAt; // карточку в меню геймпад нажимает той же кнопкой

        /// <summary>«Поставить» — для стрелки обучения; null, пока место не подходит или полосы нет.</summary>
        public RectTransform ConfirmButton => canvas != null && confirm.interactable ? (RectTransform)confirm.transform : null;

        public void Setup(CampController controller)
        {
            camp = controller;
            camp.PlacementChanged += OnPlacementChanged;
            confirmAction = new InputAction("ConfirmPlace", InputActionType.Button);
            confirmAction.AddBinding("<Keyboard>/e");
            confirmAction.AddBinding("<Gamepad>/buttonSouth");
            KeyBindings.Track(confirmAction);
            confirmAction.Enable();
        }

        private void OnDestroy()
        {
            if (camp != null)
            {
                camp.PlacementChanged -= OnPlacementChanged;
            }
            confirmAction?.Dispose();
            Hide();
        }

        private void OnPlacementChanged(BuildingData data)
        {
            Hide();
            if (camp.IsYardPlacing)
            {
                Show();
            }
        }

        private void Hide()
        {
            if (placer != null)
            {
                placer.Changed -= Refresh;
                placer = null;
            }
            if (canvas != null)
            {
                Destroy(canvas.gameObject);
                canvas = null;
            }
        }

        private void Show()
        {
            placer = camp.GetComponent<YardPlacer>();
            shownAt = Time.frameCount;
            touch = FindAnyObjectByType<TouchControlsVisibility>() != null; // на ПК убирает себя, но не сразу
            placer.Changed += Refresh;
            canvas = MenuUi.CreateCanvas(transform.parent, "PlacementBar", Order);
            GameObject panel = MenuUi.Panel(canvas.transform, "Panel", new Vector2(1000f, 214f));
            MenuUi.Rect(panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1000f, 214f));
            Transform root = panel.transform;
            title = MenuUi.Label(root, "Title", string.Empty, 27, TextAnchor.MiddleCenter, new Vector2(0f, 76f), new Vector2(940f, 40f), MenuUi.DimTextColor);
            status = MenuUi.Label(root, "Status", string.Empty, 31, TextAnchor.MiddleCenter, new Vector2(0f, 26f), new Vector2(940f, 60f));
            status.resizeTextForBestFit = true;
            status.resizeTextMinSize = 20;
            status.resizeTextMaxSize = 31;
            confirm = MenuUi.Button(root, "ConfirmPlace", string.Empty, new Vector2(150f, -54f), new Vector2(620f, 84f), () => placer.Confirm(), MenuUi.AccentColor, 36);
            MenuUi.Button(root, "CancelPlace", Loc.Get("ui.build.cancel"), new Vector2(-325f, -54f), new Vector2(290f, 84f), () => camp.CancelPlacement(), null, 32);
            Refresh();
        }

        private void Update()
        {
            if (placer != null && Time.timeScale > 0f && Time.frameCount > shownAt && confirmAction.WasPressedThisFrame())
            {
                placer.Confirm();
            }
        }

        private void Refresh()
        {
            if (placer == null || canvas == null)
            {
                return;
            }
            string name = Loc.Get(camp.Placing.nameKey);
            bool moves = camp.Moving != null;
            title.text = Loc.Format(moves ? "ui.place.title_move" : "ui.place.title_build", name) + " " +
                         Loc.Get(touch ? "ui.place.how.touch" : "ui.place.how.pc");
            PlaceResult result = placer.Result;
            string other = result.Other != null ? Loc.Get(result.Other.Building.nameKey) : string.Empty;
            string text = result.Code switch
            {
                PlaceCheck.Ok => Loc.Get("ui.place.ok"),
                PlaceCheck.Swap => Loc.Format("ui.place.swap", other),
                PlaceCheck.Busy => Loc.Format("ui.place.busy", other),
                PlaceCheck.TooClose => Loc.Format("ui.place.close", other),
                PlaceCheck.Edge => Loc.Get("ui.place.edge"),
                _ => Loc.Get(result.ReasonKey),
            };
            status.text = text;
            status.color = result.Fits ? new Color(0.62f, 0.92f, 0.5f) : new Color(1f, 0.55f, 0.42f);
            confirm.interactable = result.Fits;
            MenuUi.SetButtonText(confirm, Loc.Get(result.Code == PlaceCheck.Swap ? "ui.place.confirm_swap" : "ui.place.confirm"));
        }
    }
}
