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
    /// - Подошёл вплотную: иногда сначала бьёт палочкой (красный круг вокруг него), потом исчезает.
    /// - «Сюрпризы»: коробки по дуге (красный круг) — взрыв, огонь или кислота.
    ///   Жёстче (<see cref="BossDifficulty"/>): коробок больше, одна — на опережение; лопнул двойника — из него вылетает коробка.
    ///   Ещё жёстче: град подарков — коробки сыплются одна за другой и взрываются.
    /// - Марш: громкоговорители зовут «зрителей» (зомби). Прострелить громкоговоритель — волн оттуда больше нет.
    /// - Ярость: американские горки — вагонетки по рельсам через арену (путь подсвечивается).
    /// Брони нет, взрывы ×1.5 (ZombieData).
    /// Модель и <see cref="RingmasterBody"/> только показывают: жесты палочкой начинаются заранее (<see cref="CueGestures"/>),
    /// а время атак и урон — отсюда. Двойники повторяют жесты, чтобы настоящего выдавала только тень.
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
        [Tooltip("Во сколько раз настоящий выше двойников (только вид, попадания не меняются)")]
        [SerializeField, Range(1f, 1.4f)] private float realHeight = 1.15f;

        [Header("Двойники")]
        [SerializeField] private MannequinDecoy[] decoys = new MannequinDecoy[0];
        [SerializeField] private int decoyCount = 3;
        [SerializeField] private int enragedDecoyCount = 4;
        [Tooltip("Автоприцел (телефон) не берёт двойников, пока виден настоящий. Снять — двойники снова цели; чтобы стало совсем как раньше, верни aimPriority 1 в Z_BossRingmaster")]
        [SerializeField] private bool autoAimSkipsDecoys = true;

        [Header("Сюрпризы")]
        [SerializeField] private float surpriseCooldown = 3.5f;
        [SerializeField] private float surpriseFlightTime = 1.1f;
        [SerializeField] private float surpriseRadius = 3f;
        [SerializeField] private float surpriseExplosionDamage = 30f;
        [SerializeField] private float surpriseZoneDuration = 7f;
        [SerializeField] private float surpriseZoneDps = 9f;
        [SerializeField] private Material giftMaterial;
        [Tooltip("След кончика палочки (нет — без следа)")]
        [SerializeField] private Material wandTrailMaterial;
        [Tooltip("Модель коробки (нет — кубик giftMaterial)")]
        [SerializeField] private GameObject giftModel;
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
        [Tooltip("Модель вагонетки (нет — кубик cartMaterial)")]
        [SerializeField] private GameObject cartModel;

        [Header("Удар палочкой вблизи")]
        [Tooltip("Дальность удара (умножается на рост)")]
        [SerializeField] private float caneRange = 2.6f;
        [Tooltip("Как часто вместо побега подпускает героя, бьёт и только потом исчезает")]
        [SerializeField, Range(0f, 1f)] private float strikeChance = 0.5f;
        [Tooltip("Замах, с: красный круг, из него можно успеть выбежать")]
        [SerializeField] private float strikeWindup = 0.55f;
        [SerializeField] private float strikeCooldown = 4f;
        [Tooltip("Сколько ждёт, пока герой подойдёт на удар; не подошёл — исчезает")]
        [SerializeField] private float lureTime = 1.2f;

        // За сколько секунд до события начинается жест (только вид)
        private const float JumpCue = 0.5f;
        private const float ThrowCue = 0.45f;
        private const float MarchCue = 0.6f;
        private const float CoasterCue = 0.5f;
        private const float ThrowTail = 0.35f; // после броска рука ещё идёт вперёд — марш и горки подождут

        private int currentStage = -1;
        private float nextJump;
        private float nextSurprise;
        private float nextMarch;
        private float nextCoaster;
        private float nextCane;
        private float lureUntil = -1f; // подпускает героя
        private float strikeAt = -1f;  // замахнулся, удар в это время
        private TelegraphMarker strikeMark;

        private RingmasterBody body;
        private float cuedJump = -1f; // для какого nextJump жест уже начат
        private float cuedThrow = -1f;
        private float cuedMarch = -1f;
        private float cuedCoaster = -1f;
        private bool wantsConduct;
        private bool wantsSweep;
        private float gestureBusyUntil;

        protected override void Awake()
        {
            base.Awake();
            body = RingmasterBody.Attach(Visual, wandTrailMaterial);
            if (body != null)
            {
                body.Grow(realHeight);
            }
        }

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
                    if (body != null)
                    {
                        d.Dress(data.skin, BodyScale, wandTrailMaterial); // та же модель, но без тени
                    }
                    d.Hide();
                    if (autoAimSkipsDecoys && d.TryGetComponent(out Health decoyHealth))
                    {
                        decoyHealth.DecoyOf = health;
                    }
                    if (Hard != null)
                    {
                        d.Popped += OnDecoyPopped;
                    }
                }
            }
        }

        /// <summary>Выстрелил в копию — получи сюрприз: коробка летит оттуда, где она стояла.</summary>
        private void OnDecoyPopped(Vector3 where)
        {
            if (!IsDead && IsAwake && target != null)
            {
                ThrowSurprise(where + Vector3.up * 1.2f, target.transform.position);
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
            if (body != null)
            {
                body.Die();
            }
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

            if (strikeAt >= 0f)
            {
                if (Time.time >= strikeAt)
                {
                    if (distance <= caneRange * BodyScale)
                    {
                        target.TakeDamage(Damage(data != null ? data.attackDamage : 18f));
                    }
                    Jump(true);
                }
                return;
            }
            if (Time.time >= nextJump || (distance < escapeDistance && !Lures(distance)))
            {
                Jump();
                return;
            }
            if (strikeAt >= 0f)
            {
                return;
            }

            CueGestures();

            if (Time.time >= nextSurprise)
            {
                if (BarrageDue(BarrageRange))
                {
                    StartBarrage(); // тем же взмахом палочки
                }
                else
                {
                    ThrowSurprises(targetPos);
                }
                nextSurprise = Time.time + surpriseCooldown * CooldownMultiplier;
            }

            if (Time.time >= nextMarch)
            {
                PlayMarch();
                nextMarch = Time.time + (IsEnraged ? enragedMarchInterval : marchInterval);
            }

            if (IsEnraged && coasterTracks.Count > 0 && Time.time >= nextCoaster)
            {
                int track = Random.Range(0, coasterTracks.Count);
                LaunchCoaster(track, coasterWarning);
                if (Hard != null && Hard.comboRepeats > 0 && coasterTracks.Count > 1)
                {
                    // Вторая вагонетка — по другим рельсам и чуть позже: оба пути видны заранее
                    LaunchCoaster((track + 1 + Random.Range(0, coasterTracks.Count - 1)) % coasterTracks.Count,
                        coasterWarning + Hard.comboWindup);
                }
                nextCoaster = Time.time + coasterInterval;
            }
        }

        private void LaunchCoaster(int track, float warning) =>
            RollerCoasterRun.Launch(coasterTracks[track].points, warning, coasterSpeed, Damage(coasterDamage), cartMaterial,
                telegraphMaterial, cartModel);

        // ---------- Удар палочкой ----------

        /// <summary>Герой подошёл: иногда босс не убегает сразу, а подпускает его и замахивается. false — пора прыгать.</summary>
        private bool Lures(float distance)
        {
            float now = Time.time;
            if (lureUntil < 0f)
            {
                if (now < nextCane || nextJump - now <= JumpCue || Random.value >= strikeChance)
                {
                    return false;
                }
                lureUntil = now + lureTime;
            }
            if (distance <= caneRange * BodyScale && nextJump - now > JumpCue)
            {
                BeginStrike();
                return true;
            }
            return now < lureUntil;
        }

        private void BeginStrike()
        {
            strikeAt = Time.time + strikeWindup;
            nextCane = strikeAt + strikeCooldown;
            // Остальное подождёт: сначала удар и прыжок, потом снова броски
            nextSurprise = Mathf.Max(nextSurprise, strikeAt + ThrowCue + ThrowTail);
            nextMarch = Mathf.Max(nextMarch, strikeAt + MarchCue + ThrowTail);
            nextCoaster = Mathf.Max(nextCoaster, strikeAt + CoasterCue + ThrowTail);
            strikeMark = TelegraphMarker.Spawn(Ground(transform.position), caneRange * BodyScale, strikeWindup, telegraphMaterial);
            if (body != null)
            {
                Perform("Strike", strikeWindup);
            }
        }

        // ---------- Жесты палочкой (только вид) ----------

        /// <summary>Начинает жест чуть раньше события, чтобы пик движения пришёлся на него. Сами события не сдвигаются.</summary>
        private void CueGestures()
        {
            if (body == null)
            {
                return;
            }
            float now = Time.time;
            if (nextJump - now <= JumpCue)
            {
                if (cuedJump != nextJump)
                {
                    cuedJump = nextJump;
                    Perform("Vanish", nextJump - now);
                }
                return; // уже уходит со сцены
            }

            float toThrow = nextSurprise - now;
            if (toThrow <= ThrowCue && cuedThrow != nextSurprise)
            {
                cuedThrow = nextSurprise;
                gestureBusyUntil = nextSurprise + ThrowTail;
                Perform("Throw", toThrow);
                return;
            }

            if (nextMarch - now <= MarchCue && cuedMarch != nextMarch)
            {
                cuedMarch = nextMarch;
                wantsConduct = true;
            }
            if (IsEnraged && coasterTracks.Count > 0 && nextCoaster - now <= CoasterCue && cuedCoaster != nextCoaster)
            {
                cuedCoaster = nextCoaster;
                wantsSweep = true;
            }
            if (now < gestureBusyUntil || toThrow < ThrowCue + CoasterCue)
            {
                return; // бросок важнее: марш и горки показывает сразу после него
            }
            if (wantsSweep)
            {
                wantsSweep = false;
                gestureBusyUntil = now + CoasterCue + ThrowTail;
                Perform("Sweep", CoasterCue);
            }
            else if (wantsConduct)
            {
                wantsConduct = false;
                gestureBusyUntil = now + MarchCue + ThrowTail;
                Perform("Conduct", MarchCue);
            }
        }

        private void Perform(string action, float windup)
        {
            body.Perform(action, windup);
            foreach (MannequinDecoy decoy in decoys)
            {
                if (decoy != null)
                {
                    decoy.Perform(action, windup);
                }
            }
        }

        // ---------- Прыжки и двойники ----------

        private void Jump(bool struck = false)
        {
            lureUntil = -1f;
            strikeAt = -1f;
            if (strikeMark != null)
            {
                Destroy(strikeMark.gameObject);
            }
            float ghostTime = 0f;
            Vector3 left = Ground(transform.position);
            if (body != null)
            {
                ghostTime = body.LeaveGhost(struck ? RingmasterBody.Exit.Strike
                    : cuedJump == nextJump ? RingmasterBody.Exit.Vanished : RingmasterBody.Exit.Hurry);
            }
            nextJump = Time.time + (IsEnraged ? enragedJumpInterval : jumpInterval);
            if (stagePoints.Length == 0)
            {
                return;
            }

            ConfettiBurst.Spawn(transform.position + Vector3.up, 40, confettiMaterial, 8f);

            // Новая сцена — не та же и не рядом с героем
            if (currentStage < 0)
            {
                currentStage = StageAt(left); // первый прыжок — тоже не на то же место
            }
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
            if (body != null)
            {
                if (target != null)
                {
                    body.LookAt(target.transform.position);
                }
                body.Appear();
            }
            ConfettiBurst.Spawn(Ground(position) + Vector3.up * 1.5f, 40, confettiMaterial, 8f);
            NoiseEvents.Emit(transform.position, 15f);

            // Двойники — на другие сцены
            int count = Mathf.Min((IsEnraged ? enragedDecoyCount : decoyCount) + ExtraMinions, decoys.Length, stagePoints.Length - 1);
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
                // Сразу после Warp высота босса ещё без baseOffset — по ней двойники уходили в землю по пояс
                decoy.Show(Ground(p) + Vector3.up * agent.baseOffset, target != null ? target.transform : null,
                    (Ground(p) - left).sqrMagnitude < 4f ? ghostTime : 0f);
                ConfettiBurst.Spawn(Ground(p) + Vector3.up * 1.5f, 25, confettiMaterial, 6f);
            }
        }

        private static Vector3 Ground(Vector3 point) => new Vector3(point.x, 0f, point.z);

        private int StageAt(Vector3 point)
        {
            for (int i = 0; i < stagePoints.Length; i++)
            {
                if ((Ground(stagePoints[i]) - point).sqrMagnitude < 4f)
                {
                    return i;
                }
            }
            return -1;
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
            int plain = IsEnraged ? 2 : 1;
            int count = plain + ExtraShots;
            // Из светящегося кончика палочки; нет модели — над головой, как раньше
            Vector3 origin = body != null ? body.WandTip : transform.position + Vector3.up * 1.8f * BodyScale;
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle * 4f;
                ThrowSurprise(origin, i == plain ? LeadPoint(surpriseFlightTime) : targetPos + new Vector3(offset.x, 0f, offset.y));
            }
        }

        private void ThrowSurprise(Vector3 origin, Vector3 point)
        {
            int kind = Random.Range(0, 3); // 0 взрыв, 1 огонь, 2 кислота
            TelegraphMarker.Spawn(point, surpriseRadius, surpriseFlightTime, telegraphMaterial);
            BossDebris.Launch(origin, point, surpriseFlightTime, surpriseRadius * 0.5f, Damage(5f), giftMaterial, 0.7f,
                landed => OpenSurprise(landed, kind), giftModel);
        }

        private const float BarrageRange = 40f;

        /// <summary>Подарок из града: взрывается сразу, луж не оставляет.</summary>
        protected override void BarrageShot(Vector3 point) =>
            BarrageDebris(body != null ? body.WandTip : transform.position + Vector3.up * 1.8f * BodyScale, point, giftMaterial, giftModel, 0.7f,
                landed =>
                {
                    ConfettiBurst.Spawn(landed + Vector3.up * 0.5f, 12, confettiMaterial, 5f);
                    EffectPool.Explosion(landed, Hard.barrageRadius);
                });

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
                    DamageCalc.Apply(h, Damage(surpriseExplosionDamage), DamageType.Explosive);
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
            zone.AddComponent<HazardZone>().Setup(surpriseRadius, surpriseZoneDuration, Damage(surpriseZoneDps), slow,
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
