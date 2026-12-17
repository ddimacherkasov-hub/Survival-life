using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Эффект попадания по цели (кровь у зомби и т. п.). Пуля зовёт <see cref="Play"/> с точкой попадания
    /// и направлением полёта: брызги летят дальше по ходу пули, облачко на месте, пятна — на землю под точкой.
    /// Хедшот / крит — крупнее. На низком качестве графики без облачка и меньше капель.
    /// Сам эффект — префаб частиц (Prefabs/Effects/FX_*), генератор: Survival Life → Effects.
    /// </summary>
    public class HitEffect : MonoBehaviour
    {
        [SerializeField] private GameObject effectPrefab;
        [Tooltip("Не чаще раза в N секунд по одной цели (узи стреляет 16 раз в секунду)")]
        [SerializeField] private float minInterval = 0.06f;
        [SerializeField] private float headshotScale = 1.5f;
        [SerializeField] private float lifetime = 8f;

        private float lastPlay = -1f;
        private Color? tint;

        /// <summary>Другой цвет крови (зелёная, тёмная); null — как в префабе.</summary>
        public void SetTint(Color? color) => tint = color;

        public void Play(Vector3 point, Vector3 direction, HitKind kind)
        {
            if (effectPrefab == null || Time.time - lastPlay < minInterval)
            {
                return;
            }
            lastPlay = Time.time;
            direction.y = 0f;
            Quaternion rotation = direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : transform.rotation;
            GameObject fx = Instantiate(effectPrefab, point, rotation);
            if (kind == HitKind.Headshot || kind == HitKind.Critical)
            {
                fx.transform.localScale *= headshotScale;
            }

            // Пятна — на земле под точкой попадания, лежат плашмя
            Transform splat = fx.transform.Find("Splat");
            if (splat != null)
            {
                splat.position = new Vector3(point.x, 0.03f, point.z);
                splat.rotation = Quaternion.identity;
            }
            if (GameSettings.Quality == 0)
            {
                Transform mist = fx.transform.Find("Mist");
                if (mist != null)
                {
                    mist.gameObject.SetActive(false);
                }
            }
            foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
            {
                if (tint.HasValue)
                {
                    Recolor(ps, tint.Value);
                }
                ps.Play(false);
            }
            Destroy(fx, lifetime);
        }

        /// <summary>Цвет префаба (красный) → <paramref name="color"/>, сохраняя яркость и прозрачность каждой части.</summary>
        private static void Recolor(ParticleSystem ps, Color color)
        {
            var main = ps.main;
            ParticleSystem.MinMaxGradient start = main.startColor;
            if (start.mode == ParticleSystemGradientMode.TwoColors)
            {
                main.startColor = new ParticleSystem.MinMaxGradient(Shade(start.colorMin, color), Shade(start.colorMax, color));
            }
            else if (start.mode == ParticleSystemGradientMode.Color)
            {
                main.startColor = Shade(start.color, color);
            }
        }

        private static Color Shade(Color original, Color color)
        {
            const float RedReference = 0.58f; // «свежая» красная кровь префаба
            float k = Mathf.Clamp(Mathf.Max(original.r, Mathf.Max(original.g, original.b)) / RedReference, 0.4f, 1.3f);
            Color c = color * k;
            c.a = original.a;
            return c;
        }
    }
}
