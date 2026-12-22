using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Обломок (кусок машины), который Бугай кидает по дуге. Приземляется в точку,
    /// отмеченную красным кругом, и бьёт всех героев в радиусе.
    /// </summary>
    public class BossDebris : MonoBehaviour
    {
        private Vector3 from;
        private Vector3 to;
        private float flightTime;
        private float arcHeight;
        private float radius;
        private float damage;
        private float startTime;
        private Vector3 spin;
        private System.Action<Vector3> onLanded;

        public static void Launch(Vector3 from, Vector3 to, float flightTime, float radius, float damage,
            Material material, float size, System.Action<Vector3> landed = null,
            GameObject model = null, Quaternion? rotation = null)
        {
            GameObject go = CreateChunk(from, material, size, model);
            if (rotation.HasValue)
            {
                go.transform.rotation = rotation.Value;
            }
            var debris = go.AddComponent<BossDebris>();
            debris.from = from;
            debris.to = new Vector3(to.x, 0.3f, to.z);
            debris.flightTime = Mathf.Max(0.2f, flightTime);
            debris.arcHeight = 4f + Vector3.Distance(from, to) * 0.25f;
            debris.radius = radius;
            debris.damage = damage;
            debris.startTime = Time.time;
            debris.spin = Random.onUnitSphere * 360f;
            debris.onLanded = landed;
        }

        /// <summary>Только вид обломка — и для полёта, и в руках Бугая перед броском. Есть модель — она вместо кубика.</summary>
        public static GameObject CreateChunk(Vector3 position, Material material, float size, GameObject model = null)
        {
            if (model != null)
            {
                return Instantiate(model, position, Quaternion.identity);
            }
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "BossDebris";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = position;
            go.transform.localScale = new Vector3(size * 1.4f, size * 0.7f, size);
            if (material != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = material;
            }
            return go;
        }

        private void Update()
        {
            float t = (Time.time - startTime) / flightTime;
            if (t >= 1f)
            {
                Land();
                return;
            }

            Vector3 position = Vector3.Lerp(from, to, t);
            position.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
            transform.position = position;
            transform.Rotate(spin * Time.deltaTime, Space.Self);
        }

        private void Land()
        {
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team != Team.Player)
                {
                    continue;
                }
                Vector3 d = h.transform.position - to;
                d.y = 0f;
                if (d.magnitude <= radius)
                {
                    h.TakeDamage(damage);
                }
            }

            onLanded?.Invoke(to);
            NoiseEvents.Emit(to, 12f);
            IsometricCameraFollow.ShakeMain(0.25f, 0.3f);
            Destroy(gameObject);
        }
    }
}
