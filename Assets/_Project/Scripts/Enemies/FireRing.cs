using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Вид огненной волны Пиромана: стена огня бежит от центра вместе с кольцом урона (<see cref="FireWave"/>), за ней — хвост
    /// пламени и угольки. Только вид. Префаб Resources/Effects/FX_FireWave (меню Survival Life → Effects → Create Pyro Fire);
    /// нет префаба — FireWave показывает кольцо из кубиков.
    /// </summary>
    public class FireRing : MonoBehaviour
    {
        public const string ResourcePath = "Effects/FX_FireWave";
        private const float StartRadius = 1f;
        private const float Linger = 1.6f; // догорает хвост

        [SerializeField] private ParticleSystem flames;
        [SerializeField] private ParticleSystem core;
        [SerializeField] private ParticleSystem embers;
        [SerializeField] private Light glow;

        private float maxRadius;
        private float duration;
        private float startTime;
        private float debt;
        private bool low;

        public static FireRing Spawn(Vector3 center, float maxRadius, float duration)
        {
            FireRing prefab = Resources.Load<FireRing>(ResourcePath);
            if (prefab == null)
            {
                return null;
            }
            FireRing ring = Instantiate(prefab, new Vector3(center.x, 0f, center.z), Quaternion.identity);
            ring.maxRadius = maxRadius;
            ring.duration = duration;
            ring.startTime = Time.time;
            ring.low = GameSettings.Quality == 0;
            if (ring.glow != null)
            {
                ring.glow.enabled = !ring.low;
            }
            ring.Front();
            Destroy(ring.gameObject, duration + Linger);
            return ring;
        }

        /// <summary>Передний край: языки бегут наружу ровно с кольцом урона и гаснут у края круга.</summary>
        private void Front()
        {
            int count = low ? 44 : 84;
            float speed = (maxRadius - StartRadius) / duration;
            float turn = Random.value * 360f;
            for (int i = 0; i < count; i++)
            {
                Vector3 way = Direction((i + Random.Range(-0.3f, 0.3f)) * 360f / count + turn);
                Vector3 at = transform.position + way * (StartRadius + Random.Range(-0.35f, 0.15f)) + Vector3.up * Random.Range(0.35f, 0.7f);
                Emit(flames, at, way * speed, Random.Range(1.2f, 1.7f) * (low ? 1.3f : 1f), duration * Random.Range(0.98f, 1.12f));
                if (i % 2 == 0)
                {
                    // Второй ряд чуть позади: кольцо не редеет у края круга
                    Emit(flames, at - way * 0.6f, way * speed * 0.95f, Random.Range(0.9f, 1.3f), duration * Random.Range(0.9f, 1.05f));
                    Emit(core, at + Vector3.down * 0.15f, way * speed, Random.Range(0.8f, 1.2f), duration);
                }
            }
        }

        private void Update()
        {
            float t = (Time.time - startTime) / duration;
            if (glow != null && glow.enabled)
            {
                glow.intensity = Mathf.Clamp01(1.4f - t) * 4f;
                glow.range = Mathf.Lerp(4f, maxRadius + 3f, t);
            }
            if (t >= 1f)
            {
                return;
            }
            // Хвост: чем больше кольцо, тем больше огня надо на его длину
            debt += Mathf.Lerp(60f, 260f, t) * (low ? 0.4f : 1f) * Time.deltaTime;
            for (; debt >= 1f; debt -= 1f)
            {
                float radius = Mathf.Lerp(StartRadius, maxRadius, t) - Random.Range(0.1f, 0.9f);
                Vector3 way = Direction(Random.value * 360f);
                Vector3 at = transform.position + way * radius + Vector3.up * 0.3f;
                Emit(flames, at, way * Random.Range(1f, 3f) + Vector3.up * Random.Range(0.4f, 1.6f), Random.Range(0.6f, 1.1f), Random.Range(0.25f, 0.5f));
                if (Random.value < 0.35f)
                {
                    Emit(embers, at, way * Random.Range(1f, 5f) + Vector3.up * Random.Range(1f, 3.5f), Random.Range(0.06f, 0.12f), Random.Range(0.5f, 1.1f));
                }
            }
        }

        private static Vector3 Direction(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        private static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float life)
        {
            if (system == null)
            {
                return;
            }
            system.Emit(new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startSize = size, startLifetime = life,
                applyShapeToPosition = false,
            }, 1);
        }

#if UNITY_EDITOR
        public void SetupInEditor(ParticleSystem flameSystem, ParticleSystem coreSystem, ParticleSystem emberSystem, Light light)
        {
            flames = flameSystem;
            core = coreSystem;
            embers = emberSystem;
            glow = light;
        }
#endif
    }
}
