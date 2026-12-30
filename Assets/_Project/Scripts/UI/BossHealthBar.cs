using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Большая полоска здоровья босса сверху по центру. Появляется, когда босс проснулся,
    /// в ярости краснеет и подписывается «ЯРОСТЬ», в третьей фазе мигает — «БЕШЕНСТВО», после смерти — «ПОВЕРЖЕН» и прячется.
    /// Боссов двое (<see cref="BossBase.Partner"/>) — рядом встаёт вторая такая же, обе вдвое короче.
    /// </summary>
    public class BossHealthBar : MonoBehaviour
    {
        [SerializeField] private BossBase boss;
        [SerializeField] private GameObject root;
        [SerializeField] private Image fill;
        [SerializeField] private Text nameText;
        [SerializeField] private Color normalColor = new Color(0.85f, 0.55f, 0.15f);
        [SerializeField] private Color enragedColor = new Color(0.9f, 0.12f, 0.1f);
        [SerializeField] private float smoothSpeed = 1.5f;

        private static readonly Color FrenzyColor = new Color(1f, 0.55f, 0.1f);

        private float shown = 1f;
        private float hideAt = -1f;
        private RectTransform bar;
        private RectTransform namePlate;
        private Image namePaint;
        private int side;        // −1 и 1 — левая и правая из двух, 0 — одна
        private bool copied;     // вторая полоска: уже разложена, показать сразу
        private bool fallen;

        private const float PairGap = 24f;

        /// <summary>Идёт бой с боссом.</summary>
        public bool Shown => root != null && root.activeSelf;
        public RectTransform Bar => bar;
        public RectTransform Plate => namePlate;

        private void Start()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
            if (boss == null)
            {
                return;
            }
            if (!copied)
            {
                Arrange();
            }
            boss.Joined += OnJoined;
            boss.Awakened += Show;
            boss.Enraged += OnEnraged;
            boss.Frenzied += OnFrenzied;
            boss.Defeated += OnDefeated;
            if (fill != null)
            {
                fill.color = normalColor;
            }
            SetTitle(boss.IsEnraged ? "ui.boss.enraged" : null);
            if (copied)
            {
                if (boss.IsEnraged)
                {
                    OnEnraged();
                }
                Show();
            }
        }

        /// <summary>Вышел второй босс: копия полоски встаёт справа.</summary>
        private void OnJoined(BossBase second)
        {
            if (bar == null || side != 0)
            {
                return;
            }
            side = -1;
            GameObject twin = Instantiate(root, bar.parent);
            var other = gameObject.AddComponent<BossHealthBar>();
            other.boss = second;
            other.root = twin;
            other.bar = (RectTransform)twin.transform;
            other.fill = twin.transform.Find("Background/Fill").GetComponent<Image>();
            other.namePlate = (RectTransform)twin.transform.Find("NamePlate");
            other.namePaint = other.namePlate.GetComponent<Image>();
            other.namePaint.color = new Color(0.27f, 0.2f, 0.13f);
            other.nameText = other.namePlate.GetComponentInChildren<Text>();
            other.side = 1;
            other.copied = true;
            foreach (Text text in new[] { nameText, other.nameText })
            {
                text.resizeTextForBestFit = true; // «Паромщик — БЕШЕНСТВО» должно влезть в половину
                text.resizeTextMinSize = 16;
                text.resizeTextMaxSize = 26;
            }
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Joined -= OnJoined;
                boss.Awakened -= Show;
                boss.Enraged -= OnEnraged;
                boss.Frenzied -= OnFrenzied;
                boss.Defeated -= OnDefeated;
            }
        }

        /// <summary>
        /// Шкала — сверху, вровень со здоровьем героя, имя — на табличке под ней: раньше шкала ложилась на строку опыта.
        /// </summary>
        private void Arrange()
        {
            if (root == null || fill == null || nameText == null || !(fill.transform.parent is RectTransform body))
            {
                return;
            }
            bar = (RectTransform)root.transform;
            body.anchorMin = new Vector2(0f, 1f);
            body.anchorMax = body.pivot = Vector2.one;
            body.anchoredPosition = new Vector2(0f, -10f);

            var plate = new GameObject("NamePlate", typeof(RectTransform), typeof(Image));
            plate.transform.SetParent(bar, false);
            namePlate = (RectTransform)plate.transform;
            namePlate.anchorMin = namePlate.anchorMax = namePlate.pivot = new Vector2(0.5f, 1f);
            namePlate.anchoredPosition = new Vector2(0f, -49f);
            namePaint = plate.GetComponent<Image>();
            namePaint.raycastTarget = false;
            namePaint.color = new Color(0.27f, 0.2f, 0.13f);
            UiSkin.Set(namePaint, UiPlate.Kind.Button, 6f, true);
            nameText.transform.SetParent(namePlate, false);
            RectTransform text = nameText.rectTransform;
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.pivot = new Vector2(0.5f, 0.5f);
            text.offsetMin = text.offsetMax = Vector2.zero;
            nameText.fontSize = 30;
        }

        /// <summary>Длина шкалы — сколько свободно между здоровьем героя и паузой; табличка — по имени.</summary>
        private void LateUpdate()
        {
            if (namePlate == null || !root.activeSelf)
            {
                return;
            }
            float width = Mathf.Clamp(((RectTransform)bar.parent).rect.width - 1280f, 560f, 900f);
            if (side != 0)
            {
                width = (width - PairGap) * 0.5f;
                bar.anchoredPosition = new Vector2(side * (width + PairGap) * 0.5f, bar.anchoredPosition.y);
            }
            if (!Mathf.Approximately(bar.sizeDelta.x, width))
            {
                bar.sizeDelta = new Vector2(width, bar.sizeDelta.y);
            }
            float plate = Mathf.Max(200f, nameText.preferredWidth + 76f);
            if (side != 0)
            {
                plate = Mathf.Min(plate, width + PairGap * 0.5f);
            }
            if (!Mathf.Approximately(namePlate.sizeDelta.x, plate))
            {
                namePlate.sizeDelta = new Vector2(plate, 50f);
            }
        }

        private void Show()
        {
            if (root != null)
            {
                root.SetActive(true);
            }
        }

        private void OnEnraged()
        {
            if (fill != null)
            {
                fill.color = enragedColor;
            }
            if (namePaint != null)
            {
                namePaint.color = new Color(0.5f, 0.11f, 0.07f);
            }
            SetTitle("ui.boss.enraged");
        }

        private void OnFrenzied() => SetTitle("ui.boss.frenzy");

        private void OnDefeated()
        {
            Fallen();
            hideAt = Time.time + 3f;
        }

        private void Fallen()
        {
            fallen = true;
            shown = 0f;
            if (fill != null)
            {
                fill.fillAmount = 0f;
            }
            if (nameText != null)
            {
                nameText.text = BossName() + " — " + Loc.Get(boss.DefeatedTextKey);
            }
        }

        /// <summary>Имя, а на уровне опасности выше первого — ещё и он: «Бугай · II».</summary>
        private string BossName() => Loc.Get(boss.NameKey) +
            (SurvivalLife.Core.RaidDanger.Level > 1 ? " · " + RaidDangerText.Number(SurvivalLife.Core.RaidDanger.Level) : string.Empty);

        private void SetTitle(string phaseKey)
        {
            if (nameText == null || boss == null)
            {
                return;
            }
            string title = BossName();
            nameText.text = phaseKey != null ? title + " — " + Loc.Get(phaseKey) : title;
        }

        private void Update()
        {
            if (hideAt > 0f && Time.time >= hideAt)
            {
                hideAt = -1f;
                if (root != null)
                {
                    root.SetActive(false);
                }
                return;
            }

            if (boss == null || boss.Health == null || fill == null || boss.IsDead)
            {
                if (boss != null && boss.IsDead && !fallen)
                {
                    Fallen(); // напарник ещё дерётся: полоска остаётся до конца боя
                }
                return;
            }

            float target = boss.Health.Max > 0f ? boss.Health.Current / boss.Health.Max : 0f;
            shown = Mathf.MoveTowards(shown, target, smoothSpeed * Time.deltaTime);
            fill.fillAmount = shown;
            if (boss.IsFrenzied)
            {
                fill.color = Color.Lerp(enragedColor, FrenzyColor, 0.5f + 0.5f * Mathf.Sin(Time.time * 9f));
            }
        }
    }
}
