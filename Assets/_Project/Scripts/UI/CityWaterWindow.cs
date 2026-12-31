using System;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Выбор из двух в Затопленном городе: у главного затвора спустить воду или оставить (<see cref="CityGate"/>), письмо Бенно отдать Марте
    /// или промолчать (<see cref="CityList"/>). Слева и справа — что изменится, до решения, без сюрпризов.
    /// Пока открыто — пауза. Esc и кнопка внизу — решить позже.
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

        /// <summary>Что будет с водой.</summary>
        public void Open(Action<int> onDecided) => Open("ui.city_water", 90f, ("drain", CityStory.Drained), ("keep", CityStory.Kept), onDecided);

        /// <summary>Письмо Бенно: сверху само письмо.</summary>
        public void OpenLetter(Action<int> onDecided) => Open("ui.city_letter", 250f, ("give", CityStory.LetterGiven), ("hide", CityStory.LetterHidden), onDecided);

        private void Open(string key, float note, (string id, int choice) left, (string id, int choice) right, Action<int> onDecided)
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
            MenuUi.Title(panel, Loc.Get(key + ".title"));
            MenuUi.Label(panel, "Note", Loc.Get(key + ".note"), 28, TextAnchor.MiddleCenter, new Vector2(0f, Height * 0.5f - 105f - note * 0.5f),
                new Vector2(Width - 120f, note), MenuUi.DimTextColor);
            Side(panel, -1f, 630f - note, key + "." + left.id, left.choice, MenuUi.AccentColor);
            Side(panel, 1f, 630f - note, key + "." + right.id, right.choice, new Color(0.16f, 0.42f, 0.50f, 1f));
            MenuUi.Button(panel, "Later", Loc.Get(key + ".later"), new Vector2(0f, -Height * 0.5f + 70f), new Vector2(520f, 80f), Close, null, 30);
        }

        /// <summary>Карточка выбора; низ у обеих на одном месте, высота — сколько осталось под запиской.</summary>
        private void Side(Transform panel, float side, float height, string key, int choice, Color color)
        {
            float x = side * (Card * 0.5f + 20f);
            var back = new GameObject("Card_" + choice, typeof(RectTransform), typeof(Image));
            back.transform.SetParent(panel, false);
            MenuUi.Rect(back, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, height * 0.5f - 300f), new Vector2(Card, height));
            var shade = back.GetComponent<Image>();
            shade.color = new Color(0.19f, 0.18f, 0.16f, 1f);
            shade.raycastTarget = false;
            MenuUi.Label(back.transform, "Head", Loc.Get(key), 38, TextAnchor.MiddleCenter, new Vector2(0f, height * 0.5f - 44f), new Vector2(Card - 60f, 56f), MenuUi.TitleColor);
            Text about = MenuUi.Label(back.transform, "About", Loc.Get(key + "_about"), 28, TextAnchor.UpperLeft, new Vector2(0f, 26f), new Vector2(Card - 70f, height - 210f), MenuUi.TextColor);
            about.horizontalOverflow = HorizontalWrapMode.Wrap;
            about.resizeTextForBestFit = true;
            about.resizeTextMinSize = 20;
            about.resizeTextMaxSize = 28;
            about.lineSpacing = 1.1f;
            MenuUi.Button(back.transform, "Choice_" + choice, Loc.Get(key), new Vector2(0f, 62f - height * 0.5f), new Vector2(Card - 80f, 92f), () =>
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
