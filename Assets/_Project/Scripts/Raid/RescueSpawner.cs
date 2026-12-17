using System;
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
        [SerializeField] private Vector3[] points = new Vector3[0];
        [SerializeField] private float minDistanceFromPlayer = 30f;
        [SerializeField] private float health = 80f;
        [SerializeField] private float freeTime = 3f;
        [SerializeField] private float moveSpeed = 5.2f;
        [SerializeField] private float leaveRadius = 12f;
        [SerializeField] private int rescueXp = 75;

        [Header("Вид")]
        [SerializeField] private Material clothesMaterial;
        [SerializeField] private Material skinMaterial;
        [SerializeField] private Material ropeMaterial;
        [SerializeField] private Material markerMaterial;

        private RescueSurvivor survivor;

        /// <summary>Выживший этого рейда (null — в этот раз никого нет).</summary>
        public RescueSurvivor Survivor => survivor;

        public event Action<RescueSurvivor> Spawned;

        private void Start()
        {
            float roll = chance;
#if UNITY_EDITOR
            if (PlayerPrefs.GetInt(DebugForcePref, 0) == 1)
            {
                roll = 1f;
            }
#endif
            if (points.Length == 0 || UnityEngine.Random.value >= roll)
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
            Debug.Log("[Rescue] В этом рейде есть выживший: " + point);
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
            var root = new GameObject("RescueSurvivor");
            root.layer = 2; // Ignore Raycast — как герой: свои пули пролетают
            root.transform.position = new Vector3(point.x, 1f, point.z);
            Vector3 toHero = heroPos - point;
            toHero.y = 0f;
            if (toHero.sqrMagnitude > 0.01f)
            {
                root.transform.rotation = Quaternion.LookRotation(toHero);
            }
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = 0.35f;
            capsule.height = 2f;

            // Тело — «сидит» (сжато и опущено), когда развяжут — встанет
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            body.localScale = new Vector3(1f, 0.6f, 1f);
            body.localPosition = new Vector3(0f, -0.4f, 0f);
            Part(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, -0.1f, 0f), new Vector3(0.7f, 0.85f, 0.6f), clothesMaterial);
            Part(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 0.78f, 0f), Vector3.one * 0.42f, skinMaterial);
            Part(PrimitiveType.Cube, "Arm_L", body, new Vector3(-0.38f, 0.1f, 0f), new Vector3(0.15f, 0.6f, 0.15f), clothesMaterial);
            Part(PrimitiveType.Cube, "Arm_R", body, new Vector3(0.38f, 0.1f, 0f), new Vector3(0.15f, 0.6f, 0.15f), clothesMaterial);

            var ropes = new GameObject("Ropes").transform;
            ropes.SetParent(body, false);
            Part(PrimitiveType.Cylinder, "Rope_1", ropes, new Vector3(0f, 0.05f, 0f), new Vector3(0.82f, 0.05f, 0.72f), ropeMaterial);
            Part(PrimitiveType.Cylinder, "Rope_2", ropes, new Vector3(0f, -0.25f, 0f), new Vector3(0.82f, 0.05f, 0.72f), ropeMaterial);

            // Жёлтый «!» над головой — видно издалека
            var marker = new GameObject("Marker").transform;
            marker.SetParent(root.transform, false);
            marker.localPosition = new Vector3(0f, 1.6f, 0f);
            Part(PrimitiveType.Cube, "Bar", marker, new Vector3(0f, 0.2f, 0f), new Vector3(0.14f, 0.5f, 0.14f), markerMaterial);
            Part(PrimitiveType.Cube, "Dot", marker, new Vector3(0f, -0.2f, 0f), new Vector3(0.14f, 0.14f, 0.14f), markerMaterial);

            var rescue = root.AddComponent<RescueSurvivor>();
            rescue.Init(player, body, ropes, marker, health, freeTime, moveSpeed);
            return rescue;
        }

        private static void Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = 2;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            if (material != null)
            {
                go.GetComponent<Renderer>().sharedMaterial = material;
            }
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
            GameSession.Instance.RegisterRescuedSurvivor();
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
