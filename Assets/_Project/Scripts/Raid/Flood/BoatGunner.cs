using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Стрелок роты на палубе катера. Ходить ему не надо, поэтому это не <see cref="RaiderAI"/>: вид, здоровье, броня и оружие — из тех же
    /// данных (<see cref="RaiderData"/>), а когда стрелять, решает <see cref="PatrolBoat"/>. Убит — остаётся лежать на палубе.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class BoatGunner : MonoBehaviour, IDamageModifier
    {
        private const float TurnSpeed = 260f;
        private const float AimTime = 0.8f; // от «увидел» до первой пули
        private const float BurstPause = 1.5f;

        [SerializeField] private RaiderData data;
        [SerializeField] private Material bulletMaterial;

        private Health health;
        private CharacterVisual visual;
        private RaiderBody body;
        private Health target;
        private float aimedAt = -1f, nextShot;
        private int burst, ammo;

        public Health Health => health;
        public bool Dead => !health.IsAlive;
        public float Range => data.range;
        public int Shots { get; private set; }

        private void Awake()
        {
            health = GetComponent<Health>();
            health.Configure(data.maxHealth * RaidDanger.EnemyHealth, data.aimPriority);
            visual = CharacterVisual.Attach(gameObject, data.skin, data.scale);
            body = RaiderBody.Attach(visual, data);
            if (body != null)
            {
                body.Riding = true;
            }
            else if (visual != null)
            {
                visual.SetWeapon(data.heldWeapon);
            }
            ammo = data.magazineSize;
        }

        private void OnEnable()
        {
            health.Died += OnDied;
            health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            health.Died -= OnDied;
            health.Damaged -= OnDamaged;
        }

        /// <summary>Каждый кадр: в кого стреляет. null — смотрит вперёд по ходу.</summary>
        public void Fight(Health enemy)
        {
            if (Dead)
            {
                return;
            }
            target = enemy;
            Vector3 look = enemy != null ? enemy.transform.position - transform.position : transform.parent.forward;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), TurnSpeed * Time.deltaTime);
            }
            if (body != null)
            {
                body.Set(enemy != null, enemy != null, false, false, enemy != null ? enemy.transform : null);
            }
            if (enemy == null)
            {
                aimedAt = -1f;
                return;
            }
            if (aimedAt < 0f)
            {
                aimedAt = Time.time;
                nextShot = Mathf.Max(nextShot, Time.time + AimTime);
                burst = 0;
            }
            if (Time.time >= nextShot)
            {
                Shoot();
            }
        }

        private void Shoot()
        {
            ammo--;
            burst++;
            Shots++;
            if (body != null)
            {
                body.Shoot();
            }
            else if (visual != null)
            {
                visual.Shoot();
            }
            SoundPlayer.PlayAt("shot_assault", transform.position);
            Vector3 origin = transform.position + transform.forward * 0.6f;
            origin.y = Ballistics.BulletHeight; // как у всех: мешки и стены держат пули
            Vector3 dir = target.transform.position - origin;
            dir.y = 0f;
            float half = data.spreadAngle * 0.5f;
            for (int i = 0; i < Mathf.Max(1, data.pellets); i++)
            {
                RaiderBullet.Fire(origin, Quaternion.Euler(0f, Random.Range(-half, half), 0f) * dir, data.bulletSpeed, data.damage * RaidDanger.EnemyDamage,
                    data.range + 8f, target, bulletMaterial, body != null ? body.Muzzle : (Vector3?)null);
            }
            NoiseEvents.Emit(transform.position, data.shotNoiseRadius);
            if (ammo <= 0)
            {
                ammo = data.magazineSize;
                burst = 0;
                nextShot = Time.time + data.reloadTime;
                if (body != null)
                {
                    body.Reload(data.reloadTime);
                }
            }
            else if (burst >= data.burstSize)
            {
                burst = 0;
                nextShot = Time.time + BurstPause;
            }
            else
            {
                nextShot = Time.time + 1f / Mathf.Max(0.1f, data.fireRate);
            }
        }

        public float ModifyDamage(float amount, DamageType type, bool armorPiercing, HitKind kind) =>
            type != DamageType.Physical || armorPiercing ? amount : amount * (1f - data.armor);

        private void OnDamaged(float amount)
        {
            if (health.IsAlive)
            {
                SoundPlayer.PlayAt("raider_hurt", transform.position);
            }
        }

        private void OnDied()
        {
            SoundPlayer.PlayAt("raider_death", transform.position);
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }
            Player.RaidXp.ReportXp(data.xpReward);
            RaidStats.RecordRaiderKill(data.id);
            if (body != null)
            {
                body.Die(target != null ? target.transform.position : transform.position + transform.forward);
            }
            else if (visual != null)
            {
                visual.PlayDeath();
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(RaiderData who, Material bullet)
        {
            data = who;
            bulletMaterial = bullet;
        }
#endif
    }
}
