using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Помощник для меню, настроек и паузы: окна, тексты, кнопки и строки «название  &lt; значение &gt;» строятся кодом.
    /// Вид общий со всей игрой (<see cref="UiSkin"/>): окна — листы металла с заклёпками, кнопки — крашеные плашки под палец.
    /// </summary>
    public static class MenuUi
    {
        public static Color PanelColor => new Color(0.13f, 0.12f, 0.105f, 1f);
        public static Color ButtonColor => new Color(0.30f, 0.33f, 0.31f, 1f);
        public static Color AccentColor => new Color(0.80f, 0.36f, 0.12f, 1f);
        public static Color DangerColor => new Color(0.62f, 0.15f, 0.11f, 1f);
        public static Color TextColor => new Color(0.96f, 0.92f, 0.82f);
        public static Color DimTextColor => new Color(0.76f, 0.72f, 0.62f);

        /// <summary>Жёлтая краска заголовков.</summary>
        public static Color TitleColor => new Color(0.98f, 0.78f, 0.36f);

        public static Font Font => UiSkin.Body;

        /// <summary>Свой холст поверх всего (1920×1080, как остальной интерфейс).</summary>
        public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<UiSafeArea>();
            return canvas;
        }

        public static RectTransform Rect(GameObject go, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>Затемнение на весь экран (ловит нажатия, чтобы не кликать сквозь окно).</summary>
        public static GameObject Dim(Transform parent, float alpha = 0.6f)
        {
            var go = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, alpha);
            return go;
        }

        public static GameObject Panel(Transform parent, string name, Vector2 size, Vector2 position = default)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
            var image = go.GetComponent<Image>();
            image.color = PanelColor;
            UiSkin.Set(image, UiPlate.Kind.Window, 9f, true);
            go.AddComponent<UiWindowFit>();
            return go;
        }

        public static Text Label(Transform parent, string name, string text, int size, TextAnchor anchor,
            Vector2 position, Vector2 box, Color? color = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, box);
            var t = go.GetComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color ?? TextColor;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            UiText.Track(t);
            return t;
        }

        /// <summary>Крупный текст плотным шрифтом с чернильной обводкой — заголовки и надписи на кнопках.</summary>
        public static Text Heading(Transform parent, string name, string text, int size, TextAnchor anchor,
            Vector2 position, Vector2 box, Color? color = null)
        {
            Text t = Label(parent, name, text, size, anchor, position, box, color);
            t.font = UiSkin.Heavy;
            var ink = t.gameObject.AddComponent<Outline>();
            ink.effectColor = new Color(0.04f, 0.03f, 0.025f, 0.9f);
            ink.effectDistance = new Vector2(2.5f, -2.5f);
            return t;
        }

        /// <summary>Табличка с названием окна, прибитая к верхнему краю панели.</summary>
        public static Text Title(Transform panel, string text, float width = 640f)
        {
            var size = new Vector2(width, 92f);
            float top = ((RectTransform)panel).sizeDelta.y * 0.5f;
            if (panel.TryGetComponent(out UiWindowFit fit))
            {
                fit.Above = 24f;
            }
            var go = new GameObject("TitlePlate", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panel, false);
            Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, top - 26f), size);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, -0.8f);
            var image = go.GetComponent<Image>();
            image.color = new Color(0.36f, 0.12f, 0.08f, 1f);
            image.raycastTarget = false;
            UiSkin.Set(image, UiPlate.Kind.Button, 12f, true);
            return Heading(go.transform, "Title", text, 54, TextAnchor.MiddleCenter, Vector2.zero, size, TitleColor);
        }

        public static Button Button(Transform parent, string name, string text, Vector2 position, Vector2 size,
            UnityAction onClick, Color? color = null, int fontSize = 40)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
            var image = go.GetComponent<Image>();
            image.color = color ?? ButtonColor;
            if (image.color.a >= 0.3f)
            {
                UiSkin.Set(image, UiPlate.Kind.Button, 7f, true);
            }
            var button = go.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.68f, 0.68f, 0.68f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            button.colors = colors;
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }
            Text label = Heading(go.transform, "Text", text, fontSize, TextAnchor.MiddleCenter, Vector2.zero, size);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return button;
        }

        public static void SetButtonText(Button button, string text)
        {
            Text t = button != null ? button.GetComponentInChildren<Text>() : null;
            if (t != null)
            {
                t.text = text;
            }
        }

        /// <summary>Поле ввода в одну строку. <paramref name="placeholder"/> виден, пока пусто.</summary>
        public static InputField Input(Transform parent, string name, string value, string placeholder, int maxLength,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
            var back = go.GetComponent<Image>();
            back.color = new Color(0.085f, 0.075f, 0.065f, 1f);
            UiSkin.Set(back, UiPlate.Kind.Groove, 4f, true);
            var field = go.GetComponent<InputField>();
            field.targetGraphic = back;
            field.textComponent = Line("Text", TextColor);
            Text hint = Line("Placeholder", new Color(DimTextColor.r, DimTextColor.g, DimTextColor.b, 0.55f));
            hint.text = placeholder;
            field.placeholder = hint;
            field.characterLimit = maxLength;
            field.lineType = InputField.LineType.SingleLine;
            field.customCaretColor = true;
            field.caretColor = TitleColor;
            field.caretWidth = 3;
            field.selectionColor = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.6f);
            field.text = value;
            return field;

            // Без UiText: текстом поля управляет сам InputField, увеличивать его поверх нельзя
            Text Line(string lineName, Color color)
            {
                var line = new GameObject(lineName, typeof(RectTransform), typeof(Text));
                line.transform.SetParent(go.transform, false);
                Rect(line, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(56f, 16f));
                var t = line.GetComponent<Text>();
                t.font = Font;
                t.fontSize = 42;
                t.alignment = TextAnchor.MiddleLeft;
                t.color = color;
                t.supportRichText = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                return t;
            }
        }

        /// <summary>
        /// Строка настройки: слева название, справа «‹  значение  ›». Возвращает текст значения (обновлять снаружи).
        /// <paramref name="meter"/> — полоска под значением (громкость, размер): заполнять через <see cref="SetMeter"/>.
        /// </summary>
        public static Text Stepper(Transform parent, string name, string title, Vector2 position, float width,
            UnityAction onPrev, UnityAction onNext, out Image meter)
        {
            var row = new GameObject(name, typeof(RectTransform), typeof(Image));
            row.transform.SetParent(parent, false);
            Rect(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(width, 74f));
            var back = row.GetComponent<Image>();
            back.color = new Color(0.20f, 0.185f, 0.16f, 0.9f);
            back.raycastTarget = false;
            UiSkin.Set(back, UiPlate.Kind.Row, 5f, false);
            Label(row.transform, "Title", title, 34, TextAnchor.MiddleLeft, new Vector2(-width * 0.25f + 26f, 0f),
                new Vector2(width * 0.5f - 20f, 74f));
            float x = width * 0.5f - 262f;
            var slot = new GameObject("Slot", typeof(RectTransform), typeof(Image));
            slot.transform.SetParent(row.transform, false);
            Rect(slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(318f, 52f));
            var groove = slot.GetComponent<Image>();
            groove.color = new Color(0.085f, 0.075f, 0.065f, 1f);
            groove.raycastTarget = false;
            UiSkin.Set(groove, UiPlate.Kind.Groove, 3f, false);
            var fill = new GameObject("Meter", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(slot.transform, false);
            RectTransform fillRect = Rect(fill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(0f, 42f));
            fillRect.localScale = Vector3.one;
            meter = fill.GetComponent<Image>();
            meter.color = new Color(0.55f, 0.26f, 0.09f, 1f);
            meter.raycastTarget = false;
            UiSkin.Set(meter, UiPlate.Kind.Row, 2f, false);
            fill.SetActive(false);
            Button(row.transform, "Prev", "‹", new Vector2(x - 210f, 0f), new Vector2(88f, 70f), onPrev, null, 54);
            Button(row.transform, "Next", "›", new Vector2(x + 210f, 0f), new Vector2(88f, 70f), onNext, null, 54);
            return Heading(row.transform, "Value", string.Empty, 32, TextAnchor.MiddleCenter, new Vector2(x, 0f),
                new Vector2(312f, 74f));
        }

        public static void SetMeter(Image meter, float share)
        {
            meter.gameObject.SetActive(share > 0.01f);
            meter.rectTransform.sizeDelta = new Vector2(310f * Mathf.Clamp01(share), 42f);
        }

        /// <summary>Окно «Точно?»: текст, «Да» (опасное) и «Отмена». Закрывается само.</summary>
        public static GameObject Confirm(Transform parent, string message, string yes, string no, Action onYes,
            Action onNo = null, bool danger = true, float extraHeight = 0f)
        {
            var root = new GameObject("Confirm", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Dim(root.transform, 0.7f);
            // Длинному тексту — окно выше и чуть шире, буквы мельче
            bool tall = extraHeight > 0f;
            float half = extraHeight * 0.5f;
            GameObject panel = Panel(root.transform, "Panel", new Vector2(tall ? 1240f : 1040f, 470f + extraHeight));
            Label(panel.transform, "Message", message, tall ? 31 : 36, TextAnchor.MiddleCenter, new Vector2(0f, 72f),
                new Vector2(tall ? 1130f : 920f, 270f + extraHeight));
            Button(panel.transform, "Yes", yes, new Vector2(-230f, -150f - half), new Vector2(400f, 100f), () =>
            {
                UnityEngine.Object.Destroy(root);
                onYes?.Invoke();
            }, danger ? DangerColor : AccentColor);
            Button(panel.transform, "No", no, new Vector2(230f, -150f - half), new Vector2(400f, 100f), () =>
            {
                UnityEngine.Object.Destroy(root);
                onNo?.Invoke();
            });
            return root;
        }
    }
}
