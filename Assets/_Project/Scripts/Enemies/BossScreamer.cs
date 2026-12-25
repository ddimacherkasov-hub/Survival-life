using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Крикун — босс Больницы. Хилый и быстрый, сам почти не дерётся:
    /// - держит дистанцию: подошёл ближе <see cref="fleeDistance"/> — убегает в палату подальше от героя;
    /// - орёт (красный круг вокруг — вблизи крик бьёт и отталкивает): на крик сбегаются все зомби
    ///   больницы (шум), ближние на время ускоряются, из палат выбегают новые — прячется за толпой;
    /// - жёстче (<see cref="BossDifficulty"/>): визжит в героя — красная полоса, потом урон и отбрасывание. Стоит, пока визжит.
    ///   Ещё жёстче: сразу три полосы веером и повтор — уходить надо в промежуток;
    /// - слабость: хедшоты (ZombieData.headshotBonus 1.5 → у винтовки ×3).
    /// Ярость (50% HP): орёт чаще и зовёт больше.
    /// </summary>
    public class BossScreamer : BossBase
    {
        [Header("Бегство")]
        [Tooltip("Точки, куда убегает (центры палат) — задаёт генератор")]
        [SerializeField] private Vector3[] fleePoints = new Vector3[0];
        [SerializeField] private float fleeDistance = 9f;
        [SerializeField] private float preferredDistance = 16f;
        [SerializeField] private float repathInterval = 1.5f;

        [Header("Крик")]
        [SerializeField] private float screamCooldown = 9f;
        [SerializeField] private float screamWindup = 1f;
        [SerializeField] private float screamMaxRange = 28f;
        [SerializeField] private float screamNoiseRadius = 60f;
        [SerializeField] private float hasteRadius = 18f;
        [SerializeField] private float hasteMultiplier = 1.5f;
        [SerializeField] private float hasteDuration = 6f;
        [SerializeField] private float blastRadius = 4f;
        [SerializeField] private float blastDamage = 10f;
        [SerializeField] private float blastKnockback = 12f;

        [Header("Подмога из палат")]
        [SerializeField] private ZombieAI[] minionPrefabs = new ZombieAI[0];
        [SerializeField] private int minionsPerScream = 2;
        [SerializeField] private int enragedMinionsPerScream = 3;
        [SerializeField] private int maxMinionsAlive = 8;

        [Header("Царапина вплотную")]
        [SerializeField] private float scratchRange = 1.8f;

        private readonly List<ZombieAI> minions = new List<ZombieAI>();
        private bool screaming;
        private bool shrieking;       // визг по линии, а не крик вокруг
        private Vector3 shriekDirection;
        private float shriekLength;
        private int shriekRepeats;    // сколько раз ещё взвизгнет подряд
        private readonly List<Vector3> shriekSides = new List<Vector3>(); // боковые полосы: направление, длина — в y
        private float nextShriek;
        private float screamEndTime;
        private float nextScream;
        private float nextRepath;
        private float nextScratch;
        private float faceScratchUntil;
        private Vector3 currentFleePoint;
        private bool hasFleePoint;

        protected override void Start()
        {
            base.Start();
            nextScream = Time.time + 1.5f;
            nextShriek = Time.time + 5f;
        }

        protected override void OnEnraged()
        {
            base.OnEnraged();
            nextScream = Time.time + 0.5f; // сразу заорёт
        }

        protected override void TickAwake()
        {
            if (screaming)
            {
                StopMoving();
                if (shrieking)
                {
                    FaceTowards(transform.position + shriekDirection, 500f);
                }
                else if (target != null)
                {
                    FaceTowards(target.transform.position, 500f);
                }
                if (Time.time >= screamEndTime)
                {
                    screaming = false;
                    if (shrieking)
                    {
                        shrieking = false;
                        DoShriek();
                    }
                    else
                    {
                        DoScream();
                    }
                }
                return;
            }

            if (target == null)
            {
                StopMoving();
                return;
            }

            Vector3 targetPos = target.transform.position;
            float distance = FlatDistance(targetPos);

            // Вплотную — царапает (и всё равно пытается сбежать)
            if (distance <= scratchRange * BodyScale && Time.time >= nextScratch)
            {
                if (Visual != null)
                {
                    Visual.Attack();
                    faceScratchUntil = Time.time + 0.32f;
                }
                target.TakeDamage(Damage(data != null ? data.attackDamage : 8f));
                nextScratch = Time.time + (data != null ? data.attackCooldown : 1.2f);
            }

            if (distance <= screamMaxRange && Time.time >= nextScream && distance > fleeDistance * 0.5f)
            {
                StartScream();
                return;
            }

            if (Hard != null && Time.time >= nextShriek)
            {
                if (StartShriek(Hard.lineWindup * (IsEnraged ? 0.85f : 1f)))
                {
                    shriekRepeats = Hard.comboRepeats + (IsFrenzied ? 1 : 0);
                    return;
                }
                nextShriek = Time.time + 0.3f; // не видит героя — попробует чуть позже
            }

            if (distance < fleeDistance)
            {
                Flee(targetPos);
                // Доворачиваемся к герою на время взмаха, не прерывая бегство.
                if (Time.time < faceScratchUntil) FaceTowards(targetPos, 1080f);
                return;
            }

            hasFleePoint = false;
            if (distance > preferredDistance + 6f)
            {
                MoveTo(targetPos); // не отпускает героя далеко — чтобы было на кого орать
            }
            else
            {
                StopMoving();
                FaceTowards(targetPos);
            }
        }

        // ---------- Бегство ----------

        private void Flee(Vector3 targetPos)
        {
            bool reached = hasFleePoint && FlatDistance(currentFleePoint) < 1.5f;
            if (!hasFleePoint || reached || Time.time >= nextRepath)
            {
                nextRepath = Time.time + repathInterval;
                if (TryPickFleePoint(targetPos, out Vector3 point))
                {
                    currentFleePoint = point;
                    hasFleePoint = true;
                }
                else
                {
                    // Точек нет — просто от героя
                    Vector3 away = transform.position - targetPos;
                    away.y = 0f;
                    currentFleePoint = transform.position + away.normalized * 10f;
                    hasFleePoint = true;
                }
            }
            MoveTo(currentFleePoint);
        }

        /// <summary>Точка подальше от героя и не за его спиной (не бежать сквозь героя).</summary>
        private bool TryPickFleePoint(Vector3 threat, out Vector3 best)
        {
            best = Vector3.zero;
            float bestScore = float.MinValue;
            Vector3 me = transform.position;
            Vector3 away = me - threat;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;

            foreach (Vector3 p in fleePoints)
            {
                Vector3 toPoint = p - me;
                toPoint.y = 0f;
                float travel = toPoint.magnitude;
                if (travel < 3f || travel > 35f)
                {
                    continue;
                }
                float direction = Vector3.Dot(toPoint / travel, away); // 1 — прямо от героя
                if (direction < -0.2f)
                {
                    continue;
                }
                Vector3 fromThreat = p - threat;
                fromThreat.y = 0f;
                float score = fromThreat.magnitude + direction * 6f - travel * 0.2f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return bestScore > float.MinValue;
        }

        // ---------- Визг по линии ----------

        private const float ShriekMinRange = 3f;
        private const float ShriekKnockback = 11f;

        private const float ShriekFan = 38f; // градусов между полосами: в промежуток можно встать, а вблизи — успеть выбежать из всего веера

        private bool StartShriek(float windup)
        {
            if (!TryAimLine(ShriekMinRange, windup, out shriekDirection, out shriekLength))
            {
                return false;
            }
            shriekSides.Clear();
            for (int i = 0; i < ExtraShots; i++)
            {
                float angle = ShriekFan * (i / 2 + 1) * (i % 2 == 0 ? 1f : -1f);
                Vector3 side = Quaternion.Euler(0f, angle, 0f) * shriekDirection;
                float length = ClearWay(side, Hard.lineLength);
                TelegraphMarker.SpawnLine(transform.position, side, length, Hard.lineWidth, windup, telegraphMaterial);
                shriekSides.Add(new Vector3(side.x, length, side.z));
            }
            screaming = true;
            shrieking = true;
            screamEndTime = Time.time + windup;
            if (Visual != null) Visual.Scream(windup);
            return true;
        }

        private bool ShriekHits(Vector3 point)
        {
            if (InLine(point, transform.position, shriekDirection, shriekLength, Hard.lineWidth))
            {
                return true;
            }
            foreach (Vector3 side in shriekSides)
            {
                if (InLine(point, transform.position, new Vector3(side.x, 0f, side.z), side.y, Hard.lineWidth))
                {
                    return true;
                }
            }
            return false;
        }

        private void DoShriek()
        {
            nextShriek = Time.time + Hard.lineCooldown * (IsEnraged ? 0.75f : 1f);
            if (target != null && target.IsAlive && ShriekHits(target.transform.position))
            {
                target.TakeDamage(Hard.lineDamage);
                if (target.TryGetComponent(out PlayerMovement movement))
                {
                    movement.AddImpulse(shriekDirection * ShriekKnockback);
                }
            }
            NoiseEvents.Emit(transform.position, 25f);
            IsometricCameraFollow.ShakeMain(0.25f, 0.35f);
            if (shriekRepeats > 0 && target != null && target.IsAlive)
            {
                shriekRepeats--;
                StartShriek(Hard.comboWindup); // тут же в новую сторону
            }
        }

        // ---------- Крик ----------

        private void StartScream()
        {
            screaming = true;
            float windup = screamWindup * (IsEnraged ? 0.8f : 1f);
            screamEndTime = Time.time + windup;
            if (Visual != null) Visual.Scream(windup);
            TelegraphMarker.Spawn(transform.position, blastRadius, windup, telegraphMaterial, transform);
        }

        private void DoScream()
        {
            nextScream = Time.time + screamCooldown * CooldownMultiplier;

            // Все зомби больницы бегут сюда — Крикун оказывается за толпой
            NoiseEvents.Emit(transform.position, screamNoiseRadius);

            // Ближние ускоряются
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team != Team.Enemy || h == health)
                {
                    continue;
                }
                if (FlatDistance(h.transform.position) <= hasteRadius && h.TryGetComponent(out ZombieAI zombie))
                {
                    zombie.ApplyHaste(hasteMultiplier, hasteDuration);
                }
            }

            // Вблизи крик бьёт по ушам и отталкивает
            if (target != null && target.IsAlive && FlatDistance(target.transform.position) <= blastRadius)
            {
                target.TakeDamage(Damage(blastDamage));
                if (target.TryGetComponent(out PlayerMovement movement))
                {
                    Vector3 away = target.transform.position - transform.position;
                    away.y = 0f;
                    movement.AddImpulse((away.sqrMagnitude > 0.01f ? away.normalized : transform.forward) * blastKnockback);
                }
            }

            CallMinions((IsEnraged ? enragedMinionsPerScream : minionsPerScream) + ExtraMinions);
            IsometricCameraFollow.ShakeMain(0.2f, 0.5f);
        }

        /// <summary>Из палат (точек бегства), подальше от героя, выбегают зомби.</summary>
        private void CallMinions(int count)
        {
            if (minionPrefabs == null || minionPrefabs.Length == 0)
            {
                return;
            }
            minions.RemoveAll(m => m == null || m.IsDead);
            int toSpawn = Mathf.Min(count, maxMinionsAlive + ExtraMinions - minions.Count);
            for (int i = 0; i < toSpawn; i++)
            {
                Vector3 position = PickMinionSpawn();
                ZombieAI prefab = minionPrefabs[Random.Range(0, minionPrefabs.Length)];
                if (prefab == null)
                {
                    continue;
                }
                ZombieAI minion = Instantiate(prefab, position, Quaternion.identity);
                minion.ApplyHaste(hasteMultiplier, hasteDuration);
                minions.Add(minion);
            }
            if (toSpawn > 0)
            {
                NoiseEvents.Emit(transform.position, screamNoiseRadius); // новые тоже бегут к нему
            }
        }

        private Vector3 PickMinionSpawn()
        {
            Vector3 heroPos = target != null ? target.transform.position : transform.position;
            for (int attempt = 0; attempt < 8 && fleePoints.Length > 0; attempt++)
            {
                Vector3 p = fleePoints[Random.Range(0, fleePoints.Length)];
                float fromBoss = FlatDistance(p);
                Vector3 d = p - heroPos;
                d.y = 0f;
                if (d.magnitude > 10f && fromBoss < 30f)
                {
                    return new Vector3(p.x, 0f, p.z);
                }
            }
            Vector3 offset = Random.insideUnitSphere * 4f;
            return new Vector3(transform.position.x + offset.x, 0f, transform.position.z + offset.z);
        }
    }
}
