using SurvivalLife.Camp;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Табличка «Вилли ранен» на базе: сколько здоровья, когда заживёт само, кнопка «Перевязать» (бинт или аптечка со склада
    /// либо из рюкзака). Видна только раненому. Место — под плашкой «Рюкзак»; на телефоне там блок кнопок, поэтому
    /// табличка уходит на другую сторону, под строку цели. Строит себя сама: <see cref="BaseScreen"/> вешает её на холст базы.
    /// </summary>
    public class HeroWoundPanel : MonoBehaviour
    {
        private const float Height = 84f;
        private const float Gap = 8f;
        private const float ButtonWidth = 176f;

        private GameSession session;
        private CampController camp;
        private TouchControlsVisibility touch;
        private RectTransform banner;
        private RectTransform goal;
        private RectTransform raidButton;
        private RectTransform root;
        private Text label;
        private Button button;
        private Text buttonLabel;
        private float nextRefresh;

        private void Awake()
        {
            camp = FindAnyObjectByType<CampController>();
            touch = FindAnyObjectByType<TouchControlsVisibility>();
            banner = transform.Find("BackpackBanner") as RectTransform;
            goal = transform.Find("GoalLine") as RectTransform;
            raidButton = transform.Find("RaidButton") as RectTransform;
        }

        private void OnEnable()
        {
            session = GameSession.Instance;
            session.HeroWoundsChanged += Refresh;
            session.StashChanged += Refresh;
            session.CarriedChanged += Refresh;
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.HeroWoundsChanged -= Refresh;
                session.StashChanged -= Refresh;
                session.CarriedChanged -= Refresh;
            }
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
            if (root != null && root.gameObject.activeSelf)
            {
                Place(); // после BaseUnlocks и GoalLine: плашка «Рюкзак» и строка цели сами ездят вверх-вниз
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            bool show = camp != null && session.IsHeroWounded;
            if (root == null)
            {
                if (!show)
                {
                    return;
                }
                Build();
            }
            root.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }
            label.text = Loc.Format("ui.wound.panel", Mathf.FloorToInt(session.HeroHealth), Mathf.RoundToInt(session.HeroMaxHealth),
                UiFormat.Duration(camp.HeroRecoverySeconds));
            ItemData medicine = session.HeroMedicine;
            button.interactable = medicine != null;
            buttonLabel.text = medicine != null
                ? Loc.Format("ui.wound.bandage", Loc.Get(medicine.nameKey), session.CountOwned(medicine))
                : Loc.Get("ui.wound.no_medicine");
        }

        private void Place()
        {
            bool blockRight = touch != null && touch.isActiveAndEnabled && touch.Stick != null &&
                              raidButton != null && raidButton.anchorMin.x > 0.5f;
            RectTransform above = blockRight ? goal : banner;
            if (above == null)
            {
                return;
            }
            root.anchorMin = root.anchorMax = root.pivot = above.pivot;
            float y = above.anchoredPosition.y - (above.gameObject.activeSelf ? above.rect.height + Gap : 0f);
            root.anchoredPosition = new Vector2(above.anchoredPosition.x, y);
        }

        private void Build()
        {
            float width = banner != null ? banner.sizeDelta.x : 430f;
            var go = new GameObject("HeroWoundPanel", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            go.transform.SetAsFirstSibling(); // под окнами, как часы и строка цели
            root = MenuUi.Rect(go, Vector2.one, Vector2.one, Vector2.zero, new Vector2(width, Height));
            var back = go.GetComponent<Image>();
            back.color = new Color(0.36f, 0.12f, 0.08f, 0.95f);
            UiSkin.Set(back, UiPlate.Kind.Row, 5f, false);

            float textWidth = width - ButtonWidth - 34f;
            label = MenuUi.Label(go.transform, "Label", string.Empty, 24, TextAnchor.MiddleLeft,
                new Vector2(-width * 0.5f + 16f + textWidth * 0.5f, 0f), new Vector2(textWidth, Height - 10f));
            Fit(label, 24);
            button = MenuUi.Button(go.transform, "BandageHero", string.Empty,
                new Vector2(width * 0.5f - 8f - ButtonWidth * 0.5f, 0f), new Vector2(ButtonWidth, Height - 16f),
                () => session.BandageHero(), new Color(0.24f, 0.44f, 0.22f), 24);
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // пробел и Enter не должны тратить бинты
            buttonLabel = button.GetComponentInChildren<Text>();
            buttonLabel.rectTransform.sizeDelta = new Vector2(ButtonWidth - 12f, Height - 20f);
            Fit(buttonLabel, 24);
        }

        private static void Fit(Text text, int size)
        {
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.lineSpacing = 0.9f;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = size;
        }
    }
}
