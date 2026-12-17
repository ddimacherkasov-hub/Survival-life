using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Горение: урон огнём раз в 0.25 с, пока не истечёт время. Над целью пляшет огонёк.
    /// Вешается сам через <see cref="Apply"/>. Цели с иммунитетом к огню не поджигаются.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class BurnEffect : MonoBehaviour
    {
        private const float TickInterval = 0.25f;

        private Health health;
        private float damagePerSecond;
        private float endTime;
        private float nextTick;
        private Transform flame;
        private Renderer flameRenderer;
        private FireArea fire;

        public bool IsBurning => Time.time < endTime;

        /// <summary>Поджечь цель (или продлить/усилить горение).</summary>
        public static void Apply(Health target, float dps, float duration)
        {
            if (target == null || !target.IsAlive || dps <= 0f || duration <= 0f ||
                DamageCalc.IsImmune(target, DamageType.Fire))
            {
                return;
            }

            if (!target.TryGetComponent(out BurnEffect burn))
            {
                burn = target.gameObject.AddComponent<BurnEffect>();
            }
            burn.Ignite(dps, duration);
        }

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        private void Ignite(float dps, float duration)
        {
            damagePerSecond = Mathf.Max(damagePerSecond * (IsBurning ? 1f : 0f), dps);
            if (!IsBurning)
            {
                nextTick = Time.time + TickInterval;
            }
            endTime = Mathf.Max(endTime, Time.time + duration);
            enabled = true;
            EnsureFlame();
        }

        private void Update()
        {
            if (health == null || !health.IsAlive || Time.time >= endTime)
            {
                Extinguish();
                return;
            }

            AnimateFlame();

            if (Time.time >= nextTick)
            {
                nextTick += TickInterval;
                DamageCalc.Apply(health, damagePerSecond * TickInterval, DamageType.Fire);
            }
        }

        private void EnsureFlame()
        {
            if (fire != null)
            {
                fire.Play();
                return;
            }
            if (flame == null)
            {
                // Частицы огня (меню Survival Life → Effects → Create Fire); нет — старый огонёк-шарик
                fire = FireArea.SpawnOnBody(transform, FlameTop() * 0.55f);
                if (fire != null)
                {
                    return;
                }
            }
            if (flame != null)
            {
                flame.gameObject.SetActive(true);
                return;
            }

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "BurnFlame";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            flame = go.transform;
            flameRenderer = go.GetComponent<Renderer>();
            flameRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(1f, 0.5f, 0.1f));
            flameRenderer.SetPropertyBlock(block);
        }

        /// <summary>Высота макушки над точкой цели (по коллайдеру).</summary>
        private float FlameTop()
        {
            var col = GetComponent<Collider>();
            if (col != null && col.enabled)
            {
                return col.bounds.max.y - transform.position.y + 0.15f;
            }
            return 1.2f;
        }

        private void AnimateFlame()
        {
            if (flame == null)
            {
                return;
            }

            float top = FlameTop();
            float flicker = 0.35f + Mathf.Sin(Time.time * 25f) * 0.06f + Mathf.Sin(Time.time * 11f) * 0.05f;
            flame.position = transform.position + Vector3.up * top;
            flame.localScale = Vector3.one * flicker / Mathf.Max(0.01f, transform.lossyScale.x);
        }

        private void Extinguish()
        {
            damagePerSecond = 0f;
            if (fire != null)
            {
                fire.Stop();
            }
            if (flame != null)
            {
                flame.gameObject.SetActive(false);
            }
            enabled = false;
        }
    }
}
