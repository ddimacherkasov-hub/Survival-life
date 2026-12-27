using System;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Вид обучения, общий для базы (<see cref="TutorialGuide"/>) и рейда (<see cref="RaidTutorial"/>):
    /// табличка «Задача» сверху, рамка со стрелкой у нужной кнопки, стрелка над местом или рядом с героем, если место далеко.
    /// Задача висит, пока её не выполнят, потом на секунду зеленеет. «Пропустить» — этот шаг или всё обучение.
    /// Какой сейчас шаг, решают сами обучения; здесь только показ. Строится кодом, сцены пересоздавать не нужно.
    /// </summary>
    public class TutorialBanner : MonoBehaviour, IEscapeWindow
    {
        private const float Width = 840f, Height = 132f, CompactHeight = 84f;
        private const float BadgeSize = 92f, SkipWidth = 150f;
        private const float DoneSeconds = 1.3f;
        private const float SpotSeconds = 2.4f, SpotEvery = 20f, SpotPause = 5f, SpotAlpha = 0.6f;
        private const float BelowTarget = 170f;  // стрелка под целью: ниже её на высоту ящика
        private const float OrbitRadius = 250f;
        private const float ReadWidth = 360f, ReadHeight = 78f;
        private const float ReadDelay = 0.4f;   // нажатие, которым стреляли, не закрывает подсказку
        private const float ReadShade = 0.4f;
        private const string DoneSound = "quest_done";

        private static Color PlateColor => new Color(0.12f, 0.13f, 0.15f, 1f);
        private static Color PaintColor => new Color(1f, 0.78f, 0.16f);
        private static Color DoneColor => new Color(0.36f, 0.72f, 0.26f);
        private static Color InkColor => new Color(0.1f, 0.07f, 0.03f);

        private RectTransform layer;
        private RectTransform plate;
        private Image badge;
        private Text badgeText;
        private TutorialShape badgeCheck;
        private Text taskText;
        private Text hintText;
        private Button skipButton;
        private Button readButton;
        private Curtain curtain;
        private float readAt;
        private bool reading;
        private RectTransform frame;
        private CanvasGroup frameGroup;
        private TutorialShape arrow;
        private Text distance;
        private readonly RectTransform[] shade = new RectTransform[4];
        private CanvasGroup shadeGroup;
        private GameObject dialog;

        private readonly Vector3[] corners = new Vector3[4];
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private PointerEventData pointer;
        private float nextWindows;
        private float leftEdge;
        private float rightEdge;
        private float top;
        private bool shown;
        private bool compact;
        private float extra; // на сколько табличка выросла
        private string fitted;
        private float doneUntil;
        private float appearedAt;
        private RectTransform ui;
        private Vector3? world;
        private Transform hero;
        private float spotAt = -100f;
        private Vector2 arrowSide;
        private bool uiReachable;
        private float nextReach;
        private float savedTimeScale;

        /// <summary>«Пропустить этот шаг».</summary>
        public event Action StepSkipped;
        /// <summary>«Пропустить всё обучение».</summary>
        public event Action AllSkipped;

        /// <summary>Подсказку прочитали: «Понятно», Enter или сама подсвеченная кнопка.</summary>
        public event Action ReadDone;

        /// <summary>
        /// Подсказку читают: под табличкой кнопка «Понятно», остальное темнеет и не нажимается. Остановить игру — дело обучения.
        /// </summary>
        public bool Reading
        {
            get => reading;
            set
            {
                if (reading != value)
                {
                    reading = value;
                    readAt = Time.unscaledTime;
                }
            }
        }

        /// <summary>Затемнять всё, кроме нужной кнопки (на базе и в рюкзаке; в бою — нет).</summary>
        public bool Spotlight { get; set; }
        /// <summary>Длинной подсказке («зачем» и подробности) табличка растёт вниз, а не ужимает буквы. На базе; в бою — нет.</summary>
        public bool Grow { get; set; }
        /// <summary>Табличка у нижнего края (рюкзак рейда: сверху у него кнопки).</summary>
        public bool Low { get; set; }

        /// <summary>Табличка видна (для соседей: строка цели и плашки уступают ей место).</summary>
        public bool Visible => plate != null && plate.gameObject.activeSelf;
        /// <summary>Идёт секунда «Готово».</summary>
        public bool Celebrating => Time.unscaledTime < doneUntil;
        public bool DialogOpen => dialog != null;
        public string Task => taskText.text;
        public string Hint => hintText.text;
        /// <summary>Нижний край таблички от верха холста.</summary>
        public float Bottom => top + Height + extra + (Reading ? ReadHeight + 10f : 0f);

        bool IEscapeWindow.IsOpen => DialogOpen;
        void IEscapeWindow.Escape() => CloseDialog();

        /// <summary>left, right — сколько занято у краёв экрана сверху (часы, здоровье, пауза), top — отступ от верха.</summary>
        public static TutorialBanner Create(Transform parent, int order, float left, float right, float top, Transform hero)
        {
            Canvas canvas = MenuUi.CreateCanvas(parent, "TutorialCanvas", order);
            var banner = canvas.gameObject.AddComponent<TutorialBanner>();
            banner.layer = (RectTransform)canvas.transform;
            banner.leftEdge = left;
            banner.rightEdge = right;
            banner.top = top;
            banner.hero = hero;
            banner.Build();
            banner.Hide();
            return banner;
        }

        // ---------- Для обучений ----------

        /// <summary>Показать задачу. key — клавиша на жёлтой плашке (ПК), пусто — восклицательный знак.</summary>
        public void Show(string task, string hint, string key)
        {
            if (Celebrating)
            {
                return;
            }
            if (!shown || taskText.text != task)
            {
                appearedAt = Time.unscaledTime;
            }
            shown = true;
            plate.gameObject.SetActive(true);
            badge.color = PaintColor;
            badgeCheck.enabled = false;
            badgeText.enabled = true;
            Set(badgeText, string.IsNullOrEmpty(key) ? "!" : key);
            Set(taskText, task);
            Set(hintText, hint);
            taskText.color = MenuUi.TitleColor;
            skipButton.gameObject.SetActive(true);
        }

        /// <summary>Куда показывать: кнопка на экране или место в мире (можно ничего).</summary>
        public void Point(RectTransform button, Vector3? place, Vector2 side = default)
        {
            arrowSide = side;
            if (button != ui)
            {
                ui = button;
                nextReach = 0f;
                if (button != null)
                {
                    ScrollTo(button);
                    if (Time.unscaledTime - spotAt > SpotPause)
                    {
                        spotAt = Time.unscaledTime;
                    }
                }
            }
            world = place;
        }

        /// <summary>Долго не выходит: ещё раз затемнить всё вокруг нужной кнопки.</summary>
        public void Remind() => spotAt = Time.unscaledTime;

        /// <summary>Шаг сделан: табличка на секунду зеленеет.</summary>
        public void Celebrate(string task = null)
        {
            if (!string.IsNullOrEmpty(task))
            {
                Set(taskText, task);
            }
            if (!shown || !Visible)
            {
                return;
            }
            doneUntil = Time.unscaledTime + DoneSeconds;
            badge.color = DoneColor;
            badgeCheck.enabled = true;
            badgeText.enabled = false;
            taskText.color = new Color(0.72f, 0.95f, 0.56f);
            Set(hintText, Loc.Get("ui.tutorial.done"));
            skipButton.gameObject.SetActive(false);
            Point(null, null);
            SoundPlayer.PlayUi(DoneSound);
        }

        public void Hide()
        {
            shown = false;
            doneUntil = 0f;
            Reading = false;
            readButton.gameObject.SetActive(false);
            curtain.gameObject.SetActive(false);
            Point(null, null);
            plate.gameObject.SetActive(false);
            frame.gameObject.SetActive(false);
            arrow.gameObject.SetActive(false);
            distance.enabled = false;
            shadeGroup.gameObject.SetActive(false);
        }

        // ---------- Каждый кадр ----------

        private void LateUpdate()
        {
            if (!Visible)
            {
                return;
            }
            PlacePlate();
            bool read = Reading && !DialogOpen;
            readButton.gameObject.SetActive(read);
            curtain.gameObject.SetActive(read);
            if (read && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
            {
                Read();
            }
            bool button = ui != null && ui.gameObject.activeInHierarchy && !DialogOpen && Reachable();
            frame.gameObject.SetActive(button);
            arrow.gameObject.SetActive(false);
            if (button)
            {
                PlaceFrame();
            }
            else
            {
                shadeGroup.gameObject.SetActive(read);
                if (read)
                {
                    shadeGroup.alpha = ReadShade;
                    Rect full = layer.rect;
                    Cover(shade[0], full.xMin, full.yMin, full.xMax, full.yMax);
                    for (int i = 1; i < shade.Length; i++)
                    {
                        Cover(shade[i], 0f, 0f, 0f, 0f);
                    }
                }
                if (world.HasValue && !DialogOpen)
                {
                    PlaceArrow(world.Value);
                }
            }
        }

        /// <summary>Сверху по центру между соседями; окно достаёт до таблички — она сжимается в строку у самого края.</summary>
        private void PlacePlate()
        {
            float full = layer.rect.width;
            float width = Mathf.Min(Width, full - leftEdge - rightEdge);
            float x = Mathf.Clamp(full * 0.5f, leftEdge + width * 0.5f, full - rightEdge - width * 0.5f);
            if (Time.unscaledTime >= nextWindows)
            {
                nextWindows = Time.unscaledTime + 0.2f;
                bool tight = Low || WindowAbove(top + Height + extra);
                if (tight != compact)
                {
                    compact = tight;
                    Arrange(width);
                }
            }
            if (!Mathf.Approximately(plate.sizeDelta.x, width) || fitted != hintText.text)
            {
                Arrange(width);
            }
            // Новая задача приезжает сверху и чуть подпрыгивает
            float t = Mathf.Clamp01((Time.unscaledTime - appearedAt) / 0.45f);
            float drop = (1f - t) * (1f - t) * Mathf.Cos(t * 7f) * 170f;
            // Внизу — выезжает снизу, сверху — сверху
            float y = Low ? CompactHeight - layer.rect.height + 14f - drop : -(compact ? 4f : top) + drop;
            plate.anchoredPosition = new Vector2(Low ? 0f : x - full * 0.5f, y);
            float pulse = Celebrating ? 0f : Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 3.2f));
            badge.rectTransform.localScale = Vector3.one * (1f + 0.07f * pulse);
        }

        private void Arrange(float width)
        {
            float size = compact ? 64f : BadgeSize;
            float textWidth = width - 40f - size - 20f - SkipWidth - 16f;
            fitted = hintText.text;
            extra = Grow ? Mathf.Clamp(HintHeight(textWidth) - 62f, 0f, 150f) : 0f;
            float height = compact ? CompactHeight : Height + extra;
            plate.sizeDelta = new Vector2(width, height);
            float left = -width * 0.5f + 20f;
            badge.rectTransform.sizeDelta = new Vector2(size, size);
            badge.rectTransform.anchoredPosition = new Vector2(left + size * 0.5f, 0f);
            badgeText.rectTransform.sizeDelta = new Vector2(size - 14f, size - 14f);
            badgeCheck.rectTransform.sizeDelta = new Vector2(size * 0.6f, size * 0.6f);
            float textLeft = left + size + 20f;
            float middle = textLeft + textWidth * 0.5f;
            Fit(taskText, middle, compact ? 0f : height * 0.5f - 35f, textWidth, compact ? 60f : 50f);
            Fit(hintText, middle, height * 0.5f - 61f - (62f + extra) * 0.5f, textWidth, 62f + extra);
            hintText.enabled = !compact;
            ((RectTransform)readButton.transform).anchoredPosition = new Vector2(0f, -(height + ReadHeight) * 0.5f - 6f);
            ((RectTransform)skipButton.transform).anchoredPosition = new Vector2(width * 0.5f - 20f - SkipWidth * 0.5f, 0f);
        }

        /// <summary>Высота подсказки обычными буквами, без ужимания.</summary>
        private float HintHeight(float width)
        {
            TextGenerationSettings settings = hintText.GetGenerationSettings(new Vector2(width, 0f));
            settings.resizeTextForBestFit = false;
            settings.fontSize = hintText.resizeTextMaxSize;
            settings.generateOutOfBounds = true;
            return hintText.cachedTextGeneratorForLayout.GetPreferredHeight(hintText.text, settings) / hintText.pixelsPerUnit + 6f;
        }

        private static void Fit(Text text, float x, float y, float width, float height)
        {
            text.rectTransform.anchoredPosition = new Vector2(x, y);
            text.rectTransform.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Есть открытое окно, верх которого (с табличкой названия) выше <paramref name="line"/> (в единицах холста от верха).</summary>
        private bool WindowAbove(float line)
        {
            foreach (UiWindowFit window in FindObjectsByType<UiWindowFit>())
            {
                if (window.transform.IsChildOf(layer))
                {
                    continue;
                }
                Rect rect = Local((RectTransform)window.transform);
                Rect mine = Local(plate);
                if (rect.width > 1f && layer.rect.yMax - rect.yMax - window.Above * window.transform.localScale.y < line && rect.xMin < mine.xMax && rect.xMax > mine.xMin)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Прямоугольник кнопки в координатах слоя обучения (все холсты — поверх экрана).</summary>
        private Rect Local(RectTransform rect)
        {
            rect.GetWorldCorners(corners);
            Vector2 min = layer.InverseTransformPoint(corners[0]);
            Vector2 max = layer.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // ---------- Кнопка ----------

        /// <summary>Кнопку не закрыло окно: иначе рамка мигала бы поверх чужого окна.</summary>
        private bool Reachable()
        {
            if (Reading)
            {
                return true; // её закрывает только сама шторка подсказки
            }
            if (Time.unscaledTime < nextReach)
            {
                return uiReachable;
            }
            nextReach = Time.unscaledTime + 0.15f;
            Graphic graphic = ui.GetComponentInChildren<Graphic>();
            EventSystem events = EventSystem.current;
            if (events == null || graphic == null || !graphic.raycastTarget)
            {
                return uiReachable = true;
            }
            pointer ??= new PointerEventData(events);
            ui.GetWorldCorners(corners);
            pointer.position = (corners[0] + corners[2]) * 0.5f;
            events.RaycastAll(pointer, hits);
            return uiReachable = hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(ui);
        }

        private void PlaceFrame()
        {
            Rect rect = Local(ui);
            float wave = Mathf.Sin(Time.unscaledTime * 5f);
            float pad = 9f + 4f * wave;
            frame.anchoredPosition = rect.center;
            frame.sizeDelta = rect.size + Vector2.one * pad * 2f;
            frameGroup.alpha = 0.75f + 0.25f * wave;

            // Стрелка — с той стороны, где есть место; у мелких клеток соседи по бокам, поэтому сверху
            Rect full = layer.rect;
            const float room = 120f;
            Vector2 side = arrowSide != Vector2.zero ? arrowSide : rect.width < 130f && rect.center.y < full.yMax * 0.5f ? Vector2.up
                : full.xMax - rect.xMax > room && rect.center.x > full.width * 0.1f ? Vector2.right
                : rect.xMin - full.xMin > room && rect.center.x > 0f ? Vector2.left
                : full.yMax - rect.yMax > room ? Vector2.up
                : rect.xMin - full.xMin > room ? Vector2.left : Vector2.down;
            float away = 52f + 14f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f));
            Vector2 at = rect.center + Vector2.Scale(side, rect.size * 0.5f) + side * away;
            ShowArrow(at, -side, 66f);
            distance.enabled = false;
            Shade(rect);
        }

        /// <summary>Новая кнопка — всё вокруг темнеет на пару секунд. Долго не нажимают — ещё раз.</summary>
        private void Shade(Rect hole)
        {
            float since = Time.unscaledTime - spotAt;
            if (since > SpotEvery)
            {
                spotAt = Time.unscaledTime;
                since = 0f;
            }
            float alpha = Reading ? SpotAlpha : !Spotlight ? 0f : SpotAlpha * Mathf.Min(Mathf.Clamp01(since / 0.25f), Mathf.Clamp01((SpotSeconds - since) / 0.6f));
            shadeGroup.gameObject.SetActive(alpha > 0.01f);
            if (alpha <= 0.01f)
            {
                return;
            }
            shadeGroup.alpha = alpha;
            Rect full = layer.rect;
            const float pad = 10f;
            float left = hole.xMin - pad, right = hole.xMax + pad, low = hole.yMin - pad, high = hole.yMax + pad;
            Cover(shade[0], full.xMin, full.yMin, left, full.yMax);
            Cover(shade[1], right, full.yMin, full.xMax, full.yMax);
            Cover(shade[2], left, high, right, full.yMax);
            Cover(shade[3], left, full.yMin, right, low);
        }

        private static void Cover(RectTransform rect, float left, float low, float right, float high)
        {
            rect.anchoredPosition = new Vector2((left + right) * 0.5f, (low + high) * 0.5f);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, right - left), Mathf.Max(0f, high - low));
        }

        /// <summary>Нужная строка списка могла уехать за край — подкрутить список к ней.</summary>
        private static void ScrollTo(RectTransform target)
        {
            ScrollRect scroll = target.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null || !target.IsChildOf(scroll.content))
            {
                return;
            }
            Canvas.ForceUpdateCanvases();
            RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(view, target);
            float shift = bounds.max.y > view.rect.yMax ? view.rect.yMax - bounds.max.y - 8f
                : bounds.min.y < view.rect.yMin ? view.rect.yMin - bounds.min.y + 8f : 0f;
            if (scroll.vertical && !Mathf.Approximately(shift, 0f))
            {
                scroll.StopMovement();
                scroll.content.anchoredPosition += new Vector2(0f, shift);
            }
        }

        // ---------- Место в мире ----------

        private void PlaceArrow(Vector3 place)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }
            Vector3 screen = cam.WorldToScreenPoint(place);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out Vector2 local);
            Rect full = layer.rect;
            float bounce = 14f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f));
            float ceiling = full.yMax - Bottom; // низ таблички
            bool visible = screen.z > 0f && local.x > full.xMin + 70f && local.x < full.xMax - 70f
                           && local.y > full.yMin + 60f && local.y < ceiling;
            if (visible || hero == null)
            {
                // Под самой табличкой сверху не помещается — тогда снизу
                bool above = local.y < ceiling - 112f;
                ShowArrow(local + (above ? Vector2.up * (54f + bounce) : Vector2.down * (BelowTarget + bounce)),
                    above ? Vector2.down : Vector2.up, 88f);
                distance.enabled = false;
                return;
            }
            // Далеко: стрелка ходит вокруг героя и показывает, в какую сторону идти. Направление — по двум точкам у ног:
            // сама цель может быть за спиной камеры
            Vector3 flat = place - hero.position;
            flat.y = 0f;
            Vector2 from = cam.WorldToScreenPoint(hero.position + Vector3.up);
            Vector2 to = cam.WorldToScreenPoint(hero.position + Vector3.up + flat.normalized * 2f);
            Vector2 direction = to - from;
            if (direction.sqrMagnitude < 0.01f)
            {
                return;
            }
            direction.Normalize();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, from, null, out Vector2 center);
            float radius = OrbitRadius;
            if (direction.y > 0.1f)
            {
                radius = Mathf.Clamp((ceiling - 70f - center.y) / direction.y, 130f, OrbitRadius); // не залезать на табличку
            }
            Vector2 at = center + direction * (radius + bounce);
            Vector2 text = center + direction * (radius - 78f);
            if (Reading && at.y > ceiling - 60f)
            {
                // Над героем кнопка «Понятно» — стрелка сбоку от него
                at = new Vector2(center.x + (direction.x < 0f ? -130f : 130f), Mathf.Min(center.y, ceiling - 70f)) + direction * bounce;
                text = at + Vector2.down * 72f;
            }
            ShowArrow(at, direction, 88f);
            distance.enabled = true;
            distance.rectTransform.anchoredPosition = text;
            Set(distance, Loc.Format("ui.tutorial.meters", Mathf.RoundToInt(flat.magnitude)));
        }

        private void ShowArrow(Vector2 at, Vector2 direction, float size)
        {
            arrow.gameObject.SetActive(true);
            RectTransform rect = arrow.rectTransform;
            rect.anchoredPosition = at;
            rect.sizeDelta = new Vector2(size, size);
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f);
        }

        // ---------- «Понятно» ----------

        private void Read()
        {
            if (Reading && !DialogOpen && Time.unscaledTime - readAt >= ReadDelay)
            {
                ReadDone?.Invoke();
            }
        }

        /// <summary>Нажали мимо таблички: показанную кнопку — значит, поняли, остальное не считается.</summary>
        private void OnCurtain(Vector2 at)
        {
            if (ui != null && RectTransformUtility.RectangleContainsScreenPoint(ui, at, null))
            {
                Read();
            }
        }

        /// <summary>Ловит нажатия, пока подсказку читают: игра под ней стоит.</summary>
        private class Curtain : MonoBehaviour, IPointerDownHandler
        {
            public Action<Vector2> Pressed;

            public void OnPointerDown(PointerEventData data) => Pressed?.Invoke(data.position);
        }

        // ---------- «Пропустить» ----------

        private void OpenDialog()
        {
            if (DialogOpen)
            {
                return;
            }
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f; // в рейде зомби не ждут, пока игрок читает
            dialog = new GameObject("SkipDialog", typeof(RectTransform));
            dialog.transform.SetParent(layer, false);
            Stretch((RectTransform)dialog.transform);
            MenuUi.Dim(dialog.transform, 0.7f);
            GameObject panel = MenuUi.Panel(dialog.transform, "Panel", new Vector2(980f, 560f));
            MenuUi.Label(panel.transform, "Message", Loc.Get("ui.tutorial.skip_question"), 34, TextAnchor.MiddleCenter,
                new Vector2(0f, 175f), new Vector2(860f, 150f));
            var size = new Vector2(760f, 92f);
            MenuUi.Button(panel.transform, "Continue", Loc.Get("ui.tutorial.continue"), new Vector2(0f, 40f), size,
                CloseDialog, new Color(0.24f, 0.44f, 0.22f), 36);
            MenuUi.Button(panel.transform, "SkipStep", Loc.Get("ui.tutorial.skip_step"), new Vector2(0f, -70f), size, () =>
            {
                CloseDialog();
                StepSkipped?.Invoke();
            }, null, 36);
            MenuUi.Button(panel.transform, "SkipAll", Loc.Get("ui.tutorial.skip_all"), new Vector2(0f, -180f), size, () =>
            {
                CloseDialog();
                AllSkipped?.Invoke();
            }, MenuUi.DangerColor, 36);
        }

        private void CloseDialog()
        {
            if (!DialogOpen)
            {
                return;
            }
            Destroy(dialog);
            dialog = null;
            Time.timeScale = savedTimeScale;
        }

        private void OnDestroy()
        {
            if (DialogOpen)
            {
                Time.timeScale = savedTimeScale; // сцену сменили под открытым вопросом
            }
        }

        // ---------- Построение ----------

        private void Build()
        {
            var shadeRoot = new GameObject("Shade", typeof(RectTransform), typeof(CanvasGroup));
            shadeRoot.transform.SetParent(layer, false);
            Stretch((RectTransform)shadeRoot.transform);
            shadeGroup = shadeRoot.GetComponent<CanvasGroup>();
            shadeGroup.blocksRaycasts = false;
            shadeGroup.interactable = false;
            for (int i = 0; i < shade.Length; i++)
            {
                shade[i] = Bar(shadeRoot.transform, "Shade_" + i, Color.black);
            }

            var curtainGo = new GameObject("Curtain", typeof(RectTransform), typeof(Image));
            curtainGo.transform.SetParent(layer, false);
            Stretch((RectTransform)curtainGo.transform);
            curtainGo.GetComponent<Image>().color = Color.clear;
            curtain = curtainGo.AddComponent<Curtain>();
            curtain.Pressed = OnCurtain;

            GameObject body = MenuUi.Panel(layer, "TutorialTask", new Vector2(Width, Height));
            DestroyImmediate(body.GetComponent<UiWindowFit>()); // это не окно, место выбираем сами
            plate = MenuUi.Rect(body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Width, Height));
            var back = body.GetComponent<Image>();
            back.color = PlateColor;
            back.raycastTarget = false;
            UiSkin.Set(back, UiPlate.Kind.Card, 7f, true);

            var badgeGo = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(plate, false);
            badge = badgeGo.GetComponent<Image>();
            badge.color = PaintColor;
            badge.raycastTarget = false;
            UiSkin.Set(badge, UiPlate.Kind.Button, 9f, false);
            badgeText = MenuUi.Label(badge.transform, "Key", "!", 58, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, InkColor);
            badgeText.font = UiSkin.Heavy;
            Best(badgeText, 16, 58);
            badgeCheck = Shape(badge.transform, "Check", TutorialShape.Kind.Check, 4f, Color.white);

            taskText = MenuUi.Heading(plate, "Task", string.Empty, 38, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, MenuUi.TitleColor);
            Best(taskText, 22, 38);
            hintText = MenuUi.Label(plate, "Hint", string.Empty, 25, TextAnchor.UpperLeft, Vector2.zero, Vector2.one);
            hintText.lineSpacing = 0.95f;
            Best(hintText, 17, 25);
            skipButton = MenuUi.Button(plate, "SkipButton", Loc.Get("ui.tutorial.skip"), Vector2.zero, new Vector2(SkipWidth, 56f),
                OpenDialog, new Color(0.27f, 0.27f, 0.27f), 22);
            // Пробел в рейде — огонь: выбранная кнопка не должна нажиматься от него
            skipButton.navigation = new Navigation { mode = Navigation.Mode.None };
            readButton = MenuUi.Button(plate, "ReadButton", Loc.Get("ui.tutorial.read"), Vector2.zero, new Vector2(ReadWidth, ReadHeight),
                Read, new Color(0.24f, 0.5f, 0.2f), 34);
            readButton.navigation = new Navigation { mode = Navigation.Mode.None };
            Arrange(Width);

            var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(CanvasGroup));
            frameGo.transform.SetParent(layer, false);
            frame = (RectTransform)frameGo.transform;
            frameGroup = frameGo.GetComponent<CanvasGroup>();
            frameGroup.blocksRaycasts = false;
            frameGroup.interactable = false;
            FrameLines(InkColor, 13f);
            FrameLines(PaintColor, 7f);

            distance = MenuUi.Heading(layer, "Distance", string.Empty, 30, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(160f, 44f), PaintColor);
            arrow = Shape(layer, "Arrow", TutorialShape.Kind.Arrow, 6f, PaintColor);
            distance.transform.SetAsLastSibling();
        }

        private void FrameLines(Color color, float thickness)
        {
            for (int i = 0; i < 4; i++)
            {
                bool wide = i < 2;
                float end = i % 2;
                RectTransform rect = Bar(frame, (wide ? "Row_" : "Side_") + i, color);
                rect.anchorMin = wide ? new Vector2(0f, end) : new Vector2(end, 0f);
                rect.anchorMax = wide ? new Vector2(1f, end) : new Vector2(end, 1f);
                rect.sizeDelta = wide ? new Vector2(thickness, thickness) : new Vector2(thickness, -thickness);
            }
        }

        private static RectTransform Bar(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        private static TutorialShape Shape(Transform parent, string name, TutorialShape.Kind kind, float outline, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TutorialShape));
            go.transform.SetParent(parent, false);
            var shape = go.GetComponent<TutorialShape>();
            shape.color = color;
            shape.Setup(kind, outline);
            return shape;
        }

        private static void Best(Text text, int min, int max)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = min;
            text.resizeTextMaxSize = max;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Set(Text text, string value)
        {
            if (text.text != value)
            {
                text.text = value;
            }
        }
    }
}
