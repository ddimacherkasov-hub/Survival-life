using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Спящая охрана тупика с наградой: зомби стоят, опустив голову, и не видят героя. Просыпаются все разом:
    /// от шума в радиусе слышимости, от раны или когда герой подошёл ближе <see cref="wakeDistance"/>
    /// (через стену машин не чуют). Живут отдельно от зон <see cref="ZombieZoneSpawner"/> и не возрождаются.
    /// </summary>
    public class SleepingPack : MonoBehaviour
    {
        [Serializable]
        public class Sleeper
        {
            public ZombieAI prefab;
            public Vector3 position;
            public float yaw;
        }

        private class Actor
        {
            public ZombieAI Zombie;
            public CharacterVisual Visual;
            public Transform Spine, Head;
            public Quaternion LastSpine, LastHead;
        }

        [SerializeField] private Sleeper[] sleepers = new Sleeper[0];
        [SerializeField] private float wakeDistance = 4f;
        [Tooltip("На сколько градусов опущены спина и голова во сне")]
        [SerializeField] private float slump = 26f;
        [SerializeField] private float standUpTime = 0.45f;

        private readonly List<Actor> actors = new List<Actor>();
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private Transform player;
        private bool awake;
        private float asleep = 1f; // 1 — голова опущена, 0 — поза обычная

        public bool Awakened => awake;

        /// <summary>Зомби этой охраны (для проверок).</summary>
        public IEnumerable<ZombieAI> Zombies
        {
            get
            {
                foreach (Actor actor in actors)
                {
                    yield return actor.Zombie;
                }
            }
        }

        private void OnEnable()
        {
            NoiseEvents.NoiseMade += OnNoise;
            NoiseEvents.AlarmRaised += OnAlarm;
        }

        private void OnDisable()
        {
            NoiseEvents.NoiseMade -= OnNoise;
            NoiseEvents.AlarmRaised -= OnAlarm;
        }

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
            foreach (Sleeper s in sleepers)
            {
                if (s == null || s.prefab == null)
                {
                    continue;
                }
                ZombieAI zombie = Instantiate(s.prefab, transform.TransformPoint(s.position), Quaternion.Euler(0f, s.yaw, 0f));
                zombie.name = s.prefab.name + "_" + name + "_" + actors.Count;
                zombie.SetDormant(true); // рождается спящим
                actors.Add(new Actor { Zombie = zombie });
            }
        }

        private void Update()
        {
            if (awake)
            {
                asleep = Mathf.MoveTowards(asleep, 0f, Time.deltaTime / Mathf.Max(0.05f, standUpTime));
                if (asleep <= 0f)
                {
                    enabled = false; // дальше обычные зомби
                }
                return;
            }

            foreach (Actor actor in actors)
            {
                ZombieAI zombie = actor.Zombie;
                bool disturbed = zombie == null || zombie.IsDead || !zombie.IsDormant; // ранили или убили одного
                if (disturbed || PlayerNear(zombie.transform.position))
                {
                    WakeAll(player != null ? player.position : transform.position);
                    return;
                }
            }
        }

        private void OnNoise(Vector3 position, float radius)
        {
            if (!awake && Hears(position, radius * RaidConditions.EnemyHearing))
            {
                WakeAll(position);
            }
        }

        /// <summary>Сигнализация: охрана просыпается и бежит к герою.</summary>
        private void OnAlarm(Vector3 position, float radius, float seconds)
        {
            if (awake || !Hears(position, radius))
            {
                return;
            }
            WakeAll(position);
            foreach (Actor actor in actors)
            {
                if (actor.Zombie != null)
                {
                    actor.Zombie.HuntPlayer(seconds);
                }
            }
        }

        private bool Hears(Vector3 position, float radius)
        {
            foreach (Actor actor in actors)
            {
                if (actor.Zombie == null)
                {
                    continue;
                }
                Vector3 d = actor.Zombie.transform.position - position;
                d.y = 0f;
                if (d.sqrMagnitude <= radius * radius)
                {
                    return true;
                }
            }
            return false;
        }

        private void WakeAll(Vector3 where)
        {
            awake = true;
            foreach (Actor actor in actors)
            {
                if (actor.Zombie != null && !actor.Zombie.IsDead)
                {
                    actor.Zombie.WakeAndInvestigate(where);
                }
            }
        }

        private bool PlayerNear(Vector3 from)
        {
            if (player == null)
            {
                return false;
            }
            Vector3 d = player.position - from;
            d.y = 0f;
            float distance = d.magnitude;
            if (distance > wakeDistance)
            {
                return false;
            }
            // Машины между ними? Зомби и герой не в счёт
            int count = Physics.RaycastNonAlloc(new Vector3(from.x, 1f, from.z), d / Mathf.Max(0.01f, distance), hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.GetComponentInParent<Health>() == null)
                {
                    return false;
                }
            }
            return true;
        }

        private void LateUpdate()
        {
            foreach (Actor actor in actors)
            {
                if (actor.Zombie == null || actor.Zombie.IsDead || !FindBones(actor))
                {
                    continue;
                }
                Vector3 axis = actor.Zombie.transform.right;
                Bend(actor.Spine, axis, slump * asleep, ref actor.LastSpine);
                Bend(actor.Head, axis, slump * asleep, ref actor.LastHead);
            }
        }

        private static bool FindBones(Actor actor)
        {
            if (actor.Spine != null)
            {
                return true;
            }
            if (actor.Visual == null && !actor.Zombie.TryGetComponent(out actor.Visual))
            {
                return false;
            }
            Animator animator = actor.Visual.Animator;
            if (animator == null || !animator.isHuman)
            {
                return false;
            }
            actor.Spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            actor.Head = animator.GetBoneTransform(HumanBodyBones.Head);
            return actor.Spine != null;
        }

        private static void Bend(Transform bone, Vector3 axis, float angle, ref Quaternion last)
        {
            // За кадром аниматор кости не двигает: второй раз не гнём, иначе согнётся в кольцо
            if (bone == null || bone.localRotation == last)
            {
                return;
            }
            bone.Rotate(axis, angle, Space.World);
            last = bone.localRotation;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Sleeper[] list) => sleepers = list;

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.7f);
            foreach (Sleeper s in sleepers)
            {
                Gizmos.DrawWireSphere(transform.TransformPoint(s.position), wakeDistance);
            }
        }
#endif
    }
}
