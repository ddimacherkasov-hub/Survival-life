using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Combat
{
    /// <summary>Гильзы на сцене: один ведущий на всех, новая берёт самую старую, когда запас кончился.</summary>
    public sealed partial class CasingPool : MonoBehaviour
    {
        private const float FadeTime = 0.5f;
        private const float RestSpeed = 0.7f;

        private struct Casing
        {
            public Transform body;
            public MeshFilter shape;
            public Vector3 speed, spin;
            public float floor, radius, born;
            public bool flying, used;
        }

        private ShellCasings data;
        private Casing[] casings;
        private int next;

        public static CasingPool Create(ShellCasings data, int count)
        {
            var pool = new GameObject("ShellCasings").AddComponent<CasingPool>();
            pool.data = data;
            pool.casings = new Casing[Mathf.Max(1, count)];
            return pool;
        }

        // Гильза ждёт, пока герой передёрнет цевьё или затвор
        private ShellCasings.Kind laterLook;
        private ShellCasings.Gun laterGun;
        private Transform laterFrom;
        private float laterAt;

        public void Later(ShellCasings.Kind look, ShellCasings.Gun casing, Transform gun)
        {
            ThrowLater(); // прошлая не успела: выстрелы чаще, чем ход затвора
            laterLook = look;
            laterGun = casing;
            laterFrom = gun;
            laterAt = Time.time + casing.delay;
        }

        private void ThrowLater()
        {
            if (laterLook == null) return;
            if (laterFrom) Throw(laterLook, laterFrom.TransformPoint(laterGun.port), laterFrom.right, laterFrom.forward);
            laterLook = null;
        }

        public void Throw(ShellCasings.Kind look, Vector3 from, Vector3 outward, Vector3 along)
        {
            ref Casing c = ref casings[next];
            next = (next + 1) % casings.Length;
            if (!c.body)
            {
                var go = new GameObject("Casing");
                go.transform.SetParent(transform, false);
                c.shape = go.AddComponent<MeshFilter>();
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = data.material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                c.body = go.transform;
            }
            c.shape.sharedMesh = look.mesh;
            c.radius = look.radius;
            c.body.SetPositionAndRotation(from, Quaternion.LookRotation(along));
            c.body.localScale = Vector3.one;
            c.body.gameObject.SetActive(true);
            c.speed = outward * Random.Range(1.5f, 2.5f) + Vector3.up * Random.Range(1.9f, 2.9f) - along * Random.Range(-.2f, .8f);
            c.spin = new Vector3(Random.Range(-500f, 500f), Random.Range(-900f, 900f), Random.Range(-200f, 200f));
            c.floor = FloorUnder(from + outward * .7f, from.y);
            c.born = Time.time;
            c.flying = c.used = true;
        }

        [NoAutoStaticsCleanup] private static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>Пол под точкой вылета: зомби и сам герой не считаются.</summary>
        private static float FloorUnder(Vector3 point, float height)
        {
            int count = Physics.RaycastNonAlloc(point, Vector3.down, Hits, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].normal.y > .5f && Hits[i].point.y > best && !Hits[i].collider.GetComponentInParent<Health>()) best = Hits[i].point.y;
            }
            return float.IsNegativeInfinity(best) ? height - 1.4f : best;
        }

        private void Update()
        {
            if (laterLook != null && Time.time >= laterAt) ThrowLater();
            float dt = Time.deltaTime;
            for (int i = 0; i < casings.Length; i++)
            {
                ref Casing c = ref casings[i];
                if (!c.used) continue;
                if (c.flying)
                {
                    c.speed += Vector3.down * (data.gravity * dt);
                    Vector3 place = c.body.position + c.speed * dt;
                    Quaternion turn = c.body.rotation * Quaternion.Euler(c.spin * dt);
                    float low = c.floor + c.radius;
                    if (place.y <= low)
                    {
                        place.y = low;
                        // Упала: ложится набок и катится, пока не остановится
                        Vector3 flat = Vector3.ProjectOnPlane(turn * Vector3.forward, Vector3.up);
                        turn = Quaternion.LookRotation(flat.sqrMagnitude > .001f ? flat : Vector3.forward);
                        float up = -c.speed.y * data.bounce;
                        c.speed = new Vector3(c.speed.x * .55f, up, c.speed.z * .55f);
                        c.spin *= .5f;
                        c.flying = up > RestSpeed;
                    }
                    c.body.SetPositionAndRotation(place, turn);
                }
                float left = c.born + data.life - Time.time;
                if (left < FadeTime) c.body.localScale = Vector3.one * Mathf.Clamp01(left / FadeTime);
                if (left <= 0f)
                {
                    c.used = false;
                    c.body.gameObject.SetActive(false);
                }
            }
        }
    }
}
