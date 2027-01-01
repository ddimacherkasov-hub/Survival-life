using SurvivalLife.Combat;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Табличка боя за лодку («Вечерний рейс», <see cref="Raid.CityList"/>): какая волна, сколько врагов осталось и целы ли люди у причала.
    /// Стоит вверху по центру, где у боссов шкала: босса на крышах нет. Ставит себя сама, в сцене её нет.
    /// </summary>
    public class EveningHud : MonoBehaviour
    {
        private const float Width = 560f, Height = 34f, Top = -14f;
        private static readonly Color Back = new Color(0.10f, 0.08f, 0.07f, 0.92f), Good = new Color(0.36f, 0.58f, 0.24f), Bad = new Color(0.80f, 0.24f, 0.14f);

        private Health crowd;
        private Image fill;
        private Text state, people;
        private float shown = -1f;

        public static EveningHud Show(Health who)
        {
            var go = new GameObject("EveningHud", typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6; // под окнами рейда
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = go.AddComponent<EveningHud>();
            hud.crowd = who;
            hud.Build();
            return hud;
        }

        private void Build()
        {
            var top = new Vector2(0.5f, 1f);
            Image back = Plate(transform, "Back", Back);
            MenuUi.Rect(back.gameObject, top, top, new Vector2(0f, Top), new Vector2(Width, Height));
            fill = Plate(back.transform, "Fill", Good);
            RectTransform bar = fill.rectTransform;
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = Vector2.one;
            bar.pivot = new Vector2(0f, 0.5f);
            bar.offsetMin = new Vector2(4f, 4f);
            bar.offsetMax = new Vector2(-4f, -4f);
            people = MenuUi.Heading(back.transform, "People", Loc.Get("ui.raid.evening_people"), 22, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(Width, Height));
            state = MenuUi.Heading(back.transform, "State", string.Empty, 28, TextAnchor.MiddleCenter, new Vector2(0f, -Height - 4f), new Vector2(900f, 40f));
        }

        private static Image Plate(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public void Say(string text)
        {
            if (state.text != text)
            {
                state.text = text;
            }
        }

        public void Close() => Destroy(gameObject);

        private void Update()
        {
            float share = crowd != null ? Mathf.Clamp01(crowd.Current / crowd.Max) : 0f;
            if (Mathf.Approximately(share, shown))
            {
                return;
            }
            shown = Mathf.Approximately(shown, -1f) ? share : Mathf.MoveTowards(shown, share, Time.deltaTime * 0.8f);
            fill.rectTransform.localScale = new Vector3(shown, 1f, 1f);
            fill.color = Color.Lerp(Bad, Good, Mathf.InverseLerp(0.25f, 0.6f, shown));
        }
    }
}
