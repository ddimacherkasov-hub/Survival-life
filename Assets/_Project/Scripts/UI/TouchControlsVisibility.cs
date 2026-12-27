using System.Collections.Generic;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Прячет экранные кнопки/стик на ПК без сенсорного экрана — и в редакторе тоже.
    /// Проверить раскладку телефона в редакторе: Device Simulator (Window → General → Device Simulator)
    /// или меню Survival Life → Debug → Touch Controls in Editor (On/Off).
    /// Ещё применяет настройки управления (<see cref="GameSettings"/>): размер и прозрачность кнопок, режим левши
    /// (всё зеркально: стик справа, кнопки слева). Работает с любыми кнопками на этом холсте — и в рейде, и на базе.
    /// </summary>
    public class TouchControlsVisibility : MonoBehaviour
    {
        [Tooltip("Устарело: в редакторе кнопки включает меню Survival Life → Debug → Touch Controls in Editor")]
        [SerializeField] private bool showInEditor = true;

        /// <summary>Ключ PlayerPrefs: 1 — показывать экранные кнопки в редакторе на ПК.</summary>
        public const string EditorPrefKey = "debug.touch_controls_in_editor";

        /// <summary>Стик крупнее остальных кнопок (на телефоне был мелковат); общий размер — ещё и ползунок в настройках.</summary>
        private const float StickExtraScale = 1.45f;

        private struct Original
        {
            public bool IsStick;
            public RectTransform Rect;
            public Vector2 AnchorMin, AnchorMax, Pivot, Position;
            public Vector3 Scale;
        }

        private readonly List<Original> originals = new List<Original>();
        private CanvasGroup group;

        private void Awake()
        {
            bool show = Application.isMobilePlatform
                        || Touchscreen.current != null
                        || (Application.isEditor && showInEditor && PlayerPrefs.GetInt(EditorPrefKey, 0) == 1);

            gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            AddMeleeButton();
            // Иконки, ободки и подсказки на кнопках (патроны, гранаты, аптечки)
            TouchButtonView.SkinAll(transform);

            // Запоминаем исходную раскладку генератора: настройки применяются к ней, а не друг к другу
            foreach (Transform child in transform)
            {
                if (child is RectTransform rect)
                {
                    originals.Add(new Original
                    {
                        IsStick = rect.GetComponentInChildren<UnityEngine.InputSystem.OnScreen.OnScreenStick>(true) != null,
                        Rect = rect, AnchorMin = rect.anchorMin, AnchorMax = rect.anchorMax, Pivot = rect.pivot,
                        Position = rect.anchoredPosition, Scale = rect.localScale,
                    });
                }
            }
            // Прозрачность — одна на весь холст: кнопки сами меняют свои цвета (пусто, перезарядка)
            group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }
            Apply();
        }

        /// <summary>«Удар» левее перезарядки. Ставится кодом (только в рейде — где есть «Огонь»): сцены пересоздавать не нужно.</summary>
        private void AddMeleeButton()
        {
            if (transform.Find("FireButton") == null || transform.Find("MeleeButton") != null)
            {
                return;
            }
            var go = new GameObject("MeleeButton", typeof(RectTransform));
            go.SetActive(false); // клавишу назначаем до включения
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-640f, 210f);
            rect.sizeDelta = Vector2.one * 150f;
            go.AddComponent<Image>().color = new Color(0.72f, 0.42f, 0.16f, 0.6f);
            go.AddComponent<OnScreenButton>().controlPath = "<Gamepad>/leftTrigger";
            go.SetActive(true);
        }

        /// <summary>Кнопки этого холста (для редактора раскладки).</summary>
        public IEnumerable<RectTransform> Buttons
        {
            get
            {
                foreach (Original o in originals)
                {
                    if (o.Rect != null)
                    {
                        yield return o.Rect;
                    }
                }
            }
        }

        /// <summary>Экранный стик (вместе с фоном); null — его нет или управление скрыто.</summary>
        public RectTransform Stick
        {
            get
            {
                foreach (Original o in originals)
                {
                    if (o.IsStick && o.Rect != null && o.Rect.gameObject.activeInHierarchy)
                    {
                        return o.Rect;
                    }
                }
                return null;
            }
        }

        /// <summary>
        /// Показать кнопку со сдвигом (пока игрок тащит её в редакторе раскладки; не сохраняется). Возвращает сдвиг, с которым
        /// кнопка осталась целиком на экране.
        /// </summary>
        public Vector2 Preview(RectTransform button, Vector2 offset)
        {
            float scale = GameSettings.ButtonsScale;
            bool mirror = GameSettings.LeftHanded;
            foreach (Original o in originals)
            {
                if (o.Rect != button)
                {
                    continue;
                }
                Vector2 position = BasePosition(o, scale);
                o.Rect.anchoredPosition = (mirror ? new Vector2(-position.x, position.y) : position) + offset + SafeShift(o.Rect);
                offset += KeepInside(o.Rect);
            }
            return offset;
        }

        /// <summary>Вернуть кнопки по сохранённой раскладке.</summary>
        public void Reapply() => Apply();

        private void OnEnable() => GameSettings.Changed += Apply;

        private void OnDisable() => GameSettings.Changed -= Apply;

        /// <summary>Холст получил настоящий размер или экран поменялся: какие кнопки влезают, решается заново.</summary>
        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled)
            {
                Apply();
            }
        }

        /// <summary>
        /// Место кнопки в раскладке генератора. Крупный столбик справа выше экрана: рюкзак остаётся под счётчиком патронов,
        /// а выбор гранаты — под рюкзаком.
        /// </summary>
        private Vector2 BasePosition(Original o, float scale)
        {
            Vector2 position = o.Position * (scale * (o.IsStick ? StickExtraScale : 1f));
            Original bag = originals.Find(x => x.Rect != null && x.Rect.name == "BagButton");
            Canvas canvas = GetComponent<Canvas>();
            if (bag.Rect == null || canvas == null || o.Rect != bag.Rect && o.Rect.name != "CycleThrowableButton")
            {
                return position;
            }
            float height = ((RectTransform)canvas.transform).rect.height - UiSafeArea.Inset(canvas).w;
            float bagHalf = bag.Rect.sizeDelta.y * 0.5f * scale;
            float bagTop = Mathf.Min(bag.Position.y * scale, height - AmmoHudHeight - bagHalf);
            float top = o.Rect == bag.Rect ? bagTop : bagTop - bagHalf - o.Rect.sizeDelta.y * 0.5f * scale;
            return new Vector2(position.x, top > 0f ? Mathf.Min(position.y, top) : position.y); // холст ещё не разложен — как есть
        }

        private const float AmmoHudHeight = 140f; // счётчик патронов справа вверху

        /// <summary>
        /// Кнопка не помещается (крупный размер, своя раскладка с другого экрана) — вернуть её целиком на экран, мимо выреза.
        /// Возвращает, на сколько подвинули.
        /// </summary>
        private Vector2 KeepInside(RectTransform button)
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                return Vector2.zero;
            }
            var area = (RectTransform)canvas.transform;
            Vector4 inset = UiSafeArea.Inset(canvas);
            Vector2 min = area.rect.min + new Vector2(inset.x, inset.z), max = area.rect.max - new Vector2(inset.y, inset.w);
            button.GetWorldCorners(corners);
            Vector2 from = area.InverseTransformPoint(corners[0]), to = area.InverseTransformPoint(corners[2]);
            if (max.x - min.x < to.x - from.x || max.y - min.y < to.y - from.y)
            {
                return Vector2.zero; // холст ещё не разложен
            }
            var shift = new Vector2(Mathf.Max(0f, min.x - from.x) - Mathf.Max(0f, to.x - max.x),
                Mathf.Max(0f, min.y - from.y) - Mathf.Max(0f, to.y - max.y));
            button.anchoredPosition += shift;
            return shift;
        }

        private readonly Vector3[] corners = new Vector3[4];

        /// <summary>Вырез экрана: кнопки у края сдвигаются внутрь безопасной зоны.</summary>
        private Vector2 SafeShift(RectTransform button)
        {
            Canvas canvas = GetComponent<Canvas>();
            return canvas != null ? UiSafeArea.Shift(button, UiSafeArea.Inset(canvas)) : Vector2.zero;
        }

        private void Apply()
        {
            float scale = GameSettings.ButtonsScale;
            float opacity = GameSettings.ButtonsOpacity;
            bool mirror = GameSettings.LeftHanded;

            foreach (Original o in originals)
            {
                if (o.Rect == null)
                {
                    continue;
                }
                o.Rect.anchorMin = mirror ? new Vector2(1f - o.AnchorMax.x, o.AnchorMin.y) : o.AnchorMin;
                o.Rect.anchorMax = mirror ? new Vector2(1f - o.AnchorMin.x, o.AnchorMax.y) : o.AnchorMax;
                o.Rect.pivot = mirror ? new Vector2(1f - o.Pivot.x, o.Pivot.y) : o.Pivot;
                // Отступ от края тоже растёт с размером, чтобы большая кнопка не уезжала за экран
                float size = scale * (o.IsStick ? StickExtraScale : 1f);
                Vector2 position = BasePosition(o, scale);
                // Своя раскладка игрока (Настройки → Управление → Расположение кнопок) — сдвиг поверх
                o.Rect.anchoredPosition = (mirror ? new Vector2(-position.x, position.y) : position) + GameSettings.ButtonOffset(o.Rect.name)
                                          + SafeShift(o.Rect);
                o.Rect.localScale = o.Scale * size;
                KeepInside(o.Rect);
            }
            if (group != null)
            {
                group.alpha = opacity;
            }
        }
    }
}
