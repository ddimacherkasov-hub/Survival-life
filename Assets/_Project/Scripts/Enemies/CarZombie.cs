using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Зомби в брошенной машине (Свалка). Сидит за открытым окном, рука свисает наружу. Герой рядом — поднимает голову и рычит,
    /// подошёл вплотную к окну — хватает и держит <see cref="holdTime"/> секунд (удар битой вырывает сразу), потом вылезает
    /// через окно и дальше обычный <see cref="ZombieAI"/>. Вылезает и сам: если герой долго стоит рядом, если в машину попала
    /// пуля или рядом воет сигнализация. Пока сидит, его не видит автоприцел и не берут пули; высунулся из окна — можно убить,
    /// тогда он вываливается и остаётся лежать.
    /// </summary>
    public class CarZombie : MonoBehaviour, IBulletReaction
    {
        public enum Stage
        {
            Wait,
            Reach,
            Hold,
            Climb,
            Rise,
            Done,
        }

        private const float ShowDistance = 27f; // дальше зомби выключен целиком: за кадром он не нужен
        private const float ExposedAt = 0.25f;  // с этой доли вылезания голова и плечи снаружи: его видно — его можно подстрелить
        private const float SeatScale = 0.8f;   // за рулём сидит сгорбившись; пока вылезает — распрямляется до своего роста

        [SerializeField] private ZombieAI prefab;
        [Tooltip("Середина открытого окна, в координатах машины")]
        [SerializeField] private Vector3 window;
        [Tooltip("Куда смотрит окно, в координатах машины")]
        [SerializeField] private Vector3 outward = Vector3.right;
        [Tooltip("Куда смотрит капот, в координатах машины")]
        [SerializeField] private Vector3 forward = Vector3.forward;

        [Header("Поведение")]
        [SerializeField] private float noticeDistance = 5f;
        [SerializeField] private float grabDistance = 2.1f;
        [Tooltip("Столько секунд герой может простоять рядом (ближе lingerDistance), потом зомби вылезает сам")]
        [SerializeField] private float lingerTime = 1.6f;
        [SerializeField] private float lingerDistance = 4f;
        [SerializeField] private float reachTime = 0.3f;
        [SerializeField] private float holdTime = 1.1f;
        [Tooltip("Урон, когда схватил, и ещё раз в середине хватки")]
        [SerializeField] private float grabDamage = 6f;
        [SerializeField] private float climbTime = 0.9f;
        [SerializeField] private float riseTime = 0.65f;
        [SerializeField] private float huntSeconds = 6f;
        [SerializeField] private float alarmRadius = 14f;

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private ZombieAI zombie;
        private Health zombieHealth;
        private CharacterVisual visual;
        private Transform model;
        private Vector3 modelPosition;
        private Quaternion modelRotation;
        private Vector3 modelScale;
        private Transform hips, spine, chest, head;
        private Transform[] arms, legs; // плечо, локоть, кисть; бедро, колено, стопа — левые, потом правые
        private Quaternion restSpine, restChest, restHead, restHeadWorld;

        private Transform player;
        private Health playerHealth;
        private PlayerMovement playerMovement;
        private PlayerMelee playerMelee;
        private float stageStart;
        private float linger;
        private float alert;  // 0 — дремлет, 1 — смотрит на героя
        private float lunge;  // 0 — сидит, 1 — высунулся в окно по пояс
        private bool growled;
        private bool secondBite;
        private Vector3 landing;
        private bool exposed;

        public Stage Current { get; private set; } = Stage.Wait;

        /// <summary>Зомби этой машины (для проверок).</summary>
        public ZombieAI Zombie => zombie;

        /// <summary>Середина окна в мире.</summary>
        public Vector3 Window => transform.TransformPoint(window);

        public Vector3 Out => transform.TransformDirection(outward);

        private Vector3 Front => transform.TransformDirection(forward);
        private float StageTime => Time.time - stageStart;

        private void OnEnable() => NoiseEvents.AlarmRaised += OnAlarm;

        private void OnDisable()
        {
            NoiseEvents.AlarmRaised -= OnAlarm;
            if (zombieHealth != null)
            {
                zombieHealth.Died -= OnShotClimbing;
            }
        }

        private IEnumerator Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            if (go == null || prefab == null)
            {
                enabled = false;
                yield break;
            }
            player = go.transform;
            playerHealth = go.GetComponent<Health>();
            playerMovement = go.GetComponent<PlayerMovement>();

            Vector3 seat = transform.position + Vector3.up;
            zombie = Instantiate(prefab, seat, Quaternion.LookRotation(Front));
            zombie.name = prefab.name + "_" + name;
            zombie.enabled = false; // думать начнёт, когда вылезет
            zombieHealth = zombie.GetComponent<Health>();
            zombieHealth.enabled = false; // не цель для автоприцела и рейдеров
            SetColliders(false);
            yield return null; // модель поставлена, поза покоя посчитана
            if (!zombie.TryGetComponent(out visual) || visual.Animator == null || !visual.Animator.isHuman)
            {
                Debug.LogWarning("[CarZombie] У зомби нет модели человека — сидеть в машине некому.", this);
                Destroy(zombie.gameObject);
                enabled = false;
                yield break;
            }
            FindBones();
            zombie.gameObject.SetActive(false);
        }

        private void FindBones()
        {
            Animator a = visual.Animator;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate; // позу ставим каждый кадр, далёкие и так выключены
            model = visual.Model;
            modelPosition = model.localPosition;
            modelRotation = model.localRotation;
            modelScale = model.localScale;
            hips = a.GetBoneTransform(HumanBodyBones.Hips);
            spine = a.GetBoneTransform(HumanBodyBones.Spine);
            chest = a.GetBoneTransform(HumanBodyBones.Chest);
            head = a.GetBoneTransform(HumanBodyBones.Head);
            arms = new[]
            {
                a.GetBoneTransform(HumanBodyBones.LeftUpperArm), a.GetBoneTransform(HumanBodyBones.LeftLowerArm), a.GetBoneTransform(HumanBodyBones.LeftHand),
                a.GetBoneTransform(HumanBodyBones.RightUpperArm), a.GetBoneTransform(HumanBodyBones.RightLowerArm), a.GetBoneTransform(HumanBodyBones.RightHand),
            };
            legs = new[]
            {
                a.GetBoneTransform(HumanBodyBones.LeftUpperLeg), a.GetBoneTransform(HumanBodyBones.LeftLowerLeg), a.GetBoneTransform(HumanBodyBones.LeftFoot),
                a.GetBoneTransform(HumanBodyBones.RightUpperLeg), a.GetBoneTransform(HumanBodyBones.RightLowerLeg), a.GetBoneTransform(HumanBodyBones.RightFoot),
            };
            restSpine = spine.localRotation;
            restChest = chest != null ? chest.localRotation : Quaternion.identity;
            restHead = head.localRotation;
            // Поворот головы в покое относительно модели, смотрящей вперёд: по нему знаем, где лицо
            restHeadWorld = Quaternion.Inverse(zombie.transform.rotation) * head.rotation;
        }

        private void SetColliders(bool on)
        {
            foreach (Collider c in zombie.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = on;
            }
        }

        // ---------- Что его поднимает ----------

        public void OnBulletHit()
        {
            if (Current == Stage.Wait && model != null)
            {
                StartClimb();
            }
        }

        private void OnAlarm(Vector3 position, float radius, float seconds)
        {
            if (Current == Stage.Wait && model != null && Flat(position - transform.position).sqrMagnitude < alarmRadius * alarmRadius)
            {
                StartClimb();
            }
        }

        private void Update()
        {
            if (model == null || player == null)
            {
                return;
            }
            if (zombie == null)
            {
                enabled = false;
                return;
            }
            Vector3 toHero = Flat(player.position - Window);
            float distance = toHero.magnitude;
            float dt = Time.deltaTime;

            switch (Current)
            {
                case Stage.Wait:
                    bool close = distance < ShowDistance;
                    if (zombie.gameObject.activeSelf != close)
                    {
                        zombie.gameObject.SetActive(close);
                    }
                    bool alive = playerHealth.IsAlive;
                    bool noticed = alive && distance < noticeDistance;
                    alert = Mathf.MoveTowards(alert, noticed ? 1f : 0f, dt / 0.35f);
                    if (noticed && !growled)
                    {
                        growled = true;
                        SoundPlayer.PlayAt("zombie_idle", Window, 1f, 0.9f);
                    }
                    if (alive && distance < grabDistance && Vector3.Dot(toHero.normalized, Out) > 0.2f && !Blocked(toHero, distance))
                    {
                        Go(Stage.Reach);
                        SoundPlayer.PlayAt("zombie_attack", Window);
                        break;
                    }
                    linger = alive && distance < lingerDistance ? linger + dt : Mathf.Max(0f, linger - dt);
                    if (linger > lingerTime)
                    {
                        StartClimb();
                    }
                    break;

                case Stage.Reach:
                    alert = 1f;
                    lunge = Mathf.Clamp01(StageTime / reachTime);
                    if (lunge >= 1f)
                    {
                        if (playerHealth.IsAlive && distance < grabDistance + 0.25f)
                        {
                            Grab();
                        }
                        else
                        {
                            StartClimb(); // увернулся
                        }
                    }
                    break;

                case Stage.Hold:
                    if (!playerHealth.IsAlive)
                    {
                        StartClimb();
                        break;
                    }
                    if (playerMelee == null)
                    {
                        player.TryGetComponent(out playerMelee);
                    }
                    if (playerMelee != null && playerMelee.IsSwinging)
                    {
                        SoundPlayer.PlayAt("zombie_hurt", Window);
                        LetGo();
                        break;
                    }
                    if (!secondBite && StageTime > holdTime * 0.55f)
                    {
                        secondBite = true;
                        Bite();
                    }
                    if (StageTime > holdTime)
                    {
                        LetGo();
                    }
                    break;

                case Stage.Climb:
                    if (!exposed && StageTime >= climbTime * ExposedAt)
                    {
                        Expose();
                    }
                    if (StageTime >= climbTime)
                    {
                        if (zombieHealth.IsAlive)
                        {
                            StandUp();
                        }
                        else
                        {
                            LieDead();
                        }
                    }
                    break;

                case Stage.Rise:
                    if (StageTime >= riseTime || zombie.IsDead)
                    {
                        Finish();
                    }
                    break;
            }
        }

        private void Go(Stage stage)
        {
            Current = stage;
            stageStart = Time.time;
        }

        private void Grab()
        {
            Go(Stage.Hold);
            secondBite = false;
            // Подтягивает к окну: держит на вытянутых руках
            playerMovement.Hold(Window + Out * 0.85f, holdTime + 0.1f);
            RaidNotice.Show(Loc.Get("ui.raid.car_grab"));
            Bite();
        }

        private void Bite()
        {
            playerHealth.TakeDamage(grabDamage * SurvivalLife.Core.RaidDanger.EnemyDamage);
            SoundPlayer.PlayAt("punch", player.position);
            IsometricCameraFollow.ShakeMain(0.08f, 0.12f);
        }

        /// <summary>Герой вырвался: отшатнулся от машины, а зомби лезет следом.</summary>
        private void LetGo()
        {
            playerMovement.Release();
            playerMovement.AddImpulse(Out * 9f);
            StartClimb();
        }

        private void StartClimb()
        {
            zombie.gameObject.SetActive(true);
            alert = 1f;
            Vector3 spot = Window + Out * 1.15f;
            spot.y = transform.position.y;
            landing = NavMesh.SamplePosition(spot, out NavMeshHit hit, 1.6f, NavMesh.AllAreas) &&
                      Mathf.Abs(hit.position.y - spot.y) < 0.6f ? hit.position : spot;
            landing.y = transform.position.y;
            SoundPlayer.PlayAt("zombie_alert", Window);
            SoundPlayer.PlayAt("hit_metal", Window, 0.7f, 0.7f, climbTime * 0.25f);
            SoundPlayer.PlayAt("body_fall", landing, 0.9f, 1f, climbTime * 0.92f);
            Go(Stage.Climb);
        }

        /// <summary>Вылез из окна по пояс: с этого мига его берут пули, граната, бита и автоприцел.</summary>
        private void Expose()
        {
            exposed = true;
            FollowBody();
            zombieHealth.enabled = true;
            zombieHealth.Died += OnShotClimbing;
            SetColliders(true);
        }

        /// <summary>Хитбокс едет за видимым телом: от окна до места, куда зомби падает. Саму модель ставит <see cref="ClimbPose"/>.</summary>
        private void FollowBody()
        {
            Vector3 start = Window;
            start.y = landing.y;
            Vector3 way = landing - start;
            float body = Vector3.Dot((head.position + hips.position) * 0.5f - start, way.normalized) / Mathf.Max(0.1f, way.magnitude);
            zombie.transform.SetPositionAndRotation(start + way * Mathf.Clamp(body, 0.35f, 1f) + Vector3.up, Quaternion.LookRotation(Out));
        }

        private void OnShotClimbing()
        {
            if (Current == Stage.Climb)
            {
                zombie.DieBeforeAwake(); // опыт, счётчики, кровь; тело довалится из окна само
            }
        }

        /// <summary>Убит в окне: выпал и лежит, как упал.</summary>
        private void LieDead()
        {
            visual.Animator.enabled = false;
            ClimbPose(1f);
            Current = Stage.Done;
            enabled = false;
        }

        /// <summary>Упал на землю: теперь это обычный зомби, но первые полсекунды он поднимается.</summary>
        private void StandUp()
        {
            zombieHealth.Died -= OnShotClimbing; // дальше о своей смерти знает сам
            Go(Stage.Rise);
            zombie.transform.SetPositionAndRotation(landing + Vector3.up, Quaternion.LookRotation(Out));
            zombie.enabled = true;
            zombie.ApplySlow(0.05f, riseTime);
            StartCoroutine(Hunt());
        }

        private IEnumerator Hunt()
        {
            yield return null; // у ZombieAI сработал Start
            if (zombie != null && !zombie.IsDead)
            {
                zombie.HuntPlayer(huntSeconds);
            }
        }

        private void Finish()
        {
            Current = Stage.Done;
            model.localPosition = modelPosition;
            model.localRotation = modelRotation;
            model.localScale = modelScale;
            if (!zombie.IsDead)
            {
                visual.Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            enabled = false;
        }

        private bool Blocked(Vector3 toHero, float distance)
        {
            Vector3 from = Window + Out * 0.15f;
            from.y = 1f;
            int count = Physics.RaycastNonAlloc(from, toHero / Mathf.Max(0.01f, distance), hits, distance - 0.15f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.transform != transform && hits[i].collider.GetComponentInParent<Health>() == null)
                {
                    return true;
                }
            }
            return false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ---------- Поза ----------

        private void LateUpdate()
        {
            if (model == null || zombie == null || !zombie.gameObject.activeSelf || Current == Stage.Done)
            {
                return;
            }
            if (Current == Stage.Rise)
            {
                RisePose(Mathf.Clamp01(StageTime / riseTime));
            }
            else if (Current == Stage.Climb)
            {
                if (exposed)
                {
                    FollowBody();
                }
                ClimbPose(Mathf.Clamp01(StageTime / climbTime));
            }
            else
            {
                SeatPose();
            }
        }

        private Vector3 SeatHips(float leaning)
        {
            Vector3 sill = Window;
            sill.y = transform.position.y;
            Vector3 seated = sill - Out * 0.42f - Front * 0.2f + Vector3.up * 0.55f;
            Vector3 leaned = sill - Out * 0.3f + Vector3.up * 0.72f;
            return Vector3.Lerp(seated, leaned, leaning);
        }

        private Quaternion SeatBody(float leaning) => Quaternion.LookRotation(Vector3.Slerp(Front, Out, Mathf.Lerp(0.3f, 0.9f, leaning)));

        /// <summary>Сидит за рулём, рука за окном; высунулся — тянется к герою обеими руками.</summary>
        private void SeatPose()
        {
            float lean = Mathf.SmoothStep(0f, 1f, lunge);
            Quaternion body = SeatBody(lean);
            model.localScale = modelScale * SeatScale;
            model.rotation = body * modelRotation;
            float breath = Mathf.Sin(Time.time * 1.7f + transform.position.x) * 2f;
            float shake = Current == Stage.Hold ? Mathf.Sin(Time.time * 31f) * 4f : 0f;
            Bend(body * Vector3.right, Mathf.Lerp(Mathf.Lerp(44f, 30f, alert), 48f, lean) + breath + shake);

            // Голова: дремлет, упав на грудь, потом смотрит на героя
            Vector3 look = Vector3.Slerp((Front + Vector3.down * 1.1f).normalized, HeroFrom(head.position), alert);
            Look(look, 0.85f);

            bool right = Vector3.Dot(body * Vector3.right, Out) > 0f;
            for (int i = 0; i < 2; i++)
            {
                bool outer = (i == 1) == right;
                Vector3 upper = outer ? Out * 0.95f + Vector3.down * 0.25f + Front * 0.1f : Vector3.down * 0.8f + Front * 0.5f;
                Vector3 lower = outer ? Vector3.down + Front * (0.1f + 0.05f * Mathf.Sin(Time.time * 1.3f)) : Front * 0.9f + Out * 0.3f;
                Vector3 reach = HeroFrom(arms[i * 3].position) + Vector3.up * (shake * 0.02f * (i * 2 - 1));
                Aim(arms[i * 3], arms[i * 3 + 1], Vector3.Slerp(upper.normalized, reach, lean));
                Aim(arms[i * 3 + 1], arms[i * 3 + 2], Vector3.Slerp(lower.normalized, reach, lean));
                Aim(legs[i * 3], legs[i * 3 + 1], Front + Vector3.down * 0.1f);
                Aim(legs[i * 3 + 1], legs[i * 3 + 2], Vector3.down + Front * 0.2f);
            }
            PutHips(SeatHips(lean));
        }

        /// <summary>Вываливается через окно головой вперёд и падает на руки.</summary>
        private void ClimbPose(float t)
        {
            float slide = Mathf.SmoothStep(0f, 1f, t);
            Vector3 along = Vector3.Slerp(Vector3.up, Out, Mathf.Clamp01(t / 0.4f)); // куда смотрит макушка
            along = Vector3.Slerp(along, (Out + Vector3.down * 0.75f).normalized, Mathf.Clamp01((t - 0.4f) / 0.3f));
            along = Vector3.Slerp(along, Out, Mathf.Clamp01((t - 0.78f) / 0.22f)).normalized;
            Quaternion body = Quaternion.LookRotation(Vector3.Cross(Vector3.Cross(Vector3.up, Out), along), along);
            body = Quaternion.Slerp(SeatBody(lunge), body, Mathf.Clamp01(t / 0.25f));
            model.localScale = modelScale * Mathf.Lerp(SeatScale, 1f, slide);
            model.rotation = body * modelRotation;
            Bend(body * Vector3.right, Mathf.Lerp(35f, 0f, t * 1.4f));
            float limp = zombieHealth.IsAlive ? 0f : Mathf.Clamp01((t - 0.7f) / 0.3f); // мёртвый на руки не опирается
            Look((Out + Vector3.up * Mathf.Lerp(0.3f, -0.6f, limp)).normalized, 0.8f);

            // Таз: с сиденья на край окна, через него и вниз на землю
            Vector3 a = SeatHips(lunge), b = Window + Vector3.up * 0.18f, c = landing + Vector3.up * 0.24f;
            float over = Mathf.Clamp01(t / 0.5f), fall = Mathf.Clamp01((t - 0.5f) / 0.5f);
            Vector3 p = t < 0.5f ? Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, over)) : Vector3.Lerp(b, c, fall);
            if (t >= 0.5f)
            {
                p.y = Mathf.Lerp(b.y, c.y, fall * fall);
            }
            PutHips(p);

            float struggle = zombieHealth.IsAlive ? Mathf.Sin(t * 26f) * 0.35f * (1f - t) : 0f;
            for (int i = 0; i < 2; i++)
            {
                float s = i * 2 - 1;
                Vector3 side = Front * (0.3f * s);
                Vector3 reach = Vector3.Slerp(Out + side, Out * 0.7f + Vector3.down + side, Mathf.Clamp01(t * 1.6f));
                reach = Vector3.Slerp(reach, Out * 0.7f + side * 2f + Vector3.down * 0.12f, limp);
                Aim(arms[i * 3], arms[i * 3 + 1], reach + Vector3.up * struggle * s);
                Aim(arms[i * 3 + 1], arms[i * 3 + 2], reach + Vector3.up * struggle * -s);
                // Ноги выходят через окно, а не сквозь крышу: тянутся к сиденью, пока зомби не лёг на землю
                Vector3 seat = (Window - Out * 0.6f + Vector3.down * 0.12f - legs[i * 3].position).normalized;
                Vector3 back = Vector3.Slerp(t < 0.42f ? -Out : seat, -Out, Mathf.Clamp01((t - 0.86f) / 0.14f));
                Aim(legs[i * 3], legs[i * 3 + 1], Vector3.Slerp(Front, back + Vector3.up * struggle * s, Mathf.Clamp01(t / 0.3f)));
                Aim(legs[i * 3 + 1], legs[i * 3 + 2], Vector3.Slerp(Vector3.down, back - Vector3.up * struggle * s, Mathf.Clamp01(t / 0.4f)));
            }
        }

        /// <summary>Лежит ничком → встаёт на колено → стоит. Дальше позу ведёт аниматор.</summary>
        private void RisePose(float t)
        {
            if (zombie.IsDead)
            {
                return;
            }
            float up = Mathf.SmoothStep(0f, 1f, t);
            model.localScale = modelScale;
            model.localPosition = modelPosition;
            Quaternion root = zombie.transform.rotation;
            model.rotation = root * Quaternion.Euler(Mathf.Lerp(88f, 0f, Mathf.Clamp01(up * 1.25f)), 0f, 0f) * modelRotation;
            float crouch = Mathf.Sin(up * Mathf.PI);
            Bend(root * Vector3.right, 35f * crouch);
            float standing = hips.position.y - model.position.y;
            Vector3 ahead = root * Vector3.forward;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : 0.35f;
                Aim(legs[i * 3], legs[i * 3 + 1], Vector3.Slerp(legs[i * 3 + 1].position - legs[i * 3].position, ahead + Vector3.down * 0.4f, crouch * s));
                Aim(legs[i * 3 + 1], legs[i * 3 + 2], Vector3.Slerp(legs[i * 3 + 2].position - legs[i * 3 + 1].position, Vector3.down - ahead * 0.5f, crouch));
            }
            // Опирается: нижняя точка ног — на земле
            float ground = zombie.transform.position.y - 1f, low = Mathf.Min(legs[2].position.y, legs[5].position.y);
            Vector3 at = zombie.transform.position;
            at.y = Mathf.Lerp(ground + 0.24f, hips.position.y - (low - ground) + 0.1f, Mathf.Clamp01(up * 1.6f));
            if (up < 0.98f)
            {
                PutHips(at);
            }
        }

        private Vector3 HeroFrom(Vector3 point)
        {
            Vector3 d = player.position + Vector3.up * 0.25f - point;
            // За спину не заглядывает
            if (Vector3.Dot(d, Out) < 0f && lunge <= 0f)
            {
                d = Vector3.ProjectOnPlane(d, Out) + Out * 0.2f;
            }
            return d.normalized;
        }

        private void PutHips(Vector3 at) => model.position += at - hips.position;

        private void Bend(Vector3 axis, float angle)
        {
            spine.localRotation = restSpine;
            spine.Rotate(axis, angle * 0.6f, Space.World);
            if (chest != null)
            {
                chest.localRotation = restChest;
                chest.Rotate(axis, angle * 0.4f, Space.World);
            }
        }

        private void Look(Vector3 direction, float weight)
        {
            head.localRotation = restHead;
            // Лицо смотрит туда же, куда грудь, поэтому поворачиваем от направления модели
            Vector3 face = head.rotation * Quaternion.Inverse(restHeadWorld) * Vector3.forward;
            Quaternion turn = Quaternion.FromToRotation(face, direction);
            turn.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }
            head.Rotate(axis, Mathf.Clamp(angle * weight, -75f, 75f), Space.World);
        }

        private static void Aim(Transform bone, Transform child, Vector3 direction)
        {
            if (bone != null && child != null && direction.sqrMagnitude > 0.0001f)
            {
                bone.rotation = Quaternion.FromToRotation(child.position - bone.position, direction) * bone.rotation;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(ZombieAI zombiePrefab, Vector3 windowPoint, Vector3 windowOut, Vector3 carFront)
        {
            prefab = zombiePrefab;
            window = windowPoint;
            outward = windowOut;
            forward = carFront;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.25f, 0.1f, 0.8f);
            Gizmos.DrawWireSphere(Window, grabDistance);
            Gizmos.DrawRay(Window, Out * grabDistance);
        }
#endif
    }
}
