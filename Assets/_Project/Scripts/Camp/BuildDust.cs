using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Облако пыли, когда постройка достроена (18.12): несколько пыльных комков разлетаются от основания,
    /// поднимаются и тают. Без частиц и своих материалов — на телефоне дёшево; живёт меньше секунды.
    /// </summary>
    public class BuildDust : MonoBehaviour
    {
        private const float Life = 0.9f;
        private const int Puffs = 10;

        private Transform[] puffs;
        private Vector3[] velocity;
        private float[] size;
        private float started;

        public static void Spawn(Vector3 position, Vector2 footprint, Material material)
        {
            var root = new GameObject("BuildDust");
            root.transform.position = position;
            root.AddComponent<BuildDust>().Init(footprint, material);
        }

        private void Init(Vector2 footprint, Material material)
        {
            started = Time.time;
            puffs = new Transform[Puffs];
            velocity = new Vector3[Puffs];
            size = new float[Puffs];
            var block = new MaterialPropertyBlock();
            float rx = footprint.x * 0.45f;
            float rz = footprint.y * 0.45f;
            for (int i = 0; i < Puffs; i++)
            {
                GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.name = "Puff";
                Destroy(puff.GetComponent<Collider>());
                puff.transform.SetParent(transform, false);
                float a = i * Mathf.PI * 2f / Puffs + Random.Range(-0.2f, 0.2f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                puff.transform.localPosition = new Vector3(dir.x * rx, 0.2f, dir.z * rz);
                velocity[i] = dir * Random.Range(1.2f, 2.2f) + Vector3.up * Random.Range(0.6f, 1.2f);
                size[i] = Random.Range(0.5f, 0.9f) * Mathf.Clamp(Mathf.Min(footprint.x, footprint.y) * 0.25f, 0.6f, 1.4f);
                puff.transform.localScale = Vector3.one * size[i] * 0.4f;
                var renderer = puff.GetComponent<Renderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (material != null)
                {
                    renderer.sharedMaterial = material;
                }
                Color dust = Color.Lerp(new Color(0.72f, 0.65f, 0.52f), new Color(0.82f, 0.78f, 0.7f), Random.value);
                block.SetColor("_BaseColor", dust);
                block.SetColor("_Color", dust);
                renderer.SetPropertyBlock(block);
                puffs[i] = puff.transform;
            }
        }

        private void Update()
        {
            float t = (Time.time - started) / Life;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            float slow = 1f - t;
            for (int i = 0; i < puffs.Length; i++)
            {
                puffs[i].localPosition += velocity[i] * slow * Time.deltaTime;
                // Растёт в начале, потом тает
                float scale = size[i] * (t < 0.3f ? Mathf.Lerp(0.4f, 1f, t / 0.3f) : Mathf.Lerp(1f, 0f, (t - 0.3f) / 0.7f));
                puffs[i].localScale = Vector3.one * scale;
            }
        }
    }
}
