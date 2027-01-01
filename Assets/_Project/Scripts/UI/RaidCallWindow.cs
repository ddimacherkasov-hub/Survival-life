using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>Окно «Вызов»: кого позвать. Карточка — картинка, имя и что будет; потраченное серое. Пока открыто — пауза. Открывает <see cref="RaidCalls"/>.</summary>
    public class RaidCallWindow : MonoBehaviour, IEscapeWindow
    {
        private const float CardWidth = 400f, CardHeight = 470f, Gap = 24f;
        private static Color IdleColor => new Color(0.20f, 0.185f, 0.16f, 1f);

        private IRaidCall[] calls;
        private Canvas canvas;
        private InputAction closeAction;
        private readonly InputAction[] pick = new InputAction[3];
        private float savedTimeScale = 1f;

        public bool IsOpen => canvas != null;
        /// <summary>Открыто или закрылось в этом кадре: та же крестовина не должна нажать ещё что-то.</summary>
        public bool Busy => IsOpen || Time.frameCount == closedAt;

        void IEscapeWindow.Escape() => Close();

        private void Awake()
        {
            closeAction = new InputAction("CloseCalls", InputActionType.Button, "<Gamepad>/buttonEast");
            closeAction.Enable();
            string[] keys = { "left", "up", "right" }; // карточки слева направо
            for (int i = 0; i < pick.Length; i++)
            {
                pick[i] = new InputAction("PickCall" + i, InputActionType.Button, "<Gamepad>/dpad/" + keys[i]);
                pick[i].Enable();
            }
        }

        private void OnDestroy()
        {
            closeAction.Dispose();
            foreach (InputAction one in pick)
            {
                one.Dispose();
            }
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
                return;
            }
            for (int i = 0; i < calls.Length && i < pick.Length; i++)
            {
                if (pick[i].WasPressedThisFrame() && Time.frameCount > openedAt)
                {
                    Choose(calls[i]);
                    return;
                }
            }
        }

        private int openedAt, closedAt = -1;

        public void Open(IRaidCall[] all)
        {
            if (IsOpen)
            {
                return;
            }
            calls = all;
            openedAt = Time.frameCount; // крестовина, которой открыли, ещё нажата
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            float width = all.Length * CardWidth + (all.Length - 1) * Gap + 90f;
            canvas = MenuUi.CreateCanvas(transform, "RaidCallWindow", 58);
            MenuUi.Dim(canvas.transform);
            Transform panel = MenuUi.Panel(canvas.transform, "RaidCallPanel", new Vector2(width, CardHeight + 260f)).transform;
            MenuUi.Title(panel, Loc.Get("ui.calls.title"));
            for (int i = 0; i < all.Length; i++)
            {
                Card(panel, all[i], new Vector2((i - (all.Length - 1) * 0.5f) * (CardWidth + Gap), 4f));
            }
            MenuUi.Button(panel, "Close", Loc.Get("ui.haul.stay"), new Vector2(0f, -CardHeight * 0.5f - 70f), new Vector2(380f, 78f), Close, null, 34);
        }

        private void Card(Transform panel, IRaidCall call, Vector2 at)
        {
            var size = new Vector2(CardWidth, CardHeight);
            Button button = MenuUi.Button(panel, "Call_" + call.GiftId, string.Empty, at, size, () => Choose(call), IdleColor);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.interactable = !call.Used;
            UiSkin.Set(button.GetComponent<Image>(), UiPlate.Kind.Row, 6f, false);
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(button.transform, false);
            MenuUi.Rect(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(190f, 190f));
            var picture = icon.GetComponent<Image>();
            picture.sprite = call.Icon;
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            picture.color = call.Used ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            MenuUi.Heading(button.transform, "Name", Loc.Get("gift." + call.GiftId + ".name"), 30, TextAnchor.MiddleCenter, new Vector2(0f, -8f), new Vector2(CardWidth - 30f, 76f));
            string about = call.Used ? Loc.Get("ui.calls.used") : Loc.Format("gift." + call.GiftId + ".about", 0, Mathf.RoundToInt(Quests.LastingGifts.Value(call.GiftId)));
            MenuUi.Label(button.transform, "About", about, 25, TextAnchor.UpperCenter, new Vector2(0f, -138f), new Vector2(CardWidth - 40f, 170f), MenuUi.DimTextColor);
        }

        private void Choose(IRaidCall call)
        {
            if (call.Used)
            {
                return;
            }
            Close();
            call.TryCall();
        }

        private void Close()
        {
            Destroy(canvas.gameObject);
            canvas = null;
            closedAt = Time.frameCount;
            Time.timeScale = savedTimeScale;
        }
    }
}
