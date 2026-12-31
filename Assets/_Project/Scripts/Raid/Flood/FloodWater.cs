using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Вода одного района Затопленного города. Земля везде плоская, а глубина хранится картой: сколько метров воды в каждой точке при
    /// полном разливе (меньше нуля — суша). Мелко — идёшь медленно и плещешь на всю улицу, глубоко — не пройти, но стрелять через воду можно.
    /// Шлюз (<see cref="FloodSluice"/>) зовёт <see cref="Drain"/>: уровень падает, глубокое становится мелким, мелкое — сухим.
    /// Карту, сетку и преграды собирает генератор (<c>FloodBuilder.cs</c>). Герой, враги и шаги сами спрашивают <see cref="DepthAt"/>.
    /// </summary>
    public partial class FloodWater : MonoBehaviour
    {
        /// <summary>Глубже этого не пройти, м.</summary>
        public const float Deep = 0.9f;
        /// <summary>Мельче этого — просто мокро, м.</summary>
        public const float Wet = 0.08f;

        private const int MostMen = 8; // как FLOOD_MEN в шейдере
        private const float SplashEvery = 0.55f;
        private const float MenEvery = 0.2f;
        private const float MenReach = 24f; // дальше — за краем кадра

        private static readonly int DropId = Shader.PropertyToID("_Drop");
        private static readonly int CountId = Shader.PropertyToID("_SLFloodCount");
        private static readonly int ManId = Shader.PropertyToID("_SLFloodMan");

        [NoAutoStaticsCleanup] // чистит себя сам: район уходит со сцены — уходит и из списка
        private static readonly List<FloodWater> all = new List<FloodWater>();

        [Tooltip("Прямоугольник района: x, z")]
        [SerializeField] private Rect area;
        [Tooltip("Точек карты глубины по x и z (шаг ровный)")]
        [SerializeField] private Vector2Int nodes;
        [Tooltip("Карта глубины: байт на точку, шаг 2 см от −1 м (<see cref=\"Pack\"/>). Так сцена города легче в десять раз")]
        [SerializeField, HideInInspector] private byte[] bed = new byte[0];
        [SerializeField] private Renderer[] surfaces = new Renderer[0];
        [Tooltip("На сколько метров шлюз опускает воду")]
        [SerializeField] private float drainDrop = 1.3f;
        [Tooltip("Доля скорости на мелководье")]
        [Range(0.2f, 1f)] [SerializeField] private float wadeSpeed = 0.62f;
        [Tooltip("Как далеко слышен плеск героя, м")]
        [SerializeField] private float splashNoise = 11f;
        [Tooltip("Преграды там, где после спуска можно пройти. Вечная глубина стоит отдельно и не выключается")]
        [SerializeField] private GameObject deepFull;

        private readonly Vector4[] men = new Vector4[MostMen];
        private readonly List<(Transform body, Vector3 last)> walkers = new List<(Transform, Vector3)>();
        private Material material;
        private PlayerMovement hero;
        private float drop, sluice, drainFrom, drainTime, nextSplash, nextMen;
        private float ebb, ebbFrom, ebbDown, ebbHold, ebbUp;
        private bool draining;

        /// <summary>Воду уже спустили (или как раз спускают).</summary>
        public bool Open { get; private set; }
        /// <summary>0 — полный разлив, 1 — спущено.</summary>
        public float Drained => drainDrop > 0f ? sluice / drainDrop : 1f;
        /// <summary>Воду ненадолго увели вентилем (<see cref="Ebb"/>), и она ещё не вернулась.</summary>
        public bool Ebbing => ebb > 0f;

        /// <summary>Глубина в точке карты сейчас, м. Ноль и меньше — сухо. Где воды нет вовсе — сразу ноль.</summary>
        public static float DepthAt(Vector3 world)
        {
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].area.Contains(new Vector2(world.x, world.z)))
                {
                    return all[i].Here(world.x, world.z);
                }
            }
            return 0f;
        }

        public static bool IsWet(Vector3 world) => all.Count > 0 && DepthAt(world) > Wet;

        /// <summary>0 — сухо, 1 — стоит в воде как следует. У берега нарастает плавно.</summary>
        public static float WetnessAt(Vector3 world) => all.Count > 0 ? Mathf.InverseLerp(Wet, 0.35f, DepthAt(world)) : 0f;

        /// <summary>Доля скорости в этой точке: 1 на суше, меньше в воде. У берега замедляет плавно.</summary>
        public static float SpeedAt(Vector3 world)
        {
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].area.Contains(new Vector2(world.x, world.z)))
                {
                    return Mathf.Lerp(1f, all[i].wadeSpeed, Mathf.InverseLerp(Wet, 0.35f, all[i].Here(world.x, world.z)));
                }
            }
            return 1f;
        }

        private float Here(float x, float z)
        {
            float u = (x - area.xMin) / area.width * (nodes.x - 1), v = (z - area.yMin) / area.height * (nodes.y - 1);
            int i = Mathf.Clamp((int)u, 0, nodes.x - 2), j = Mathf.Clamp((int)v, 0, nodes.y - 2);
            float low = Mathf.Lerp(bed[j * nodes.x + i], bed[j * nodes.x + i + 1], u - i);
            float high = Mathf.Lerp(bed[(j + 1) * nodes.x + i], bed[(j + 1) * nodes.x + i + 1], u - i);
            return Unpack(Mathf.Lerp(low, high, v - j)) - drop;
        }

        /// <summary>Глубина от −1 до 4,1 м в байт и обратно.</summary>
        public static byte Pack(float metres) => (byte)Mathf.Clamp(Mathf.RoundToInt((metres + 1f) * 50f), 0, 255);
        public static float Unpack(float packed) => packed * 0.02f - 1f;

        private void Awake()
        {
            if (surfaces.Length > 0)
            {
                material = new Material(surfaces[0].sharedMaterial); // уровень у каждого района свой
                foreach (Renderer surface in surfaces)
                {
                    surface.sharedMaterial = material;
                }
            }
            Show();
            Block();
        }

        private void OnEnable() => all.Add(this);

        private void OnDisable()
        {
            all.Remove(this);
            if (all.Count == 0)
            {
                Shader.SetGlobalFloat(CountId, 0f);
            }
        }

        private void OnDestroy() => Destroy(material);

        private void Start() => hero = FindAnyObjectByType<PlayerMovement>();

        /// <summary>Спустить воду за столько секунд.</summary>
        public void Drain(float seconds)
        {
            if (Open)
            {
                return;
            }
            Open = true;
            draining = true;
            drainFrom = Time.time;
            drainTime = Mathf.Max(0.01f, seconds);
        }

        /// <summary>Воды здесь больше нет: город спустили ещё в прошлый раз.</summary>
        public void Dry()
        {
            Open = true;
            draining = false;
            drop = sluice = drainDrop;
            Show();
            Block();
        }

        /// <summary>
        /// Отлив у пристани: вода падает ещё на <paramref name="metres"/>, держится и возвращается сама. Преграды глубины при этом стоят:
        /// ходить по дну нельзя, это только для Паромщика.
        /// </summary>
        public void Ebb(float metres, float down, float hold, float up)
        {
            ebb = metres;
            ebbFrom = Time.time;
            ebbDown = Mathf.Max(0.01f, down);
            ebbHold = hold;
            ebbUp = Mathf.Max(0.01f, up);
        }

        private void Update()
        {
            if (ebb > 0f)
            {
                float t = Time.time - ebbFrom, back = t - ebbDown - ebbHold;
                float low = back < 0f ? Mathf.SmoothStep(0f, 1f, t / ebbDown) : 1f - Mathf.SmoothStep(0f, 1f, back / ebbUp);
                drop = sluice + ebb * low;
                if (back >= ebbUp)
                {
                    ebb = 0f;
                    drop = sluice;
                }
                Show();
            }
            if (draining)
            {
                float share = Mathf.Clamp01((Time.time - drainFrom) / drainTime);
                sluice = drainDrop * Mathf.SmoothStep(0f, 1f, share);
                if (ebb <= 0f)
                {
                    drop = sluice;
                }
                Show();
                if (share >= 1f)
                {
                    draining = false;
                    Block();
                }
            }
            if (hero == null || all[0] != this) // плеск и круги — одни на все районы
            {
                return;
            }
            if (hero.IsMoving && Time.time >= nextSplash && IsWet(hero.transform.position))
            {
                nextSplash = Time.time + SplashEvery;
                NoiseEvents.Emit(hero.transform.position, splashNoise * hero.PuddleShare);
            }
            if (Time.time >= nextMen)
            {
                nextMen = Time.time + MenEvery;
                FindWalkers();
            }
            DrawRings();
        }

        private void Show()
        {
            if (material != null)
            {
                material.SetFloat(DropId, drop);
            }
        }

        private void Block()
        {
            if (deepFull != null)
            {
                deepFull.SetActive(!Open || draining);
            }
        }

        private void FindWalkers()
        {
            walkers.Clear();
            Vector3 centre = hero.transform.position;
            walkers.Add((hero.transform, centre));
            foreach (UnityEngine.AI.NavMeshAgent agent in FindObjectsByType<UnityEngine.AI.NavMeshAgent>())
            {
                if (walkers.Count == MostMen)
                {
                    break;
                }
                Vector3 at = agent.transform.position;
                if (agent.enabled && (at - centre).sqrMagnitude < MenReach * MenReach && IsWet(at))
                {
                    walkers.Add((agent.transform, at));
                }
            }
        }

        private void DrawRings()
        {
            int count = 0;
            for (int i = 0; i < walkers.Count; i++)
            {
                (Transform body, Vector3 last) = walkers[i];
                if (body == null)
                {
                    continue;
                }
                Vector3 at = body.position;
                float speed = Time.deltaTime > 0f ? (at - last).magnitude / Time.deltaTime : 0f;
                float before = men[count].z;
                walkers[i] = (body, at);
                if (IsWet(at))
                {
                    men[count++] = new Vector4(at.x, at.z, Mathf.MoveTowards(before, Mathf.Clamp01(speed / 2f), Time.deltaTime * 4f), 0f);
                }
            }
            Shader.SetGlobalFloat(CountId, count);
            if (count > 0)
            {
                Shader.SetGlobalVectorArray(ManId, men);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Rect rect, Vector2Int count, byte[] map, Renderer[] water, GameObject whenFull, float drain)
        {
            area = rect;
            nodes = count;
            bed = map;
            surfaces = water;
            deepFull = whenFull;
            drainDrop = drain;
        }
#endif
    }
}
