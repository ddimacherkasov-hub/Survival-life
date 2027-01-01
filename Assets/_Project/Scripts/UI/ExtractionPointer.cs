using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Стрелка у края экрана, указывающая на ближайший выход, с расстоянием («ВЫХОД 42 м»).
    /// Прячется, когда зона и так видна на экране.
    /// </summary>
    public class ExtractionPointer : MonoBehaviour
    {
        [SerializeField] private RectTransform arrow;
        [SerializeField] private Text label;
        [Tooltip("Отступ от края экрана в пикселях")]
        [SerializeField] private float edgeMargin = 90f;
        [Tooltip("Отступ снизу (доля высоты экрана): там ячейки оружия")]
        [SerializeField] private float bottomMargin = 0.2f;
        [Tooltip("Исходная стрелка в спрайте смотрит вниз — поправка угла")]
        [SerializeField] private float spriteAngleOffset = 90f;
        [Tooltip("На столько метров другой выход должен быть ближе, чтобы стрелка перешла на него (не мечется на полпути)")]
        [SerializeField] private float switchMargin = 3f;

        private const string ArrowSpritePath = "UI/ExitArrow"; // тоже смотрит вниз
        private const float ArrowSize = 84f;
        private const float LabelSide = 135f;
        private const float LabelUp = 62f;
        // Место стрелки с подписью вокруг её середины и вокруг середины подписи (пиксели интерфейса)
        private static Vector2 ArrowHalf => new Vector2(46f, 46f);
        private static Vector2 LabelHalf => new Vector2(105f, 22f);
        private const float SlideStep = 0.04f;   // шаг к середине экрана в поисках свободного места
        private const float NearestSlide = 0.3f; // ближе к герою не заходит
        private const float SlideSpeed = 4f;

        private ExtractionZone[] zones;
        private ExtractionZone zone;
        private LowerLevel lower;
        private Transform wayUp, nora;
        private NoraRescue rescue;
        private Vector3 Goal => nora != null ? nora.position : wayUp != null ? wayUp.position : zone.transform.position;

        private RectTransform canvasRect;
        private Camera cam;
        private Transform player;
        private TouchControlsVisibility touch;
        private RaidNotice notice;
        private RaidMap map;
        private BossHealthBar bossBar;
        private EliteHealthBar eliteBar;
        private float nextSearch;
        private float slideNow = 1f;
        private readonly Vector3[] corners = new Vector3[4];

        private void Start()
        {
            canvasRect = GetComponentInParent<Canvas>().GetComponent<RectTransform>();
            touch = FindAnyObjectByType<TouchControlsVisibility>(); // на ПК экранных кнопок нет — null
            bossBar = FindAnyObjectByType<BossHealthBar>();
            lower = FindAnyObjectByType<LowerLevel>();
            rescue = FindAnyObjectByType<NoraRescue>();
            zones = FindObjectsByType<ExtractionZone>();
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;

            var sprite = Resources.Load<Sprite>(ArrowSpritePath);
            if (sprite != null && arrow != null && arrow.TryGetComponent(out Image image))
            {
                image.sprite = sprite; // вместо бледной галочки Unity
                image.color = Color.white;
                arrow.sizeDelta = new Vector2(ArrowSize, ArrowSize);
            }
        }

        private void LateUpdate()
        {
            if (cam == null)
            {
                cam = Camera.main;
            }
            PickNearest();
            wayUp = lower != null ? lower.WayUp() : null; // в подземелье сначала к лифту
            nora = rescue != null && wayUp != null ? rescue.Calling : null; // заперта и ждёт
            if (zone == null || arrow == null || cam == null)
            {
                SetVisible(false);
                return;
            }

            Vector3 screen = cam.WorldToScreenPoint(Goal);
            bool onScreen = screen.z > 0f &&
                            screen.x > edgeMargin && screen.x < Screen.width - edgeMargin &&
                            screen.y > edgeMargin && screen.y < Screen.height - edgeMargin;

            if (onScreen || (zone.PlayerInside && wayUp == null))
            {
                SetVisible(false);
                return;
            }
            SetVisible(true);

            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            // Направление считаем по земле от героя к выходу и переводим в экран через две близкие к герою точки.
            // (Проекция самой дальней точки ломается, когда она «за спиной» камеры — стрелка смотрела не туда.)
            Vector2 dir;
            if (player != null)
            {
                Vector3 flat = Goal - player.position;
                flat.y = 0f;
                Vector3 a = cam.WorldToScreenPoint(player.position);
                Vector3 b = cam.WorldToScreenPoint(player.position + flat.normalized * 2f);
                dir = (Vector2)(b - a);
            }
            else
            {
                dir = (Vector2)screen - center;
                if (screen.z < 0f)
                {
                    dir = -dir;
                }
            }
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = Vector2.down;
            }

            // Точка на краю экрана по направлению к цели
            float halfW = Screen.width * 0.5f - edgeMargin;
            float halfH = Screen.height * 0.5f - (dir.y < 0f ? Mathf.Max(edgeMargin, Screen.height * bottomMargin) : edgeMargin);
            float scale = Mathf.Min(halfW / Mathf.Max(Mathf.Abs(dir.x), 0.001f), halfH / Mathf.Max(Mathf.Abs(dir.y), 0.001f));
            Vector2 toCenter = -dir.normalized;
            var labelShift = new Vector2(toCenter.x * LabelSide, toCenter.y * LabelUp);
            // Надпись появилась или ушла — стрелка отъезжает плавно, а не прыгает
            slideNow = Mathf.MoveTowards(slideNow, FreeSlide(center, dir * scale, labelShift), SlideSpeed * Time.unscaledDeltaTime);
            Vector2 edgePoint = center + dir * (scale * slideNow);

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, edgePoint, null, out Vector2 local))
            {
                arrow.anchoredPosition = local;
            }

            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            arrow.localRotation = Quaternion.Euler(0f, 0f, angle + spriteAngleOffset);

            if (label != null)
            {
                // Подпись не вращаем вместе со стрелкой
                label.rectTransform.localRotation = Quaternion.Inverse(arrow.localRotation);
                // Стоит от стрелки к середине экрана; вбок — дальше: надпись широкая. Стрелка повёрнута — переводим в её оси
                label.rectTransform.anchoredPosition = Quaternion.Inverse(arrow.localRotation) * labelShift;
                float meters = player != null
                    ? Vector3.Distance(new Vector3(player.position.x, 0f, player.position.z),
                        new Vector3(Goal.x, 0f, Goal.z))
                    : 0f;
                label.text = Loc.Format(nora != null ? "ui.raid.nora_distance" : "ui.raid.exit_distance", Mathf.RoundToInt(meters));
            }
        }

        /// <summary>
        /// Доля пути от середины экрана к краю, где стрелка с подписью ни на чём не лежит: ни на экранных кнопках телефона,
        /// ни на надписи рейда, ни на шкале босса или редкого зомби, ни на круглой карте.
        /// </summary>
        private float FreeSlide(Vector2 center, Vector2 toEdge, Vector2 labelShift)
        {
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 0.25f;
                map = map != null ? map : FindAnyObjectByType<RaidMap>();
                // Обе создают себя сами при первом показе
                notice = notice != null ? notice : FindAnyObjectByType<RaidNotice>();
                eliteBar = eliteBar != null ? eliteBar : FindAnyObjectByType<EliteHealthBar>();
            }
            float pixel = canvasRect.lossyScale.x; // экранных пикселей в пикселе интерфейса
            for (float slide = 1f; slide >= NearestSlide; slide -= SlideStep)
            {
                Vector2 point = center + toEdge * slide;
                if (!Busy(point, ArrowHalf * pixel) && !Busy(point + labelShift * pixel, LabelHalf * pixel))
                {
                    return slide;
                }
            }
            return 1f;
        }

        private bool Busy(Vector2 middle, Vector2 half)
        {
            if ((notice != null && notice.Covers(middle, half)) || (map != null && On(map.Mini, middle, half)) ||
                (bossBar != null && bossBar.Shown && (On(bossBar.Bar, middle, half) || On(bossBar.Plate, middle, half))) ||
                (eliteBar != null && (On(eliteBar.Bar, middle, half) || On(eliteBar.Plate, middle, half))))
            {
                return true;
            }
            if (touch == null)
            {
                return false;
            }
            foreach (RectTransform button in touch.Buttons)
            {
                if (On(button, middle, half))
                {
                    return true;
                }
            }
            return false;
        }

        private bool On(RectTransform item, Vector2 middle, Vector2 half)
        {
            if (item == null || !item.gameObject.activeInHierarchy)
            {
                return false;
            }
            item.GetWorldCorners(corners); // холст поверх экрана: углы сразу в пикселях
            return middle.x + half.x > corners[0].x && middle.x - half.x < corners[2].x &&
                   middle.y + half.y > corners[0].y && middle.y - half.y < corners[2].y;
        }

        /// <summary>Ещё один выход появился посреди рейда (броневик).</summary>
        public void Add(ExtractionZone extra) => zones = new List<ExtractionZone>(zones) { extra }.ToArray();

        private void PickNearest()
        {
            Vector3 from = player != null ? player.position : transform.position;
            float best = zone != null && zone.isActiveAndEnabled ? FlatDistance(from, zone) - switchMargin : float.MaxValue;
            foreach (ExtractionZone z in zones)
            {
                if (z == null || z == zone || !z.isActiveAndEnabled)
                {
                    continue;
                }
                float distance = FlatDistance(from, z);
                if (distance < best)
                {
                    best = distance;
                    zone = z;
                }
            }
        }

        private static float FlatDistance(Vector3 from, ExtractionZone z)
        {
            Vector3 offset = z.transform.position - from;
            offset.y = 0f;
            return offset.magnitude;
        }

        private void SetVisible(bool visible)
        {
            if (arrow != null && arrow.gameObject.activeSelf != visible)
            {
                arrow.gameObject.SetActive(visible);
            }
        }
    }
}
