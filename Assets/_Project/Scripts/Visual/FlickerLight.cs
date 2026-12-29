using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Неровный свет завода: старая лампа, которая моргает и гаснет, отсвет печи или вспышка вместе с искрами
    /// (тогда свет горит только в начале каждого круга частиц).
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class FlickerLight : MonoBehaviour
    {
        public enum Kind { Lamp, Fire, Sparks }

        [SerializeField] private Kind kind;
        [SerializeField] private float strength = 2f;
        [Tooltip("Искры, вместе с которыми вспыхивает свет")]
        [SerializeField] private ParticleSystem sparks;

        private const float Flash = 0.42f;

        private Light glow;
        private float seed;

        private void Awake()
        {
            glow = GetComponent<Light>();
            seed = Mathf.Repeat(transform.position.x * 7.31f + transform.position.z * 3.17f, 50f); // у каждой лампы свой ритм
        }

        private void Update()
        {
            float level = Level();
            glow.intensity = strength * level;
            glow.enabled = level > 0.02f;
        }

        private float Level()
        {
            float time = Time.time + seed;
            switch (kind)
            {
                case Kind.Fire:
                    return 0.72f + 0.42f * Mathf.PerlinNoise(time * 2.6f, seed);
                case Kind.Sparks:
                    float since = sparks != null ? sparks.time : Flash;
                    return since < Flash ? Mathf.PerlinNoise(time * 34f, seed) * (1f - since / Flash) * 1.8f : 0f;
                default:
                    return RaidConditions.Current.Night ? 0f : Tremble(time, seed); // ночью за эту лампу светит NightLamps
            }
        }

        /// <summary>Как сейчас горит моргающая лампа: 1 — ровно, около нуля — погасла.</summary>
        public static float LampLevel(float now, Vector3 place)
        {
            float own = Mathf.Repeat(place.x * 7.31f + place.z * 3.17f, 50f);
            return Tremble(now + own, own);
        }

        // Горит ровно, а раз в несколько секунд сыплется дрожью и гаснет
        private static float Tremble(float time, float own)
        {
            if (Mathf.PerlinNoise(time * 0.33f, own) > 0.42f)
            {
                return 1f;
            }
            return Mathf.PerlinNoise(time * 17f, own + 9f) > 0.46f ? 0.85f : 0.05f;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Kind look, float power, ParticleSystem with = null)
        {
            kind = look;
            strength = power;
            sparks = with;
        }
#endif
    }
}
