using SurvivalLife.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Полоска здоровья героя.
    /// </summary>
    public class PlayerHealthHud : MonoBehaviour
    {
        [SerializeField] private Health health;
        [Tooltip("Image с Image Type = Filled")]
        [SerializeField] private Image fill;
        [SerializeField] private Color healthyColor = new Color(0.35f, 0.85f, 0.35f);
        [SerializeField] private Color lowColor = new Color(0.9f, 0.25f, 0.2f);
        [SerializeField] private float smoothSpeed = 4f;

        private float shown = 1f;

        private void Update()
        {
            if (health == null || fill == null)
            {
                return;
            }

            float target = health.Max > 0f ? health.Current / health.Max : 0f;
            shown = Mathf.MoveTowards(shown, target, smoothSpeed * Time.deltaTime);
            fill.fillAmount = shown;
            fill.color = Color.Lerp(lowColor, healthyColor, shown);
        }
    }
}
