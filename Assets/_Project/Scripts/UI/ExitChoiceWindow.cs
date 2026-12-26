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
    /// Незачищенные локации тоже видны — серыми, с замком: туда отсюда нельзя.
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

        /// <param name="locations">Все локации в окне, по порядку.</param>
        /// <param name="targets">Те из них, куда можно уйти; остальные — серые.</param>
        public void Open(ExtractionZone exit, List<LocationData> locations, List<LocationData> targets)
        {
            if (IsOpen)
            {
                return;
            }
            zone = exit;
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;

            int rows = (locations.Count + 1) / 2;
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
            for (int i = 0; i < locations.Count; i++)
            {
                LocationData target = locations[i];
                bool alone = i == locations.Count - 1 && i % 2 == 0;
                float x = alone ? 0f : (i % 2 == 0 ? -1f : 1f) * (column + 20f) * 0.5f;
                var place = new Vector2(x, y - RowStep * (i / 2 + 1));
                if (targets.Contains(target))
                {
                    int danger = SurvivalLife.Save.GameSession.Instance.TravelDanger(target);
                    AddButton(panel, "Go_" + target.id, Loc.Get(target.nameKey) + (danger > 1 ? " · " + RaidDangerText.Number(danger) : string.Empty), place, column, MenuUi.ButtonColor, () => zone.GoTo(target));
                }
                else
                {
                    AddLocked(panel, target, place, column);
                }
            }
            MenuUi.Button(panel, "Stay", Loc.Get("ui.raid.leave_stay"), new Vector2(0f, y - RowStep * (rows + 1)),
                new Vector2(column, RowHeight - 16f), Stay, null, 32);
        }

        /// <summary>Сюда отсюда нельзя: серая плашка с замком и причиной. Не нажимается и не выбирается геймпадом.</summary>
        private static void AddLocked(Transform panel, LocationData location, Vector2 position, float width)
        {
            Button button = MenuUi.Button(panel, "Locked_" + location.id, Loc.Get(location.nameKey), position,
                new Vector2(width, RowHeight), null, new Color(0.17f, 0.165f, 0.155f, 1f), 32);
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;
            button.interactable = false;

            Text label = button.GetComponentInChildren<Text>();
            label.color = new Color(0.60f, 0.58f, 0.53f);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.rectTransform.sizeDelta = new Vector2(width - 150f, 44f);
            label.rectTransform.anchoredPosition = new Vector2(0f, 15f);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 18;
            label.resizeTextMaxSize = 32;
            MenuUi.Label(button.transform, "Why", Loc.Get(location.HasBoss ? "ui.raid.leave_boss_alive" : "ui.raid.leave_not_passed"),
                23, TextAnchor.MiddleCenter, new Vector2(0f, -23f), new Vector2(width - 150f, 32f), new Color(0.56f, 0.53f, 0.47f));

            var go = new GameObject("Lock", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(button.transform, false);
            MenuUi.Rect(go, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(48f, 0f), new Vector2(50f, 50f));
            var icon = go.GetComponent<Image>();
            icon.sprite = Resources.Load<Sprite>("UI/TouchIcons/lock");
            icon.color = new Color(0.66f, 0.63f, 0.57f);
            icon.raycastTarget = false;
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
