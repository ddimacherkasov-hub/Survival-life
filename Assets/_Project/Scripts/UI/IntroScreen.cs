using System;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Вступление при новой игре: экраны <see cref="IntroData"/> по очереди — тёмный фон, (картинка), текст проявляется.
    /// Дальше — тап/клик в любом месте, «Дальше», Пробел/Enter, A геймпада. «Пропустить» / Esc — сразу в игру.
    /// </summary>
    public class IntroScreen : MonoBehaviour
    {
        private IntroData data;
        private Action onFinished;
        private int index = -1;
        private float shownAt;
        private bool finished;

        private Image background;
        private Image picture;
        private Image flash;
        private Text text;
        private Text bigText;
        private Button nextButton;
        private InputAction nextAction;
        private InputAction skipAction;

        public static IntroScreen Play(Transform canvas, IntroData data, Action onFinished)
        {
            var go = new GameObject("Intro", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            Stretch((RectTransform)go.transform);
            var intro = go.AddComponent<IntroScreen>();
            intro.data = data;
            intro.onFinished = onFinished;
            intro.Build();
            intro.Next();
            return intro;
        }

        private void Build()
        {
            // Фон ловит тап — «дальше»
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image), typeof(Button));
            bg.transform.SetParent(transform, false);
            Stretch((RectTransform)bg.transform);
            background = bg.GetComponent<Image>();
            background.color = new Color(0.03f, 0.03f, 0.04f, 1f);
            Button tap = bg.GetComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(Next);

            var pic = new GameObject("Picture", typeof(RectTransform), typeof(Image));
            pic.transform.SetParent(transform, false);
            MenuUi.Rect(pic, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1400f, 700f));
            picture = pic.GetComponent<Image>();
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            picture.color = new Color(1f, 1f, 1f, 0f); // без картинки не видно (иначе белый прямоугольник)

            text = MenuUi.Label(transform, "Text", string.Empty, 40, TextAnchor.MiddleCenter, new Vector2(0f, 0f),
                new Vector2(1300f, 600f));
            text.lineSpacing = 1.15f;
            bigText = MenuUi.Label(transform, "BigText", string.Empty, 170, TextAnchor.MiddleCenter, Vector2.zero,
                new Vector2(1600f, 400f));
            bigText.fontStyle = FontStyle.Bold;

            var fl = new GameObject("Flash", typeof(RectTransform), typeof(Image));
            fl.transform.SetParent(transform, false);
            Stretch((RectTransform)fl.transform);
            flash = fl.GetComponent<Image>();
            flash.color = new Color(1f, 0.95f, 0.85f, 0f);
            flash.raycastTarget = false;

            Button skip = MenuUi.Button(transform, "Skip", Loc.Get("ui.intro.skip"), Vector2.zero, new Vector2(300f, 80f),
                Finish, new Color(0.17f, 0.155f, 0.135f), 30);
            MenuUi.Rect(skip.gameObject, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(300f, 80f));
            nextButton = MenuUi.Button(transform, "Next", Loc.Get("ui.intro.next"), Vector2.zero, new Vector2(340f, 90f),
                Next, MenuUi.AccentColor, 34);
            MenuUi.Rect(nextButton.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(340f, 90f));

            nextAction = new InputAction("IntroNext", InputActionType.Button);
            nextAction.AddBinding("<Keyboard>/space");
            nextAction.AddBinding("<Keyboard>/enter");
            nextAction.AddBinding("<Gamepad>/buttonSouth");
            nextAction.Enable();
            skipAction = new InputAction("IntroSkip", InputActionType.Button);
            skipAction.AddBinding("<Keyboard>/escape");
            skipAction.AddBinding("<Gamepad>/start");
            skipAction.Enable();
        }

        private void OnDestroy()
        {
            nextAction?.Dispose();
            skipAction?.Dispose();
        }

        private void Update()
        {
            if (finished)
            {
                return;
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

            float fade = data.fadeTime > 0f ? Mathf.Clamp01((Time.unscaledTime - shownAt) / data.fadeTime) : 1f;
            SetAlpha(text, fade);
            SetAlpha(bigText, fade);
            SetAlpha(picture, picture.sprite != null ? fade : 0f);
            Color f = flash.color;
            f.a = Mathf.MoveTowards(f.a, 0f, Time.unscaledDeltaTime * 2.5f);
            flash.color = f;
        }

        /// <summary>Текст ещё проявляется — показать сразу; иначе — следующий экран (после последнего — в игру).</summary>
        private void Next()
        {
            if (finished)
            {
                return;
            }
            if (index >= 0 && data.fadeTime > 0f && Time.unscaledTime - shownAt < data.fadeTime)
            {
                shownAt = Time.unscaledTime - data.fadeTime;
                return;
            }
            index++;
            if (data == null || index >= data.slides.Count)
            {
                Finish();
                return;
            }
            IntroSlide slide = data.slides[index];
            shownAt = Time.unscaledTime;
            string line = Loc.Get(slide.textKey);
            text.text = slide.big ? string.Empty : line;
            bigText.text = slide.big ? line : string.Empty;
            text.color = slide.textColor;
            bigText.color = slide.textColor;
            picture.sprite = slide.image;
            // С картинкой текст уходит вниз, под неё
            ((RectTransform)text.transform).anchoredPosition = slide.image != null ? new Vector2(0f, -330f) : Vector2.zero;
            if (slide.flash)
            {
                Color f = flash.color;
                f.a = 0.9f;
                flash.color = f;
            }
            MenuUi.SetButtonText(nextButton, Loc.Get(index == data.slides.Count - 1 ? "ui.intro.start" : "ui.intro.next"));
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

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color c = graphic.color;
            c.a = alpha;
            graphic.color = c;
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
