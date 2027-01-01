using System;
using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно «Рейс домой»: добыча из рюкзака по ячейкам, нажал — отметил. Сразу отмечены первые, сколько влезает в рейс.
    /// Пока открыто — пауза. Открывает <see cref="Raid.HomeRun"/>; A или Enter — отправить, B или Esc — не сейчас.
    /// </summary>
    public class HomeRunWindow : MonoBehaviour, IEscapeWindow
    {
        private const int Columns = 7;
        private const float Size = 118f, Step = 130f, Width = 1060f;
        private static Color IdleColor => new Color(0.20f, 0.185f, 0.16f, 1f);
        private static Color ChosenColor => new Color(0.62f, 0.42f, 0.12f, 1f);

        private readonly List<Image> plates = new List<Image>();
        private readonly List<int> chosen = new List<int>();
        private List<GameSession.HaulCell> cells;
        private Canvas canvas;
        private Text state;
        private Button sendButton;
        private InputAction closeAction, sendAction;
        private Action<List<GameSession.HaulCell>> send;
        private float savedTimeScale = 1f;
        private int limit;

        public bool IsOpen => canvas != null;

        void IEscapeWindow.Escape() => Close();

        private void Awake()
        {
            closeAction = new InputAction("CloseHomeRun", InputActionType.Button, "<Gamepad>/buttonEast");
            sendAction = new InputAction("SendHomeRun", InputActionType.Button, "<Gamepad>/buttonSouth");
            sendAction.AddBinding("<Keyboard>/enter");
            closeAction.Enable();
            sendAction.Enable();
        }

        private void OnDestroy()
        {
            closeAction.Dispose();
            sendAction.Dispose();
            if (IsOpen)
            {
                Time.timeScale = savedTimeScale;
            }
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
                Close();
            }
            else if (sendAction.WasPressedThisFrame())
            {
                Send();
            }
        }

        public void Open(List<GameSession.HaulCell> loot, int most, Action<List<GameSession.HaulCell>> onSend)
        {
            if (IsOpen)
            {
                return;
            }
            cells = loot;
            limit = most;
            send = onSend;
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            plates.Clear();
            chosen.Clear();

            int rows = (loot.Count + Columns - 1) / Columns;
            float height = 430f + rows * Step;
            canvas = MenuUi.CreateCanvas(transform, "HomeRunWindow", 58);
            MenuUi.Dim(canvas.transform);
            Transform panel = MenuUi.Panel(canvas.transform, "HomeRunPanel", new Vector2(Width, height)).transform;
            MenuUi.Title(panel, Loc.Get("gift.home_run.name"));
            float y = height * 0.5f - 128f;
            MenuUi.Label(panel, "Note", Loc.Format("ui.haul.note", most), 27, TextAnchor.MiddleCenter, new Vector2(0f, y), new Vector2(Width - 100f, 110f), MenuUi.DimTextColor);
            y -= 66f + Step * 0.5f;
            for (int i = 0; i < loot.Count; i++)
            {
                int inRow = Mathf.Min(Columns, loot.Count - i / Columns * Columns);
                Cell(panel, i, new Vector2((i % Columns - (inRow - 1) * 0.5f) * Step, y - i / Columns * Step));
                if (i < most)
                {
                    chosen.Add(i);
                }
            }
            y -= (rows - 1) * Step + Step * 0.5f + 34f;
            state = MenuUi.Heading(panel, "State", string.Empty, 30, TextAnchor.MiddleCenter, new Vector2(0f, y), new Vector2(Width - 80f, 44f));
            y -= 74f;
            MenuUi.Button(panel, "Stay", Loc.Get("ui.haul.stay"), new Vector2(-240f, y), new Vector2(440f, 78f), Close, null, 34);
            sendButton = MenuUi.Button(panel, "Send", Loc.Get("ui.haul.send"), new Vector2(240f, y), new Vector2(440f, 78f), Send, MenuUi.AccentColor, 34);
            Refresh();
        }

        private void Cell(Transform panel, int index, Vector2 at)
        {
            Button button = MenuUi.Button(panel, "Loot_" + index, string.Empty, at, new Vector2(Size, Size), () => Toggle(index), IdleColor);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var plate = button.GetComponent<Image>();
            UiSkin.Set(plate, UiPlate.Kind.Row, 6f, false);
            plates.Add(plate);
            var icon = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(button.transform, false);
            icon.transform.SetAsFirstSibling();
            MenuUi.Rect(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(Size - 26f, Size - 26f));
            ItemIcon.Set(icon.GetComponent<Image>(), cells[index].Item);
            MenuUi.Heading(button.transform, "Count", cells[index].Count.ToString(), 26, TextAnchor.LowerRight, Vector2.zero, new Vector2(Size - 16f, Size - 8f));
        }

        private void Toggle(int index)
        {
            if (!chosen.Remove(index))
            {
                if (chosen.Count >= limit)
                {
                    chosen.RemoveAt(0); // лишнюю не берут: самая давняя отметка снимается
                }
                chosen.Add(index);
            }
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < plates.Count; i++)
            {
                plates[i].color = chosen.Contains(i) ? ChosenColor : IdleColor;
            }
            GameSession session = GameSession.Instance;
            bool fits = chosen.Count == 0 || chosen.Any(i => session.FreeFor(cells[i].Item) > 0);
            bool all = session.Fits(chosen.Select(i => new Items.ItemStack(cells[i].Item, cells[i].Count)));
            state.text = !fits ? Loc.Get("ui.haul.full") : Loc.Format(all ? "ui.haul.picked" : "ui.haul.partly", chosen.Count, limit);
            state.color = fits && all ? MenuUi.TextColor : MenuUi.TitleColor;
            sendButton.interactable = chosen.Count > 0 && fits;
        }

        private void Send()
        {
            if (!sendButton.interactable)
            {
                return;
            }
            List<GameSession.HaulCell> load = chosen.OrderBy(i => i).Select(i => cells[i]).ToList();
            Close();
            send(load);
        }

        private void Close()
        {
            Destroy(canvas.gameObject);
            canvas = null;
            Time.timeScale = savedTimeScale;
        }
    }
}
