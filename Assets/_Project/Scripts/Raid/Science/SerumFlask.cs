using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Колба с красной сывороткой R-7 в круглом зале. Восьмой доползает до неё и пьёт (<see cref="Drink"/>): заживает. Герой может
    /// разбить её раньше, хватает двух-трёх попаданий: сыворотка разливается и жжёт всех, кто в луже, — Восьмого сильно, героя тоже.
    /// Разбить можно и пока он пьёт. Ставит генератор сцены (<c>ScienceHall.cs</c>).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class SerumFlask : MonoBehaviour
    {
        private const float Tick = 0.25f, GrowSeconds = 0.5f, FadeSeconds = 1.2f, BossBody = 1.6f;
        private static readonly Color Blood = new Color(0.85f, 0.05f, 0.07f);

        [Tooltip("Столб сыворотки: ось внизу, при питье опускается")]
        [SerializeField] private Transform fluid;
        [SerializeField] private GameObject glass, shards;
        [SerializeField] private Transform[] bubbles = new Transform[0];
        [SerializeField] private float fluidHeight = 1.6f;
        [SerializeField] private Material poolMaterial;
        [SerializeField] private int lamp = -1;

        [Header("Лужа")]
        [SerializeField] private float poolRadius = 3.2f;
        [SerializeField] private float poolSeconds = 9f;
        [SerializeField] private float heroDps = 9f;
        [Tooltip("Восьмого жжёт сильнее: доля всего его здоровья в секунду")]
        [SerializeField] private float bossShare = 0.02f;
        [SerializeField] private float zombieDps = 60f;

        private Health health;
        private NightLamps night;
        private Transform pool;
        private float poolStart, nextTick, size;

        public bool IsFull => health.IsAlive && Level > 0f;
        /// <summary>Сколько осталось сыворотки, 0–1.</summary>
        public float Level { get; private set; } = 1f;
        public bool Burning => pool != null;

        private void Awake() => health = GetComponent<Health>();
        private void OnEnable() => health.Died += Break;
        private void OnDisable() => health.Died -= Break;
        private void Start() => night = FindAnyObjectByType<NightLamps>();

        /// <summary>Отпить долю колбы. Вернёт, сколько правда выпито; пустая колба лопается, но лужи уже нет.</summary>
        public float Drink(float share)
        {
            if (!IsFull)
            {
                return 0f;
            }
            share = Mathf.Min(share, Level);
            Level = Level - share < 0.001f ? 0f : Level - share;
            fluid.localScale = new Vector3(1f, Mathf.Max(0.02f, Level), 1f);
            if (Level <= 0f)
            {
                Smash();
            }
            return share;
        }

        /// <summary>Разбить сразу: Восьмой влетел в неё на рывке.</summary>
        public void Smash()
        {
            if (health.IsAlive)
            {
                health.TakeDamage(health.Max * 10f);
            }
        }

        private void Break()
        {
            foreach (Collider c in GetComponents<Collider>())
            {
                c.enabled = false;
            }
            glass.SetActive(false);
            fluid.gameObject.SetActive(false);
            shards.SetActive(true);
            foreach (Transform bubble in bubbles)
            {
                bubble.gameObject.SetActive(false);
            }
            if (lamp >= 0 && night != null)
            {
                night.Remove(lamp);
            }
            Vector3 middle = transform.position + Vector3.up * 1.4f;
            SoundPlayer.PlayAt("glass", middle, 1f);
            NoiseEvents.Emit(transform.position, 18f);
            IsometricCameraFollow.ShakeMain(0.15f, 0.2f);
            if (Level > 0f)
            {
                EffectPool.Death(middle, 1.5f, Blood);
                Spill();
            }
        }

        private void Spill()
        {
            size = poolRadius * Mathf.Lerp(0.6f, 1f, Level);
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "SerumPool";
            Destroy(disc.GetComponent<Collider>());
            pool = disc.transform;
            pool.SetParent(transform, false);
            pool.localPosition = new Vector3(0f, 0.04f, 0f);
            pool.localScale = new Vector3(0.01f, 0.02f, 0.01f);
            var skin = disc.GetComponent<MeshRenderer>();
            skin.sharedMaterial = poolMaterial;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            poolStart = Time.time;
        }

        private void Update()
        {
            if (pool != null)
            {
                TickPool();
                return;
            }
            if (!IsFull)
            {
                return;
            }
            for (int i = 0; i < bubbles.Length; i++) // пузыри идут вверх, у каждого свой ход
            {
                float rise = Mathf.Repeat(Time.time * (0.16f + 0.05f * i) + i * 0.37f, 1f);
                Vector3 at = bubbles[i].localPosition;
                at.y = fluid.localPosition.y + 0.1f + rise * (fluidHeight * Level - 0.2f);
                bubbles[i].localPosition = at;
            }
        }

        private void TickPool()
        {
            float life = Time.time - poolStart, left = poolSeconds - life;
            if (left <= 0f)
            {
                Destroy(pool.gameObject);
                pool = null;
                enabled = false;
                return;
            }
            float wide = size * 2f * Mathf.Clamp01(1f - Mathf.Pow(1f - Mathf.Clamp01(life / GrowSeconds), 3f)) * Mathf.SmoothStep(0f, 1f, left / FadeSeconds);
            pool.localScale = new Vector3(wide, 0.02f, wide);
            if (Time.time < nextTick)
            {
                return;
            }
            nextTick = Time.time + Tick;
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health one = all[i];
                if (one == null || !one.IsAlive || one.Team == Team.Neutral)
                {
                    continue;
                }
                bool boss = one.TryGetComponent(out BossBase _);
                Vector3 off = one.transform.position - transform.position;
                off.y = 0f;
                if (off.magnitude > wide * 0.5f + (boss ? BossBody : 0f))
                {
                    continue;
                }
                if (boss)
                {
                    one.TakeDamage(one.Max * bossShare * Tick); // мимо брони: жжёт изнутри
                }
                else if (one.Team == Team.Player)
                {
                    DamageCalc.Apply(one, heroDps * Tick * RaidDanger.BossDamage, DamageType.Acid);
                }
                else
                {
                    DamageCalc.Apply(one, zombieDps * Tick, DamageType.Fire);
                }
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform red, GameObject whole, GameObject broken, Transform[] small, float height, Material spilled, int lampIndex)
        {
            fluid = red;
            glass = whole;
            shards = broken;
            bubbles = small;
            fluidHeight = height;
            poolMaterial = spilled;
            lamp = lampIndex;
        }
#endif
    }
}
