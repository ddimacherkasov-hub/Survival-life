using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Машина с сигнализацией (лабиринт Свалки). Попала пуля или задел герой: <see cref="duration"/> секунд воет,
    /// мигает поворотниками и пускает по земле волны, а зомби, которые её слышат, бегут к герою, даже если он уже отошёл. Срабатывает один раз за рейд.
    /// До этого о ней предупреждает красный огонёк в салоне. Зомби, задевшие машину, её не включают.
    /// </summary>
    public class AlarmCar : MonoBehaviour, IBulletReaction
    {
        private const int WavePoints = 56;
        private const float WaveHeight = 0.07f;

        [SerializeField] private float duration = 12f;
        [Tooltip("Радиус слышимости. Спящих зомби спавнер зон будит ещё дальше (×1.6)")]
        [SerializeField] private float noiseRadius = 30f;
        [Tooltip("Как часто сигнал повторяется, с: шум и волна на земле")]
        [SerializeField] private float pulse = 1.5f;
        [Tooltip("Расстояние от края героя до кузова, на котором считается, что он задел машину")]
        [SerializeField] private float touchGap = 0.12f;
        [SerializeField] private BoxCollider body;
        [Tooltip("Красный огонёк в салоне: медленно мигает, пока сигнализация цела")]
        [SerializeField] private Renderer warningLight;
        [Tooltip("Поворотники по углам: мигают, пока машина воет")]
        [SerializeField] private Renderer[] blinkers = new Renderer[0];

        [Header("Волна на земле")]
        [SerializeField] private Material waveMaterial;
        [SerializeField] private float waveRadius = 13f;
        [SerializeField] private Color waveColor = new Color(1f, 0.35f, 0.12f, 0.85f);

        private Transform player;
        private float playerRadius = 0.5f;
        private float howlUntil;
        private float nextPulse;
        private float waveStart = -10f;
        private LineRenderer wave;
        private bool used;

        /// <summary>Уже сработала (воет или отвыла).</summary>
        public bool Used => used;

        /// <summary>Воет прямо сейчас.</summary>
        public bool Howling => used && Time.time < howlUntil;

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
            if (go != null && go.TryGetComponent(out CharacterController controller))
            {
                playerRadius = controller.radius;
            }
            ShowBlinkers(false);
        }

        public void OnBulletHit() => Trigger();

        private void Trigger()
        {
            if (used)
            {
                return;
            }
            used = true;
            howlUntil = Time.time + duration;
            nextPulse = Time.time;
            RaidNotice.Show(Loc.Get("ui.raid.car_alarm"));
        }

        private void Update()
        {
            if (!used)
            {
                if (warningLight != null)
                {
                    warningLight.enabled = Mathf.Repeat(Time.time, 1.4f) < 0.9f;
                }
                if (PlayerTouches())
                {
                    Trigger();
                }
                return;
            }

            if (Time.time < howlUntil)
            {
                bool lit = Mathf.Repeat(Time.time * 2.5f, 1f) < 0.55f;
                ShowBlinkers(lit);
                if (warningLight != null)
                {
                    warningLight.enabled = !lit;
                }
                if (Time.time >= nextPulse)
                {
                    nextPulse = Time.time + pulse;
                    waveStart = Time.time;
                    NoiseEvents.RaiseAlarm(transform.position, noiseRadius, howlUntil - Time.time); // бегут к герою, пока воет
                }
                DrawWave();
                return;
            }

            // Отвыла: огни погасли, больше не сработает
            ShowBlinkers(false);
            if (warningLight != null)
            {
                warningLight.enabled = false;
            }
            if (wave != null)
            {
                Destroy(wave.gameObject);
            }
            enabled = false;
        }

        private bool PlayerTouches()
        {
            if (player == null || body == null)
            {
                return false;
            }
            Vector3 p = player.position;
            if ((p - transform.position).sqrMagnitude > 16f)
            {
                return false;
            }
            Vector3 d = body.ClosestPoint(p) - p;
            d.y = 0f;
            float reach = playerRadius + touchGap;
            return d.sqrMagnitude <= reach * reach;
        }

        private void ShowBlinkers(bool on)
        {
            foreach (Renderer blinker in blinkers)
            {
                if (blinker != null)
                {
                    blinker.enabled = on;
                }
            }
        }

        private void DrawWave()
        {
            if (wave == null)
            {
                var go = new GameObject("AlarmWave");
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(
                    new Vector3(transform.position.x, WaveHeight, transform.position.z), Quaternion.Euler(90f, 0f, 0f));
                wave = go.AddComponent<LineRenderer>();
                wave.sharedMaterial = waveMaterial;
                wave.useWorldSpace = false;
                wave.loop = true;
                wave.alignment = LineAlignment.TransformZ; // лежит на земле
                wave.positionCount = WavePoints;
                wave.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                wave.receiveShadows = false;
            }
            float t = Mathf.Clamp01((Time.time - waveStart) / (pulse * 0.9f));
            float radius = Mathf.Lerp(1.5f, waveRadius, 1f - (1f - t) * (1f - t));
            for (int i = 0; i < WavePoints; i++)
            {
                float a = i * Mathf.PI * 2f / WavePoints;
                wave.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            wave.widthMultiplier = Mathf.Lerp(0.55f, 0.2f, t);
            Color c = waveColor;
            c.a *= 1f - t * t;
            wave.startColor = c;
            wave.endColor = c;
        }

#if UNITY_EDITOR
        public void SetupInEditor(BoxCollider carBody, Renderer warning, Renderer[] turnLights, Material waveMat)
        {
            body = carBody;
            warningLight = warning;
            blinkers = turnLights;
            waveMaterial = waveMat;
        }
#endif
    }
}
