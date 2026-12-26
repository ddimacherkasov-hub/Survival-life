using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Здоровье редкого сильного зомби сверху по центру: видно, пока он дерётся с героем рядом. Если идёт бой с боссом —
    /// опускается под его шкалу. Создаёт себя сама при первом <see cref="Show"/>.
    /// </summary>
    public class EliteHealthBar : MonoBehaviour
    {
        private const float HideDistance = 32f;
        private const float Width = 520f;

        private RoamingElite elite;
        private Transform hero;
        private BossHealthBar bossBar;
        private RectTransform root;
        private RectTransform namePlate;
        private Image fill;
        private Text title;
        private float shown = 1f;
        private float hideAt = -1f;

        public static void Show(RoamingElite enemy)
        {
            var bar = FindAnyObjectByType<EliteHealthBar>(FindObjectsInactive.Include);
            if (bar == null)
            {
                bar = Create();
            }
            bar.elite = enemy;
            bar.hideAt = -1f;
            bar.shown = enemy.Health.Current / enemy.Health.Max;
            bar.title.text = Loc.Get(enemy.NameKey) + (RaidDanger.Level > 1 ? " · " + RaidDangerText.Number(RaidDanger.Level) : string.Empty);
            bar.namePlate.sizeDelta = new Vector2(Mathf.Max(190f, bar.title.preferredWidth + 64f), 44f);
            bar.gameObject.SetActive(true);
            bar.Update();
        }

        /// <summary>Шкала и табличка с именем: место, которое занято на экране.</summary>
        public RectTransform Bar => root;
        public RectTransform Plate => namePlate;

        private static EliteHealthBar Create()
        {
            var canvasGo = new GameObject("EliteHealthBar", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var bar = canvasGo.AddComponent<EliteHealthBar>();
            bar.hero = GameObject.FindWithTag("Player").transform;
            bar.bossBar = FindAnyObjectByType<BossHealthBar>();
            bar.root = Box("Bar", canvasGo.transform, new Color(0.13f, 0.1f, 0.08f), out Image back);
            bar.root.anchorMin = bar.root.anchorMax = bar.root.pivot = new Vector2(0.5f, 1f);
            bar.root.sizeDelta = new Vector2(Width, 32f);
            UiSkin.Set(back, UiPlate.Kind.Row, 5f, false);

            RectTransform line = Box("Fill", bar.root, new Color(0.93f, 0.55f, 0.12f), out bar.fill);
            line.anchorMin = Vector2.zero;
            line.anchorMax = Vector2.one;
            line.offsetMin = new Vector2(5f, 5f);
            line.offsetMax = new Vector2(-5f, -5f);

            bar.namePlate = Box("NamePlate", bar.root, new Color(0.34f, 0.2f, 0.06f), out Image plate);
            UiSkin.Set(plate, UiPlate.Kind.Button, 6f, true);

            var textGo = new GameObject("Name", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(bar.namePlate, false);
            var rect = (RectTransform)textGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            bar.title = textGo.GetComponent<Text>();
            bar.title.font = UiSkin.Heavy;
            bar.title.fontSize = 26;
            bar.title.alignment = TextAnchor.MiddleCenter;
            bar.title.color = new Color(1f, 0.93f, 0.8f);
            bar.title.raycastTarget = false;
            UiText.Track(bar.title);
            return bar;
        }

        private static RectTransform Box(string name, Transform parent, Color color, out Image image)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        private void Update()
        {
            if (elite == null || (hideAt > 0f && Time.time >= hideAt) ||
                (elite.Health.IsAlive && RaidEvents.Flat(elite.transform.position - hero.position) > HideDistance))
            {
                gameObject.SetActive(false);
                return;
            }
            if (!elite.Health.IsAlive && hideAt < 0f)
            {
                hideAt = Time.time + 2f;
            }
            shown = Mathf.MoveTowards(shown, Mathf.Clamp01(elite.Health.Current / elite.Health.Max), 1.5f * Time.deltaTime);
            fill.rectTransform.anchorMax = new Vector2(shown, 1f);
            fill.enabled = shown > 0.02f;
            Place(bossBar != null && bossBar.Shown);
        }

        /// <summary>Рядом с боссом имя уходит вбок от шкалы: под ней место крупных надписей рейда.</summary>
        private void Place(bool underBoss)
        {
            root.anchoredPosition = new Vector2(0f, underBoss ? -122f : -14f);
            namePlate.anchorMin = namePlate.anchorMax = underBoss ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0f);
            namePlate.pivot = underBoss ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 1f);
            namePlate.anchoredPosition = underBoss ? new Vector2(4f, 0f) : new Vector2(0f, 3f);
        }
    }
}
