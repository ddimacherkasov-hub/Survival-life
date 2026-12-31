using System;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Выбор у главного затвора Затопленного города: спустить воду или оставить. Слева и справа — что изменится, до решения, без сюрпризов.
    /// Пока открыто — пауза. Esc и кнопка внизу — решить позже. Ставит <see cref="CityGate"/>.
    /// </summary>
    public class CityWaterWindow : MonoBehaviour, IEscapeWindow
    {
        private const float Width = 1500f, Height = 900f, Card = 680f;

        private Canvas canvas;
        private InputAction closeAction;
        private Action<int> decided;
        private float savedTimeScale = 1f;

        public bool IsOpen => canvas != null;

        void IEscapeWindow.Escape() => Close();

        private void Awake()
        {
            closeAction = new InputAction("DecideLater", InputActionType.Button);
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
                Close();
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

        public void Open(Action<int> onDecided)
        {
            if (IsOpen)
            {
                return;
            }
            decided = onDecided;
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            canvas = MenuUi.CreateCanvas(transform, "CityWater", 58);
            MenuUi.Dim(canvas.transform);
            Transform panel = MenuUi.Panel(canvas.transform, "CityWaterPanel", new Vector2(Width, Height)).transform;
            MenuUi.Title(panel, Loc.Get("ui.city_water.title"));
            MenuUi.Label(panel, "Note", Loc.Get("ui.city_water.note"), 28, TextAnchor.MiddleCenter, new Vector2(0f, Height * 0.5f - 150f),
                new Vector2(Width - 120f, 90f), MenuUi.DimTextColor);
            Side(panel, "Drain", -1f, "ui.city_water.drain", CityStory.Drained, MenuUi.AccentColor);
            Side(panel, "Keep", 1f, "ui.city_water.keep", CityStory.Kept, new Color(0.16f, 0.42f, 0.50f, 1f));
            MenuUi.Button(panel, "Later", Loc.Get("ui.city_water.later"), new Vector2(0f, -Height * 0.5f + 70f), new Vector2(520f, 80f), Close, null, 30);
        }

        private void Side(Transform panel, string id, float side, string key, int choice, Color color)
        {
            float x = side * (Card * 0.5f + 20f);
            var back = new GameObject(id + "Card", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(panel, false);
            MenuUi.Rect(back, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -30f), new Vector2(Card, 540f));
            var shade = back.GetComponent<Image>();
            shade.color = new Color(0.19f, 0.18f, 0.16f, 1f);
            shade.raycastTarget = false;
            MenuUi.Label(back.transform, "Head", Loc.Get(key), 38, TextAnchor.MiddleCenter, new Vector2(0f, 226f), new Vector2(Card - 60f, 56f), MenuUi.TitleColor);
            Text about = MenuUi.Label(back.transform, "About", Loc.Get(key + "_about"), 28, TextAnchor.UpperLeft, new Vector2(0f, 26f), new Vector2(Card - 70f, 330f), MenuUi.TextColor);
            about.horizontalOverflow = HorizontalWrapMode.Wrap;
            about.resizeTextForBestFit = true;
            about.resizeTextMinSize = 20;
            about.resizeTextMaxSize = 28;
            about.lineSpacing = 1.1f;
            MenuUi.Button(back.transform, id, Loc.Get(key), new Vector2(0f, -208f), new Vector2(Card - 80f, 92f), () =>
            {
                Close();
                decided?.Invoke(choice);
            }, color, 34);
        }

        private void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            Destroy(canvas.gameObject);
            canvas = null;
            Time.timeScale = savedTimeScale;
        }
    }
}
