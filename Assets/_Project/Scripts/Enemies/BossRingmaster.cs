using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Raid;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Конферансье — финальный босс Луна-парка. Обратился, но сохранил частичку разума и обожает шоу.
    /// Сам не бегает — выступает со сцен в шапито:
    /// - Двойники-манекены (3, в ярости 4): копии без тени, лопаются от любого попадания. Настоящего выдаёт тень.
    /// - Прыжки между сценами в облаке конфетти (по таймеру и когда герой подошёл); двойники при этом переставляются.
    /// - «Сюрпризы»: коробки по дуге (красный круг) — взрыв, огонь или кислота.
    /// - Марш: громкоговорители зовут «зрителей» (зомби). Прострелить громкоговоритель — волн оттуда больше нет.
    /// - Ярость: американские горки — вагонетки по рельсам через арену (путь подсвечивается).
    /// Брони нет, взрывы ×1.5 (ZombieData).
    /// </summary>
    public class BossRingmaster : BossBase
    {
        [Serializable]
        public class CoasterTrack
        {
            public Vector3[] points = new Vector3[0];
        }

        [Header("Сцены и прыжки")]
        [SerializeField] private Vector3[] stagePoints = new Vector3[0];
        [SerializeField] private float jumpInterval = 9f;
        [SerializeField] private float enragedJumpInterval = 6f;
        [Tooltip("Герой подошёл ближе — сразу прыгает на другую сцену")]
        [SerializeField] private float escapeDistance = 5f;
        [SerializeField] private Material confettiMaterial;

        [Header("Двойники")]
        [SerializeField] private MannequinDecoy[] decoys = new MannequinDecoy[0];
        [SerializeField] private int decoyCount = 3;
        [SerializeField] private int enragedDecoyCount = 4;

        [Header("Сюрпризы")]
        [SerializeField] private float surpriseCooldown = 3.5f;
        [SerializeField] private float surpriseFlightTime = 1.1f;
        [SerializeField] private float surpriseRadius = 3f;
        [SerializeField] private float surpriseExplosionDamage = 30f;
        [SerializeField] private float surpriseZoneDuration = 7f;
        [SerializeField] private float surpriseZoneDps = 9f;
        [SerializeField] private Material giftMaterial;
        [SerializeField] private Material explosionMaterial;
        [SerializeField] private Material hazardMaterial;

        [Header("Марш (громкоговорители)")]
        [SerializeField] private Loudspeaker[] speakers = new Loudspeaker[0];
        [SerializeField] private float marchInterval = 22f;
        [SerializeField] private float enragedMarchInterval = 15f;

        [Header("Ярость: американские горки")]
        [SerializeField] private List<CoasterTrack> coasterTracks = new List<CoasterTrack>();
        [SerializeField] private float coasterInterval = 6f;
        [SerializeField] private float coasterWarning = 1.1f;
        [SerializeField] private float coasterSpeed = 26f;
        [SerializeField] private float coasterDamage = 35f;
        [SerializeField] private Material cartMaterial;

        [Header("Трость вблизи")]
        [SerializeField] private float caneRange = 2.6f;

        private int currentStage = -1;
        private float nextJump;
        private float nextSurprise;
        private float nextMarch;
        private float nextCoaster;
        private float nextCane;

        protected override void OnEnable()
        {
            base.OnEnable();
            Awakened += OnAwakened;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Awakened -= OnAwakened;
        }

        protected override void Start()
        {
            base.Start();
            foreach (MannequinDecoy d in decoys)
            {
                if (d != null)
                {
                    d.Hide();
                }
            }
        }

        private void OnAwakened()
        {
            Jump();
            nextSurprise = Time.time + 2f;
            nextMarch = Time.time + 6f;
        }

        protected override void OnEnraged()
        {
            base.OnEnraged();
            nextCoaster = Time.time + 1f;
            Jump();
        }

        protected override void OnBossDied()
        {
            foreach (MannequinDecoy d in decoys)
            {
                if (d != null && d.gameObject.activeSelf)
                {
                    d.Hide();
                    ConfettiBurst.Spawn(d.transform.position + Vector3.up, 20, confettiMaterial);
                }
            }
            ConfettiBurst.Spawn(transform.position + Vector3.up * 2f, 80, confettiMaterial, 10f);
        }

        protected override void TickAwake()
        {
            StopMoving();
            if (target == null)
            {
                return;
            }

            Vector3 targetPos = target.transform.position;
            float distance = FlatDistance(targetPos);
            FaceTowards(targetPos, 300f);

            if (Time.time >= nextJump || distance < escapeDistance)
            {
                // Вплотную — сначала тростью, потом прыжок
                if (distance <= caneRange * BodyScale && Time.time >= nextCane)
                {
                    target.TakeDamage(data != null ? data.attackDamage : 18f);
                    nextCane = Time.time + 1.5f;
                }
                Jump();
                return;
            }

            if (Time.time >= nextSurprise)
            {
                ThrowSurprises(targetPos);
                nextSurprise = Time.time + surpriseCooldown * CooldownMultiplier;
            }

            if (Time.time >= nextMarch)
            {
                PlayMarch();
                nextMarch = Time.time + (IsEnraged ? enragedMarchInterval : marchInterval);
            }

            if (IsEnraged && coasterTracks.Count > 0 && Time.time >= nextCoaster)
            {
                CoasterTrack track = coasterTracks[Random.Range(0, coasterTracks.Count)];
                RollerCoasterRun.Launch(track.points, coasterWarning, coasterSpeed, coasterDamage, cartMaterial,
                    telegraphMaterial);
                nextCoaster = Time.time + coasterInterval;
            }
        }

        // ---------- Прыжки и двойники ----------

        private void Jump()
        {
            nextJump = Time.time + (IsEnraged ? enragedJumpInterval : jumpInterval);
            if (stagePoints.Length == 0)
            {
                return;
            }

            ConfettiBurst.Spawn(transform.position + Vector3.up, 40, confettiMaterial, 8f);

            // Новая сцена — не та же и не рядом с героем
            int stage = PickStage(currentStage, -1);
            currentStage = stage;
            Vector3 position = stagePoints[stage];
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.Warp(position);
            }
            else
            {
                transform.position = new Vector3(position.x, transform.position.y, position.z);
            }
            ConfettiBurst.Spawn(transform.position + Vector3.up, 40, confettiMaterial, 8f);
            NoiseEvents.Emit(transform.position, 15f);

            // Двойники — на другие сцены
            int count = Mathf.Min(IsEnraged ? enragedDecoyCount : decoyCount, decoys.Length, stagePoints.Length - 1);
            var used = new HashSet<int> { stage };
            for (int i = 0; i < decoys.Length; i++)
            {
                MannequinDecoy decoy = decoys[i];
                if (decoy == null)
                {
                    continue;
                }
                if (i >= count)
                {
                    decoy.Hide();
                    continue;
                }
                int s = PickFreeStage(used);
                if (s < 0)
                {
                    decoy.Hide();
                    continue;
                }
                used.Add(s);
                Vector3 p = stagePoints[s];
                decoy.Show(new Vector3(p.x, transform.position.y, p.z), target != null ? target.transform : null);
                ConfettiBurst.Spawn(decoy.transform.position + Vector3.up, 25, confettiMaterial, 6f);
            }
        }

        private int PickStage(int exclude, int fallback)
        {
            Vector3 heroPos = target != null ? target.transform.position : transform.position;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                int s = Random.Range(0, stagePoints.Length);
                if (s == exclude)
                {
                    continue;
                }
                Vector3 d = stagePoints[s] - heroPos;
                d.y = 0f;
                if (d.magnitude > escapeDistance + 4f)
                {
                    return s;
                }
            }
            int any = (exclude + 1 + Random.Range(0, Mathf.Max(1, stagePoints.Length - 1))) % stagePoints.Length;
            return fallback >= 0 ? fallback : any;
        }

        private int PickFreeStage(HashSet<int> used)
        {
            int start = Random.Range(0, stagePoints.Length);
            for (int i = 0; i < stagePoints.Length; i++)
            {
                int s = (start + i) % stagePoints.Length;
                if (!used.Contains(s))
                {
                    return s;
                }
            }
            return -1;
        }

        // ---------- Сюрпризы ----------

        private void ThrowSurprises(Vector3 targetPos)
        {
            int count = IsEnraged ? 2 : 1;
            Vector3 origin = transform.position + Vector3.up * 1.8f * BodyScale;
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle * 4f;
                Vector3 point = targetPos + new Vector3(offset.x, 0f, offset.y);
                int kind = Random.Range(0, 3); // 0 взрыв, 1 огонь, 2 кислота
                TelegraphMarker.Spawn(point, surpriseRadius, surpriseFlightTime, telegraphMaterial);
                BossDebris.Launch(origin, point, surpriseFlightTime, surpriseRadius * 0.5f, 5f, giftMaterial, 0.7f,
                    landed => OpenSurprise(landed, kind));
            }
        }

        private void OpenSurprise(Vector3 point, int kind)
        {
            ConfettiBurst.Spawn(point + Vector3.up * 0.5f, 20, confettiMaterial, 5f);
            switch (kind)
            {
                case 0:
                    Explode(point);
                    break;
                case 1:
                    SpawnZone(point, DamageType.Fire, new Color(1f, 0.4f, 0.08f), new Color(1f, 0.75f, 0.2f), 1f);
                    break;
                default:
                    SpawnZone(point, DamageType.Acid, new Color(0.45f, 0.95f, 0.15f), new Color(0.75f, 1f, 0.35f), 0.6f);
                    break;
            }
        }

        private void Explode(Vector3 point)
        {
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h == health || h.Team == Team.Enemy)
                {
                    continue;
                }
                Vector3 d = h.transform.position - point;
                d.y = 0f;
                if (d.magnitude <= surpriseRadius)
                {
                    DamageCalc.Apply(h, surpriseExplosionDamage, DamageType.Explosive);
                }
            }
            if (EffectPool.Explosion(point, surpriseRadius))
            {
                IsometricCameraFollow.ShakeMain(0.3f, 0.3f);
                return;
            }
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "SurpriseExplosion";
            Destroy(flash.GetComponent<Collider>());
            flash.transform.position = point;
            var rend = flash.GetComponent<Renderer>();
            if (explosionMaterial != null)
            {
                rend.sharedMaterial = explosionMaterial;
            }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flash.AddComponent<ExplosionFlash>().Play(surpriseRadius * 2f);
            IsometricCameraFollow.ShakeMain(0.3f, 0.3f);
        }

        private void SpawnZone(Vector3 point, DamageType type, Color outer, Color inner, float slow)
        {
            var zone = new GameObject("Surprise_" + type);
            zone.transform.position = new Vector3(point.x, 0f, point.z);
            zone.AddComponent<HazardZone>().Setup(surpriseRadius, surpriseZoneDuration, surpriseZoneDps, slow,
                hazardMaterial, outer, inner, type, type == DamageType.Fire ? 3f : 0f, type == DamageType.Fire ? 2f : 0f);
        }

        // ---------- Марш ----------

        private void PlayMarch()
        {
            int extra = IsEnraged ? 1 : 0;
            foreach (Loudspeaker speaker in speakers)
            {
                if (speaker != null && !speaker.IsBroken)
                {
                    speaker.PlayMarch(extra);
                }
            }
        }
    }
}
