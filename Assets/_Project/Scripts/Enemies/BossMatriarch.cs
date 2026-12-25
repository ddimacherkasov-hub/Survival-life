using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Матка — босс Очистных. Огромная, почти не ходит: сидит в центральном резервуаре.
    /// - Веер плевков: 3 (в ярости 5) кислотных плевка веером в сторону героя.
    ///   Жёстче (<see cref="BossDifficulty"/>): плевков больше, в ярости сразу второй веер — в промежутки первого.
    ///   Ещё жёстче: второй веер с начала боя, кислотный дождь — сгустки падают один за другим.
    /// - Кислотные лужи: кидает сгустки по дуге (красные круги), на месте падения — лужа, которая жжёт и замедляет.
    /// - Выброс вблизи: подошёл вплотную — круг вокруг неё, потом удар кислотой и отталкивание.
    /// - Роды: раз в 16 с сама рожает личинку (не больше двух живых от неё); пока рожает, не атакует. Выключатель — givesBirth.
    /// - Кладки вокруг (<see cref="EggClutch"/>) выводят личинок, пока их не сожгут.
    /// Модель (клипы Spit, Lob, Burst, Birth) и <see cref="MatriarchBody"/> только показывают атаки: урон и время — отсюда.
    /// Огонь ×2 (ZombieData.fireMultiplier 2), кислота не берёт (acidMultiplier 0).
    /// </summary>
    public class BossMatriarch : BossBase
    {
        private enum MatriarchAction
        {
            None,
            SpitWindup,
            LobWindup,
            BurstWindup,
            Birth,
        }

        [Header("Веер плевков")]
        [SerializeField] private SpitProjectile spitPrefab;
        [SerializeField] private float spitCooldown = 3f;
        [SerializeField] private float spitWindup = 0.4f;
        [SerializeField] private int spitCount = 3;
        [SerializeField] private int enragedSpitCount = 5;
        [SerializeField] private float spitSpreadAngle = 36f;
        [SerializeField] private float spitSpeed = 13f;
        [SerializeField] private float spitDamage = 10f;
        [SerializeField] private float spitMaxRange = 26f;

        [Header("Кислотные лужи")]
        [SerializeField] private float lobCooldown = 7f;
        [SerializeField] private float lobWindup = 0.5f;
        [SerializeField] private float lobFlightTime = 1.2f;
        [SerializeField] private int lobCount = 2;
        [SerializeField] private int enragedLobCount = 3;
        [SerializeField] private float lobSpread = 4f;
        [SerializeField] private float puddleRadius = 2.6f;
        [SerializeField] private float puddleDuration = 9f;
        [SerializeField] private float puddleDps = 7f;
        [Range(0.05f, 1f)] [SerializeField] private float puddleSlow = 0.6f;
        [SerializeField] private Material blobMaterial;
        [SerializeField] private Material hazardMaterial;

        [Header("Выброс вблизи")]
        [SerializeField] private float burstTriggerRange = 5f;
        [SerializeField] private float burstRadius = 6f;
        [SerializeField] private float burstWindup = 0.9f;
        [SerializeField] private float burstDamage = 22f;
        [SerializeField] private float burstKnockback = 14f;
        [SerializeField] private float burstCooldown = 4f;

        [Header("Роды")]
        [Tooltip("Выключить — сама никого не рожает, личинки лезут только из кладок")]
        [SerializeField] private bool givesBirth = true;
        [SerializeField] private ZombieAI larvaPrefab;
        [Tooltip("Через сколько секунд боя первые роды")]
        [SerializeField] private float birthFirstDelay = 10f;
        [SerializeField] private float birthCooldown = 16f;
        [Tooltip("Сколько живых личинок от неё самой может быть сразу (кладки считают своих)")]
        [SerializeField] private int birthMaxAlive = 2;
        [Tooltip("Шум в точке героя при рождении (зовёт личинку к нему)")]
        [SerializeField] private float birthCallNoise = 40f;

        // Время клипа Matriarch_Birth: личинка уже на полу и сейчас поползёт; конец движения
        private const float BirthDropTime = 2.5f;
        private const float BirthLength = 3.05f;

        [Header("Перемещение")]
        [Tooltip("Ползает в пределах этого радиуса от места, где сидит")]
        [SerializeField] private float homeRadius = 5f;
        [SerializeField] private float repositionInterval = 6f;

        private MatriarchAction current = MatriarchAction.None;
        private float actionEndTime;
        private Vector3 aimPoint;
        private bool secondSpit;
        private bool rain; // этот бросок — кислотный дождь, а не лужи
        private float secondSpitSwing = -1f; // когда откидываться для второго веера
        private Vector3 home;
        private float nextSpit;
        private float nextLob;
        private float nextBurst;
        private float nextReposition;
        private float nextBirth = -1f;
        private float birthDropAt;
        private bool born;
        private Vector3 birthPoint;
        private MatriarchBody body;
        private readonly System.Collections.Generic.List<ZombieAI> brood = new System.Collections.Generic.List<ZombieAI>();

        protected override void Awake()
        {
            base.Awake();
            body = MatriarchBody.Attach(Visual);
        }

        protected override void Start()
        {
            base.Start();
            home = transform.position;
            nextSpit = Time.time + 1.5f;
            nextLob = Time.time + 4f;
        }

        protected override void TickAwake()
        {
            if (current != MatriarchAction.None)
            {
                StopMoving();
                if (current == MatriarchAction.Birth && !born)
                {
                    if (body != null && Time.time < birthDropAt - 0.05f)
                    {
                        birthPoint = body.BirthPoint; // в самом кадре рождения личинка из клипа уже спрятана
                    }
                    if (Time.time >= birthDropAt)
                    {
                        born = true;
                        DropLarva();
                    }
                }
                if (secondSpitSwing >= 0f && Time.time >= secondSpitSwing)
                {
                    secondSpitSwing = -1f;
                    if (Visual != null && !Visual.Again("Spit"))
                    {
                        Visual.Attack();
                    }
                }
                if (current != MatriarchAction.BurstWindup && current != MatriarchAction.Birth)
                {
                    FaceTowards(aimPoint, 300f);
                }
                if (Time.time >= actionEndTime)
                {
                    FinishAction();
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
            FaceTowards(targetPos, 150f);

            if (distance <= burstTriggerRange && Time.time >= nextBurst)
            {
                current = MatriarchAction.BurstWindup;
                float windup = burstWindup * (IsEnraged ? 0.8f : 1f);
                actionEndTime = Time.time + windup;
                TelegraphMarker.Spawn(transform.position, burstRadius, windup, telegraphMaterial, transform);
                body?.Charge(windup);
                Visual?.Scream(windup); // сжимается и дрожит, выброс — ровно в конце замаха
                return;
            }

            if (CanGiveBirth())
            {
                current = MatriarchAction.Birth;
                born = false;
                birthDropAt = Time.time + BirthDropTime;
                actionEndTime = Time.time + BirthLength;
                Visual?.Action("Birth", 1f);
                return;
            }

            rain = BarrageDue(HardLobRange);
            if (rain || (distance <= (Hard != null ? HardLobRange : spitMaxRange) && Time.time >= nextLob))
            {
                current = MatriarchAction.LobWindup;
                actionEndTime = Time.time + lobWindup;
                aimPoint = targetPos;
                Visual?.Throw(); // встаёт на дыбы и швыряет сгустки вверх (клип рассчитан на замах 0.5 с)
                return;
            }

            if (distance <= spitMaxRange && Time.time >= nextSpit)
            {
                current = MatriarchAction.SpitWindup;
                actionEndTime = Time.time + spitWindup;
                aimPoint = targetPos;
                Visual?.Attack(); // откидывается и плюёт (клип рассчитан на замах 0.4 с)
                return;
            }

            // Ползает у своего места, к герою не идёт
            if (Time.time >= nextReposition)
            {
                nextReposition = Time.time + repositionInterval;
                Vector2 offset = Random.insideUnitCircle * homeRadius;
                MoveTo(home + new Vector3(offset.x, 0f, offset.y));
            }
        }

        private void FinishAction()
        {
            MatriarchAction finished = current;
            current = MatriarchAction.None;
            switch (finished)
            {
                case MatriarchAction.SpitWindup:
                    SpitFan();
                    if (Combos && !secondSpit && target != null)
                    {
                        secondSpit = true;
                        current = MatriarchAction.SpitWindup;
                        actionEndTime = Time.time + Hard.comboWindup;
                        aimPoint = target.transform.position;
                        secondSpitSwing = actionEndTime - spitWindup; // клип рассчитан на замах 0.4 с: плюёт ровно к вееру
                        break;
                    }
                    secondSpit = false;
                    nextSpit = Time.time + spitCooldown * CooldownMultiplier;
                    break;
                case MatriarchAction.LobWindup:
                    if (rain)
                    {
                        rain = false;
                        StartBarrage();
                    }
                    else
                    {
                        LobPuddles();
                        nextLob = Time.time + lobCooldown * CooldownMultiplier;
                    }
                    nextSpit = Mathf.Max(nextSpit, Time.time + 0.8f);
                    break;
                case MatriarchAction.BurstWindup:
                    Burst();
                    nextBurst = Time.time + burstCooldown * CooldownMultiplier;
                    break;
                case MatriarchAction.Birth:
                    // Зовём к герою не в кадре рождения: личинка слышит только после своего Start
                    if (target != null)
                    {
                        NoiseEvents.Emit(target.transform.position, birthCallNoise);
                    }
                    nextBirth = Time.time + birthCooldown * CooldownMultiplier;
                    break;
            }
        }

        private bool CanGiveBirth()
        {
            if (!givesBirth || larvaPrefab == null)
            {
                return false;
            }
            if (nextBirth < 0f)
            {
                nextBirth = Time.time + birthFirstDelay; // отсчёт — с пробуждения
            }
            if (Time.time < nextBirth)
            {
                return false;
            }
            brood.RemoveAll(z => z == null || z.IsDead);
            return brood.Count < birthMaxAlive + ExtraMinions;
        }

        /// <summary>Личинка из клипа уже на полу — на её месте появляется настоящая и ползёт к герою.</summary>
        private void DropLarva()
        {
            Vector3 way = body != null ? body.BirthDirection : -transform.forward;
            Vector3 point = body != null ? birthPoint : transform.position + way * (1.6f * BodyScale);
            point.y = 0f;
            if (UnityEngine.AI.NavMesh.SamplePosition(point, out UnityEngine.AI.NavMeshHit hit, 3f, UnityEngine.AI.NavMesh.AllAreas))
            {
                point = new Vector3(hit.position.x, 0f, hit.position.z);
            }
            brood.Add(Instantiate(larvaPrefab, point, Quaternion.LookRotation(way)));
            EffectPool.AcidSplash(point + Vector3.up * 0.1f, 0.8f);
        }

        protected override void OnBossDied()
        {
            body?.Die();
        }

        private const float MinSpitStep = 15f;
        private const float HardLobRange = 34f; // дальше винтовки (32 м): безопасного места для стрельбы издали нет

        private void SpitFan()
        {
            if (spitPrefab == null || target == null)
            {
                return;
            }
            int plain = IsEnraged ? enragedSpitCount : spitCount;
            int count = plain + ExtraShots;
            Vector3 origin = transform.position + Vector3.up * 0.6f * BodyScale + transform.forward * (0.8f * BodyScale);
            Vector3 aim = target.transform.position;
            if (body != null)
            {
                origin = body.Mouth; // из пасти прямо в героя
            }
            else
            {
                aim.y = origin.y;
            }
            EffectPool.AcidSplash(origin, 0.5f);
            Vector3 baseDir = aim - origin;
            if (baseDir.sqrMagnitude < 0.01f)
            {
                return;
            }
            // Лишние плевки делают веер шире, а промежутки не меньше, чем в ярости раньше: между струями можно встать
            float step = count > 1 ? Mathf.Max(spitSpreadAngle / (count - 1), ExtraShots > 0 ? MinSpitStep : 0f) : 0f;
            float first = -step * (count - 1) * 0.5f + (secondSpit ? step * 0.5f : 0f);
            for (int i = 0; i < count; i++)
            {
                float angle = count > 1 ? first + step * i : 0f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * baseDir;
                SpitProjectile spit = Instantiate(spitPrefab, origin, Quaternion.identity);
                // Жёстче: плевок долетает туда, откуда она начинает плевать; раньше гас на полпути, и издали её били бесплатно
                spit.Launch(origin, dir, spitSpeed, Damage(spitDamage), target, Hard != null ? spitMaxRange : 0f);
            }
            NoiseEvents.Emit(transform.position, 15f);
        }

        private void LobPuddles()
        {
            int plain = IsEnraged ? enragedLobCount : lobCount;
            int count = plain + ExtraShots;
            Vector3 origin = body != null ? body.Mouth : transform.position + Vector3.up * 1.8f * BodyScale;
            EffectPool.AcidSplash(origin, 0.7f);
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle * lobSpread;
                Vector3 point = aimPoint + new Vector3(offset.x, 0f, offset.y);
                if (i == plain && target != null)
                {
                    point = LeadPoint(lobFlightTime); // одна — туда, куда герой бежит
                }
                TelegraphMarker.Spawn(point, puddleRadius, lobFlightTime, telegraphMaterial);
                BossDebris.Launch(origin, point, lobFlightTime, puddleRadius * 0.6f, Damage(6f), blobMaterial, 0.7f,
                    landed => SpawnPuddle(landed), Resources.Load<GameObject>(EffectPool.AcidGlobPath));
            }
        }

        /// <summary>Брызги выброса кольцом до края круга. Только вид: урон уже посчитан по кругу.</summary>
        private void BurstSpray()
        {
            const int count = 12;
            for (int i = 0; i < count; i++)
            {
                Vector3 way = Quaternion.Euler(0f, 360f / count * i, 0f) * transform.forward;
                float reach = i % 2 == 0 ? 0.85f : 0.6f;
                Vector3 point = transform.position + way * (burstRadius * reach);
                EffectPool.AcidSplash(new Vector3(point.x, 0.15f, point.z), 1.1f);
            }
        }

        /// <summary>Сгусток кислотного дождя: от него остаётся маленькая лужа ненадолго.</summary>
        protected override void BarrageShot(Vector3 point) =>
            BarrageDebris(body != null ? body.Mouth : transform.position + Vector3.up * 1.8f * BodyScale, point, blobMaterial,
                Resources.Load<GameObject>(EffectPool.AcidGlobPath), 0.6f, landed => SpawnPuddle(landed, RainPuddleRadius, RainPuddleTime));

        private const float RainPuddleRadius = 1.5f;
        private const float RainPuddleTime = 3f;

        private void SpawnPuddle(Vector3 position) => SpawnPuddle(position, puddleRadius, puddleDuration);

        private void SpawnPuddle(Vector3 position, float radius, float duration)
        {
            var zone = new GameObject("AcidPuddle");
            zone.transform.position = new Vector3(position.x, 0f, position.z);
            zone.AddComponent<HazardZone>().Setup(radius, duration, Damage(puddleDps), puddleSlow, hazardMaterial,
                new Color(0.45f, 0.95f, 0.15f), new Color(0.75f, 1f, 0.35f), DamageType.Acid);
        }

        private void Burst()
        {
            if (target != null && target.IsAlive && FlatDistance(target.transform.position) <= burstRadius)
            {
                DamageCalc.Apply(target, Damage(burstDamage), DamageType.Acid);
                if (target.TryGetComponent(out PlayerMovement movement))
                {
                    Vector3 away = target.transform.position - transform.position;
                    away.y = 0f;
                    movement.AddImpulse((away.sqrMagnitude > 0.01f ? away.normalized : transform.forward) * burstKnockback);
                }
            }
            SpawnPuddle(transform.position + transform.forward * 2f);
            body?.Release();
            BurstSpray();
            IsometricCameraFollow.ShakeMain(0.3f, 0.35f);
        }
    }
}
