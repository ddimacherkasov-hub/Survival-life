using System;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace SurvivalLife.Combat
{
    /// <summary>Кого можно оттолкнуть ударом (зомби, рейдеры). Боссы не реализуют — их не сдвинуть.</summary>
    public interface IShovable
    {
        void Shove(Vector3 direction, float distance);
    }

    /// <summary>
    /// Бита: всегда с героем, места не занимает. F / левый курок геймпада / экранная кнопка «Удар»; кончились патроны —
    /// бьёт и «Огонь». Оружие менять не надо: на время взмаха ствол убран, потом снова в руках.
    /// Ставит и ведёт её <see cref="PlayerShooter"/> (прицел, поворот героя и запрет стрелять во взмахе — там).
    /// </summary>
    public class PlayerMelee : MonoBehaviour
    {
        private const string DataPath = "Melee/Bat";
        private const float MaxHeightDifference = 1.6f; // со дна ямы наверх не достать

        private readonly List<(Health health, float distance)> targets = new List<(Health, float)>();
        private readonly RaycastHit[] wallHits = new RaycastHit[8];

        private MeleeWeaponData data;
        private InputAction hitAction;
        private PlayerSkills skills;
        private CharacterVisual visual;
        private Transform bat;
        private Transform chest;
        private Transform hips;
        private BatPose pose;
        private float startTime = float.NegativeInfinity;
        private bool landed = true;

        public MeleeWeaponData Data => data;

        /// <summary>Идёт взмах: стрелять нельзя, герой смотрит в сторону удара.</summary>
        public bool IsSwinging => Time.time < startTime + data.swingTime;

        public bool Ready => Time.time >= startTime + data.cooldown;
        public bool Pressed => hitAction.WasPressedThisFrame();
        public Vector3 Direction { get; private set; } = Vector3.forward;

        /// <summary>Удар прошёл: скольких задел (0 — мимо). Для обучения и звуков.</summary>
        public event Action<int> Landed;

        public static PlayerMelee Install(GameObject hero)
        {
            var melee = Resources.Load<MeleeWeaponData>(DataPath);
            if (melee == null)
            {
                return null;
            }
            var component = hero.AddComponent<PlayerMelee>();
            component.data = melee;
            return component;
        }

        private void Awake()
        {
            hitAction = new InputAction("Melee", InputActionType.Button);
            hitAction.AddBinding("<Keyboard>/f");
            hitAction.AddBinding("<Gamepad>/leftTrigger");
            KeyBindings.Track(hitAction);
            TryGetComponent(out skills);
        }

        private void OnEnable() => hitAction.Enable();

        private void OnDisable()
        {
            hitAction.Disable();
            startTime = float.NegativeInfinity;
            landed = true;
            if (visual != null)
            {
                visual.SetHeldVisible(true);
            }
        }

        private void OnDestroy() => hitAction.Dispose();

        private void Start()
        {
            // Модель героя вешается в Awake движения — к Start она уже есть
            if (data.model == null || !TryGetComponent(out visual) || visual.Animator == null || !visual.Animator.isHuman)
            {
                return;
            }
            chest = visual.Animator.GetBoneTransform(HumanBodyBones.Chest) ?? visual.Animator.GetBoneTransform(HumanBodyBones.Spine);
            hips = visual.Animator.GetBoneTransform(HumanBodyBones.Hips);
            bat = Instantiate(data.model).transform;
            bat.name = "Bat";
            bat.SetParent(transform, true);
            pose = new BatPose(visual.Animator, bat);
        }

        // ---------- Удар ----------

        /// <summary>Замахнуться. <paramref name="aim"/> — куда целится игрок; ноль — в ближайшего рядом или вперёд.</summary>
        public bool Swing(Vector3 aim)
        {
            if (!enabled || !Ready)
            {
                return false;
            }
            if (aim.sqrMagnitude < 0.001f)
            {
                Collect(transform.forward, 360f, data.reach + 0.8f);
                aim = targets.Count > 0 ? targets[0].health.transform.position - transform.position : transform.forward;
            }
            aim.y = 0f;
            Direction = aim.sqrMagnitude > 0.001f ? aim.normalized : transform.forward;
            startTime = Time.time;
            landed = false;
            SoundPlayer.Play("throw", 0.9f, 0.8f, data.hitTime * 0.4f);
            return true;
        }

        private void Update()
        {
            if (!landed && Time.time >= startTime + data.hitTime)
            {
                landed = true;
                Hit();
            }
        }

        private void Hit()
        {
            Collect(Direction, data.arc, data.reach);
            int count = Mathf.Min(targets.Count, data.maxTargets);
            int killsBefore = RaidStats.KillCount;
            for (int i = 0; i < count; i++)
            {
                Health enemy = targets[i].health;
                bool critical = skills != null && Random.value < skills.CritChance;
                Vector3 away = enemy.transform.position - transform.position;
                away.y = 0f;
                DamageCalc.Apply(enemy, data.damage * (critical ? 2f : 1f), DamageType.Physical,
                    critical ? HitKind.Critical : HitKind.Normal);
                if (enemy != null && enemy.IsAlive && enemy.TryGetComponent(out IShovable shovable))
                {
                    // Больше вбок по взмаху не кидаем: от героя, чтобы разорвать дистанцию
                    shovable.Shove(away.sqrMagnitude > 0.001f ? away.normalized : Direction, data.push);
                }
            }
            RaidStats.RecordHow(RaidStats.BatKills, killsBefore);
            if (count > 0)
            {
                SoundPlayer.PlayAt("punch", transform.position + Direction, 1f, 0.85f);
                IsometricCameraFollow.ShakeMain(0.07f, 0.09f);
            }
            NoiseEvents.Emit(transform.position, data.noiseRadius);
            Landed?.Invoke(count);
        }

        /// <summary>Живые враги, до которых достанет бита, — ближние первыми.</summary>
        private void Collect(Vector3 direction, float arc, float reach)
        {
            targets.Clear();
            Vector3 origin = transform.position;
            foreach (Health candidate in Health.All)
            {
                if (candidate == null || !candidate.IsAlive || candidate.Team != Team.Enemy)
                {
                    continue;
                }
                Vector3 offset = candidate.transform.position - origin;
                if (Mathf.Abs(offset.y) > MaxHeightDifference || offset.sqrMagnitude > 64f)
                {
                    continue;
                }
                // До края тела: у толстяков и боссов центр далеко
                var body = candidate.GetComponentInChildren<Collider>();
                Vector3 edge = (body != null ? body.bounds.ClosestPoint(origin) : candidate.transform.position) - origin;
                offset.y = 0f;
                edge.y = 0f;
                if (edge.magnitude > reach || edge.magnitude > 0.3f && Vector3.Angle(direction, offset) > arc * 0.5f ||
                    BehindWall(candidate, offset))
                {
                    continue;
                }
                targets.Add((candidate, edge.magnitude));
            }
            targets.Sort((a, b) => a.distance.CompareTo(b.distance));
        }

        /// <summary>Между героем и врагом стена, ящик или машина. Другие враги биту не останавливают.</summary>
        private bool BehindWall(Health candidate, Vector3 offset)
        {
            float distance = offset.magnitude;
            if (distance < 0.01f)
            {
                return false;
            }
            Vector3 origin = transform.position;
            int count = Physics.RaycastNonAlloc(origin, offset / distance, wallHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (wallHits[i].collider.GetComponentInParent<Health>() == null)
                {
                    return true;
                }
            }
            return QuarantineCurtain.Blocks(origin, candidate.transform.position);
        }

        // ---------- Вид ----------

        private void LateUpdate()
        {
            if (bat == null || visual.IsDead)
            {
                return;
            }
            float time = Time.time - startTime;
            bool swinging = time < data.swingTime;
            float weight = swinging ? pose.Apply(Direction, time, data.hitTime, data.swingTime) : 0f;
            bool inHands = weight > 0.5f;
            visual.SetHeldVisible(!inHands);
            if (!inHands && chest != null)
            {
                // Наклоняется вместе со спиной: на бегу корпус подан вперёд
                Vector3 up = (chest.position - hips.position).normalized;
                Quaternion back = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, up), up);
                bat.SetPositionAndRotation(chest.position + back * data.backPosition, back * Quaternion.Euler(data.backRotation));
            }
        }
    }
}
