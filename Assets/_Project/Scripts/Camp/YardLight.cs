using SurvivalLife.Audio;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Прожектор Дойла на старой радиомачте в углу двора — подарок навсегда «Прожектор на ферму» (<see cref="LastingGifts.YardLight"/>).
    /// Ночью луч ходит по полю за забором, а когда орда у ворот, светит на её сторону. Это только вид: минуту на подготовку
    /// добавляет <see cref="NightAttackController.EarlySeconds"/>. Ставит себя сам, в сцене его нет. Голова — Resources/YardLight.prefab.
    /// </summary>
    public class YardLight : MonoBehaviour
    {
        public const string ResourcePath = "YardLight";
        private static readonly int ColorId = Shader.PropertyToID("_BeamColor");

        /// <summary>Мачта стоит в юго-западном углу (BaseSceneBuilder, «ui.place.old_tower»), фонарь — на перилах её площадки.</summary>
        private static readonly Vector3 Place = new Vector3(-17.55f, 9.3f, -18.45f);
        private static readonly Color Warm = new Color(1f, 0.93f, 0.70f);
        private const float Radius = 3.6f, Speed = 5f, Ground = 0.16f, Muzzle = 0.55f;

        // Тихой ночью — по полю за забором, у которого стоит мачта
        private static readonly Vector3[] Round = { new Vector3(-31f, 0f, 4f), new Vector3(-33f, 0f, -14f), new Vector3(-29f, 0f, -29f), new Vector3(-12f, 0f, -32f), new Vector3(8f, 0f, -31f) };
        // Орда: север, восток, юг, запад — как NightBattleView.SideIndex
        private static readonly Vector3[] Sides = { new Vector3(0f, 0f, 29f), new Vector3(29f, 0f, 0f), new Vector3(0f, 0f, -30f), new Vector3(-30f, 0f, 0f) };

        private readonly Vector3[] ring = new Vector3[Searchlight.Round * 2 + 2];
        private DayCycle day;
        private NightAttackController attacks;
        private Transform head;
        private Material material;
        private Mesh disc, cone;
        private MeshRenderer spot, beam;
        private Vector3 at = Round[0];
        private int next, step = 1;
        private float glow, nextCheck;
        private bool? dark;
        private bool has;

        /// <summary>Для проверок.</summary>
        public Transform Head => head;
        public bool Shines => glow > 0.5f;
        public Vector3 Spot => at;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<CampController>() != null)
            {
                new GameObject("YardLight").AddComponent<YardLight>();
            }
        }

        private void Start()
        {
            day = FindAnyObjectByType<DayCycle>();
            attacks = FindAnyObjectByType<NightAttackController>();
        }

        private void OnDestroy()
        {
            foreach (Object made in new Object[] { material, disc, cone })
            {
                if (made != null)
                {
                    Destroy(made);
                }
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                if (!has && LastingGifts.Has(LastingGifts.YardLight))
                {
                    has = Put();
                }
            }
            if (!has)
            {
                return;
            }
            bool night = day != null && day.IsNight;
            if (night && dark == false)
            {
                SoundPlayer.PlayAt("lamp_on", spot.transform.position); // зажёгся при игроке, а не до загрузки
            }
            dark = night;
            glow = Mathf.MoveTowards(glow, night ? 1f : 0f, Time.deltaTime);
            spot.enabled = beam.enabled = glow > 0.01f;
            if (!spot.enabled)
            {
                return;
            }
            bool horde = attacks != null && attacks.HoldsHero;
            Vector3 to = horde ? Side(attacks.ComingSide) : Round[next];
            at = Vector3.MoveTowards(at, to, (horde ? Speed * 2.2f : Speed) * Time.deltaTime);
            if (!horde && (at - to).sqrMagnitude < 0.1f)
            {
                step = next + step < 0 || next + step >= Round.Length ? -step : step;
                next += step;
            }
            Draw();
        }

        /// <summary>Водит лучом вдоль забора, откуда идут.</summary>
        private static Vector3 Side(int side)
        {
            Vector3 along = side % 2 == 0 ? Vector3.right : Vector3.forward;
            return Sides[side] + along * (Mathf.Sin(Time.time * 0.7f) * 9f);
        }

        private bool Put()
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null)
            {
                return false;
            }
            head = Instantiate(prefab, Place, Quaternion.identity, transform).transform;
            material = new Material(Resources.Load<Shader>("Shaders/SearchBeam"));
            disc = Searchlight.Disc();
            cone = Searchlight.Cone(ring);
            spot = Part("Spot", disc);
            beam = Part("Beam", cone);
            spot.transform.localScale = new Vector3(Radius, 1f, Radius);
            Draw();
            return true;
        }

        private MeshRenderer Part(string title, Mesh mesh)
        {
            var go = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var part = go.GetComponent<MeshRenderer>();
            part.sharedMaterial = material;
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            part.receiveShadows = false;
            part.enabled = false;
            return part;
        }

        private void Draw()
        {
            Vector3 from = head.position, way = (at - from).normalized;
            head.rotation = Quaternion.LookRotation(way);
            spot.transform.position = new Vector3(at.x, Ground, at.z);
            material.SetColor(ColorId, Warm * (0.75f * glow));
            for (int i = 0; i <= Searchlight.Round; i++)
            {
                float a = i * Mathf.PI * 2f / Searchlight.Round;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ring[i * 2] = from + way * Muzzle + side * 0.3f;
                ring[i * 2 + 1] = new Vector3(at.x, Ground, at.z) + side * Radius;
            }
            cone.vertices = ring;
            cone.RecalculateBounds();
        }
    }
}
