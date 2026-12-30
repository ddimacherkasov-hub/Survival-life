using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using SurvivalLife.Localization;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Каска зомби-солдата: пока она на голове, выстрел в голову не страшнее, чем в плечо. Несколько попаданий, взрыв рядом
    /// или тяжёлый удар её сбивают: каска слетает на землю, и голова открыта. Прочность — <see cref="ZombieData.helmet"/>.
    /// Ставит себя <see cref="ZombieAI"/>, каска на модели — отдельная часть «Helmet».
    /// </summary>
    public class ZombieHelmet : MonoBehaviour, IHitGuard
    {
        private const float HeadShare = 0.3f;     // столько от попадания в голову проходит сквозь каску
        private const float OtherShare = 0.5f;    // взрывы и удары бьют по каске вполсилы
        private const float LieTime = 14f;

        private SkinnedMeshRenderer look;
        private Health health;
        private float strength;
        private bool byBullet;

        public bool On => strength > 0f;

        public static void Attach(ZombieAI zombie, ZombieData data, Transform model)
        {
            if (data.helmet <= 0f || model == null)
            {
                return;
            }
            foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r.name == "Helmet")
                {
                    var helmet = zombie.gameObject.AddComponent<ZombieHelmet>();
                    helmet.look = r;
                    helmet.strength = data.helmet;
                    helmet.health = zombie.GetComponent<Health>();
                    helmet.health.Damaged += helmet.OnDamaged;
                    helmet.health.Died += helmet.OnDied;
                    return;
                }
            }
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
        }

        public bool Guard(ref HitKind kind, ref float amount, Vector3 direction, bool armorPiercing, Vector3 shown)
        {
            byBullet = true;
            if (!On || kind != HitKind.Headshot)
            {
                return false;
            }
            SoundPlayer.PlayAt("hit_metal", transform.position, 1f, 1.35f);
            EffectPool.Impact(look.bounds.center - direction * 0.15f, -direction, null);
            strength -= amount;
            kind = HitKind.Normal;
            amount *= armorPiercing ? 0.6f : HeadShare;
            if (!On)
            {
                KnockOff(direction);
            }
            else
            {
                RaidNotice.ShowOnce("helmet", Loc.Get("ui.raid.helmet"), 6f);
            }
            return false;
        }

        public void Smash(Vector3 direction)
        {
            byBullet = true;
            if (On)
            {
                SoundPlayer.PlayAt("hit_metal", transform.position, 1f, 1.35f);
                KnockOff(direction);
            }
        }

        private void OnDamaged(float amount)
        {
            if (!byBullet && On)
            {
                strength -= amount * OtherShare;
                if (!On)
                {
                    KnockOff(-transform.forward);
                }
            }
            byBullet = false;
        }

        private void OnDied()
        {
            if (On && Random.value < 0.5f)
            {
                strength = 0f;
                KnockOff(-transform.forward);
            }
        }

        /// <summary>Каска слетает: на голове её больше нет, на земле лежит такая же.</summary>
        private void KnockOff(Vector3 along)
        {
            strength = 0f;
            var mesh = new Mesh { name = "HelmetFallen" };
            look.BakeMesh(mesh, true);
            var fallen = new GameObject("FallenHelmet") { layer = 2 };
            Vector3 middle = mesh.bounds.center;
            fallen.transform.SetPositionAndRotation(look.transform.position, look.transform.rotation);
            fallen.AddComponent<MeshFilter>().sharedMesh = mesh;
            fallen.AddComponent<MeshRenderer>().sharedMaterials = look.sharedMaterials;
            fallen.transform.localScale = look.transform.lossyScale;
            var ball = fallen.AddComponent<SphereCollider>();
            ball.center = middle;
            ball.radius = mesh.bounds.extents.magnitude * 0.5f;
            var body = fallen.AddComponent<Rigidbody>();
            body.mass = 1.5f;
            body.angularDamping = 1.5f;
            body.centerOfMass = middle;
            along.y = 0f;
            body.linearVelocity = along.normalized * Random.Range(1.6f, 2.8f) + Vector3.up * Random.Range(2.6f, 3.6f) + transform.right * Random.Range(-1f, 1f);
            body.angularVelocity = Random.insideUnitSphere * 9f;
            look.enabled = false;
            Destroy(fallen, LieTime);
            Destroy(mesh, LieTime + 0.1f);
            SoundPlayer.PlayAt("hit_metal", transform.position, 0.8f, 0.8f, 0.45f);
        }
    }
}
