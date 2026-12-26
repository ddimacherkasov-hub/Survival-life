using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Красная вспышка по краям экрана, когда бьют героя, + пульсация при низком здоровье.
    /// Image на весь экран (лучше с прозрачной серединой — пока просто полупрозрачная заливка).
    /// </summary>
    public class DamageVignette : MonoBehaviour
    {
        [SerializeField] private Health health;
        [SerializeField] private Image image;
        [SerializeField] private Color color = new Color(0.85f, 0.05f, 0.05f);
        [SerializeField] private float hitAlpha = 0.35f;
        [SerializeField] private float fadeSpeed = 1.6f;
        [Tooltip("Ниже этой доли здоровья экран пульсирует")]
        [Range(0f, 1f)] [SerializeField] private float lowHealthThreshold = 0.3f;
        [SerializeField] private float lowHealthAlpha = 0.18f;

        private float flash;

        private void OnEnable()
        {
            if (health != null)
            {
                health.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }
        }

        private void OnDamaged(float amount)
        {
            flash = Mathf.Max(flash, hitAlpha * Mathf.Clamp(amount / 15f, 0.5f, 1.5f));
            IsometricCameraFollow.ShakeMain(Mathf.Clamp(amount / 80f, 0.08f, 0.35f), 0.2f);
            if (amount >= 8f)
            {
                GameSettings.Vibrate(); // телефон, если включено в настройках
            }
        }

        private void Update()
        {
            if (image == null)
            {
                return;
            }

            flash = Mathf.MoveTowards(flash, 0f, fadeSpeed * Time.unscaledDeltaTime);

            float low = 0f;
            if (health != null && health.IsAlive && health.Max > 0f && health.Current / health.Max <= lowHealthThreshold)
            {
                low = lowHealthAlpha * (0.5f + 0.5f * Mathf.Sin(Time.time * 5f));
            }

            float alpha = Mathf.Max(flash, low);
            image.enabled = alpha > 0.005f;
            Color c = color;
            c.a = alpha;
            image.color = c;
        }
    }
}
