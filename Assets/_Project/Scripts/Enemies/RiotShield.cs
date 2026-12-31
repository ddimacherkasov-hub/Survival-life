using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Щит щитоносца роты. Держит пули спереди; сбоку и со спины щитоносец обычный. Взрыв, огонь и «Разряд» щиту не помеха.
    /// Удар вблизи отводит щит на секунду, а много попаданий его ломают. Ставит себя <see cref="RaiderAI"/>, модель —
    /// Resources/RiotShield, висит перед левой рукой.
    /// </summary>
    public class RiotShield : MonoBehaviour, IHitGuard
    {
        private const string ModelPath = "RiotShield";
        private const float HalfAngle = 62f;
        private const float PiercingShare = 0.35f;

        private Transform look;
        private Transform hand;
        private float strength;
        private float openUntil;
        private float shake;
        private float swing; // 0 — перед собой, 1 — отведён
        private float scale;
        private Transform head;
        private Transform chest;   // щит ведёт корпус, а не кисть (Начальник охраны: его левую руку к щиту ставит ShieldArms)
        private Vector3? chestRest; // как корпус стоит в покое

        public bool Up => strength > 0f && Time.time >= openUntil;
        public bool Broken => strength <= 0f;
        public Transform Look => look;

        public static RiotShield Attach(GameObject raider, Transform model, float strength, float scale)
        {
            var prefab = Resources.Load<GameObject>(ModelPath);
            if (prefab == null || strength <= 0f)
            {
                return null;
            }
            var shield = raider.AddComponent<RiotShield>();
            shield.strength = strength;
            shield.scale = scale;
            shield.look = Instantiate(prefab, raider.transform).transform;
            shield.look.localScale = Vector3.one * scale;
            foreach (Transform t in model != null ? model.GetComponentsInChildren<Transform>() : raider.GetComponentsInChildren<Transform>())
            {
                if (t.name == "LeftHand" || t.name.EndsWith(":LeftHand"))
                {
                    shield.hand = t;
                }
            }
            shield.Place(1f);
            return shield;
        }

        public bool Guard(ref HitKind kind, ref float amount, Vector3 direction, bool armorPiercing, Vector3 shown)
        {
            Vector3 from = -direction;
            from.y = 0f;
            if (!Up || Vector3.Angle(transform.forward, from) > HalfAngle)
            {
                return false;
            }
            strength -= amount;
            shake = 1f;
            Vector3 at = look.position + Vector3.up * Random.Range(-0.35f, 0.4f) + transform.right * Random.Range(-0.2f, 0.2f) + transform.forward * 0.05f;
            EffectPool.Impact(at, transform.forward, null);
            SoundPlayer.PlayAt("hit_metal", at, 1f, Random.Range(0.85f, 1.05f));
            if (strength <= 0f)
            {
                Break(direction);
                return true;
            }
            RaidNotice.ShowOnce("shield", Loc.Get("ui.raid.shield"), 7f);
            if (armorPiercing)
            {
                kind = HitKind.Normal;
                amount *= PiercingShare;
                return false;
            }
            return true;
        }

        public void Smash(Vector3 direction)
        {
            Vector3 from = -direction;
            from.y = 0f;
            if (!Broken && look != null && Vector3.Angle(transform.forward, from) <= HalfAngle)
            {
                EffectPool.Impact(look.position, transform.forward, null);
                Break(direction);
            }
        }

        /// <summary>Щит отвели: удар битой, взрыв рядом.</summary>
        public void Open(float seconds) => openUntil = Mathf.Max(openUntil, Time.time + seconds);

        /// <summary>Щит ходит вместе с корпусом, а не за левой кистью.</summary>
        public void Follow(Transform bone, Transform headBone)
        {
            head = headBone;
            hand = null;
            chest = bone;
            chestRest = null;
        }

        /// <summary>Щит снова перед собой (таран).</summary>
        public void Raise() => openUntil = 0f;

        /// <summary>Стукнули по щиту дубинкой: вздрогнул.</summary>
        public void Knock() => shake = 1f;

        /// <summary>Щит выпал из руки и лежит на земле.</summary>
        public void Break(Vector3 along)
        {
            strength = 0f;
            if (look == null)
            {
                return;
            }
            look.SetParent(null, true);
            var box = look.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(0.66f, 1.2f, 0.1f);
            var body = look.gameObject.AddComponent<Rigidbody>();
            body.mass = 8f;
            along.y = 0f;
            body.linearVelocity = along.normalized * 1.6f + Vector3.up * 1.4f;
            body.angularVelocity = Random.insideUnitSphere * 3f;
            Destroy(look.gameObject, 14f);
            look = null;
            SoundPlayer.PlayAt("hit_metal", transform.position, 1f, 0.55f);
        }

        private void LateUpdate()
        {
            if (look != null)
            {
                swing = Mathf.MoveTowards(swing, Up ? 0f : 1f, Time.deltaTime * 5f);
                shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 6f);
                Place(Time.deltaTime * 14f);
            }
        }

        private void Place(float follow)
        {
            // Щит держит левая рука, но смотрит он туда же, куда щитоносец: кисть в клипах гуляет
            Vector3 goal = new Vector3(-0.2f - swing * 0.38f, 0.08f - swing * 0.2f, 0.60f - shake * 0.09f) * scale;
            if (hand != null)
            {
                Vector3 local = transform.InverseTransformPoint(hand.position);
                goal.y += Mathf.Clamp(local.y - 0.25f * scale, -0.18f, 0.12f) * 0.5f;
                goal.z = Mathf.Max(goal.z, Mathf.Min(local.z + 0.12f, 0.78f * scale) - shake * 0.09f);
            }
            if (chest != null)
            {
                goal += new Vector3(-0.05f, 0.07f, -0.05f) * scale; // ближе к плечу: руки короткие
                Vector3 now = transform.InverseTransformPoint(chest.position);
                chestRest ??= now;
                goal += Vector3.ClampMagnitude(now - chestRest.Value, 0.3f) * 0.7f;
                if (head != null)
                {
                    // При наклоне голова уходит вперёд дальше груди: щит держится перед ней, а не проходит сквозь визор
                    goal.z = Mathf.Max(goal.z, transform.InverseTransformPoint(head.position).z + 0.64f * (1f - swing));
                }
            }
            look.localPosition = Vector3.Lerp(look.localPosition, goal, Mathf.Clamp01(follow));
            look.localRotation = Quaternion.Euler(-6f + shake * 7f, -swing * 65f, swing * -14f);
        }
    }
}
