using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Свечение «Разряда»: колба и концы вилки разгораются по мере накопления заряда и вспыхивают при выстреле.
    /// Только вид. Ставит на модель ArsenalMenu; лежит на земле или показан в окне — просто тлеет.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class ArcGlow : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color Dim = new Color(0.05f, 0.26f, 0.42f);
        private static readonly Color Bright = new Color(0.45f, 1.05f, 1.5f);

        private Renderer body;
        private MaterialPropertyBlock block;
        private PlayerShooter owner;
        private ArcDischarge source;

        private void Awake()
        {
            body = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
        }

        private void OnEnable() => owner = GetComponentInParent<PlayerShooter>();

        private void LateUpdate()
        {
            if (source == null && owner != null)
            {
                owner.TryGetComponent(out source);
            }
            float charge = source != null ? source.Charge : 0f;
            float level = 0.35f + 0.5f * charge;
            level += (0.05f + 0.13f * charge) * Mathf.Sin(Time.time * (5f + 14f * charge)); // полный заряд дрожит заметнее
            if (source != null)
            {
                level += 1.2f * Mathf.Clamp01(1f - (Time.time - source.LastShot) / 0.2f);
            }
            block.SetColor(ColorId, Color.LerpUnclamped(Dim, Bright, level));
            body.SetPropertyBlock(block);
        }
    }
}
