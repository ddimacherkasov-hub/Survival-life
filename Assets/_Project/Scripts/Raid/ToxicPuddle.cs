using System.Collections.Generic;
using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Ядовитая лужа завода: неровное пятно из нескольких слившихся кругов. Жжёт и замедляет всех, кто в неё зашёл, — и врагов тоже.
    /// Зомби и мародёры обходят её: под лужей лежат плоские коробки с меткой <see cref="NavMeshNoWalk"/>.
    /// Вид (<c>AcidSurface.shader</c>, _Shape 2) и коробки собирает генератор по той же <see cref="Depth(float, float)"/>.
    /// </summary>
    public class ToxicPuddle : MonoBehaviour
    {
        private const float TickInterval = 0.25f;
        private const float Blend = 1.1f;     // насколько мягко сливаются круги, м
        private const float SafeEdge = 0.15f; // самый край не жжёт: видно, что ещё не зашёл

        [Tooltip("Круги пятна в координатах лужи: x, радиус, z")]
        [SerializeField] private Vector3[] blobs = new Vector3[0];
        [SerializeField] private float dps = 8f;
        [Range(0.1f, 1f)] [SerializeField] private float slow = 0.6f;

        private readonly HashSet<Health> hit = new HashSet<Health>();
        private readonly Collider[] found = new Collider[48];
        private Vector3 centre;
        private Vector3 half;
        private float nextTick;

        public IReadOnlyList<Vector3> Blobs => blobs;
        public float Dps => dps;

        /// <summary>Глубина в точке карты: больше нуля — внутри лужи, меньше — сколько метров до края.</summary>
        public float Depth(Vector3 world) => Depth(world.x - transform.position.x, world.z - transform.position.z);

        /// <summary>То же в координатах лужи.</summary>
        public float Depth(float x, float z)
        {
            float depth = float.MinValue;
            foreach (Vector3 blob in blobs)
            {
                float dx = x - blob.x, dz = z - blob.z;
                float own = blob.y - Mathf.Sqrt(dx * dx + dz * dz);
                if (depth < -1000f)
                {
                    depth = own;
                    continue;
                }
                float share = Mathf.Clamp01(0.5f + 0.5f * (own - depth) / Blend);
                depth = Mathf.Lerp(depth, own, share) + Blend * share * (1f - share);
            }
            return depth;
        }

        /// <summary>Прямоугольник вокруг пятна (x, z) в координатах лужи.</summary>
        public Rect Area
        {
            get
            {
                Vector2 min = Vector2.one * float.MaxValue, max = Vector2.one * float.MinValue;
                foreach (Vector3 blob in blobs)
                {
                    min = Vector2.Min(min, new Vector2(blob.x - blob.y, blob.z - blob.y));
                    max = Vector2.Max(max, new Vector2(blob.x + blob.y, blob.z + blob.y));
                }
                return blobs.Length > 0 ? Rect.MinMaxRect(min.x - 0.4f, min.y - 0.4f, max.x + 0.4f, max.y + 0.4f) : default;
            }
        }

        private void Start()
        {
            Rect area = Area;
            centre = transform.position + new Vector3(area.center.x, 1f, area.center.y);
            half = new Vector3(area.width * 0.5f, 1.2f, area.height * 0.5f);
            nextTick = Time.time + Random.value * TickInterval; // лужи считают по очереди, а не все в один кадр
        }

        /// <summary>Герой в болотниках: жжёт слабее.</summary>
        internal static float Share(Health who) => who.TryGetComponent(out Player.PlayerMovement hero) ? hero.PuddleShare : 1f;

        private void Update()
        {
            if (Time.time < nextTick)
            {
                return;
            }
            nextTick = Time.time + TickInterval;
            int count = Physics.OverlapBoxNonAlloc(centre, half, found, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            hit.Clear();
            for (int i = 0; i < count; i++)
            {
                Health health = found[i].GetComponentInParent<Health>();
                if (health == null || !health.IsAlive || health.Team == Team.Neutral || !hit.Add(health)
                    || Depth(health.transform.position) < SafeEdge)
                {
                    continue;
                }
                DamageCalc.Apply(health, dps * TickInterval * Share(health), DamageType.Acid);
                if (slow < 1f && health.TryGetComponent(out ISlowable slowable))
                {
                    slowable.ApplySlow(slow, TickInterval * 2.5f);
                }
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Vector3[] shape) => blobs = shape;
#endif
    }
}
