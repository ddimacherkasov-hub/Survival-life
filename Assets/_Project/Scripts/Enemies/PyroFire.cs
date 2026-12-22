using SurvivalLife.Core;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Огонь и дым Пиромана — только вид: дым из труб, пламя и свет топки, искры с раскалённой руки, свечение трещин.
    /// Топка тлеет, пока он спит, горит в бою, раздувается перед огненной волной и гаснет после смерти.
    /// Префаб Resources/Effects/FX_Pyro (меню Survival Life → Effects → Create Pyro Fire). Нет префаба или модели — ничего нет.
    /// </summary>
    public class PyroFire : MonoBehaviour
    {
        public const string ResourcePath = "Effects/FX_Pyro";
        private const float DeathFade = 3f;

        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private ParticleSystem flames;
        [SerializeField] private ParticleSystem core;
        [SerializeField] private ParticleSystem embers;
        [SerializeField] private Light glow;
        [Tooltip("Верх труб: точки модели в позе покоя (x вправо, y вверх, z вперёд; высота модели 2)")]
        [SerializeField] private Vector3[] pipes = new Vector3[0];
        [SerializeField] private Vector3 door;
        [SerializeField] private Vector2 doorHalf = new Vector2(0.08f, 0.08f);
        [Tooltip("Середина куска угля, зажатого в большой руке")]
        [SerializeField] private Vector3 palm;
        [SerializeField] private Color glowColor = new Color(1.5f, 1.2f, 1f);

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int TintId = Shader.PropertyToID("_BaseColor");
        private static readonly Color ColdTint = new Color(0.7f, 0.67f, 0.67f);

        private Transform chest;
        private Transform hand;
        private Vector3[] pipeLocal;
        private Vector3 doorLocal;
        private Vector3 doorForward;
        private Vector3 doorUp;
        private Vector3 palmLocal;
        private Material material;
        private float scale = 1f;      // метров в единице модели
        private float heat;            // 0 — тлеет, 1 — ярость
        private float chargeStart = -1f;
        private float chargeEnd = -1f;
        private float flash;
        private float diedAt = -1f;
        private float smokeDebt;
        private float flameDebt;
        private float emberDebt;
        private float seed;
        private bool low;

        public bool Awakened { get; set; }
        public bool Enraged { get; set; }

        /// <summary>Место куска угля в большой руке.</summary>
        public Vector3 PalmPosition => hand.TransformPoint(palmLocal);
        public Quaternion PalmRotation => hand.rotation;

        /// <summary>Звать сразу после появления модели, пока она стоит в позе покоя: точки привязываются к костям.</summary>
        public static PyroFire Attach(CharacterVisual visual)
        {
            if (visual == null || visual.Animator == null || !visual.Animator.isHuman)
            {
                return null;
            }
            PyroFire prefab = Resources.Load<PyroFire>(ResourcePath);
            Transform chestBone = visual.Animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chestBone == null)
            {
                chestBone = visual.Animator.GetBoneTransform(HumanBodyBones.Chest);
            }
            Transform handBone = visual.Animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (prefab == null || chestBone == null || handBone == null)
            {
                return null;
            }
            PyroFire fire = Instantiate(prefab, visual.transform);
            fire.name = prefab.name;
            fire.Bind(visual.Model, chestBone, handBone);
            return fire;
        }

        private void Bind(Transform model, Transform chestBone, Transform handBone)
        {
            chest = chestBone;
            hand = handBone;
            scale = model.lossyScale.y;
            pipeLocal = new Vector3[pipes.Length];
            for (int i = 0; i < pipes.Length; i++)
            {
                pipeLocal[i] = chest.InverseTransformPoint(model.TransformPoint(pipes[i]));
            }
            doorLocal = chest.InverseTransformPoint(model.TransformPoint(door));
            doorForward = chest.InverseTransformDirection(model.forward);
            doorUp = chest.InverseTransformDirection(model.up);
            palmLocal = hand.InverseTransformPoint(model.TransformPoint(palm));
            seed = Random.value * 100f;
            low = GameSettings.Quality == 0;
            var body = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (body != null && body.sharedMaterial != null && body.sharedMaterial.HasProperty(EmissionId))
            {
                material = body.material; // своя копия: светится только этот босс
            }
            if (glow != null)
            {
                glow.enabled = !low;
            }
        }

        /// <summary>Перед огненной волной топка раздувается <paramref name="seconds"/> секунд.</summary>
        public void Charge(float seconds)
        {
            chargeStart = Time.time;
            chargeEnd = Time.time + Mathf.Max(0.05f, seconds);
        }

        /// <summary>Волна пошла: пламя вырывается из топки и из всех труб.</summary>
        public void Blast()
        {
            chargeEnd = chargeStart = -1f;
            flash = 1f;
            Vector3 at = chest.TransformPoint(doorLocal);
            Vector3 forward = chest.TransformDirection(doorForward);
            int count = low ? 14 : 34;
            for (int i = 0; i < count; i++)
            {
                Vector3 way = (forward + Random.insideUnitSphere * 0.7f + Vector3.down * 0.25f).normalized;
                Emit(core, at, way * Random.Range(3f, 9f), Random.Range(0.8f, 1.4f));
                Emit(embers, at, way * Random.Range(5f, 11f), Random.Range(0.08f, 0.16f));
            }
            foreach (Vector3 pipe in pipeLocal)
            {
                Vector3 top = chest.TransformPoint(pipe);
                for (int i = 0; i < (low ? 2 : 5); i++)
                {
                    Emit(core, top, Vector3.up * Random.Range(2f, 5f) + Random.insideUnitSphere, Random.Range(0.4f, 0.7f));
                    Emit(smoke, top, Vector3.up * Random.Range(2f, 4f) + Random.insideUnitSphere, Random.Range(0.7f, 1.2f));
                }
            }
        }

        /// <summary>Рука выхватила уголь из топки: сноп искр.</summary>
        public void Grab()
        {
            flash = Mathf.Max(flash, 0.6f);
            Vector3 at = chest.TransformPoint(doorLocal);
            Vector3 forward = chest.TransformDirection(doorForward);
            for (int i = 0; i < (low ? 6 : 16); i++)
            {
                Emit(embers, at, (forward + Random.insideUnitSphere) * Random.Range(2f, 5f), Random.Range(0.08f, 0.14f));
                if (i % 3 == 0)
                {
                    Emit(core, at, forward * Random.Range(0.6f, 1.4f), Random.Range(0.35f, 0.6f));
                }
            }
        }

        public void Die()
        {
            if (diedAt < 0f)
            {
                diedAt = Time.time;
                chargeStart = chargeEnd = -1f;
                flash = 1f;
            }
        }

        // После анимации: кости уже на месте этого кадра
        private void LateUpdate()
        {
            if (chest == null)
            {
                return;
            }
            float dt = Time.deltaTime;
            heat = Mathf.MoveTowards(heat, !Awakened ? 0f : Enraged ? 1f : 0.45f, dt * 0.8f);
            flash = Mathf.MoveTowards(flash, 0f, dt * 1.8f);
            float charge = chargeEnd > 0f ? Mathf.Clamp01((Time.time - chargeStart) / (chargeEnd - chargeStart)) : 0f;
            charge *= charge;
            float life = diedAt < 0f ? 1f : Mathf.Clamp01(1f - (Time.time - diedAt) / DeathFade);
            float flicker = 0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 6f, seed);
            float power = (0.35f + heat * 0.5f + charge * 1.6f + flash * 1.2f) * life;

            if (material != null)
            {
                material.SetColor(EmissionId, glowColor * (0.12f * life + power * 1.1f * flicker));
                if (diedAt >= 0f && material.HasProperty(TintId))
                {
                    material.SetColor(TintId, Color.Lerp(ColdTint, Color.white, life)); // остыл: трещины и металл темнеют
                }
            }
            Vector3 at = chest.TransformPoint(doorLocal);
            Vector3 forward = chest.TransformDirection(doorForward);
            Vector3 up = chest.TransformDirection(doorUp);
            Vector3 side = Vector3.Cross(up, forward);
            if (glow != null && glow.enabled)
            {
                glow.transform.position = at + forward * 0.9f;
                glow.intensity = power * 3.2f * flicker;
                glow.range = 5f + 4f * Mathf.Clamp01(charge + flash);
            }

            float amount = low ? 0.5f : 1f;
            // Вдох перед волной: дым из труб почти пропадает, вся тяга идёт в топку
            for (int n = Count(ref smokeDebt, (16f + heat * 12f) * (1f - charge * 0.85f) * Mathf.Max(life, 0.45f) * amount, dt); n > 0; n--)
            {
                Vector3 top = chest.TransformPoint(pipeLocal[Random.Range(0, pipeLocal.Length)]);
                Emit(smoke, top, Vector3.up * Random.Range(1f, 1.5f) + Random.insideUnitSphere * 0.15f, Random.Range(0.6f, 0.9f));
                if (Random.value < (heat - 0.5f) * 1.2f * life)
                {
                    Emit(flames, top, Vector3.up * Random.Range(0.1f, 0.4f), Random.Range(0.4f, 0.6f)); // в ярости из труб бьёт огонь
                }
            }
            for (int n = Count(ref flameDebt, (8f + heat * 10f + charge * 60f) * life * amount, dt); n > 0; n--)
            {
                Vector3 point = at + (side * Random.Range(-doorHalf.x, doorHalf.x) + up * Random.Range(-doorHalf.y, doorHalf.y)) * scale;
                Vector3 way = forward * Random.Range(0.1f, 0.35f + charge * 2.4f) + Vector3.up * Random.Range(0.3f, 0.8f);
                Emit(Random.value < charge ? core : flames, point, way, Random.Range(0.2f, 0.32f) * (1f + charge * 2f));
            }
            for (int n = Count(ref emberDebt, (3f + heat * 8f + charge * 30f) * life * amount, dt); n > 0; n--)
            {
                bool arm = Random.value < 0.6f;
                Vector3 point = arm ? Vector3.Lerp(hand.parent.position, hand.position, Random.value * 1.3f) + Random.insideUnitSphere * 0.25f : at;
                Emit(embers, point, Vector3.up * Random.Range(0.4f, 1.4f) + Random.insideUnitSphere * 0.6f, Random.Range(0.05f, 0.1f));
            }
        }

        private static int Count(ref float debt, float perSecond, float dt)
        {
            debt += perSecond * dt;
            int n = Mathf.FloorToInt(debt);
            debt -= n;
            return Mathf.Min(n, 12);
        }

        private void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size)
        {
            if (system == null)
            {
                return;
            }
            system.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize3D = new Vector3(size, system == flames ? size * 1.6f : size, 1f), // язык выше, чем шире
                applyShapeToPosition = false,
            }, 1);
        }

        private void OnDestroy()
        {
            if (material != null)
            {
                Destroy(material);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(ParticleSystem smokeSystem, ParticleSystem flameSystem, ParticleSystem coreSystem,
            ParticleSystem emberSystem, Light light, Vector3[] pipeTops, Vector3 doorCenter, Vector2 doorHalfSize, Vector3 palmCenter)
        {
            smoke = smokeSystem;
            flames = flameSystem;
            core = coreSystem;
            embers = emberSystem;
            glow = light;
            pipes = pipeTops;
            door = doorCenter;
            doorHalf = doorHalfSize;
            palm = palmCenter;
        }
#endif
    }
}
