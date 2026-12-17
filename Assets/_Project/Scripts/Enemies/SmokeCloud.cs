using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>Дымовая шашка: серые клубы раздуваются и тают (Форточник уходит в дыму).</summary>
    public class SmokeCloud : MonoBehaviour
    {
        private const float Lifetime = 4f;

        private Transform[] puffs;
        private float[] maxSize;
        private Vector3[] drift;
        private float startTime;

        public static void Spawn(Vector3 position, int count, float radius, Material material)
        {
            var go = new GameObject("SmokeCloud");
            go.transform.position = position;
            go.AddComponent<SmokeCloud>().Build(count, radius, material);
        }

        private void Build(int count, float radius, Material material)
        {
            startTime = Time.time;
            puffs = new Transform[count];
            maxSize = new float[count];
            drift = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                p.name = "Puff";
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(transform, false);
                Vector2 o = Random.insideUnitCircle * radius;
                p.transform.localPosition = new Vector3(o.x, Random.Range(0.3f, 1.5f), o.y);
                p.transform.localScale = Vector3.one * 0.2f;
                var rend = p.GetComponent<Renderer>();
                if (material != null)
                {
                    rend.sharedMaterial = material;
                }
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                puffs[i] = p.transform;
                maxSize[i] = Random.Range(1.6f, 3f);
                drift[i] = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.2f, 0.5f), Random.Range(-0.3f, 0.3f));
            }
        }

        private void Update()
        {
            float t = (Time.time - startTime) / Lifetime;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            // Быстро раздулся, долго висит, потом сдувается
            float k = t < 0.15f ? t / 0.15f : t > 0.7f ? 1f - (t - 0.7f) / 0.3f : 1f;
            for (int i = 0; i < puffs.Length; i++)
            {
                puffs[i].localScale = Vector3.one * Mathf.Max(0.05f, maxSize[i] * k);
                puffs[i].localPosition += drift[i] * Time.deltaTime;
            }
        }
    }
}
