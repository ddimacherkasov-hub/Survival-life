using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Показ комикса <see cref="ComicData"/>: ряд страницы на весь экран, рисунки в нём появляются по одному.
    /// Дальше — тап/клик в любом месте, «Дальше», Пробел/Enter/→, A геймпада. Назад — «Назад», ←, B.
    /// «Пропустить», Esc, Start — сразу до конца. Работает и на паузе (время не игровое).
    /// </summary>
    public class ComicScreen : MonoBehaviour
    {
        private const float Side = 40f;
        private const float Top = 22f;
        private const float Bottom = 122f; // полоса кнопок
        private const float ShakeTime = 0.4f;

        private static Color Ink => new Color(0.09f, 0.075f, 0.065f);
        private static Color Pale => new Color(0.95f, 0.91f, 0.82f);
        private static Color Paper => new Color(0.90f, 0.85f, 0.74f);

        private ComicData data;
        private Action onFinished;
        private int page = -1;
        private int shown;
        private float shownAt;
        private float shakeUntil;
        private bool finished;
        private Vector2 builtFor;

        private Canvas canvas;
        private RectTransform sheet;
        private Vector2 sheetPosition;
        private readonly List<CanvasGroup> panels = new List<CanvasGroup>();
        private Image flash;
        private Button skipButton;
        private Button nextButton;
        private Button backButton;
        private InputAction nextAction;
        private InputAction backAction;
        private InputAction skipAction;

        public static ComicScreen Play(Transform canvas, ComicData data, Action onFinished)
        {
            var go = new GameObject("Comic", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var comic = go.AddComponent<ComicScreen>();
            comic.canvas = canvas.GetComponentInParent<Canvas>().rootCanvas;
            comic.data = data;
            comic.onFinished = onFinished;
            comic.Build();
            comic.Next();
            return comic;
        }

        private void Build()
        {
            // Фон ловит тап — «дальше»
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image), typeof(Button));
            bg.transform.SetParent(transform, false);
            Stretch((RectTransform)bg.transform);
            bg.GetComponent<Image>().color = new Color(0.045f, 0.04f, 0.036f, 1f);
            Button tap = bg.GetComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(Next);

            var fl = new GameObject("Flash", typeof(RectTransform), typeof(Image));
            fl.transform.SetParent(transform, false);
            Stretch((RectTransform)fl.transform);
            flash = fl.GetComponent<Image>();
            flash.color = new Color(1f, 0.95f, 0.85f, 0f);
            flash.raycastTarget = false;

            skipButton = MenuUi.Button(transform, "Skip", Loc.Get("ui.intro.skip"), Vector2.zero, new Vector2(300f, 84f),
                Finish, new Color(0.17f, 0.155f, 0.135f), 30);
            nextButton = MenuUi.Button(transform, "Next", Loc.Get("ui.intro.next"), Vector2.zero, new Vector2(340f, 84f),
                Next, MenuUi.AccentColor, 34);
            backButton = MenuUi.Button(transform, "Back", Loc.Get("ui.comic.back"), Vector2.zero, new Vector2(240f, 84f),
                Back, null, 30);

            nextAction = Bind("ComicNext", "<Keyboard>/space", "<Keyboard>/enter", "<Keyboard>/rightArrow", "<Gamepad>/buttonSouth");
            backAction = Bind("ComicBack", "<Keyboard>/leftArrow", "<Gamepad>/buttonEast");
            skipAction = Bind("ComicSkip", "<Keyboard>/escape", "<Gamepad>/start");
        }

        private static InputAction Bind(string name, params string[] paths)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (string path in paths)
            {
                action.AddBinding(path);
            }
            action.Enable();
            return action;
        }

        private void OnDestroy()
        {
            nextAction?.Dispose();
            backAction?.Dispose();
            skipAction?.Dispose();
        }

        private void Update()
        {
            if (finished)
            {
                return;
            }
            // Нажатая мышью кнопка осталась бы выбранной, и Enter сработал бы дважды
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
            if (skipAction.WasPressedThisFrame())
            {
                Finish();
                return;
            }
            if (nextAction.WasPressedThisFrame())
            {
                Next();
            }
            else if (backAction.WasPressedThisFrame())
            {
                Back();
            }
            if (finished)
            {
                return;
            }
            if (((RectTransform)canvas.transform).rect.size != builtFor)
            {
                Open(page, shown); // телефон повернули или окно растянули
            }

            float fade = data.fadeTime > 0f ? Mathf.Clamp01((Time.unscaledTime - shownAt) / data.fadeTime) : 1f;
            CanvasGroup last = panels[shown - 1];
            last.alpha = fade;
            last.transform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, Mathf.SmoothStep(0f, 1f, fade));
            Color f = flash.color;
            f.a = Mathf.MoveTowards(f.a, 0f, Time.unscaledDeltaTime * 2.5f);
            flash.color = f;
            float shake = Mathf.Max(0f, shakeUntil - Time.unscaledTime) / ShakeTime;
            sheet.anchoredPosition = sheetPosition + UnityEngine.Random.insideUnitCircle * (16f * shake * shake);
        }

        /// <summary>Рисунок ещё проявляется — показать сразу; иначе следующий рисунок, следующий экран, конец.</summary>
        private void Next()
        {
            if (finished)
            {
                return;
            }
            if (page >= 0 && Time.unscaledTime - shownAt < data.fadeTime)
            {
                shownAt = Time.unscaledTime - data.fadeTime;
                return;
            }
            if (page >= 0 && shown < panels.Count)
            {
                panels[shown - 1].alpha = 1f;
                panels[shown - 1].transform.localScale = Vector3.one;
                shown++;
            }
            else if (page + 1 >= data.pages.Count)
            {
                Finish();
                return;
            }
            else
            {
                Open(page + 1, 1);
            }
            shownAt = Time.unscaledTime;
            ComicPanel panel = data.pages[page].panels[shown - 1];
            if (panel.flash)
            {
                Color f = flash.color;
                f.a = 0.9f;
                flash.color = f;
            }
            if (panel.shake && GameSettings.CameraShake)
            {
                shakeUntil = Time.unscaledTime + ShakeTime;
            }
            Buttons();
        }

        private void Back()
        {
            if (finished || page <= 0)
            {
                return;
            }
            Open(page - 1, data.pages[page - 1].panels.Count);
            shownAt = Time.unscaledTime - data.fadeTime;
            Buttons();
        }

        private void Buttons()
        {
            bool last = page == data.pages.Count - 1 && shown == panels.Count;
            MenuUi.SetButtonText(nextButton, Loc.Get(last ? data.lastButtonKey : "ui.intro.next"));
            backButton.gameObject.SetActive(page > 0);
        }

        private void Finish()
        {
            if (finished)
            {
                return;
            }
            finished = true;
            onFinished?.Invoke();
        }

        // ---------- Экран комикса ----------

        private void Open(int number, int visible)
        {
            page = number;
            shown = visible;
            if (sheet != null)
            {
                Destroy(sheet.gameObject);
            }
            panels.Clear();

            ComicPage source = data.pages[page];
            // Экран стоит по центру, а не растянут: иначе вырез телефона его сдвинул бы ещё и UiSafeArea
            builtFor = ((RectTransform)canvas.transform).rect.size;
            MenuUi.Rect(gameObject, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, builtFor);
            Vector4 inset = UiSafeArea.Inset(canvas);
            Vector2 left = Vector2.zero, right = new Vector2(1f, 0f);
            MenuUi.Rect(skipButton.gameObject, left, left, new Vector2(Side + inset.x, 18f), new Vector2(300f, 84f));
            MenuUi.Rect(nextButton.gameObject, right, right, new Vector2(-Side - inset.y, 18f), new Vector2(340f, 84f));
            MenuUi.Rect(backButton.gameObject, right, right, new Vector2(-Side - inset.y - 364f, 18f), new Vector2(240f, 84f));

            float width = builtFor.x - 2f * Mathf.Max(Side, Mathf.Max(inset.x, inset.y) + 12f);
            float height = builtFor.y - Top - inset.w - Bottom;
            float scale = Mathf.Min(width / source.size.x, height / source.size.y);
            sheetPosition = new Vector2(0f, (Bottom - Top - inset.w) * 0.5f);
            sheet = Child(transform, "Sheet");
            MenuUi.Rect(sheet.gameObject, Vector2.one * 0.5f, Vector2.one * 0.5f, sheetPosition, source.size * scale);
            sheet.SetSiblingIndex(1); // над фоном, под вспышкой и кнопками
            foreach (ComicPanel panel in source.panels)
            {
                panels.Add(Panel(panel, scale));
            }
            for (int i = 0; i < panels.Count; i++)
            {
                panels[i].alpha = i < shown ? 1f : 0f;
            }
        }

        private CanvasGroup Panel(ComicPanel panel, float scale)
        {
            RectTransform root = Child(sheet, "Picture");
            Place(root, panel.box, scale, true);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; // тап ловит фон
            Edge(root, Paper, 7f);
            Edge(root, Ink, 3f);
            RectTransform art = Child(root, "Art");
            Stretch(art);
            art.gameObject.AddComponent<RawImage>().texture = panel.image;
            foreach (ComicPatch patch in panel.patches)
            {
                if (patch.language == Loc.ArtLanguage)
                {
                    RectTransform piece = Child(root, "Patch");
                    Place(piece, patch.box, scale, false);
                    piece.gameObject.AddComponent<RawImage>().texture = patch.image;
                }
            }
            foreach (ComicText text in panel.texts)
            {
                if (string.IsNullOrEmpty(text.language) || text.language == Loc.ArtLanguage)
                {
                    Letter(root, text, scale);
                }
            }
            return group;
        }

        private static void Letter(RectTransform root, ComicText source, float scale)
        {
            RectTransform rect = Child(root, "Text");
            Place(rect, source.box, scale, true);
            rect.localRotation = Quaternion.Euler(0f, 0f, source.angle);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = source.kind == ComicTextKind.Shout ? UiSkin.Heavy : UiSkin.Body;
            text.color = source.light ? Pale : Ink;
            text.alignment = source.left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow; // строки разбиты в тексте, как на странице
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.fontSize = Mathf.RoundToInt(source.size * scale);
            text.text = Loc.Get(source.key);
            // Перевод бывает длиннее места на рисунке; у круглого пузыря буквам нужен запас до края
            bool plate = source.kind == ComicTextKind.Caption;
            text.lineSpacing = plate ? 0.95f : 0.88f;
            float fit = Mathf.Min(1f, Mathf.Min(rect.sizeDelta.x * (plate ? 1f : 0.95f) / Mathf.Max(1f, text.preferredWidth),
                rect.sizeDelta.y * (plate ? 1.2f : 1.05f) / Mathf.Max(1f, text.preferredHeight)));
            text.fontSize = Mathf.FloorToInt(text.fontSize * fit);
            UiText.Track(text);
        }

        private static void Edge(RectTransform root, Color color, float width)
        {
            RectTransform rect = Child(root, "Edge");
            Stretch(rect);
            rect.offsetMin = -Vector2.one * width;
            rect.offsetMax = Vector2.one * width;
            rect.gameObject.AddComponent<RawImage>().color = color;
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Рамка в пикселях страницы от левого верхнего угла → место внутри родителя.</summary>
        private static void Place(RectTransform rect, Rect box, float scale, bool centered)
        {
            Vector2 size = box.size * scale;
            Vector2 pivot = centered ? Vector2.one * 0.5f : new Vector2(0f, 1f);
            MenuUi.Rect(rect.gameObject, new Vector2(0f, 1f), pivot,
                new Vector2(box.x * scale + size.x * pivot.x, -box.y * scale - size.y * (1f - pivot.y)), size);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
