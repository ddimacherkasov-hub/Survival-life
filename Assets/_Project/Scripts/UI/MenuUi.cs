using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Помощник для меню, настроек и паузы: окна, тексты, кнопки и строки «название  &lt; значение &gt;» строятся кодом.
    /// Стиль один на всё меню: тёмные полупрозрачные панели, крупные кнопки под палец.
    /// </summary>
    public static class MenuUi
    {
        public static Color PanelColor => new Color(0.08f, 0.09f, 0.1f, 0.92f);
        public static Color ButtonColor => new Color(0.22f, 0.25f, 0.28f, 0.95f);
        public static Color AccentColor => new Color(0.75f, 0.32f, 0.18f, 0.95f);
        public static Color DangerColor => new Color(0.62f, 0.16f, 0.14f, 0.95f);
        public static Color TextColor => new Color(0.94f, 0.92f, 0.86f);
        public static Color DimTextColor => new Color(0.7f, 0.68f, 0.62f);

        public static Font Font => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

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
            go.GetComponent<Image>().color = PanelColor;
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
            return t;
        }

        public static Button Button(Transform parent, string name, string text, Vector2 position, Vector2 size,
            UnityAction onClick, Color? color = null, int fontSize = 40)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
            var image = go.GetComponent<Image>();
            image.color = color ?? ButtonColor;
            var button = go.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            button.colors = colors;
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }
            Text label = Label(go.transform, "Text", text, fontSize, TextAnchor.MiddleCenter, Vector2.zero, size);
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

        /// <summary>
        /// Строка настройки: слева название, справа «‹  значение  ›». Возвращает текст значения (обновлять снаружи).
        /// </summary>
        public static Text Stepper(Transform parent, string name, string title, Vector2 position, float width,
            UnityAction onPrev, UnityAction onNext)
        {
            var row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            Rect(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(width, 80f));
            Label(row.transform, "Title", title, 34, TextAnchor.MiddleLeft, new Vector2(-width * 0.25f, 0f),
                new Vector2(width * 0.5f, 80f));
            float x = width * 0.25f;
            Button(row.transform, "Prev", "‹", new Vector2(x - 210f, 0f), new Vector2(80f, 70f), onPrev, null, 48);
            Button(row.transform, "Next", "›", new Vector2(x + 210f, 0f), new Vector2(80f, 70f), onNext, null, 48);
            return Label(row.transform, "Value", string.Empty, 34, TextAnchor.MiddleCenter, new Vector2(x, 0f),
                new Vector2(330f, 80f));
        }

        /// <summary>Окно «Точно?»: текст, «Да» (опасное) и «Отмена». Закрывается само.</summary>
        public static GameObject Confirm(Transform parent, string message, string yes, string no, Action onYes,
            Action onNo = null, bool danger = true)
        {
            var root = new GameObject("Confirm", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Dim(root.transform, 0.7f);
            GameObject panel = Panel(root.transform, "Panel", new Vector2(1000f, 460f));
            Label(panel.transform, "Message", message, 36, TextAnchor.MiddleCenter, new Vector2(0f, 70f), new Vector2(900f, 260f));
            Button(panel.transform, "Yes", yes, new Vector2(-230f, -150f), new Vector2(400f, 100f), () =>
            {
                UnityEngine.Object.Destroy(root);
                onYes?.Invoke();
            }, danger ? DangerColor : AccentColor);
            Button(panel.transform, "No", no, new Vector2(230f, -150f), new Vector2(400f, 100f), () =>
            {
                UnityEngine.Object.Destroy(root);
                onNo?.Invoke();
            });
            return root;
        }
    }
}
