using System;
using SurvivalLife.Combat;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Прожектор на вышке: пятно света ходит по плацу. Постоял в пятне — тревога (<see cref="SearchlightYard"/>).
    /// За машиной или стеной луч не достаёт. Погасить можно двумя путями: прострелить (коробка по всей высоте вышки) или
    /// обесточить все сразу рубильником в щитовой.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Searchlight : MonoBehaviour
    {
        internal const int Round = 28;
        private const float Shown = 60f; // дальше от героя луч не рисуем
        private const float SpotHeight = 0.07f;

        private static readonly int ColorId = Shader.PropertyToID("_BeamColor");

        [SerializeField] private Transform head;
        [Tooltip("Разбитая голова — вместо целой, когда погас")]
        [SerializeField] private GameObject broken;
        [Tooltip("По каким точкам на земле ходит пятно (по кругу)")]
        [SerializeField] private Vector3[] path = new Vector3[0];
        [Tooltip("Катер, который везёт прожектор: точки пути считаются от него. Пусто — стоит на вышке")]
        [SerializeField] private Transform carrier;
        [Tooltip("Дальше этого от прожектора луч за героем не идёт (0 — без предела)")]
        [SerializeField] private float reach;
        [SerializeField] private float radius = 4.4f;
        [SerializeField] private float speed = 4.6f;
        [Tooltip("Скорость, пока ведёт героя: убежать можно")]
        [SerializeField] private float huntSpeed = 4.1f;
        [Tooltip("Столько секунд в пятне — и тревога")]
        [SerializeField] private float noticeTime = 0.75f;
        [SerializeField] private Color calm = new Color(1f, 0.93f, 0.68f), alarm = new Color(1f, 0.22f, 0.12f);

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly Vector3[] ring = new Vector3[Round * 2 + 2];
        private Health health;
        private Transform hero;
        private NightLamps night;
        private int lamp = -1;
        private Mesh spotMesh, coneMesh;
        private MeshRenderer spot, cone;
        private Material material;
        private Vector3 at;
        private int next = 1;
        private float seen, huntUntil;
        private Vector3 carried;

        /// <summary>Погас: разбит или без тока.</summary>
        public bool IsOut { get; private set; }
        /// <summary>Герой сейчас в пятне и виден.</summary>
        public bool Sees { get; private set; }
        public bool Hunting => Time.time < huntUntil;
        public Vector3 Spot => at;
        /// <summary>На катере: по какому борту светить (1 — правый, −1 — левый).</summary>
        public float Side { get; set; } = 1f;
        public float Radius => radius;
        public Vector3 Head => head != null ? head.position : transform.position + Vector3.up * 7f;

        /// <summary>Заметил героя: тревога.</summary>
        public event Action<Searchlight> Caught;
        /// <summary>Погас. true — прострелили, false — обесточили.</summary>
        public event Action<Searchlight, bool> WentOut;

        private void Awake()
        {
            health = GetComponent<Health>();
            at = path.Length > 0 ? Point(0) : transform.position;
        }

        private Vector3 Point(int index)
        {
            if (carrier == null)
            {
                return path[index];
            }
            Vector3 point = path[index];
            point.x *= Side;
            point = carrier.TransformPoint(point);
            point.y = 0f;
            return point;
        }

        private bool TooFar()
        {
            Vector3 d = hero.position - Head;
            d.y = 0f;
            return reach > 0f && d.sqrMagnitude > reach * reach;
        }

        private void OnEnable() => health.Died += OnBroken;
        private void OnDisable() => health.Died -= OnBroken;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            night = FindAnyObjectByType<NightLamps>();
            carried = carrier != null ? carrier.position : Vector3.zero;
            material = new Material(Resources.Load<Shader>("Shaders/SearchBeam"));
            spotMesh = Disc();
            coneMesh = Cone(ring);
            spot = Part("Spot", spotMesh);
            cone = Part("Beam", coneMesh);
        }

        private void OnDestroy()
        {
            foreach (UnityEngine.Object made in new UnityEngine.Object[] { material, spotMesh, coneMesh, spot != null ? spot.gameObject : null, cone != null ? cone.gameObject : null })
            {
                if (made != null)
                {
                    Destroy(made);
                }
            }
        }

        private void Update()
        {
            if (IsOut || hero == null || path.Length < 2)
            {
                return;
            }
            if (Hunting && TooFar())
            {
                huntUntil = 0f;
            }
            if (carrier != null)
            {
                at += carrier.position - carried; // пятно едет вместе с катером
                carried = carrier.position;
            }
            bool follow = Hunting || carrier != null && Sees; // на катере светит человек: задел героя — ведёт за ним
            Vector3 target = follow ? new Vector3(hero.position.x, 0f, hero.position.z) : Point(next);
            at = Vector3.MoveTowards(at, target, (follow ? huntSpeed : speed) * Time.deltaTime);
            if (!follow && (at - target).sqrMagnitude < 0.05f)
            {
                next = (next + 1) % path.Length;
            }
            Sees = InSpot() && !TooFar() && CanSee();
            seen = Mathf.Clamp01(seen + Time.deltaTime / (Sees ? noticeTime : -1.2f));
            if (Sees && seen >= 1f)
            {
                huntUntil = Time.time + 6f;
                Caught?.Invoke(this);
            }
            Draw();
        }

        private bool InSpot()
        {
            Vector3 d = hero.position - at;
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius * 0.92f;
        }

        /// <summary>Луч идёт сверху: спасает только то, что выше героя, — машина, стена, навес.</summary>
        private bool CanSee()
        {
            Vector3 from = Head, to = hero.position + Vector3.up * 0.35f, way = to - from;
            int count = Physics.RaycastNonAlloc(from, way.normalized, hits, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider body = hits[i].collider;
                if (body.transform.IsChildOf(transform) || body.GetComponentInParent<Health>() != null || body.GetComponentInParent<NavMeshAgent>() != null)
                {
                    continue;
                }
                return false;
            }
            return true;
        }

        /// <summary>Снять с тока: гаснет без шума.</summary>
        public void CutPower() => GoOut(false);

        private void OnBroken() => GoOut(true);

        private void GoOut(bool shot)
        {
            if (IsOut)
            {
                return;
            }
            IsOut = true;
            Sees = false;
            spot.enabled = cone.enabled = false;
            if (night != null && lamp >= 0)
            {
                night.Remove(lamp);
            }
            if (shot && head != null && broken != null)
            {
                broken.SetActive(true);
                broken.transform.rotation = head.rotation;
                head.gameObject.SetActive(false);
            }
            if (!shot)
            {
                health.SetTeam(Team.Neutral); // автоприцелу тут делать больше нечего
            }
            foreach (Collider body in GetComponents<Collider>())
            {
                body.isTrigger = shot && body.isTrigger;
            }
            WentOut?.Invoke(this, shot);
        }

        // ---------- Вид ----------

        private MeshRenderer Part(string title, Mesh mesh)
        {
            var go = new GameObject(name + title, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var part = go.GetComponent<MeshRenderer>();
            part.sharedMaterial = material;
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            part.receiveShadows = false;
            return part;
        }

        private void Draw()
        {
            Vector3 away = hero.position - at;
            away.y = 0f;
            bool near = away.sqrMagnitude < Shown * Shown;
            spot.enabled = cone.enabled = near;
            Vector3 from = Head, way = at - from;
            if (head != null)
            {
                head.rotation = Quaternion.LookRotation(way);
            }
            Color color = Color.Lerp(calm, alarm, Hunting ? 1f : seen);
            if (night != null)
            {
                var light = new NightLamps.Lamp
                {
                    at = new Vector3(at.x, 7f, at.z), range = radius * 1.35f, color = color * 0.9f, bounds = new Vector4(-9999f, -9999f, 9999f, 9999f), plain = true,
                };
                if (lamp < 0)
                {
                    lamp = night.Add(light);
                }
                else
                {
                    night.Set(lamp, light);
                }
            }
            if (!near)
            {
                return;
            }
            spot.transform.position = new Vector3(at.x, SpotHeight, at.z);
            spot.transform.localScale = new Vector3(radius, 1f, radius);
            material.SetColor(ColorId, color);
            for (int i = 0; i <= Round; i++)
            {
                float a = i * Mathf.PI * 2f / Round;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ring[i * 2] = from + way.normalized * 0.7f + side * 0.42f;
                ring[i * 2 + 1] = new Vector3(at.x, SpotHeight, at.z) + side * radius;
            }
            coneMesh.vertices = ring;
            coneMesh.RecalculateBounds();
        }

        /// <summary>Круг: внутри ровный свет, по краю — яркий ободок, чтобы границу было видно и днём.</summary>
        internal static Mesh Disc()
        {
            float[] far = { 0f, 0.8f, 0.9f, 0.95f, 1f }, power = { 0.3f, 0.24f, 0.62f, 0.62f, 0f };
            var points = new Vector3[Round * far.Length];
            var colors = new Color[points.Length];
            var faces = new int[Round * (far.Length - 1) * 6];
            for (int k = 0, f = 0; k < far.Length; k++)
            {
                for (int i = 0; i < Round; i++)
                {
                    float a = i * Mathf.PI * 2f / Round;
                    points[k * Round + i] = new Vector3(Mathf.Cos(a) * far[k], 0f, Mathf.Sin(a) * far[k]);
                    colors[k * Round + i] = new Color(1f, 1f, 1f, power[k]);
                    if (k == far.Length - 1)
                    {
                        continue;
                    }
                    int p = k * Round + i, q = k * Round + (i + 1) % Round;
                    foreach (int v in new[] { p, p + Round, q, q, p + Round, q + Round })
                    {
                        faces[f++] = v;
                    }
                }
            }
            return new Mesh { name = "SearchSpot", vertices = points, colors = colors, triangles = faces };
        }

        internal static Mesh Cone(Vector3[] ring)
        {
            var colors = new Color[ring.Length];
            var faces = new int[Round * 6];
            for (int i = 0; i <= Round; i++)
            {
                colors[i * 2] = new Color(1f, 1f, 1f, 0.17f);
                colors[i * 2 + 1] = new Color(1f, 1f, 1f, 0.012f);
                if (i == Round)
                {
                    continue;
                }
                int p = i * 2, f = i * 6;
                faces[f] = p; faces[f + 1] = p + 1; faces[f + 2] = p + 2;
                faces[f + 3] = p + 2; faces[f + 4] = p + 1; faces[f + 5] = p + 3;
            }
            var mesh = new Mesh { name = "SearchBeam", vertices = ring, colors = colors, triangles = faces };
            mesh.MarkDynamic();
            return mesh;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform lightHead, GameObject brokenHead, Vector3[] points)
        {
            head = lightHead;
            broken = brokenHead;
            path = points;
        }

        /// <summary>Прожектор на катере: точки — от катера, луч достаёт не дальше <paramref name="far"/>.</summary>
        public void SetupOnBoatInEditor(Transform boat, Vector3[] points, float far, float spot, float sweep, float chase)
        {
            path = points;
            speed = sweep;
            carrier = boat;
            reach = far;
            radius = spot;
            huntSpeed = chase;
        }
#endif
    }
}
