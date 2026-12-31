using System;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Пульт грузового лифта «Карьера-4»: все пять этажей с названиями, закрытые — серые и с причиной. С этажа лифт идёт только
    /// ниже или сразу домой. Пока открыто — пауза. Открывают <see cref="LabLift"/> и <see cref="LabFloor"/>.
    /// </summary>
    public class LiftWindow : MonoBehaviour, IEscapeWindow
    {
        private const float Width = 1060f, RowHeight = 84f, RowStep = 92f;
        private static Color ClosedColor => new Color(0.17f, 0.165f, 0.155f, 1f);

        private Canvas canvas;
        private InputAction closeAction;
        private Action stay;
        private float savedTimeScale = 1f;

        public bool IsOpen => canvas != null;

        void IEscapeWindow.Escape() => Stay();

        private void Awake()
        {
            closeAction = new InputAction("StayAtLift", InputActionType.Button);
            closeAction.AddBinding("<Gamepad>/buttonEast");
            closeAction.Enable();
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }
            Time.timeScale = 0f; // паузу могли открыть и закрыть поверх
            if (closeAction.WasPressedThisFrame())
            {
                Stay();
            }
        }

        private void OnDestroy()
        {
            closeAction?.Dispose();
            if (IsOpen)
            {
                Time.timeScale = savedTimeScale;
            }
        }

        /// <param name="here">Где герой: 0 — наверху, 1 — на этаже −1…</param>
        /// <param name="home">Домой; null — отсюда домой уходят не на лифте.</param>
        public void Open(int here, Action home, Action<int> ride, Action onStay)
        {
            if (IsOpen)
            {
                return;
            }
            stay = onStay;
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;

            float height = 370f + LabFloors.Count * RowStep + (home != null ? RowStep : 0f);
            canvas = MenuUi.CreateCanvas(transform, "LiftWindow", 58);
            MenuUi.Dim(canvas.transform);
            Transform panel = MenuUi.Panel(canvas.transform, "LiftPanel", new Vector2(Width, height)).transform;
            MenuUi.Title(panel, Loc.Get("ui.raid.lift_title"));
            float y = height * 0.5f - 128f;
            MenuUi.Label(panel, "Note", Loc.Get(home != null ? "ui.raid.lift_note" : "ui.raid.lift_note_top"), 27, TextAnchor.MiddleCenter, new Vector2(0f, y),
                new Vector2(Width - 100f, 84f), MenuUi.DimTextColor);
            y -= 98f;
            if (home != null)
            {
                Row(panel, "Home", Loc.Get("ui.raid.lift_home"), null, y, MenuUi.AccentColor, home);
                y -= RowStep;
            }
            for (int floor = 1; floor <= LabFloors.Count; floor++)
            {
                int target = floor;
                string why = Why(here, floor);
                Row(panel, "Floor_" + floor, Loc.Get(LabFloors.NameKey(floor)), why, y, why == null ? MenuUi.ButtonColor : ClosedColor, why == null ? () => ride(target) : null);
                y -= RowStep;
            }
            MenuUi.Button(panel, "Stay", Loc.Get("ui.raid.leave_stay"), new Vector2(0f, y - 4f), new Vector2(460f, 74f), Stay, null, 32);
        }

        /// <summary>Почему на этот этаж не поехать; null — можно.</summary>
        private static string Why(int here, int floor)
        {
            if (floor == here)
            {
                return Loc.Get("ui.raid.lift_here");
            }
            if (floor < here)
            {
                return Loc.Get("ui.raid.lift_passed");
            }
            if (LabFloors.Unlocked(floor))
            {
                return null;
            }
            return LabFloors.Built(floor) ? Loc.Format("ui.raid.lift_boss", floor - 1) : Loc.Get("ui.raid.lift_closed");
        }

        private void Row(Transform panel, string id, string text, string why, float y, Color color, Action action)
        {
            const float width = Width - 100f;
            Button button = MenuUi.Button(panel, id, text, new Vector2(0f, y), new Vector2(width, RowHeight), action == null ? null : () =>
            {
                Close();
                action();
            }, color, 34);
            Text label = button.GetComponentInChildren<Text>();
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.rectTransform.sizeDelta = new Vector2(width - 60f, why == null ? RowHeight - 12f : 42f);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 20;
            label.resizeTextMaxSize = 34;
            if (why == null)
            {
                return;
            }
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.interactable = false;
            label.color = new Color(0.60f, 0.58f, 0.53f);
            label.rectTransform.anchoredPosition = new Vector2(0f, 14f);
            MenuUi.Label(button.transform, "Why", why, 23, TextAnchor.MiddleCenter, new Vector2(0f, -21f), new Vector2(width - 60f, 30f), new Color(0.62f, 0.58f, 0.50f));
        }

        private void Stay()
        {
            Close();
            stay?.Invoke();
        }

        private void Close()
        {
            Destroy(canvas.gameObject);
            canvas = null;
            Time.timeScale = savedTimeScale;
        }
    }
}
