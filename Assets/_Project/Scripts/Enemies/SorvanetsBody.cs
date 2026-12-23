using SurvivalLife.Combat;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Тело Сорванца — только вид: на урон, разброс и частоту атак не влияет. Правая рука всегда держит автомат у бедра,
    /// поэтому очередь может идти одновременно с чем угодно; левая — за всё остальное: цевьё, обрез со спины, граната, свист,
    /// дымовая шашка. Ноги бегут в любую сторону (нижний слой), верх тела играет отдельным слоем и всегда повёрнут стволом
    /// на героя. Отсюда бой берёт точки: дуло автомата, дуло обреза, граната в руке.
    /// Аниматор AC_BossSorvanets собирает CreatureModels. Нет модели — ничего нет, босс работает на кубиках.
    /// </summary>
    public class SorvanetsBody : MonoBehaviour
    {
        private enum Hand { Free, Draw, Level, Shot, Stow, Throw, Whistle }

        // Точки в позе покоя: x вправо, y вверх, z вперёд, единицы модели. «Сзади» — 0.2 назад по стволу
        private static readonly Vector3 RifleTip = new Vector3(0.8372f, 0.5406f, 0.4839f);
        private static readonly Vector3 RifleBack = new Vector3(0.7294f, 0.6667f, 0.3722f);
        private static readonly Vector3 SawedTip = new Vector3(-0.8833f, 0.5629f, 0.4187f);
        private static readonly Vector3 SawedBack = new Vector3(-0.7618f, 0.6842f, 0.3161f);
        private static readonly Vector3 FistRest = new Vector3(-0.554f, 0.8958f, 0.0547f);
        private static readonly int HandRateId = Animator.StringToHash("HandRate");
        private static readonly int BodyRateId = Animator.StringToHash("BodyRate");

        private const int BodyLayer = 0;
        private const int HandLayer = 1;
        private const int BurstLayer = 2;
        private const float Peak = 1f;          // пик каждого действия — на 1-й секунде клипа
        private const float DrawTime = 0.4f;    // за сколько обрез оказывается в руке
        private const float StowTime = 0.3f;
        private const float ThrowTime = 0.45f;  // замах гранаты
        private const float HurryRate = 1.3f;   // вблизи всё быстрее: обрез скоро снова нужен
        private const float ShotKick = 0.2f;    // после отдачи обрез уже можно убирать
        private const float LayerFade = 0.1f;
        private const float DrawEnd = 1.02f;
        private const float ShotEnd = 0.5f;
        private const float StowEnd = 0.95f;
        private const float ThrowEnd = 1.45f;
        private const float WhistleEnd = 2.75f;
        private const float GrenadeInHand = 0.36f;
        private const float SmokeInHand = 0.42f;
        private const float WhistleRate = 1.25f;
        private const float WhistlePatience = 2f; // не освободилась рука — банда прибежит и без свиста
        private const float HurtRunSpeed = 6.84f; // скорость, под которую сделан клип бега раненого
        private const float FlashScale = 1.25f;

        private CharacterVisual visual;
        private Animator animator;
        private Transform spine;
        private Transform rifle;
        private Transform sawed;
        private Transform fist;
        private Vector3 rifleTip;
        private Vector3 rifleBack;
        private Vector3 sawedTip;
        private Vector3 sawedBack;
        private Vector3 fistPoint;
        private Renderer grenade;
        private Renderer smoke;
        private EffectBurst rifleFlash;
        private EffectBurst rifleShell;
        private EffectBurst sawedFlash;
        private EffectBurst sawedShell;

        private Hand hand;
        private float handTime;     // секунды клипа
        private float handRate = 1f;
        private float handWeight;
        private bool wantsSawed;
        private bool wantsThrow;
        private bool released;
        private float whistleUntil = -1f;
        private bool fighting;
        private bool fleeing;
        private float smokeTime = -1f;
        private float smokeRate = 1f;
        private float aimWeight;
        private Transform target;
        private Vector3 lastPosition;
        private bool flashRifle;
        private bool flashSawed;

        public Vector3 RifleMuzzle => rifle.TransformPoint(rifleTip);
        public Vector3 SawedMuzzle => sawed.TransformPoint(sawedTip);
        /// <summary>Кулак левой руки: отсюда летит граната и сюда же ложится дымовая шашка.</summary>
        public Vector3 HandPoint => fist.TransformPoint(fistPoint);
        /// <summary>Обрез в руке и смотрит на героя.</summary>
        public bool SawedReady => hand == Hand.Level || hand == Hand.Shot;
        public bool Throwing => wantsThrow || (hand == Hand.Throw && !released);

        /// <summary>Звать сразу после появления модели, пока она стоит в позе покоя: точки привязываются к костям.</summary>
        public static SorvanetsBody Attach(CharacterVisual visual, GameObject rifleFlash, GameObject rifleShell,
            GameObject sawedFlash, GameObject sawedShell)
        {
            if (visual == null || visual.Animator == null || visual.Model == null || visual.Animator.layerCount <= BurstLayer)
            {
                return null;
            }
            if (visual.TryGetComponent(out SorvanetsBody existing))
            {
                return existing;
            }
            Transform model = visual.Model;
            Transform rifleBone = null, sawedBone = null, grenadeBone = null, spineBone = null;
            foreach (Transform t in model.GetComponentsInChildren<Transform>())
            {
                bool bone = !t.TryGetComponent(out Renderer _); // меши зовутся так же, как их кости
                if (!bone) continue;
                switch (t.name)
                {
                    case "Rifle": rifleBone = t; break;
                    case "Sawed": sawedBone = t; break;
                    case "Grenade": grenadeBone = t; break;
                    case "Spine": spineBone = t; break;
                }
            }
            if (rifleBone == null || sawedBone == null || grenadeBone == null || spineBone == null)
            {
                Debug.LogWarning("[Sorvanets] В модели нет костей Rifle / Sawed / Grenade / Spine — оружие без точек", visual);
                return null;
            }
            var body = visual.gameObject.AddComponent<SorvanetsBody>();
            body.visual = visual;
            body.animator = visual.Animator;
            body.spine = spineBone;
            body.rifle = rifleBone;
            body.sawed = sawedBone;
            body.fist = grenadeBone;
            body.rifleTip = Local(rifleBone, model, RifleTip);
            body.rifleBack = Local(rifleBone, model, RifleBack);
            body.sawedTip = Local(sawedBone, model, SawedTip);
            body.sawedBack = Local(sawedBone, model, SawedBack);
            body.fistPoint = Local(grenadeBone, model, FistRest);
            // Руки и стволы выходят за рамку позы покоя, а рамка оружия стоит на месте руки в покое: без запаса
            // пропадали бы у края экрана. Рамки — относительно таза, общая на всё.
            SkinnedMeshRenderer[] meshes = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            Bounds frame = default;
            foreach (SkinnedMeshRenderer r in meshes)
            {
                if (r.name == "Grenade") body.grenade = r;
                if (r.name == "Smoke") body.smoke = r;
                if (r.localBounds.size.y > frame.size.y) frame = r.localBounds;
            }
            frame.Expand(frame.size.y * 0.9f);
            foreach (SkinnedMeshRenderer r in meshes)
            {
                r.localBounds = frame;
            }
            Show(body.grenade, false);
            Show(body.smoke, false);
            body.animator.SetLayerWeight(HandLayer, 0f);
            body.rifleFlash = Effect(rifleFlash);
            body.rifleShell = Effect(rifleShell);
            body.sawedFlash = Effect(sawedFlash);
            body.sawedShell = Effect(sawedShell);
            body.lastPosition = visual.transform.position;
            return body;
        }

        private static Vector3 Local(Transform bone, Transform model, Vector3 rest) =>
            bone.InverseTransformPoint(model.TransformPoint(rest));

        private static EffectBurst Effect(GameObject prefab)
        {
            if (prefab == null)
            {
                return null;
            }
            GameObject instance = Instantiate(prefab);
            instance.name = prefab.name + "_Sorvanets";
            return instance.GetComponent<EffectBurst>();
        }

        private static void Show(Renderer r, bool on)
        {
            if (r != null && r.enabled != on)
            {
                r.enabled = on;
            }
        }

        private void OnDestroy()
        {
            foreach (EffectBurst e in new[] { rifleFlash, rifleShell, sawedFlash, sawedShell })
            {
                if (e != null)
                {
                    Destroy(e.gameObject);
                }
            }
        }

        // ---------- Команды боя ----------

        /// <summary>Заметил героя: автомат с плеча — к бедру.</summary>
        public void Wake()
        {
            if (fighting)
            {
                return;
            }
            fighting = true;
            animator.CrossFadeInFixedTime("Locomotion", 0.22f, BodyLayer);
        }

        /// <summary>В кого целиться и пора ли держать обрез наготове.</summary>
        public void Aim(Transform at, bool sawedOut)
        {
            target = at;
            wantsSawed = sawedOut;
        }

        /// <summary>Свистнуть банде. Рука занята — подождёт немного и не свистнет вовсе.</summary>
        public void Whistle() => whistleUntil = Time.time + WhistlePatience;

        /// <summary>Очередь: отдача автомата поверх любого движения.</summary>
        public void Burst() => animator.Play("Burst", BurstLayer, 0f);

        public void FlashRifle() => flashRifle = true;

        public void ShootSawed()
        {
            flashSawed = true;
            if (SawedReady)
            {
                Go(Hand.Shot, 1f, 0.03f);
            }
        }

        /// <summary>Начать бросок (обрез в руке — сначала за спину). Граната вылетает, когда <see cref="TakeGrenade"/> вернёт true.</summary>
        public void Throw()
        {
            wantsThrow = true;
            released = false;
        }

        /// <summary>true один раз — когда рука разжалась.</summary>
        public bool TakeGrenade()
        {
            if (hand != Hand.Throw || released || handTime < Peak)
            {
                return false;
            }
            released = true;
            handRate = 1.5f;
            animator.SetFloat(HandRateId, handRate);
            Show(grenade, false);
            return true;
        }

        /// <summary>Надеть на летящий снаряд вид гранаты вместо шарика.</summary>
        public void Dress(GameObject thrown)
        {
            if (!(grenade is SkinnedMeshRenderer skinned) || skinned.sharedMesh == null)
            {
                return;
            }
            foreach (Renderer r in thrown.GetComponentsInChildren<Renderer>())
            {
                r.enabled = false;
            }
            var go = new GameObject("GrenadeModel");
            go.transform.SetParent(thrown.transform, false);
            Vector3 parent = thrown.transform.lossyScale;
            Vector3 own = skinned.transform.lossyScale;
            go.transform.localScale = new Vector3(own.x / parent.x, own.y / parent.y, own.z / parent.z);
            var mesh = new GameObject("Mesh");
            mesh.transform.SetParent(go.transform, false);
            mesh.transform.localPosition = -skinned.sharedMesh.bounds.center;
            mesh.AddComponent<MeshFilter>().sharedMesh = skinned.sharedMesh;
            var rend = mesh.AddComponent<MeshRenderer>();
            rend.sharedMaterials = skinned.sharedMaterials;
            rend.shadowCastingMode = ShadowCastingMode.On;
        }

        /// <summary>Ранен: срывает с пояса дымовую шашку и бьёт ею оземь через <paramref name="windup"/> секунд.</summary>
        public void SlamSmoke(float windup)
        {
            fleeing = true;
            fighting = true;
            wantsThrow = false;
            whistleUntil = -1f;
            hand = Hand.Free;
            smokeTime = 0f;
            smokeRate = Peak / Mathf.Max(0.1f, windup);
            Show(grenade, false);
            animator.SetFloat(BodyRateId, smokeRate);
            animator.CrossFadeInFixedTime("Smoke", 0.08f, BodyLayer, 0f);
        }

        /// <summary>Побежал прочь, согнувшись и держась за бок.</summary>
        public void Flee()
        {
            smokeTime = -1f;
            Show(smoke, false);
            animator.SetFloat(BodyRateId, 1f);
            animator.CrossFadeInFixedTime("HurtRun", 0.18f, BodyLayer, 0f);
        }

        // ---------- Левая рука ----------

        private void Go(Hand next, float rate, float fade)
        {
            hand = next;
            handTime = 0f;
            handRate = rate;
            animator.SetFloat(HandRateId, rate);
            if (handWeight <= 0.01f)
            {
                animator.Play(next.ToString(), HandLayer, 0f); // слой молчал — переливать не из чего
            }
            else
            {
                animator.CrossFadeInFixedTime(next.ToString(), fade, HandLayer, 0f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }
            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            if (fleeing)
            {
                handWeight = Mathf.MoveTowards(handWeight, 0f, dt / LayerFade);
                animator.SetLayerWeight(HandLayer, handWeight);
                if (smokeTime >= 0f)
                {
                    smokeTime += dt * smokeRate;
                    Show(smoke, smokeTime > SmokeInHand && smokeTime < Peak);
                }
                else
                {
                    step.y = 0f;
                    animator.SetFloat(BodyRateId, Mathf.Clamp(step.magnitude / dt / HurtRunSpeed, 0.6f, 1.3f));
                }
                return;
            }
            handTime += dt * handRate;
            switch (hand)
            {
                case Hand.Free:
                    if (wantsThrow)
                    {
                        wantsThrow = false;
                        Go(Hand.Throw, Peak / ThrowTime * (wantsSawed ? HurryRate : 1f), 0.06f);
                    }
                    else if (wantsSawed)
                    {
                        Go(Hand.Draw, Peak / DrawTime, 0.06f);
                    }
                    else if (fighting && Time.time < whistleUntil)
                    {
                        whistleUntil = -1f;
                        Go(Hand.Whistle, WhistleRate, 0.06f);
                    }
                    break;
                case Hand.Draw:
                    if (handTime >= DrawEnd) Go(Hand.Level, 1f, 0.08f);
                    break;
                case Hand.Shot:
                    if (wantsThrow && handTime >= ShotKick) Go(Hand.Stow, Peak / StowTime * HurryRate, 0.06f);
                    else if (handTime >= ShotEnd) Go(Hand.Level, 1f, 0.08f);
                    break;
                case Hand.Level:
                    if (wantsThrow || !wantsSawed) Go(Hand.Stow, Peak / StowTime * (wantsThrow ? HurryRate : 1f), 0.06f);
                    break;
                case Hand.Stow:
                    if (handTime >= StowEnd) hand = Hand.Free;
                    break;
                case Hand.Throw:
                    if (handTime >= ThrowEnd) hand = Hand.Free;
                    else if (released && wantsSawed && handTime > Peak + 0.12f) Go(Hand.Draw, Peak / DrawTime * HurryRate, 0.1f);
                    break;
                case Hand.Whistle:
                    if (handTime >= WhistleEnd || wantsThrow || wantsSawed) hand = Hand.Free;
                    break;
            }
            Show(grenade, hand == Hand.Throw && !released && handTime > GrenadeInHand);
            handWeight = Mathf.MoveTowards(handWeight, hand == Hand.Free ? 0f : 1f, dt / LayerFade);
            animator.SetLayerWeight(HandLayer, handWeight);
        }

        // ---------- Прицел и вспышки: после аниматора ----------

        private void LateUpdate()
        {
            aimWeight = Mathf.MoveTowards(aimWeight, fighting && !fleeing ? 1f : 0f, Time.deltaTime / 0.2f);
            if (aimWeight > 0f)
            {
                // Таз у каждого бега повёрнут по-своему, а верх тела играет свой клип — доворачиваем стволом на героя
                Vector3 muzzle = SawedReady ? (RifleMuzzle + SawedMuzzle) * 0.5f : RifleMuzzle;
                Vector3 barrel = Flat(RifleMuzzle - rifle.TransformPoint(rifleBack));
                Vector3 want = transform.forward;
                if (target != null)
                {
                    Vector3 to = Flat(target.position - muzzle);
                    if (Vector3.Dot(to, Flat(target.position - transform.position)) > 0f && to.sqrMagnitude > 1f)
                    {
                        want = to;
                    }
                }
                float turn = Mathf.Clamp(Vector3.SignedAngle(barrel, want, Vector3.up), -95f, 95f);
                spine.rotation = Quaternion.AngleAxis(turn * aimWeight, Vector3.up) * spine.rotation;
            }
            if (flashRifle)
            {
                flashRifle = false;
                Flash(rifleFlash, rifleShell, RifleMuzzle, rifle.TransformPoint(rifleBack), transform.right);
            }
            if (flashSawed)
            {
                flashSawed = false;
                Flash(sawedFlash, sawedShell, SawedMuzzle, sawed.TransformPoint(sawedBack), -transform.right);
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static void Flash(EffectBurst flash, EffectBurst shell, Vector3 tip, Vector3 back, Vector3 outward)
        {
            Vector3 along = Flat(tip - back).normalized;
            if (along == Vector3.zero)
            {
                return;
            }
            if (flash != null)
            {
                flash.Fire(tip, Quaternion.LookRotation(along), FlashScale);
            }
            if (shell != null)
            {
                shell.Fire(back + (back - tip), Quaternion.LookRotation(outward + Vector3.up * 0.7f - along * 0.2f), FlashScale);
            }
        }
    }
}
