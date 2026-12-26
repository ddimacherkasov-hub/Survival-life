using SurvivalLife.Camp;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Экран боя за базу поверх рейдового HUD: шкала «сколько орды осталось» с номером волны, стрелки у краёв — с каких
    /// сторон лезут (краснеют, когда там рвут ограду), объявления о волнах и проломах. Ставит <see cref="NightDefense"/>.
    /// </summary>
    public class NightBattleHud : MonoBehaviour
    {
        private const float EdgeMargin = 88f;
        private const float TouchHalf = 0.19f;
        private const float BottomShare = 0.24f; // снизу — ячейки оружия и кнопки
        private const float TopShare = 0.21f;    // сверху — шкалы
        private static Color Calm => new Color(1f, 0.8f, 0.42f);
        private static Color Danger => new Color(1f, 0.27f, 0.18f);

        private class Arrow
        {
            public RectTransform Root;
            public RectTransform Pointer;
            public Image Image;
            public Text Count;
        }

        private NightAttackController attacks;
        private NightBattleView view;
        private Transform hero;
        private TouchControlsVisibility touch;
        private Camera cam;
        private RectTransform canvasRect;
        private Image fill;
        private Text title;
        private readonly Arrow[] arrows = new Arrow[4];
        private RectTransform bar;
        private float shown = 1f;
        private float titleAt;

        /// <summary>Докуда сверху достаёт табличка обучения (единицы холста, 0 — её нет): стрелки ниже.</summary>
        public float TaughtTop { get; set; }
        /// <summary>Шкала орды (для обучения).</summary>
        public RectTransform Bar => bar;
        /// <summary>Любая видимая стрелка стороны; null — все на экране.</summary>
        public RectTransform SideArrow
        {
            get
            {
                foreach (Arrow arrow in arrows)
                {
                    if (arrow != null && arrow.Root.gameObject.activeSelf)
                    {
                        return arrow.Root;
                    }
                }
                return null;
            }
        }

        public static NightBattleHud Create(Transform parent, NightAttackController attacks, NightBattleView view, Transform hero)
        {
            Canvas canvas = MenuUi.CreateCanvas(parent, "NightBattleHud", 8);
            Destroy(canvas.GetComponent<GraphicRaycaster>()); // нажатия не ловит
            var hud = canvas.gameObject.AddComponent<NightBattleHud>();
            hud.attacks = attacks;
            hud.view = view;
            hud.hero = hero;
            hud.touch = parent.GetComponentInChildren<TouchControlsVisibility>(); // на ПК её нет или она спрятана
            hud.canvasRect = (RectTransform)canvas.transform;
            hud.Build();
            return hud;
        }

        private void Build()
        {
            var body = new GameObject("Horde", typeof(RectTransform), typeof(Image));
            body.transform.SetParent(transform, false);
            bar = MenuUi.Rect(body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(620f, 34f));
            var back = body.GetComponent<Image>();
            back.color = new Color(0.1f, 0.09f, 0.08f, 0.95f);
            back.raycastTarget = false;
            UiSkin.Set(back, UiPlate.Kind.Gauge, 5f, false);
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bar, false);
            var rect = (RectTransform)fillGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            fill = fillGo.GetComponent<Image>();
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.color = new Color(0.66f, 0.2f, 0.13f);
            fill.raycastTarget = false;
            UiSkin.Set(fill, UiPlate.Kind.Fill, 0f, false);

            title = MenuUi.Heading(bar, "Title", string.Empty, 26, TextAnchor.MiddleCenter, new Vector2(0f, -40f), new Vector2(760f, 36f));
            title.raycastTarget = false;
            Outline(title.gameObject);

            var sprite = Resources.Load<Sprite>("UI/ThreatArrow");
            for (int i = 0; i < arrows.Length; i++)
            {
                var root = new GameObject("Side_" + i, typeof(RectTransform));
                root.transform.SetParent(transform, false);
                var pointer = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
                pointer.transform.SetParent(root.transform, false);
                var arrow = new Arrow { Root = (RectTransform)root.transform, Pointer = (RectTransform)pointer.transform, Image = pointer.GetComponent<Image>() };
                arrow.Root.sizeDelta = new Vector2(120f, 120f); // рамка обучения берёт размер отсюда
                arrow.Pointer.sizeDelta = new Vector2(76f, 76f);
                arrow.Image.sprite = sprite;
                arrow.Image.raycastTarget = false;
                arrow.Count = MenuUi.Heading(root.transform, "Count", string.Empty, 30, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(80f, 40f));
                arrow.Count.raycastTarget = false;
                Outline(arrow.Count.gameObject);
                root.SetActive(false);
                arrows[i] = arrow;
            }

            view.WaveStarted += OnWave;
            view.Breached += OnBreached;
        }

        private static void Outline(GameObject go)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
        }

        private void OnDestroy()
        {
            if (view != null)
            {
                view.WaveStarted -= OnWave;
                view.Breached -= OnBreached;
            }
        }

        private void OnWave(int number, int side)
        {
            RaidNotice.Show(Loc.Format("ui.defense.wave", number, view.WaveCount, Loc.Get("ui.defense.side." + side)), 3f);
        }

        private void OnBreached(Vector3 place)
        {
            RaidNotice.Show(Loc.Format("ui.defense.breach", Loc.Get("ui.defense.side." + NightBattleView.SideIndex(place))), 3.5f);
        }

        private void LateUpdate()
        {
            if (attacks == null || view == null || hero == null || !view.IsLive)
            {
                return;
            }
            float left = 1f - attacks.BattleSlain / Mathf.Max(0.01f, attacks.BattleStrength);
            shown = Mathf.MoveTowards(shown, left, Time.deltaTime * 0.6f);
            fill.fillAmount = view.IsWon ? 0f : shown;
            if (Time.unscaledTime >= titleAt)
            {
                titleAt = Time.unscaledTime + 0.25f;
                string text = Loc.Format("ui.defense.bar", Mathf.Max(1, view.WaveNumber), view.WaveCount);
                title.text = view.InsideCount > 0
                    ? text + "  " + UiFormat.Warning(Loc.Format("ui.defense.inside", view.InsideCount))
                    : text;
            }
            if (cam == null)
            {
                cam = Camera.main;
            }
            for (int i = 0; i < arrows.Length; i++)
            {
                Place(arrows[i], view.Threats[i]);
            }
        }

        private void Place(Arrow arrow, NightBattleView.Threat threat)
        {
            if (threat.Count == 0 || cam == null || OnScreen(cam.WorldToScreenPoint(threat.Nearest)))
            {
                arrow.Root.gameObject.SetActive(false);
                return;
            }
            arrow.Root.gameObject.SetActive(true);
            Vector2 center = new Vector2(Screen.width, Screen.height) * 0.5f;
            Vector3 flat = threat.Nearest - hero.position;
            flat.y = 0f;
            Vector2 dir = cam.WorldToScreenPoint(hero.position + flat.normalized * 2f) - cam.WorldToScreenPoint(hero.position);
            float scale = canvasRect.lossyScale.x;
            // На телефоне по бокам стик и кнопки — стрелки ближе к середине
            float halfW = touch != null && touch.isActiveAndEnabled ? Screen.width * TouchHalf : Screen.width * 0.5f - EdgeMargin * scale;
            float halfH = Screen.height * (0.5f - (dir.y < 0f ? BottomShare : Mathf.Max(TopShare, TaughtTop / canvasRect.rect.height)));
            float k = Mathf.Min(halfW / Mathf.Max(0.001f, Mathf.Abs(dir.x)), halfH / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, center + dir * k, null, out Vector2 local))
            {
                arrow.Root.anchoredPosition = local;
            }
            arrow.Pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f);
            arrow.Count.rectTransform.anchoredPosition = -dir.normalized * 58f;
            arrow.Count.text = threat.Count.ToString();
            bool hit = Time.time - threat.HitAt < 1.8f;
            Color color = hit ? Color.Lerp(Danger, Calm, Mathf.PingPong(Time.time * 2.5f, 0.45f)) : Calm;
            arrow.Image.color = color;
            arrow.Count.color = hit ? Danger : Calm;
            arrow.Pointer.localScale = Vector3.one * (hit ? 1.12f : 1f);
        }

        private static bool OnScreen(Vector3 screen) => screen.z > 0f &&
            screen.x > Screen.width * 0.04f && screen.x < Screen.width * 0.96f &&
            screen.y > Screen.height * 0.05f && screen.y < Screen.height * 0.94f;
    }
}
