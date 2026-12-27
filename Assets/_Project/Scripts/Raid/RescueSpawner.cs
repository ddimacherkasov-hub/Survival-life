using System;
using SurvivalLife.Camp;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Шанс найти выжившего в рейде. При старте с шансом <see cref="chance"/> ставит связанного выжившего
    /// у одной из точек (генератор берёт их у ящиков: туда герой и так ходит; вдали от старта и босса).
    /// Выход (<see cref="ExtractionZone"/>) спрашивает <see cref="TryRescue"/>: если выживший идёт за героем
    /// и рядом — он спасён: GameSession.RegisterRescuedSurvivor() (ждёт у ворот базы) и +опыт.
    /// Отладка: Survival Life → Debug → Rescue Survivor: Always / Normal (только в редакторе).
    /// </summary>
    public class RescueSpawner : MonoBehaviour
    {
        public const string DebugForcePref = "debug_force_rescue_survivor";

        [Range(0f, 1f)] [SerializeField] private float chance = 0.35f;
        [Tooltip("Учебная локация (ферма): человек есть точно, пока никого ещё не спасли, а потом — никогда")]
        [SerializeField] private bool firstOnly;
        [SerializeField] private Vector3[] points = new Vector3[0];
        [SerializeField] private float minDistanceFromPlayer = 30f;
        [SerializeField] private float health = 80f;
        [SerializeField] private float freeTime = 3f;
        [SerializeField] private float moveSpeed = 5.2f;
        [SerializeField] private float leaveRadius = 12f;
        [SerializeField] private int rescueXp = 75;

        [Header("Вид")]
        [Tooltip("Имена и статы — те же, что у выживших на базе")]
        [SerializeField] private SurvivorSettings settings;
        [Tooltip("Модели и одежда — те же, что на базе")]
        [SerializeField] private SurvivorLooks looks;
        [Tooltip("Props/rescue_ropes: верёвки под каждую модель, верёвка на земле и знак «!»")]
        [SerializeField] private GameObject ropes;
        [SerializeField] private Material ropeMaterial;
        [SerializeField] private Material markerMaterial;

        private const float SeatBehind = 0.7f; // сидит на столько позади своей точки, ступни — чуть впереди
        private const float FeetAhead = 0.5f;

        private RescueSurvivor survivor;

        /// <summary>Выживший этого рейда (null — в этот раз никого нет).</summary>
        public RescueSurvivor Survivor => survivor;

        public event Action<RescueSurvivor> Spawned;

        private void Start()
        {
            float roll = firstOnly ? (GameSession.Instance.GetStat(GameSession.StatRescued) == 0 ? 1f : 0f) : chance;
#if UNITY_EDITOR
            if (PlayerPrefs.GetInt(DebugForcePref, 0) == 1)
            {
                roll = 1f;
            }
#endif
            if (points.Length == 0 || roll <= 0f || UnityEngine.Random.value >= roll && roll < 1f)
            {
                return;
            }

            GameObject playerGo = GameObject.FindWithTag("Player");
            Vector3 heroPos = playerGo != null ? playerGo.transform.position : Vector3.zero;
            if (!TryPickPoint(heroPos, out Vector3 point))
            {
                return;
            }
            survivor = Build(point, heroPos, playerGo != null ? playerGo.transform : null);
            Debug.Log("[Rescue] В этом рейде есть выживший: " + survivor.Person.name + " " + point);
            Spawned?.Invoke(survivor);
        }

        private bool TryPickPoint(Vector3 heroPos, out Vector3 point)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 p = points[UnityEngine.Random.Range(0, points.Length)];
                Vector3 d = p - heroPos;
                d.y = 0f;
                if (d.magnitude < minDistanceFromPlayer && attempt < 8)
                {
                    continue;
                }
                // Рядом с ящиком, но не в нём: точка NavMesh в 1.3–2.2 м
                Vector2 o = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(1.3f, 2.2f);
                if (NavMesh.SamplePosition(p + new Vector3(o.x, 0f, o.y), out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                {
                    point = hit.position;
                    return true;
                }
            }
            point = Vector3.zero;
            return false;
        }

        private RescueSurvivor Build(Vector3 point, Vector3 heroPos, Transform player)
        {
            // Кого нашли здесь, тот и придёт к воротам: имя, статы и внешность решаются сразу
            SurvivorState person = SurvivorMaker.Create(settings, GameSession.Instance.Camp);

            var root = new GameObject("RescueSurvivor");
            root.layer = 2; // Ignore Raycast — как герой: свои пули пролетают
            root.transform.position = new Vector3(point.x, 1f, point.z);
            root.transform.rotation = Quaternion.LookRotation(FreeSide(point, heroPos));
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = 0.35f;
            capsule.height = 2f;

            ResidentFigure figure = looks != null ? ResidentFigure.Attach(root, looks.SkinFor(person), looks.IsFighter(person)) : null;
            if (figure == null)
            {
                Debug.LogError("[Rescue] Нет модели для выжившего " + person.name, this);
            }
            else
            {
                looks.Dress(figure, person);
                figure.Tie(ropes, ropeMaterial);
            }

            // Жёлтый «!» над головой — видно издалека
            Transform marker = null;
            Transform bang = ropes != null ? ropes.transform.Find("Bang") : null;
            if (bang != null)
            {
                marker = new GameObject("Marker").transform;
                marker.SetParent(root.transform, false);
                marker.localPosition = new Vector3(0f, 1.35f, 0f);
                GameObject sign = Instantiate(bang.gameObject, marker);
                sign.transform.localPosition = Vector3.zero;
                sign.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            }

            var rescue = root.AddComponent<RescueSurvivor>();
            rescue.Init(player, person, figure, marker, health, freeTime, moveSpeed);
            return rescue;
        }

        /// <summary>Куда смотрит связанный: к герою, а если сзади ящик или стена — ближайшая сторона, где есть место.</summary>
        private static Vector3 FreeSide(Vector3 point, Vector3 heroPos)
        {
            Vector3 toHero = heroPos - point;
            toHero.y = 0f;
            toHero = toHero.sqrMagnitude > 0.01f ? toHero.normalized : Vector3.back;
            for (int i = 0; i < 8; i++)
            {
                // 0, 45, −45, 90, −90… от направления на героя
                Vector3 side = Quaternion.Euler(0f, (i + 1) / 2 * (i % 2 == 0 ? -45f : 45f), 0f) * toHero;
                if (!NavMesh.Raycast(point, point - side * SeatBehind, out _, NavMesh.AllAreas) &&
                    !NavMesh.Raycast(point, point + side * FeetAhead, out _, NavMesh.AllAreas))
                {
                    return side;
                }
            }
            return toHero;
        }

        /// <summary>
        /// Герой выходит из рейда: если выживший идёт за ним и рядом — спасён (база + опыт). Вызывать до RaidXp.Commit.
        /// </summary>
        public bool TryRescue(Vector3 heroPosition)
        {
            if (survivor == null || !survivor.CanLeaveWith(heroPosition, leaveRadius))
            {
                return false;
            }
            survivor.MarkRescued();
            SurvivalLife.Player.RaidXp.ReportXp(rescueXp);
            GameSession.Instance.RegisterRescuedSurvivor(survivor.Person);
            return true;
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Survival Life/Debug/Rescue Survivor: Always")]
        private static void DebugAlways()
        {
            PlayerPrefs.SetInt(DebugForcePref, 1);
            Debug.Log("[Rescue] Выживший будет в каждом рейде (отладка)");
        }

        [UnityEditor.MenuItem("Survival Life/Debug/Rescue Survivor: Normal")]
        private static void DebugNormal()
        {
            PlayerPrefs.SetInt(DebugForcePref, 0);
            Debug.Log("[Rescue] Выживший — по шансу локации (как в игре)");
        }
#endif
    }
}
