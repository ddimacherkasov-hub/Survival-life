using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Выбор на выходе с зачищенной локации: домой, на другую зачищенную локацию или остаться. Пока открыто — пауза.
    /// Ставит <see cref="RaidExits"/>, интерфейс строится при открытии.
    /// </summary>
    public class ExitChoiceWindow : MonoBehaviour, IEscapeWindow
    {
        private const float Width = 1120f;
        private const float RowHeight = 96f;
        private const float RowStep = 108f;

        private Canvas canvas;
        private ExtractionZone zone;
        private InputAction closeAction;
        private float savedTimeScale = 1f;

        public bool IsOpen => canvas != null;

        /// <summary>Esc — остаться здесь.</summary>
        void IEscapeWindow.Escape() => Stay();

        private void Awake()
        {
            closeAction = new InputAction("StayInRaid", InputActionType.Button);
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

        public void Open(ExtractionZone exit, List<LocationData> targets)
        {
            if (IsOpen)
            {
                return;
            }
            zone = exit;
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;

            int rows = (targets.Count + 1) / 2;
            float height = 420f + rows * RowStep;
            canvas = MenuUi.CreateCanvas(transform, "ExitChoice", 58);
            MenuUi.Dim(canvas.transform);
            Transform panel = MenuUi.Panel(canvas.transform, "ExitChoicePanel", new Vector2(Width, height)).transform;
            MenuUi.Title(panel, Loc.Get("ui.raid.leave_title"));

            float y = height * 0.5f - 140f;
            MenuUi.Label(panel, "Note", Loc.Get("ui.raid.leave_note"), 28, TextAnchor.MiddleCenter, new Vector2(0f, y),
                new Vector2(Width - 100f, 84f), MenuUi.DimTextColor);
            y -= 108f;
            AddButton(panel, "Home", Loc.Get("ui.raid.leave_home"), new Vector2(0f, y), Width - 100f, MenuUi.AccentColor, () => zone.GoHome());

            const float column = (Width - 100f - 20f) * 0.5f;
            for (int i = 0; i < targets.Count; i++)
            {
                LocationData target = targets[i];
                bool alone = i == targets.Count - 1 && i % 2 == 0;
                float x = alone ? 0f : (i % 2 == 0 ? -1f : 1f) * (column + 20f) * 0.5f;
                AddButton(panel, "Go_" + target.id, Loc.Get(target.nameKey), new Vector2(x, y - RowStep * (i / 2 + 1)), column,
                    MenuUi.ButtonColor, () => zone.GoTo(target));
            }
            MenuUi.Button(panel, "Stay", Loc.Get("ui.raid.leave_stay"), new Vector2(0f, y - RowStep * (rows + 1)),
                new Vector2(column, RowHeight - 16f), Stay, null, 32);
        }

        private void AddButton(Transform panel, string id, string text, Vector2 position, float width, Color color, Action action)
        {
            Button button = MenuUi.Button(panel, id, text, position, new Vector2(width, RowHeight), () =>
            {
                Close();
                action();
            }, color, 36);
            Text label = button.GetComponentInChildren<Text>();
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.rectTransform.sizeDelta = new Vector2(width - 32f, RowHeight - 12f);
            label.resizeTextForBestFit = true; // длинные названия локаций
            label.resizeTextMinSize = 20;
            label.resizeTextMaxSize = 36;
        }

        private void Stay()
        {
            Close();
            zone.Stay();
        }

        private void Close()
        {
            Destroy(canvas.gameObject);
            canvas = null;
            Time.timeScale = savedTimeScale;
        }
    }
}
