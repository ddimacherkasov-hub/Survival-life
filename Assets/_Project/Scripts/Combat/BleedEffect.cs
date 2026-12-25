using SurvivalLife.Raid;
using UnityEngine;

namespace SurvivalLife.Combat
{
    /// <summary>
    /// Кровотечение от удара (катана): урон раз в полсекунды, пока не истечёт время. Броня его не держит: рана уже есть.
    /// Удары не складываются: новый начинает время заново, сильный заменяет слабый. Брызги и пятна — <see cref="HitEffect"/> врага.
    /// Вешается сам через <see cref="Apply"/>, образец — <see cref="BurnEffect"/>.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class BleedEffect : MonoBehaviour
    {
        private const float TickInterval = 0.5f;

        private Health health;
        private HitEffect blood;
        private float damagePerSecond;
        private float endTime;
        private float nextTick;

        public bool IsBleeding => enabled && Time.time < endTime;

        public static void Apply(Health target, float dps, float duration)
        {
            if (target == null || !target.IsAlive || dps <= 0f || duration <= 0f)
            {
                return;
            }
            if (!target.TryGetComponent(out BleedEffect bleed))
            {
                bleed = target.gameObject.AddComponent<BleedEffect>();
            }
            bleed.Cut(dps, duration);
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            TryGetComponent(out blood);
        }

        private void Cut(float dps, float duration)
        {
            if (!IsBleeding)
            {
                damagePerSecond = 0f;
                nextTick = Time.time + TickInterval;
            }
            damagePerSecond = Mathf.Max(damagePerSecond, dps);
            // Запас на полкадра: последний тик приходится ровно на конец
            endTime = Mathf.Max(endTime, Time.time + duration + TickInterval * 0.5f);
            enabled = true;
        }

        private void Update()
        {
            if (!health.IsAlive || Time.time >= endTime)
            {
                enabled = false;
                return;
            }
            if (Time.time < nextTick)
            {
                return;
            }
            nextTick += TickInterval;
            if (blood != null)
            {
                Vector2 side = Random.insideUnitCircle.normalized;
                blood.Play(transform.position + Vector3.up * 0.2f, new Vector3(side.x, 0f, side.y), HitKind.Bleed);
            }
            int killsBefore = RaidStats.KillCount;
            DamageCalc.Apply(health, damagePerSecond * TickInterval, DamageType.Physical, HitKind.Bleed, true);
            RaidStats.RecordHow(RaidStats.BatKills, killsBefore); // истёк кровью — тоже добит в ближнем бою
        }
    }
}
