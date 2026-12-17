using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Большая полоска здоровья босса сверху по центру. Появляется, когда босс проснулся,
    /// в ярости краснеет и подписывается «ЯРОСТЬ», после смерти — «ПОВЕРЖЕН» и прячется.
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

        private float shown = 1f;
        private float hideAt = -1f;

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
            boss.Awakened += Show;
            boss.Enraged += OnEnraged;
            boss.Defeated += OnDefeated;
            if (fill != null)
            {
                fill.color = normalColor;
            }
            SetTitle(false);
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Awakened -= Show;
                boss.Enraged -= OnEnraged;
                boss.Defeated -= OnDefeated;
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
            SetTitle(true);
        }

        private void OnDefeated()
        {
            shown = 0f;
            if (fill != null)
            {
                fill.fillAmount = 0f;
            }
            if (nameText != null)
            {
                nameText.text = Loc.Get(boss.NameKey) + " — " + Loc.Get(boss.DefeatedTextKey);
            }
            hideAt = Time.time + 3f;
        }

        private void SetTitle(bool enraged)
        {
            if (nameText == null || boss == null)
            {
                return;
            }
            string title = Loc.Get(boss.NameKey);
            nameText.text = enraged ? title + " — " + Loc.Get("ui.boss.enraged") : title;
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
                return;
            }

            float target = boss.Health.Max > 0f ? boss.Health.Current / boss.Health.Max : 0f;
            shown = Mathf.MoveTowards(shown, target, smoothSpeed * Time.deltaTime);
            fill.fillAmount = shown;
        }
    }
}
