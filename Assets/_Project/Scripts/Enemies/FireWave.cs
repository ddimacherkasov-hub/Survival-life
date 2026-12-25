using SurvivalLife.Combat;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Огненная волна Пиромана: кольцо огня расходится от центра до maxRadius.
    /// Герой, которого кольцо задело, получает урон и загорается (один раз за волну).
    /// Спастись — уйти дальше maxRadius до удара (его показывает красный круг-предупреждение).
    /// Вид — <see cref="FireRing"/> (частицы); нет его префаба — кольцо из кубиков.
    /// </summary>
    public class FireWave : MonoBehaviour
    {
        private const int Segments = 40;

        private Transform[] parts;
        private float maxRadius;
        private float duration;
        private float damage;
        private float burnDps;
        private float burnDuration;
        private float startTime;
        private bool hitPlayer;

        public static void Spawn(Vector3 center, float maxRadius, float duration, float damage, float burnDps,
            float burnDuration, Material material)
        {
            var go = new GameObject("FireWave");
            go.transform.position = new Vector3(center.x, 0f, center.z);
            var wave = go.AddComponent<FireWave>();
            wave.maxRadius = maxRadius;
            wave.duration = Mathf.Max(0.1f, duration);
            wave.damage = damage;
            wave.burnDps = burnDps;
            wave.burnDuration = burnDuration;
            wave.startTime = Time.time;
            if (FireRing.Spawn(go.transform.position, maxRadius, wave.duration) == null)
            {
                wave.Build(material);
            }
        }

        private void Build(Material material)
        {
            parts = new Transform[Segments];
            for (int i = 0; i < Segments; i++)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Flame_" + i;
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(transform, false);
                var rend = p.GetComponent<Renderer>();
                if (material != null)
                {
                    rend.sharedMaterial = material;
                }
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                parts[i] = p.transform;
            }
            Place(1f);
        }

        private void Place(float radius)
        {
            float segmentLength = 2f * Mathf.PI * radius / Segments * 1.05f;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                parts[i].localPosition = dir * radius + Vector3.up * 0.5f;
                parts[i].localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir));
                parts[i].localScale = new Vector3(0.5f, 1f, segmentLength);
            }
        }

        private void Update()
        {
            float t = (Time.time - startTime) / duration;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            float radius = Mathf.Lerp(1f, maxRadius, t);
            if (parts != null)
            {
                Place(radius);
            }

            if (hitPlayer)
            {
                return;
            }
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team != Team.Player)
                {
                    continue;
                }
                Vector3 d = h.transform.position - transform.position;
                d.y = 0f;
                // Дальше красного круга не достаёт (0.4 — тело героя); раньше обжигало ещё метр за краем
                if (Mathf.Abs(d.magnitude - radius) <= 1f && d.magnitude <= maxRadius + 0.4f)
                {
                    hitPlayer = true;
                    h.TakeDamage(damage);
                    BurnEffect.Apply(h, burnDps, burnDuration);
                }
            }
        }
    }
}
