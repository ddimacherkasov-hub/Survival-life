using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Скафандр водолаза. Спереди медь и толстый холст почти не пускают пули, сбоку он обычный, а на спине баллон с воздухом:
    /// пробил — шипит <see cref="Fuse"/> секунды и взрывается вместе с хозяином и всеми, кто рядом. Поворачивается водолаз
    /// медленно (<see cref="ZombieData.turnSpeed"/>), поэтому его можно обежать. Числа — <see cref="ZombieData.suitFront"/> и
    /// <see cref="ZombieData.tank"/>. Ставит себя <see cref="ZombieAI"/>.
    /// </summary>
    public class DiverSuit : MonoBehaviour, IHitGuard
    {
        private const float FrontAngle = 65f;    // пуля пришла отсюда — попала в медь
        private const float BackAngle = 118f;    // дальше этого — в баллон
        private const float PiercingShare = 0.55f;
        private const float Fuse = 1.1f;
        private const float BlastRadius = 4.2f;
        private const float BlastDamage = 110f;
        private const float BlastEdge = 0.3f;
        private const float BlastNoise = 30f;

        private ZombieData data;
        private Health health;
        private float tank;
        private float explodeAt = -1f;
        private float nextPuff;
        private bool byBullet;

        /// <summary>Баллон пробит и сейчас рванёт.</summary>
        public bool Leaking => explodeAt > 0f;

        private Vector3 Tank => transform.position + Vector3.up * (0.35f * data.scale) - transform.forward * (0.5f * data.scale);

        public static void Attach(ZombieAI zombie, ZombieData data)
        {
            if (data.suitFront <= 0f && data.tank <= 0f)
            {
                return;
            }
            var suit = zombie.gameObject.AddComponent<DiverSuit>();
            suit.data = data;
            suit.tank = data.tank;
            suit.health = zombie.GetComponent<Health>();
            suit.health.Damaged += suit.OnDamaged;
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }
        }

        public bool Guard(ref HitKind kind, ref float amount, Vector3 direction, bool armorPiercing, Vector3 shown)
        {
            byBullet = true;
            Vector3 from = -direction;
            from.y = 0f;
            float angle = Vector3.Angle(transform.forward, from);
            if (angle >= BackAngle && tank > 0f)
            {
                EffectPool.Impact(Tank, -transform.forward, null);
                SoundPlayer.PlayAt("hit_metal", Tank, 1f, 1.5f);
                tank -= amount;
                if (tank <= 0f)
                {
                    Leak();
                }
                return true;
            }
            if (angle <= FrontAngle && data.suitFront > 0f)
            {
                EffectPool.Impact(shown - direction * 0.1f, -direction, null);
                SoundPlayer.PlayAt("hit_metal", transform.position, 1f, 0.7f);
                kind = HitKind.Normal; // шлем медный: голову спереди не достать
                amount *= armorPiercing ? Mathf.Max(PiercingShare, data.suitFront) : data.suitFront;
                RaidNotice.ShowOnce("diver", Loc.Get("ui.raid.diver"), 8f);
            }
            return false;
        }

        /// <summary>«Гвоздь» прошивает скафандр вместе с баллоном с любой стороны.</summary>
        public void Smash(Vector3 direction)
        {
            byBullet = true;
            if (tank > 0f)
            {
                Leak();
            }
        }

        /// <summary>Взрыв рядом или тяжёлый удар тоже рвут баллон.</summary>
        private void OnDamaged(float amount)
        {
            if (!byBullet && tank > 0f)
            {
                tank -= amount * 0.5f;
                if (tank <= 0f)
                {
                    Leak();
                }
            }
            byBullet = false;
        }

        private void Leak()
        {
            tank = 0f;
            if (Leaking)
            {
                return;
            }
            explodeAt = Time.time + Fuse;
            SoundPlayer.PlayAt("steam", Tank, 1f, 1.3f);
            RaidNotice.ShowOnce("diver_tank", Loc.Get("ui.raid.diver_tank"), 5f);
        }

        private void Update()
        {
            if (!Leaking)
            {
                return;
            }
            if (Time.time >= nextPuff)
            {
                nextPuff = Time.time + 0.12f;
                EffectPool.Impact(Tank, Vector3.up - transform.forward, null);
            }
            if (Time.time < explodeAt)
            {
                return;
            }
            explodeAt = -1f;
            enabled = false;
            Blast.At(Tank, BlastRadius, BlastDamage * Core.RaidDanger.EnemyDamage, BlastEdge, BlastNoise, health);
            if (health.IsAlive)
            {
                health.TakeDamage(health.Current + 1f, HitKind.Critical);
            }
        }
    }
}
