using SurvivalLife.Core;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно «Клавиши» поверх настроек (только ПК): нажал строку, потом новую клавишу. Занятые клавиши меняются местами,
    /// Esc отменяет выбор. Сами замены — в <see cref="KeyBindings"/>.
    /// </summary>
    public class KeysWindow : MonoBehaviour
    {
        private const int PerColumn = 10;
        private const float RowStep = 57f;
        private const float RowHeight = 52f;
        private const float RowWidth = 640f;

        private static Color RowColor => new Color(0.20f, 0.185f, 0.16f, 1f);

        private Text[] labels;
        private Image[] rows;
        private Text hint;
        private int waiting = -1;
        private int startedFrame;

        public static KeysWindow Open(Transform parent)
        {
            var go = new GameObject("KeysWindow", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var window = go.AddComponent<KeysWindow>();
            window.Build();
            return window;
        }

        /// <summary>Esc / B: сначала отменить выбор клавиши, потом закрыть окно.</summary>
        public void Back()
        {
            if (waiting >= 0)
            {
                Wait(-1);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Build()
        {
            MenuUi.Dim(transform, 0.7f);
            Transform panel = MenuUi.Panel(transform, "Panel", new Vector2(1400f, 920f)).transform;
            MenuUi.Title(panel, Loc.Get("ui.keys.title"));
            hint = MenuUi.Label(panel, "Hint", string.Empty, 28, TextAnchor.MiddleCenter, new Vector2(0f, 352f), new Vector2(1280f, 44f));
            labels = new Text[KeyBindings.Count];
            rows = new Image[KeyBindings.Count];
            for (int i = 0; i < KeyBindings.Count; i++)
            {
                int index = i;
                var position = new Vector2((i / PerColumn - 0.5f) * (RowWidth + 20f), 300f - i % PerColumn * RowStep);
                Button row = MenuUi.Button(panel, "Key_" + KeyBindings.IdAt(i), string.Empty, position, new Vector2(RowWidth, RowHeight),
                    () => Wait(index), RowColor);
                rows[i] = row.GetComponent<Image>();
                UiSkin.Set(rows[i], UiPlate.Kind.Row, 5f, false);
                MenuUi.Label(row.transform, "Name", Loc.Get("ui.keys." + KeyBindings.IdAt(i)), 30, TextAnchor.MiddleLeft,
                    new Vector2(-98f, 0f), new Vector2(400f, RowHeight));
                labels[i] = row.transform.Find("Text").GetComponent<Text>();
                labels[i].fontSize = 30;
                labels[i].rectTransform.anchoredPosition = new Vector2(208f, 0f);
                labels[i].rectTransform.sizeDelta = new Vector2(196f, 48f);
                labels[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                var slot = new GameObject("Slot", typeof(RectTransform), typeof(Image));
                slot.transform.SetParent(row.transform, false);
                slot.transform.SetAsFirstSibling();
                MenuUi.Rect(slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(208f, 0f), new Vector2(204f, 48f));
                var groove = slot.GetComponent<Image>();
                groove.color = new Color(0.085f, 0.075f, 0.065f, 1f);
                groove.raycastTarget = false;
                UiSkin.Set(groove, UiPlate.Kind.Groove, 3f, false);
            }
            MenuUi.Label(panel, "Fixed", Loc.Get("ui.keys.fixed"), 26, TextAnchor.MiddleCenter, new Vector2(0f, -288f),
                new Vector2(1280f, 68f), MenuUi.DimTextColor);
            MenuUi.Button(panel, "ResetKeys", Loc.Get("ui.keys.reset"), new Vector2(-250f, -376f), new Vector2(460f, 86f), () =>
            {
                KeyBindings.ResetAll();
                Wait(-1);
            }, null, 34);
            MenuUi.Button(panel, "CloseKeys", Loc.Get("ui.layout.done"), new Vector2(250f, -376f), new Vector2(460f, 86f),
                () => Destroy(gameObject), MenuUi.AccentColor, 38);
            Wait(-1);
        }

        private void Update()
        {
            if (waiting < 0 || Keyboard.current == null)
            {
                return;
            }
            Deselect(); // иначе пробел и Enter ещё и «нажимают» выбранную кнопку
            if (Time.frameCount == startedFrame)
            {
                return;
            }
            foreach (KeyControl key in Keyboard.current.allKeys)
            {
                if (key != null && key.wasPressedThisFrame && Allowed(key.keyCode))
                {
                    KeyBindings.Set(KeyBindings.IdAt(waiting), key);
                    Wait(-1);
                    return;
                }
            }
        }

        private static bool Allowed(Key key)
        {
            // Esc — «назад», остальное перехватывает система
            return key != Key.None && key != Key.Escape && key != Key.LeftMeta && key != Key.RightMeta &&
                   key != Key.ContextMenu && key != Key.PrintScreen;
        }

        private void Wait(int index)
        {
            waiting = index;
            startedFrame = Time.frameCount;
            Deselect();
            for (int i = 0; i < labels.Length; i++)
            {
                rows[i].color = i == waiting ? MenuUi.AccentColor : RowColor;
                labels[i].text = i == waiting ? "…" : KeyBindings.Label(KeyBindings.IdAt(i));
            }
            hint.text = waiting >= 0
                ? Loc.Format("ui.keys.press", Loc.Get("ui.keys." + KeyBindings.IdAt(waiting)))
                : Loc.Get("ui.keys.hint");
        }

        private static void Deselect()
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
