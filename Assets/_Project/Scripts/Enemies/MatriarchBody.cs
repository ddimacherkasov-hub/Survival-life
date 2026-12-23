using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Тело Матки — только вид, на урон не влияет: откуда летит кислота (пасть), где падает новорождённая личинка,
    /// изгиб тела при повороте (голова идёт первой, хвост отстаёт, лапы перебирают) и свечение пузырей:
    /// пульсирует, разгорается перед выбросом, гаснет после смерти. Нет модели — ничего нет, Матка работает на кубиках.
    /// </summary>
    [DefaultExecutionOrder(50)] // после CharacterVisual: тот ставит Speed по перемещению, здесь добавляется поворот
    public class MatriarchBody : MonoBehaviour
    {
        // Точки модели в позе покоя: x вправо, y вверх, z вперёд, единицы модели
        private static readonly Vector3 MouthRest = new Vector3(-0.12f, 1.22f, 1.9f);
        private static readonly Vector3 BirthWayRest = new Vector3(-0.93f, 0f, -0.36f);
        private const float DeathFade = 3f;
        private const float MaxBend = 34f;        // градусов на всю переднюю половину
        private const float FullTurnSpeed = 110f; // градусов в секунду, при которых изгиб полный
        private const float StepsWhileTurning = 0.7f;

        private static readonly string[] FrontNames = { "Chest2", "Chest3", "Chest4", "Chest5", "Neck" };
        private static readonly string[] RearNames = { "Belly1", "Belly2", "Belly3", "Belly4" };
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SpeedId = Animator.StringToHash("Speed");

        private readonly Transform[] front = new Transform[FrontNames.Length];
        private readonly Transform[] rear = new Transform[RearNames.Length];
        private Animator animator;
        private Transform model;
        private Transform head;
        private Transform larva;
        private Vector3 mouthLocal;
        private Material material;
        private Color glow;
        private float lastYaw;
        private float turn;
        private float chargeStart = -1f;
        private float chargeEnd = -1f;
        private float flash;
        private float diedAt = -1f;

        /// <summary>Пасть: отсюда летит кислота.</summary>
        public Vector3 Mouth => head.TransformPoint(mouthLocal);

        /// <summary>Личинка, которая выходит из неё в клипе родов: здесь появится настоящая.</summary>
        public Vector3 BirthPoint => larva.position;

        public Vector3 BirthDirection
        {
            get
            {
                Vector3 way = model.TransformDirection(BirthWayRest);
                way.y = 0f;
                return way.normalized;
            }
        }

        /// <summary>Звать сразу после появления модели, пока она стоит в позе покоя: пасть привязывается к голове.</summary>
        public static MatriarchBody Attach(CharacterVisual visual)
        {
            if (visual == null || visual.Animator == null || visual.Model == null)
            {
                return null;
            }
            Transform headBone = Find(visual.Model, "Head");
            Transform larvaBone = Find(visual.Model, "LarvaTail");
            if (headBone == null || larvaBone == null)
            {
                return null;
            }
            var body = visual.gameObject.AddComponent<MatriarchBody>();
            body.animator = visual.Animator;
            body.model = visual.Model;
            body.head = headBone;
            body.larva = larvaBone;
            body.mouthLocal = headBone.InverseTransformPoint(visual.Model.TransformPoint(MouthRest));
            for (int i = 0; i < FrontNames.Length; i++)
            {
                body.front[i] = Find(visual.Model, FrontNames[i]);
            }
            for (int i = 0; i < RearNames.Length; i++)
            {
                body.rear[i] = Find(visual.Model, RearNames[i]);
            }
            body.lastYaw = visual.transform.eulerAngles.y;
            var skin = visual.Model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin != null && skin.sharedMaterial != null && skin.sharedMaterial.HasProperty(EmissionId))
            {
                body.material = skin.material; // своя копия: пульсирует только эта
                body.glow = body.material.GetColor(EmissionId);
            }
            return body;
        }

        /// <summary>Перед выбросом пузыри разгораются <paramref name="seconds"/> секунд.</summary>
        public void Charge(float seconds)
        {
            chargeStart = Time.time;
            chargeEnd = Time.time + Mathf.Max(0.05f, seconds);
        }

        /// <summary>Выброс: вспышка пузырей.</summary>
        public void Release()
        {
            chargeStart = chargeEnd = -1f;
            flash = 1f;
        }

        public void Die()
        {
            if (diedAt < 0f)
            {
                diedAt = Time.time;
                chargeStart = chargeEnd = -1f;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }
            float yaw = transform.eulerAngles.y;
            float speed = diedAt < 0f ? Mathf.DeltaAngle(lastYaw, yaw) / dt : 0f;
            lastYaw = yaw;
            turn = Mathf.Lerp(turn, Mathf.Clamp(speed / FullTurnSpeed, -1f, 1f), 1f - Mathf.Exp(-6f * dt));
            float steps = Mathf.Abs(turn) * StepsWhileTurning;
            if (diedAt < 0f && steps > animator.GetFloat(SpeedId))
            {
                animator.SetFloat(SpeedId, steps); // поворачивается на месте — перебирает лапами
            }
        }

        // После анимации: кости уже на месте этого кадра
        private void LateUpdate()
        {
            if (Mathf.Abs(turn) > 0.01f)
            {
                Bend(front, turn * MaxBend);
                Bend(rear, -turn * MaxBend * 0.7f);
            }
            if (material == null)
            {
                return;
            }
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.5f);
            float charge = chargeEnd > 0f ? Mathf.Clamp01((Time.time - chargeStart) / (chargeEnd - chargeStart)) : 0f;
            float life = diedAt < 0f ? 1f : Mathf.Lerp(0.12f, 1f, 1f - Mathf.Clamp01((Time.time - diedAt) / DeathFade));
            float pulse = 0.9f + 0.15f * Mathf.Sin(Time.time * 3.1f);
            material.SetColor(EmissionId, glow * ((pulse + charge * charge * 0.9f + flash * 0.8f) * life));
        }

        private void Bend(Transform[] bones, float degrees)
        {
            Vector3 up = transform.up;
            foreach (Transform bone in bones)
            {
                if (bone != null)
                {
                    bone.Rotate(up, degrees / bones.Length, Space.World);
                }
            }
        }

        private static Transform Find(Transform root, string boneName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == boneName)
                {
                    return t;
                }
            }
            return null;
        }

        private void OnDestroy()
        {
            if (material != null)
            {
                Destroy(material);
            }
        }
    }
}
