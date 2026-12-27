using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Редактор расположения экранных кнопок: поверх игры (пауза) рамки вокруг каждой кнопки — тяни, куда удобно.
    /// «Готово» — сохранить, «Сбросить» — всё по умолчанию, «Отмена» — как было. Остальные окна на это время прячутся.
    /// Открывается из Настройки → Управление → «Расположение кнопок» (только в игре, где кнопки на экране).
    /// </summary>
    public class TouchLayoutEditor : MonoBehaviour
    {
        private TouchControlsVisibility target;
        private Action onDone;
        private Canvas overlay;
        private readonly Dictionary<RectTransform, Vector2> offsets = new Dictionary<RectTransform, Vector2>();
        private readonly List<(RectTransform button, RectTransform frame)> frames = new List<(RectTransform, RectTransform)>();
        private readonly List<Canvas> hidden = new List<Canvas>();

        /// <summary>Есть ли на сцене экранные кнопки, которые можно двигать.</summary>
        public static bool Available => FindAnyObjectByType<TouchControlsVisibility>() != null;

        public static TouchLayoutEditor Begin(Action done)
        {
            TouchControlsVisibility controls = FindAnyObjectByType<TouchControlsVisibility>();
            if (controls == null)
            {
                done?.Invoke();
                return null;
            }
            var go = new GameObject("TouchLayoutEditor", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var editor = go.AddComponent<TouchLayoutEditor>();
            editor.target = controls;
            editor.onDone = done;
            editor.Build();
            return editor;
        }

        private void Build()
        {
            overlay = GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 200;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Прячем все остальные окна, кроме самих кнопок
            Canvas own = target.GetComponentInParent<Canvas>();
            foreach (Canvas c in FindObjectsByType<Canvas>())
            {
                if (c != overlay && c != own && c.isRootCanvas && c.enabled)
                {
                    c.enabled = false;
                    hidden.Add(c);
                }
            }

            foreach (RectTransform button in target.Buttons)
            {
                offsets[button] = GameSettings.ButtonOffset(button.name);
                RectTransform frame = NewRect("Frame_" + button.name, transform);
                frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.zero;
                Image image = frame.gameObject.AddComponent<Image>();
                image.color = new Color(1f, 0.85f, 0.3f, 0.1f);
                Edge(frame, new Vector2(0f, 1f), Vector2.one, new Vector2(4f, 4f));
                Edge(frame, Vector2.zero, new Vector2(1f, 0f), new Vector2(4f, 4f));
                Edge(frame, Vector2.zero, new Vector2(0f, 1f), new Vector2(4f, 4f));
                Edge(frame, new Vector2(1f, 0f), Vector2.one, new Vector2(4f, 4f));
                var drag = frame.gameObject.AddComponent<Draggable>();
                RectTransform captured = button;
                drag.Dragged = delta => Move(captured, delta);
                frames.Add((button, frame));
            }

            RectTransform bar = NewRect("Bar", transform);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(0f, 120f);
            Image top = bar.gameObject.AddComponent<Image>();
            top.color = new Color(0.17f, 0.155f, 0.135f, 0.97f);
            UiSkin.Set(top, UiPlate.Kind.Strip, 0f, false);
            hint = Label(bar, Loc.Get("ui.layout.hint"), new Vector2(0f, -60f), new Vector2(900f, 60f));
            // Между «Отмена» и «Сбросить», на узком экране — в две строки
            hint.rectTransform.anchorMin = new Vector2(0f, 1f);
            hint.rectTransform.anchorMax = Vector2.one;
            hint.rectTransform.offsetMin = new Vector2(320f, -114f);
            hint.rectTransform.offsetMax = new Vector2(-620f, -6f);
            TopButton(bar, Loc.Get("ui.layout.done"), new Vector2(-150f, -60f), MenuUi.AccentColor, Done, right: true);
            TopButton(bar, Loc.Get("ui.layout.reset"), new Vector2(-460f, -60f), MenuUi.DangerColor, ResetLayout, right: true);
            TopButton(bar, Loc.Get("ui.layout.cancel"), new Vector2(160f, -60f), MenuUi.ButtonColor, Cancel, right: false);
        }

        private void Update()
        {
            // Рамки повторяют кнопки (размер, положение, масштаб)
            float scale = overlay.scaleFactor > 0f ? overlay.scaleFactor : 1f;
            var corners = new Vector3[4];
            foreach (var (button, frame) in frames)
            {
                if (button == null || !button.gameObject.activeInHierarchy)
                {
                    frame.gameObject.SetActive(false);
                    continue;
                }
                target.Preview(button, offsets[button]); // экран сменил размер — раскладка разложилась заново без сдвигов
                button.GetWorldCorners(corners);
                frame.gameObject.SetActive(true);
                frame.anchoredPosition = (Vector2)corners[0] / scale;
                frame.sizeDelta = ((Vector2)corners[2] - (Vector2)corners[0]) / scale;
            }
            WarnOverlaps();
        }

        private void Move(RectTransform button, Vector2 screenDelta)
        {
            float scale = overlay.scaleFactor > 0f ? overlay.scaleFactor : 1f;
            // За экран не утащить даже край: Preview вернёт кнопку и скажет, где она на самом деле
            offsets[button] = target.Preview(button, offsets[button] + screenDelta / scale);
        }

        /// <summary>Кнопки круглые: налезли — центры ближе, чем сумма радиусов. Касание краями не в счёт.</summary>
        private static bool Overlap(RectTransform a, RectTransform b) =>
            Vector2.Distance(a.anchoredPosition + a.sizeDelta * 0.5f, b.anchoredPosition + b.sizeDelta * 0.5f)
            < (a.sizeDelta.x + b.sizeDelta.x) * 0.5f * TouchPart;

        private const float TouchPart = 0.85f;

        /// <summary>Налезшие друг на друга кнопки — красные рамки и строка вверху: палец нажмёт не то.</summary>
        private void WarnOverlaps()
        {
            bool any = false;
            foreach (var (_, frame) in frames)
            {
                bool bad = frame.gameObject.activeSelf &&
                    frames.Exists(other => other.frame != frame && other.frame.gameObject.activeSelf && Overlap(frame, other.frame));
                any |= bad;
                frame.GetComponent<Image>().color = bad ? new Color(1f, 0.2f, 0.15f, 0.45f) : new Color(1f, 0.85f, 0.3f, 0.1f);
            }
            hint.text = Loc.Get(any ? "ui.layout.overlap" : "ui.layout.hint");
            hint.color = any ? new Color(1f, 0.6f, 0.45f) : new Color(0.95f, 0.9f, 0.8f);
        }

        private Text hint;

        private void Done()
        {
            var save = new List<KeyValuePair<string, Vector2>>();
            foreach (KeyValuePair<RectTransform, Vector2> pair in offsets)
            {
                if (pair.Key != null)
                {
                    save.Add(new KeyValuePair<string, Vector2>(pair.Key.name, pair.Value));
                }
            }
            GameSettings.SetButtonOffsets(save);
            Finish();
        }

        private void ResetLayout()
        {
            var names = new List<string>();
            var keys = new List<RectTransform>(offsets.Keys);
            foreach (RectTransform button in keys)
            {
                if (button != null)
                {
                    names.Add(button.name);
                    offsets[button] = Vector2.zero;
                }
            }
            GameSettings.ResetButtonOffsets(names);
        }

        public void Cancel()
        {
            target.Reapply();
            Finish();
        }

        private void Finish()
        {
            foreach (Canvas c in hidden)
            {
                if (c != null)
                {
                    c.enabled = true;
                }
            }
            Destroy(gameObject);
            onDone?.Invoke();
        }

        // ---------- Мелочи ----------

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Полоска рамки: обводка (Outline) заливала кнопку жёлтым целиком.</summary>
        private static void Edge(RectTransform frame, Vector2 min, Vector2 max, Vector2 size)
        {
            RectTransform rect = NewRect("Edge", frame);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.sizeDelta = size;
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 0.85f, 0.3f, 0.95f);
            image.raycastTarget = false;
        }

        private static Text Label(RectTransform parent, string text, Vector2 position, Vector2 size)
        {
            RectTransform rect = NewRect("Hint", parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var label = rect.gameObject.AddComponent<Text>();
            label.font = UiSkin.Body;
            label.text = text;
            label.fontSize = 32;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.95f, 0.9f, 0.8f);
            label.raycastTarget = false;
            return label;
        }

        private static void TopButton(RectTransform parent, string text, Vector2 position, Color color, Action action, bool right)
        {
            RectTransform rect = NewRect("Button", parent);
            rect.anchorMin = rect.anchorMax = new Vector2(right ? 1f : 0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(280f, 84f);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            UiSkin.Set(image, UiPlate.Kind.Button, 7f, true);
            rect.gameObject.AddComponent<Button>().onClick.AddListener(() => action());
            RectTransform labelRect = NewRect("Text", rect);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            var label = labelRect.gameObject.AddComponent<Text>();
            label.font = UiSkin.Heavy;
            label.text = text;
            label.fontSize = 34;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
        }

        /// <summary>Рамка, которую можно тянуть.</summary>
        private class Draggable : MonoBehaviour, IDragHandler
        {
            public Action<Vector2> Dragged;

            public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData.delta);
        }
    }
}
