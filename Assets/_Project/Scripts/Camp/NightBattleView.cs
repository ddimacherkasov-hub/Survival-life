using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Бои у ограды базы. Ночная орда с 26.12 настоящая: зомби из рейдов, урон и проломы, Вилли дерётся сам — всё это
    /// во второй половине класса (NightBattleView.Live.cs). Здесь — налёт рейдеров днём (9.2): только вид, исход считает
    /// RaiderController на цифрах, — и стрельба охраны с турелями, общая для обоих боёв.
    /// Как было с ордой до 26.12 (осталось про запас, без моделей): заглушки-зомби бредут из темноты к ограде и бьются в неё (частокол и турели вспыхивают),
    /// охранники на постах и турели стреляют (трассер + вспышка), попавшие падают, на их место приходят новые;
    /// охрана кричит. После расчёта: отбились — орда редеет и отходит; прорыв — оставшиеся проламывают забор
    /// (<see cref="FenceBreach"/>), лезут в дыры, бегут в лагерь и исчезают.
    /// Зомби — модели из рейдов (<see cref="HordeFigure"/>); нет их — заглушки.
    /// Днём так же показывается налёт рейдеров (9.2, RaiderController): люди останавливаются поодаль от ограды
    /// и стреляют по обороне, охрана отвечает; прорыв — бегут в лагерь.
    /// </summary>
    public partial class NightBattleView : MonoBehaviour
    {
        private enum ZState { Walking, AtFence, Dying, Leaving, Breaking }

        private class Zombie
        {
            public GameObject Go;
            public ZState State;
            public Vector3 Target;
            public float Speed;
            public float Timer;
            public float Phase;
            /// <summary>Пламя на теле (убит огнемётом) — догорает отдельно, когда тело исчезнет.</summary>
            public FireArea Fire;
            /// <summary>Убит (а не просто ушёл за край).</summary>
            public bool Killed;
            /// <summary>3D-модель рейдера или зомби; null — кубики.</summary>
            public BattleFigure Figure;
            public RaidFigure Raider;
            public HordeFigure Horde;
            /// <summary>Прорыв: через какой пролом лезет, где ждёт перед ним и когда его очередь после обвала.</summary>
            public FenceBreach.Hole Hole;
            public Vector3 Slot;
            public float Turn;
            /// <summary>Путь через пролом во двор; Target — ближайшая точка.</summary>
            public readonly Queue<Vector3> Route = new Queue<Vector3>();
            /// <summary>Настоящий зомби ночной орды; null — фигура для вида.</summary>
            public LiveZombie Live;
        }

        /// <summary>Граната или Молотов рейдера в полёте: светящаяся точка по дуге к ограде.</summary>
        private class Throw
        {
            public LineRenderer Line;
            public Vector3 From;
            public Vector3 To;
            public float Start;
            public float Duration;
            public bool Molotov;
            /// <summary>Заряд под забор: взрыв открывает этот пролом.</summary>
            public FenceBreach.Hole Hole;
        }

        private class Shooter
        {
            public Transform Source;
            public Vector3 Muzzle;
            public float NextShot;
            public bool Turret;
            public TurretStyle Style;
            /// <summary>Кого ведёт снайпер на вышке: одного, пока не упадёт.</summary>
            public Zombie Target;
            /// <summary>Настоящий урон в секунду (бой с ордой), пока есть в кого стрелять.</summary>
            public float DamagePerSecond;
        }

        [SerializeField] private NightAttackController attacks;
        [Tooltip("Налёт рейдеров днём (9.2) — тот же бой, другие фигуры")]
        [SerializeField] private RaiderController raiders;
        [Tooltip("Заглушка рейдера (неактивная)")]
        [SerializeField] private GameObject raiderTemplate;
        [Tooltip("Модели рейдеров для налёта (R_shooter, R_brawler, R_sniper) — только вид. Пусто — кубики")]
        [SerializeField] private RaiderData[] raiderModels = new RaiderData[0];
        [Tooltip("Как часто встречается каждая модель (как в засадах: стрелки, штурмовики, снайперы)")]
        [SerializeField] private float[] raiderWeights = { 5f, 3f, 2f };
        [SerializeField] private CampController camp;
        [SerializeField] private CampLife life;
        [Tooltip("Снайпер на сторожевой вышке — стреляет за неё. Пусто или нет модели — вышка стреляет сама")]
        [SerializeField] private TowerSniper sniper;
        [Tooltip("Дальность снайпера (м) — только вид, как и остальной бой")]
        [SerializeField] private float sniperRange = 24f;
        [Tooltip("Пауза между выстрелами снайпера (с): успевает передёрнуть затвор")]
        [SerializeField] private Vector2 sniperPause = new Vector2(1.9f, 2.6f);
        [Tooltip("Как часто снайпер попадает: стреляет редко, зато метко (только вид)")]
        [Range(0f, 1f)] [SerializeField] private float sniperHit = 0.9f;
        [Tooltip("Заглушка зомби (неактивная): копии бредут к ограде")]
        [SerializeField] private GameObject zombieTemplate;
        [Tooltip("Модели зомби орды (из Z_Walker, Z_Runner, Z_Police) — только вид. Пусто — кубики")]
        [SerializeField] private HordeFigure.Look[] hordeModels = new HordeFigure.Look[0];
        [Tooltip("Модели выходят из темноты на таком расстоянии от ограды (м)")]
        [SerializeField] private float hordeApproach = 6f;
        [Tooltip("Больше убитых зомби на земле не лежит — дорого для телефона")]
        [SerializeField] private int maxBodies = 6;
        [Tooltip("Материал трассера (неосвещённый, яркий)")]
        [SerializeField] private Material tracerMaterial;
        [Tooltip("Материал струи огнемёта (неосвещённый, оранжевый)")]
        [SerializeField] private Material flameMaterial;
        [Header("Эффекты напарника (Prefabs/Effects, Resources/Effects). Нет префаба — остаётся трассер")]
        [Tooltip("Вспышка турели (очередь): FX_Muzzle_Auto")]
        [SerializeField] private EffectBurst turretMuzzlePrefab;
        [Tooltip("Вспышка охранника и рейдера: FX_Muzzle_Rifle")]
        [SerializeField] private EffectBurst rifleMuzzlePrefab;
        [Tooltip("Гильзы турели и охраны: FX_Shell_Rifle")]
        [SerializeField] private EffectBurst shellPrefab;
        [Tooltip("Кровь при попадании (зомби и рейдеры): FX_BloodHit — только на убитых, не на каждый выстрел")]
        [SerializeField] private GameObject bloodPrefab;
        [Tooltip("Горящая лужа от огнемёта — не чаще раза в столько секунд (на каждый выстрел — слишком много объектов)")]
        [SerializeField] private float groundFireCooldown = 2f;
        [Tooltip("Сколько горит тело, убитое огнемётом (с)")]
        [SerializeField] private float burningBodySeconds = 3f;
        [Tooltip("Больше горящих тел одновременно не поджигаем — дорого для телефона")]
        [SerializeField] private int maxBurningBodies = 8;
        [Tooltip("Налёт: рейдер бросает гранату или Молотов в ограду — шанс на каждый его выстрел")]
        [SerializeField] private float raiderThrowChance = 0.08f;
        [Tooltip("Налёт: не чаще одного броска в столько секунд на весь отряд")]
        [SerializeField] private float raiderThrowCooldown = 6f;
        [Tooltip("Дальность огнемёта (м) — бьёт только подошедших к ограде")]
        [SerializeField] private float flameRange = 7f;
        [Tooltip("Половина стороны ограды (м)")]
        [SerializeField] private float fenceHalf = 16f;
        [Tooltip("Откуда выходит орда — расстояние от центра (м)")]
        [SerializeField] private float spawnRadius = 23f;
        [SerializeField] private Vector2Int zombieCount = new Vector2Int(5, 22);
        [SerializeField] private float shootRange = 16f;
        [Header("Прорыв через забор")]
        [Tooltip("Прорыв длится не дольше (с): проломить, пролезть и разбежаться по лагерю")]
        [SerializeField] private float breachTime = 13f;
        [Tooltip("Пауза между теми, кто лезет в один пролом (с)")]
        [SerializeField] private float breachGap = 0.3f;

        private readonly List<Zombie> zombies = new List<Zombie>();
        private readonly List<BattleFigure> bodies = new List<BattleFigure>(); // убитые модели: ещё лежат
        private readonly List<Shooter> shooters = new List<Shooter>();
        private readonly List<Vector3> focusPoints = new List<Vector3>();
        private readonly List<(LineRenderer line, Light light, float until)> flashes =
            new List<(LineRenderer, Light, float)>();
        private bool active;
        private bool ending;
        private float endAt;
        private float nextShooterRefresh;
        private float nextLine;
        private float killChance = 0.3f;
        private bool raidMode;
        private EffectBurst turretMuzzle;
        private EffectBurst rifleMuzzle;
        private EffectBurst shells;
        private float nextGroundFire;
        private float nextBlood;
        private float nextThrow;
        private FenceBreach fence;
        private bool breaking;
        private float insideAt;
        private NavMeshPath path;
        private readonly List<Throw> throws = new List<Throw>();

        public bool IsActive => active;
        /// <summary>Идёт налёт рейдеров (а не ночная орда).</summary>
        public bool IsRaid => active && raidMode;
        public int RaiderShots { get; private set; }
        public int ZombieCount => zombies.Count;
        public int ShotsFired { get; private set; }
        public int WallHits { get; private set; }
        /// <summary>Сколько гранат/Молотовых бросили рейдеры за бой (для проверки).</summary>
        public int RaiderThrows { get; private set; }
        /// <summary>Сколько тел горит прямо сейчас (для проверки).</summary>
        public int BurningBodies => zombies.FindAll(z => z.Fire != null).Count;

        private void Start()
        {
            if (raiders != null)
            {
                raiders.RaidResolved += OnRaidResolved;
            }
        }

        private void OnDestroy()
        {
            if (raiders != null)
            {
                raiders.RaidResolved -= OnRaidResolved;
            }
        }

        private void Update()
        {
            if (attacks == null)
            {
                return;
            }
            if (live)
            {
                UpdateLive(Time.deltaTime);
                return;
            }
            if (!active && !attacks.HoldsHero && raiders != null && raiderTemplate != null && raiders.IsBattle)
            {
                Begin(true);
            }
            if (!active)
            {
                return;
            }
            float dt = Time.deltaTime;
            if (!ending)
            {
                if (Time.time >= nextShooterRefresh)
                {
                    RefreshShooters();
                }
                Shoot();
                Chatter();
            }
            else if (Time.time >= endAt || breaking && AllInside())
            {
                Clear();
                return;
            }
            for (int i = zombies.Count - 1; i >= 0; i--)
            {
                MoveZombie(zombies[i], dt);
            }
            UpdateThrows();
            UpdateFlashes();
        }

        // ---------- Начало и конец ----------

        private void Begin(bool raid)
        {
            active = true;
            ending = false;
            raidMode = raid;
            breaking = false;
            if (fence == null)
            {
                fence = FindAnyObjectByType<FenceBreach>();
            }
            if (fence != null)
            {
                fence.Hold(); // проломы — когда бой решится
            }
            if (life != null)
            {
                life.BattleMode = true;
            }
            int expected = raid ? raiders.ExpectedStrength : attacks.ExpectedStrength;
            int count = raid ? Mathf.Clamp(expected / 2, 4, 12) : Mathf.Clamp(expected, zombieCount.x, zombieCount.y);
            focusPoints.Clear();
            foreach (BuildingLot lot in camp.DefenseLots())
            {
                focusPoints.Add(Flat(lot.transform.position));
            }
            if (life != null)
            {
                foreach (SurvivorState guard in camp.Guards)
                {
                    Transform figure = life.GuardOnPost(guard);
                    if (figure != null)
                    {
                        focusPoints.Add(Flat(figure.position));
                    }
                }
            }
            int fire = raid ? raiders.RaidFirePower : camp.NightFirePower;
            // Насколько огонь «тянет» орду — так часто и падают (только вид); люди за укрытиями падают реже
            killChance = Mathf.Lerp(0.12f, 0.6f, Mathf.Clamp01(fire / (float)Mathf.Max(1, expected))) * (raid ? 0.5f : 1f);
            for (int i = 0; i < count; i++)
            {
                Spawn(Random.Range(0f, 6f));
            }
            RefreshShooters();
            nextLine = Time.time + 1.5f;
            Debug.Log(raid ? $"[Camp] Налёт рейдеров: рейдеров {count}, стрелков {shooters.Count}"
                : $"[Camp] Ночь нападения: зомби {count}, стрелков {shooters.Count}");
        }

        private void OnRaidResolved(RaiderRaidReport report)
        {
            if (active && raidMode)
            {
                End(report.breach);
            }
        }

        private void End(bool breach)
        {
            ending = true;
            endAt = Time.time + 6f;
            if (breach && fence != null)
            {
                BreakThrough();
            }
            else if (fence != null)
            {
                fence.Release(null);
            }
            foreach (Zombie z in zombies)
            {
                if (z.State == ZState.Dying || z.State == ZState.Breaking)
                {
                    continue;
                }
                if (breach)
                {
                    // Прорыв: лезут в лагерь
                    z.State = ZState.Leaving;
                    z.Target = new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
                    z.Speed = z.Horde != null ? Random.Range(2.2f, 3.4f) : z.Speed * 1.6f; // модели зомби — бегом
                }
                else if (Random.value < 0.5f)
                {
                    Vector3 at = z.Go.transform.position + Vector3.up;
                    Die(z, at, -Flat(at), false); // последние выстрелы
                }
                else
                {
                    z.State = ZState.Leaving; // отходят в темноту
                    z.Speed *= z.Figure != null ? 1.6f : 1f; // бегут, а не уходят шагом
                    Vector3 dir = Flat(z.Go.transform.position).normalized;
                    z.Target = z.Horde != null ? FencePoint(dir) + dir * (hordeApproach + 6f) : dir * (spawnRadius + 6f);
                }
            }
            SayBattleLine(raidMode
                ? (breach ? "chatter.raid.7" : "chatter.raid.8")
                : (breach ? "chatter.battle.7" : "chatter.battle.8"));
        }

        private void Clear()
        {
            foreach (Zombie z in zombies)
            {
                PutOutBody(z);
                Destroy(z.Go);
            }
            zombies.Clear();
            foreach (BattleFigure body in bodies)
            {
                if (body != null)
                {
                    Destroy(body.gameObject);
                }
            }
            bodies.Clear();
            foreach (Throw thrown in throws)
            {
                Destroy(thrown.Line.gameObject);
            }
            throws.Clear();
            foreach (var flash in flashes)
            {
                flash.line.enabled = false;
                flash.light.enabled = false;
            }
            active = false;
            ending = false;
            if (life != null)
            {
                life.BattleMode = false;
            }
        }

        // ---------- Орда ----------

        private void Spawn(float delay)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            // Большинство идёт на свет и шум: к частоколу, турелям и постам охраны
            if (focusPoints.Count > 0 && Random.value < 0.75f)
            {
                Vector3 focus = focusPoints[Random.Range(0, focusPoints.Count)];
                angle = Mathf.Atan2(focus.z, focus.x) + Random.Range(-0.2f, 0.2f);
            }
            Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            // Ограда — квадрат: у углов круг spawnRadius оказался бы внутри неё, и рейдер вышел бы сквозь забор
            float outside = FencePoint(dir).magnitude + hordeApproach;
            Vector3 start = dir * (Mathf.Max(spawnRadius, outside) + Random.Range(-1.5f, 3f));
            if (!raidMode && hordeModels.Length > 0)
            {
                start = FencePoint(dir) + dir * (hordeApproach + Random.Range(-1.5f, 3f)); // не из-за спины ограды на углах
            }
            GameObject go = Instantiate(raidMode ? raiderTemplate : zombieTemplate, start, Quaternion.LookRotation(-dir), transform);
            go.name = raidMode ? "RaidRaider" : "HordeZombie";
            go.SetActive(true);
            RaidFigure raider = raidMode ? RaidFigure.Attach(go, PickRaider()) : null;
            HordeFigure horde = raidMode ? null : HordeFigure.Attach(go, PickHorde());
            if (raider != null)
            {
                raider.AimAt(PickFocus());
            }
            zombies.Add(new Zombie
            {
                Go = go,
                Figure = raidMode ? raider : horde,
                Raider = raider,
                Horde = horde,
                State = ZState.Walking,
                // Рейдеры встают поодаль и стреляют, зомби лезут к самой ограде
                Target = raidMode ? FencePoint(dir) + dir * Random.Range(3f, 5.5f) : FencePoint(dir),
                Speed = raidMode ? Random.Range(1.4f, 2.2f) : Random.Range(0.6f, 1.1f),
                Timer = delay, // ждёт в темноте, прежде чем пойти
                Phase = Random.Range(0f, 10f),
            });
        }

        private RaiderData PickRaider()
        {
            float total = 0f;
            for (int i = 0; i < raiderModels.Length; i++)
            {
                total += i < raiderWeights.Length ? raiderWeights[i] : 1f;
            }
            float roll = Random.value * total;
            for (int i = 0; i < raiderModels.Length; i++)
            {
                roll -= i < raiderWeights.Length ? raiderWeights[i] : 1f;
                if (roll <= 0f)
                {
                    return raiderModels[i];
                }
            }
            return null;
        }

        private HordeFigure.Look PickHorde()
        {
            float total = 0f;
            foreach (HordeFigure.Look look in hordeModels)
            {
                total += look.weight;
            }
            float roll = Random.value * total;
            foreach (HordeFigure.Look look in hordeModels)
            {
                roll -= look.weight;
                if (roll <= 0f)
                {
                    return look;
                }
            }
            return default;
        }

        /// <summary>Куда стрелять рейдеру: случайная постройка обороны или пост охраны, иначе — в сторону лагеря.</summary>
        private Vector3 PickFocus() => focusPoints.Count > 0 ? focusPoints[Random.Range(0, focusPoints.Count)] : Vector3.zero;

        /// <summary>Точка у ограды снаружи по направлению из центра (ограда — квадрат).</summary>
        private Vector3 FencePoint(Vector3 dir)
        {
            float max = Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z));
            return dir / Mathf.Max(0.01f, max) * (fenceHalf + 0.9f);
        }

        private void MoveZombie(Zombie z, float dt)
        {
            Transform t = z.Go.transform;
            z.Phase += dt;
            switch (z.State)
            {
                case ZState.Walking:
                case ZState.Leaving:
                {
                    if (z.Timer > 0f)
                    {
                        z.Timer -= dt;
                        return;
                    }
                    if (z.Figure != null)
                    {
                        if (z.State == ZState.Leaving) z.Figure.Run(z.Hole == null && z.Target.magnitude > fenceHalf);
                        else z.Figure.Walk();
                    }
                    Vector3 pos = Vector3.MoveTowards(Flat(t.position), z.Target, z.Speed * dt);
                    Vector3 step = z.Target - Flat(t.position);
                    if (step.sqrMagnitude > 0.01f)
                    {
                        t.rotation = z.Hole != null && z.Figure != null // по пути через пролом — плавно на поворотах
                            ? Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(step), 540f * dt)
                            : Quaternion.LookRotation(step);
                    }
                    if (z.Figure != null)
                    {
                        t.position = pos; // шаг и бег — у самой модели
                    }
                    else
                    {
                        // Шаркающая походка (зомби) / бег (рейдеры)
                        t.position = pos + Vector3.up * Mathf.Abs(Mathf.Sin(z.Phase * (raidMode ? 9f : 5f))) * 0.06f;
                        t.localRotation = t.rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(z.Phase * 2.5f) * (raidMode ? 2f : 8f));
                    }
                    if ((pos - z.Target).sqrMagnitude < 0.04f)
                    {
                        if (z.State == ZState.Leaving && z.Route.Count > 0)
                        {
                            z.Target = z.Route.Dequeue();
                        }
                        else if (z.State == ZState.Leaving && z.Figure != null && z.Target.magnitude < fenceHalf)
                        {
                            z.State = ZState.AtFence; // прорвался в лагерь: осматривается с оружием, пока бой не кончился
                        }
                        else if (z.State == ZState.Leaving)
                        {
                            Kill(z);
                        }
                        else
                        {
                            z.State = ZState.AtFence;
                            z.Timer = Random.Range(0.5f, 2.5f);
                        }
                    }
                    break;
                }
                case ZState.Breaking:
                {
                    Break(z, dt);
                    break;
                }
                case ZState.AtFence when raidMode:
                {
                    // Рейдер на позиции: стреляет по обороне
                    if (z.Raider != null)
                    {
                        z.Raider.Hold(dt);
                        if (z.Raider.TakeGrenade())
                        {
                            ThrowAtFence(z, z.Raider.Chest);
                        }
                    }
                    z.Timer -= dt;
                    if (z.Timer <= 0f && !ending)
                    {
                        z.Timer = Random.Range(1f, 2.5f);
                        RaiderShoot(z);
                    }
                    break;
                }
                case ZState.AtFence:
                {
                    // Бьётся в ограду: модель — руками, заглушка — всем телом
                    if (z.Horde != null)
                    {
                        if (!ending)
                        {
                            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(-Facing(z.Target)), 180f * dt);
                            z.Horde.Claw(z.Timer - dt);
                        }
                    }
                    else t.position = z.Target - Flat(z.Target).normalized * (Mathf.Sin(z.Phase * 6f) * 0.12f); // в ограду и назад
                    z.Timer -= dt;
                    if (z.Timer <= 0f && !ending)
                    {
                        z.Timer = Random.Range(1.5f, 3.5f);
                        BuildingLot lot = HitFence(z.Target);
                        // Щепки и пыль от удара по ограде
                        Vector3 outward = Flat(z.Target).normalized;
                        EffectPool.Impact(z.Target - outward * 0.7f + Vector3.up * Random.Range(0.5f, 1.2f), outward,
                            lot != null ? lot.GetComponentInChildren<Collider>() : null);
                    }
                    break;
                }
                case ZState.Dying:
                {
                    z.Timer -= dt;
                    if (z.Figure == null)
                    {
                        // Горящее тело падает и уходит в землю медленнее — видно, как догорает
                        t.position += Vector3.down * dt * (z.Fire != null ? 0.3f : 0.9f);
                        t.localRotation = Quaternion.Slerp(t.localRotation, t.localRotation * Quaternion.Euler(70f, 0f, 0f), dt * 3f);
                    }
                    if (z.Horde != null && z.Fire != null)
                    {
                        z.Horde.KeepFire(z.Fire.transform);
                    }
                    if (z.Timer <= 0f)
                    {
                        zombies.Remove(z);
                        PutOutBody(z);
                        if (z.Figure != null && z.Killed)
                        {
                            z.Figure.LeaveBody(); // модель упала — пусть полежит
                            bodies.RemoveAll(b => b == null);
                            bodies.Add(z.Figure);
                            if (!raidMode && bodies.Count > maxBodies)
                            {
                                bodies[0].SinkNow();
                                bodies.RemoveAt(0);
                            }
                        }
                        else
                        {
                            Destroy(z.Go);
                        }
                        if (!ending)
                        {
                            Spawn(Random.Range(1f, 4f)); // из темноты подходят новые
                        }
                    }
                    break;
                }
            }
        }

        // ---------- Прорыв через забор ----------

        /// <summary>
        /// Прорыв: каждый бежит к своему пролому (их выбирает <see cref="FenceBreach"/> — рядом со сломанной обороной).
        /// Зомби выбивают доски руками, рейдеры — гранатой; потом лезут по одному и разбегаются по лагерю.
        /// </summary>
        private void BreakThrough()
        {
            var attackers = zombies.FindAll(z => z.State != ZState.Dying);
            List<FenceBreach.Hole> holes = fence.Release(attackers.ConvertAll(z => Flat(z.Go.transform.position)));
            var groups = new Dictionary<FenceBreach.Hole, List<Zombie>>();
            for (int i = 0; i < attackers.Count; i++)
            {
                Zombie z = attackers[i];
                z.Hole = holes[i];
                if (z.Hole == null)
                {
                    continue; // забора рядом нет — по-старому, напрямик
                }
                z.State = ZState.Breaking;
                z.Speed = z.Horde != null ? Random.Range(2.2f, 3.4f) : z.Speed * 1.6f; // модели зомби — бегом
                if (!groups.TryGetValue(z.Hole, out List<Zombie> group))
                {
                    groups[z.Hole] = group = new List<Zombie>();
                }
                group.Add(z);
            }
            foreach (KeyValuePair<FenceBreach.Hole, List<Zombie>> pair in groups)
            {
                FenceBreach.Hole hole = pair.Key;
                List<Zombie> group = pair.Value;
                Vector3 along = Vector3.Cross(Vector3.up, hole.Outward);
                group.Sort((a, b) => (a.Go.transform.position - hole.Lane).sqrMagnitude
                    .CompareTo((b.Go.transform.position - hole.Lane).sqrMagnitude));
                for (int i = 0; i < group.Count; i++)
                {
                    Zombie z = group[i];
                    float side = i % 3 == 0 ? 0f : i % 3 == 1 ? 0.7f : -0.7f;
                    // Зомби — вплотную к доскам, рядами; рейдеры — в стороне от взрыва
                    float away = raidMode ? 3.2f + i / 3 * 0.9f : 0.75f + i / 3 * 0.85f;
                    z.Slot = hole.Lane + hole.Outward * away + along * (side + Random.Range(-0.12f, 0.12f));
                    z.Turn = i * breachGap + Random.Range(0f, 0.15f);
                    z.Timer = Random.Range(0.45f, 0.8f);
                }
                if (raidMode && !hole.IsOpen)
                {
                    group[0].Slot = Flat(group[0].Go.transform.position); // бросает оттуда, где стоит
                    if (group[0].Raider != null)
                    {
                        group[0].Raider.Throw(); // граната полетит, когда рука разожмётся (Break)
                    }
                    else
                    {
                        Charge(group[0], group[0].Go.transform.position + Vector3.up * 1.2f);
                    }
                }
            }
            breaking = groups.Count > 0;
            if (breaking)
            {
                endAt = Time.time + breachTime;
            }
        }

        /// <summary>Перед забором: добежать, выбить доски, дождаться своей очереди.</summary>
        private void Break(Zombie z, float dt)
        {
            Transform t = z.Go.transform;
            if (z.Hole.IsOpen)
            {
                z.Turn -= dt;
                if (z.Turn <= 0f)
                {
                    EnterCamp(z);
                    return;
                }
            }
            if (z.Raider != null && z.Raider.TakeGrenade())
            {
                Charge(z, z.Raider.Chest);
            }
            Vector3 left = z.Slot - Flat(t.position);
            bool throwing = raidMode && !z.Hole.IsOpen && left.magnitude < 6f; // граната летит — не под неё
            if (left.sqrMagnitude > 0.03f && !throwing)
            {
                if (z.Figure != null)
                {
                    z.Figure.Run(false);
                }
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(left), 540f * dt);
                t.position = Vector3.MoveTowards(Flat(t.position), z.Slot, z.Speed * dt);
                return;
            }
            if (raidMode)
            {
                if (z.Raider != null)
                {
                    z.Raider.AimAt(z.Hole.Lane - z.Hole.Outward * 4f);
                    z.Raider.Hold(dt);
                }
                return;
            }
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(-z.Hole.Outward), 360f * dt);
            if (z.Hole.IsOpen)
            {
                return;
            }
            z.Timer -= dt;
            if (z.Horde != null)
            {
                z.Horde.Claw(z.Timer);
            }
            if (z.Timer <= 0f)
            {
                z.Timer = Random.Range(0.6f, 0.95f);
                Vector3 hit = z.Slot - z.Hole.Outward * Vector3.Dot(z.Slot - z.Hole.Lane, z.Hole.Outward);
                EffectPool.Impact(hit + Vector3.up * Random.Range(0.5f, 1.2f), z.Hole.Outward, null);
                fence.Strike(z.Hole);
            }
        }

        /// <summary>Доски выбиты: через дыру и дальше по двору в обход построек (по сетке жителей).</summary>
        private void EnterCamp(Zombie z)
        {
            Vector3 along = Vector3.Cross(Vector3.up, z.Hole.Outward) * Random.Range(-0.3f, 0.3f);
            Vector3 inside = z.Hole.Lane - z.Hole.Outward * 2.4f + along;
            var goal = new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
            z.State = ZState.Leaving;
            z.Timer = 0f;
            z.Target = z.Hole.Lane + z.Hole.Outward * 0.3f + along;
            z.Route.Enqueue(inside);
            path ??= new NavMeshPath();
            if (NavMesh.SamplePosition(inside, out NavMeshHit from, 2f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(goal, out NavMeshHit to, 5f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.corners.Length > 1)
            {
                Vector3[] corners = path.corners;
                for (int i = 1; i < corners.Length; i++)
                {
                    z.Route.Enqueue(Flat(corners[i]));
                }
            }
            else
            {
                z.Route.Enqueue(goal);
            }
        }

        /// <summary>Граната под забор: взорвётся — пролёт рухнет.</summary>
        private void Charge(Zombie z, Vector3 from)
        {
            ThrowAtFence(z, from);
            Throw thrown = throws[throws.Count - 1];
            thrown.To = z.Hole.Lane + z.Hole.Outward * 0.4f;
            thrown.Molotov = false;
            thrown.Hole = z.Hole;
        }

        /// <summary>Все, кто лез, уже в лагере и огляделись.</summary>
        private bool AllInside()
        {
            if (zombies.Exists(z => z.State == ZState.Breaking || z.State == ZState.Leaving))
            {
                insideAt = Time.time;
                return false;
            }
            return Time.time - insideAt > 1.5f;
        }

        private void Kill(Zombie z)
        {
            z.State = ZState.Dying;
            z.Timer = 1.2f;
        }

        /// <summary>
        /// Убит: фонтан крови с лужей (<see cref="EffectPool.Death"/>) и брызги по ходу пули;
        /// огнемёт — тело горит <see cref="burningBodySeconds"/> и изредка оставляет горящую лужу.
        /// </summary>
        private void Die(Zombie z, Vector3 point, Vector3 direction, bool flame)
        {
            Kill(z);
            z.Killed = true;
            if (z.Figure != null)
            {
                z.Figure.Die(point - direction);
            }
            if (flame)
            {
                z.Timer = burningBodySeconds;
                Burn(z);
                return;
            }
            EffectPool.Death(z.Go.transform.position, 1f);
            Blood(point, direction);
        }

        /// <summary>Тело исчезает — пламя отцепляется и догорает само (новые языки не появляются).</summary>
        private static void PutOutBody(Zombie z)
        {
            if (z.Fire == null)
            {
                return;
            }
            z.Fire.transform.SetParent(null, true);
            z.Fire.Stop();
            Destroy(z.Fire.gameObject, 2.5f);
            z.Fire = null;
        }

        /// <summary>Рейдер стреляет по ближайшей постройке обороны (или в сторону лагеря).</summary>
        private void RaiderShoot(Zombie z)
        {
            Vector3 from = z.Raider != null ? z.Raider.Muzzle : z.Go.transform.position + Vector3.up * 1.2f;
            Vector3 aim = z.Raider != null ? z.Raider.Aim : PickFocus();
            Vector3 look = Flat(aim - z.Go.transform.position);
            if (z.Raider == null && look.sqrMagnitude > 0.01f)
            {
                z.Go.transform.rotation = Quaternion.LookRotation(look);
            }
            Vector3 to = aim + Vector3.up * 1f + Random.insideUnitSphere * 0.4f;
            if (Time.time >= nextThrow && Random.value < raiderThrowChance)
            {
                nextThrow = Time.time + raiderThrowCooldown;
                if (z.Raider != null)
                {
                    z.Raider.Throw(); // полетит, когда рука разожмётся (MoveZombie)
                }
                else
                {
                    ThrowAtFence(z, from);
                }
                return;
            }
            if (z.Raider != null)
            {
                z.Raider.Shoot(); // вспышка и гильзы — у своего ствола
                z.Raider.AimAt(PickFocus()); // за паузу довернётся к следующей цели
            }
            else
            {
                Muzzle(Burst(ref rifleMuzzle, rifleMuzzlePrefab), from, to, 0.45f);
                Muzzle(Burst(ref shells, shellPrefab), from, to, 0.8f);
            }
            ShowShot(from, to);
            RaiderShots++;
            if (Random.value < 0.5f)
            {
                Vector3 outward = Flat(z.Go.transform.position).normalized;
                BuildingLot lot = HitFence(FencePoint(outward));
                // Искры и щепки по ограде (цвет — по поверхности постройки)
                Vector3 point = FencePoint(outward) + Vector3.up * Random.Range(0.4f, 1.3f) + outward * 0.2f;
                EffectPool.Impact(point, outward, lot != null ? lot.GetComponentInChildren<Collider>() : null);
            }
        }

        private BuildingLot HitFence(Vector3 point)
        {
            BuildingLot nearest = null;
            float best = 5f * 5f;
            foreach (BuildingLot lot in camp.DefenseLots())
            {
                float d = (Flat(lot.transform.position) - point).sqrMagnitude;
                if (d < best && !camp.IsBroken(lot))
                {
                    best = d;
                    nearest = lot;
                }
            }
            if (nearest != null)
            {
                nearest.FlashHit();
                WallHits++;
            }
            return nearest;
        }

        // ---------- Стрельба ----------

        private void RefreshShooters()
        {
            nextShooterRefresh = Time.time + 1f;
            var list = new List<Shooter>();
            foreach (SurvivorState guard in camp.Guards)
            {
                Transform figure = life != null && !guard.IsInjuredNow ? life.GuardOnPost(guard) : null;
                if (figure != null)
                {
                    list.Add(Keep(figure, false));
                }
            }
            foreach (BuildingLot lot in camp.DefenseLots())
            {
                if ((live ? camp.LoadedFirePower(lot) : camp.FirePower(lot)) > 0)
                {
                    Shooter turret = Keep(lot.transform, true);
                    BuildingLevel level = camp.LevelOf(lot);
                    turret.Style = level != null ? level.turretStyle : TurretStyle.Single;
                    list.Add(turret);
                }
            }
            shooters.Clear();
            shooters.AddRange(list);
            if (live)
            {
                RateShooters();
            }
        }

        private Shooter Keep(Transform source, bool turret)
        {
            Shooter old = shooters.Find(s => s.Source == source);
            return old ?? new Shooter { Source = source, Turret = turret, NextShot = Time.time + Random.Range(0.2f, 1.5f) };
        }

        private void Shoot()
        {
            foreach (Shooter shooter in shooters)
            {
                if (sniper != null && shooter.Turret && sniper.Holds(shooter.Source))
                {
                    SniperShoot(shooter);
                    continue;
                }
                ResidentFigure fighter = null;
                if (shooter.Source != null && !shooter.Turret && shooter.Source.TryGetComponent(out fighter) && fighter.Steady)
                {
                    HoldReady(shooter, fighter);
                }
                if (shooter.Source == null || Time.time < shooter.NextShot)
                {
                    continue;
                }
                shooter.NextShot = Time.time + ShotInterval(shooter);
                Vector3 muzzle = shooter.Source.position + Vector3.up * (shooter.Turret ? 1.5f : 1.2f);
                bool flame = shooter.Turret && shooter.Style == TurretStyle.Flamethrower;
                Zombie target = NearestTarget(muzzle, flame ? flameRange : shootRange);
                if (target == null)
                {
                    if (fighter != null)
                    {
                        fighter.LoadShell(shooter.NextShot - Time.time, true);
                    }
                    continue;
                }
                Vector3 hit = target.Go.transform.position + Vector3.up * 1f + Random.insideUnitSphere * 0.25f;
                if (!shooter.Turret)
                {
                    Vector3 look = Flat(hit - shooter.Source.position);
                    if (look.sqrMagnitude > 0.01f)
                    {
                        shooter.Source.rotation = Quaternion.LookRotation(look); // целится
                    }
                    if (fighter != null && (!fighter.Shoots || fighter.Resident && !fighter.Steady))
                    {
                        fighter = null; // нет такой анимации или ружьё не выдано
                    }
                    if (fighter != null && !fighter.Aim() && !fighter.Steady)
                    {
                        shooter.NextShot = Time.time + 0.1f; // сначала вскинет оружие
                        continue;
                    }
                }
                Vector3 barrel = muzzle + Flat(hit - muzzle).normalized * (shooter.Turret ? 0.7f : 0.45f);
                if (fighter != null)
                {
                    barrel = muzzle = fighter.Barrel;
                    fighter.Fire(shooter.NextShot - Time.time);
                }
                if (!flame)
                {
                    // Вспышка и гильзы у ствола (один экземпляр на всех — частицы в мире, объекты не плодятся)
                    Muzzle(shooter.Turret ? Burst(ref turretMuzzle, turretMuzzlePrefab) : Burst(ref rifleMuzzle, rifleMuzzlePrefab),
                        barrel, hit, 1f);
                    Muzzle(Burst(ref shells, shellPrefab), barrel, hit, 1f);
                }
                ShowShot(flame ? barrel : muzzle, hit, flame);
                if (shooter.Turret && shooter.Style == TurretStyle.Twin)
                {
                    Vector3 second = barrel + Vector3.up * 0.15f;
                    Muzzle(Burst(ref turretMuzzle, turretMuzzlePrefab), second, hit, 1f);
                    ShowShot(second, hit + Random.insideUnitSphere * 0.2f, false); // второй ствол
                }
                ShotsFired++;
                // Огнемёт по зомби — почти наверняка, по рейдерам (держат дистанцию) — хуже; миниган — наоборот
                float chance = killChance;
                if (flame)
                {
                    chance = raidMode ? killChance * 0.5f : 0.6f;
                }
                else if (shooter.Turret && shooter.Style == TurretStyle.Minigun)
                {
                    chance = raidMode ? 0.35f : killChance * 0.6f; // часто и много, но вразброс
                }
                Struck(shooter, target, muzzle, hit, chance, flame);
            }
        }

        private const float TurnAhead = 0.35f; // за столько секунд до выстрела житель начинает поворачиваться к цели
        private const float TurnSpeed = 400f;

        /// <summary>
        /// Житель с ружьём весь бой держит его у плеча и заранее поворачивается к цели: выстрел приходит в своё время,
        /// ждать, пока он вскинет оружие, не нужно.
        /// </summary>
        private void HoldReady(Shooter shooter, ResidentFigure figure)
        {
            figure.Aim();
            float left = shooter.NextShot - Time.time;
            Zombie target = left > 0f && left < TurnAhead ? NearestTarget(shooter.Source.position, shootRange) : null;
            Vector3 look = target != null ? Flat(target.Go.transform.position - shooter.Source.position) : Vector3.zero;
            if (look.sqrMagnitude > 0.01f)
            {
                shooter.Source.rotation = Quaternion.RotateTowards(shooter.Source.rotation, Quaternion.LookRotation(look),
                    TurnSpeed * Time.deltaTime);
            }
        }

        /// <summary>Пуля дошла: убит или только ранен.</summary>
        private void Struck(Shooter shooter, Zombie target, Vector3 muzzle, Vector3 hit, float chance, bool flame)
        {
            if (target.Live != null)
            {
                // Орда настоящая: урон за выстрел — столько, чтобы за секунду набегало положенное
                CampHit(target, shooter.DamagePerSecond * Mathf.Max(0.05f, shooter.NextShot - Time.time));
                return;
            }
            if (Random.value < chance)
            {
                Die(target, hit, hit - muzzle, flame);
                return;
            }
            target.Go.transform.position += Flat(target.Go.transform.position - muzzle).normalized * 0.2f; // отбросило
            if (target.Figure != null)
            {
                target.Figure.Flinch();
            }
            if (flame)
            {
                Burn(target); // подожгли, но ещё идёт — горит на ходу
            }
            else
            {
                Blood(hit, hit - muzzle); // ранен
            }
        }

        private const float SniperSwing = 1.2f; // за столько секунд до выстрела переводит прицел на новую цель

        /// <summary>Снайпер на вышке: выбирает цель, ведёт её прицелом и стреляет, когда навёлся.</summary>
        private void SniperShoot(Shooter shooter)
        {
            Zombie target = shooter.Target;
            Vector3 from = shooter.Source.position;
            if (target != null && target.State == ZState.Dying && target.Go != null && shooter.NextShot - Time.time > SniperSwing)
            {
                sniper.Aim(target.Go.transform.position + Vector3.up * 0.6f); // смотрит, как цель падает, потом ищет следующую
                return;
            }
            if (target == null || target.Go == null || target.State == ZState.Dying ||
                Flat(target.Go.transform.position - from).sqrMagnitude > sniperRange * sniperRange)
            {
                target = shooter.Target = NearestTarget(from, sniperRange);
            }
            if (target == null)
            {
                return;
            }
            Vector3 chest = target.Go.transform.position + Vector3.up * 1.1f;
            if (!sniper.Aim(chest) || Time.time < shooter.NextShot)
            {
                return;
            }
            shooter.NextShot = Time.time + Random.Range(sniperPause.x, sniperPause.y);
            Vector3 hit = chest + Random.insideUnitSphere * 0.12f;
            Vector3 barrel = sniper.Barrel;
            sniper.Fire();
            Muzzle(Burst(ref rifleMuzzle, rifleMuzzlePrefab), barrel, hit, 1.2f);
            Muzzle(Burst(ref shells, shellPrefab), barrel, hit, 1f);
            ShowShot(barrel, hit);
            ShotsFired++;
            Struck(shooter, target, barrel, hit, sniperHit, false);
        }

        /// <summary>Пауза между выстрелами: охранник — редко, турель — очередью, миниган — сплошным огнём.</summary>
        private static float ShotInterval(Shooter shooter)
        {
            if (!shooter.Turret)
            {
                return Random.Range(0.8f, 1.7f);
            }
            switch (shooter.Style)
            {
                case TurretStyle.Twin: return Random.Range(0.2f, 0.4f);
                case TurretStyle.Minigun: return Random.Range(0.06f, 0.1f);
                case TurretStyle.Flamethrower: return Random.Range(0.12f, 0.2f);
                default: return Random.Range(0.25f, 0.5f);
            }
        }

        private Zombie NearestTarget(Vector3 from, float range)
        {
            Zombie best = null;
            float bestDistance = range * range;
            foreach (Zombie z in zombies)
            {
                if (z.State == ZState.Dying || z.Timer > 0f && z.State == ZState.Walking)
                {
                    continue;
                }
                float d = (Flat(z.Go.transform.position) - Flat(from)).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = z;
                }
            }
            return best;
        }

        private void ShowShot(Vector3 from, Vector3 to, bool flame = false)
        {
            // Струя огнемёта напарника (клубы огня, сердцевина, искры, дым, свет у сопла); нет эффекта — старая линия
            if (flame && EffectPool.FlameShot(from, to))
            {
                return;
            }
            int index = flashes.FindIndex(f => Time.time >= f.until);
            LineRenderer line;
            Light light;
            if (index >= 0)
            {
                (line, light, _) = flashes[index];
            }
            else
            {
                var go = new GameObject("Shot");
                go.transform.SetParent(transform, false);
                line = go.AddComponent<LineRenderer>();
                line.positionCount = 2;
                line.widthMultiplier = 0.05f;
                line.sharedMaterial = tracerMaterial;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.8f, 0.4f);
                light.range = 5f;
                light.intensity = 4f;
                flashes.Add((line, light, 0f));
                index = flashes.Count - 1;
            }
            // Огнемёт — толстая оранжевая струя и рыжий свет, остальные — тонкий трассер
            line.sharedMaterial = flame && flameMaterial != null ? flameMaterial : tracerMaterial;
            line.widthMultiplier = flame ? 0.35f : 0.05f;
            light.color = flame ? new Color(1f, 0.5f, 0.15f) : new Color(1f, 0.8f, 0.4f);
            light.range = flame ? 8f : 5f;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.enabled = true;
            light.transform.position = from;
            light.enabled = true;
            flashes[index] = (line, light, Time.time + (flame ? 0.15f : 0.07f));
        }

        // ---------- Эффекты ----------

        private EffectBurst Burst(ref EffectBurst instance, EffectBurst prefab)
        {
            if (instance == null && prefab != null)
            {
                instance = Instantiate(prefab, transform);
                instance.name = prefab.name + " (battle)";
            }
            return instance;
        }

        private static void Muzzle(EffectBurst burst, Vector3 from, Vector3 to, float scale)
        {
            Vector3 dir = to - from;
            if (burst != null && dir.sqrMagnitude > 0.001f)
            {
                burst.Fire(from, Quaternion.LookRotation(dir), scale);
            }
        }

        /// <summary>Поджечь фигуру (один огонь на тело); изредка под ней — горящая лужа с гарью.</summary>
        private void Burn(Zombie z)
        {
            if (z?.Go == null)
            {
                return;
            }
            if (z.Fire == null && BurningBodies < maxBurningBodies)
            {
                z.Fire = FireArea.SpawnOnBody(z.Go.transform, 1f);
            }
            if (Time.time >= nextGroundFire)
            {
                nextGroundFire = Time.time + groundFireCooldown;
                FireArea.SpawnGround(z.Go.transform.position, 0.9f, 4f);
            }
        }

        /// <summary>Брызги крови по ходу пули и пятна на земле (не чаще 10 раз в секунду на весь бой).</summary>
        private void Blood(Vector3 point, Vector3 direction)
        {
            if (bloodPrefab == null || Time.time < nextBlood)
            {
                return;
            }
            nextBlood = Time.time + 0.1f;
            direction.y = 0f;
            GameObject fx = Instantiate(bloodPrefab, point,
                direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : Quaternion.identity);
            Transform splat = fx.transform.Find("Splat");
            if (splat != null)
            {
                splat.position = new Vector3(point.x, 0.03f, point.z);
                splat.rotation = Quaternion.identity;
            }
            foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
            {
                ps.Play(false);
            }
            Destroy(fx, 6f);
        }

        // ---------- Гранаты и Молотовы рейдеров ----------

        /// <summary>Рейдер бросает гранату или Молотов в ограду: дуга 0.9 с, потом взрыв или лужа огня.</summary>
        private void ThrowAtFence(Zombie z, Vector3 from)
        {
            Vector3 outward = Flat(z.Go.transform.position).normalized;
            Vector3 to = FencePoint(outward) - outward * Random.Range(0.3f, 1.5f) +
                         Vector3.Cross(Vector3.up, outward) * Random.Range(-1.5f, 1.5f);
            var go = new GameObject("RaiderThrow");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.widthMultiplier = 0.12f;
            line.sharedMaterial = flameMaterial != null ? flameMaterial : tracerMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bool molotov = Random.value < 0.5f;
            throws.Add(new Throw { Line = line, From = from, To = to, Start = Time.time, Duration = 0.9f, Molotov = molotov });
            RaiderThrows++;
        }

        private void UpdateThrows()
        {
            for (int i = throws.Count - 1; i >= 0; i--)
            {
                Throw thrown = throws[i];
                float k = (Time.time - thrown.Start) / thrown.Duration;
                if (k < 1f)
                {
                    // Дуга: горящий фитиль / тряпка — короткая светящаяся черта вдоль полёта
                    thrown.Line.SetPosition(0, Arc(thrown, Mathf.Max(0f, k - 0.06f)));
                    thrown.Line.SetPosition(1, Arc(thrown, k));
                    continue;
                }
                Vector3 at = thrown.To;
                if (thrown.Hole != null)
                {
                    fence.Blast(thrown.Hole);
                }
                if (thrown.Molotov)
                {
                    FireArea.SpawnGround(at, 1.4f, 5f); // Молотов: лужа огня у ограды, гаснет и оставляет гарь
                }
                else if (!EffectPool.Explosion(at + Vector3.up * 0.3f, 2.5f))
                {
                    EffectPool.Impact(at + Vector3.up * 0.5f, Vector3.up, null); // нет эффекта взрыва — хотя бы искры
                }
                HitFence(Flat(at));
                Destroy(thrown.Line.gameObject);
                throws.RemoveAt(i);
            }
        }

        private static Vector3 Arc(Throw thrown, float k)
        {
            Vector3 p = Vector3.Lerp(thrown.From, thrown.To, k);
            p.y += Mathf.Sin(k * Mathf.PI) * 3f;
            return p;
        }

        private void UpdateFlashes()
        {
            foreach (var flash in flashes)
            {
                if (Time.time >= flash.until && flash.line.enabled)
                {
                    flash.line.enabled = false;
                    flash.light.enabled = false;
                }
            }
        }

        // ---------- Реплики ----------

        private void Chatter()
        {
            if (Time.time < nextLine)
            {
                return;
            }
            nextLine = Time.time + Random.Range(5f, 9f);
            IReadOnlyList<string> keys = raidMode ? raiders.BattleKeys : attacks.BattleKeys;
            if (keys.Count > 0)
            {
                SayBattleLine(keys[Random.Range(0, keys.Count)]);
            }
        }

        private void SayBattleLine(string key)
        {
            if (life == null)
            {
                return;
            }
            List<SurvivorState> onPost = camp.Guards.FindAll(g => life.GuardOnPost(g) != null);
            if (onPost.Count > 0)
            {
                life.SayLine(onPost[Random.Range(0, onPost.Count)], key);
            }
        }

        /// <summary>Наружу поперёк ограды в этой точке (ограда — квадрат).</summary>
        private static Vector3 Facing(Vector3 point) => Mathf.Abs(point.x) > Mathf.Abs(point.z)
            ? new Vector3(Mathf.Sign(point.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(point.z));

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

#if UNITY_EDITOR
        public void SetupInEditor(NightAttackController controller, CampController campController, CampLife campLife,
            GameObject template, Material tracer, float fence)
        {
            attacks = controller;
            camp = campController;
            life = campLife;
            zombieTemplate = template;
            tracerMaterial = tracer;
            fenceHalf = fence;
        }

        public void SetSniperInEditor(TowerSniper towerSniper) => sniper = towerSniper;

        public void SetFlameMaterialInEditor(Material flame) => flameMaterial = flame;

        public void SetEffectsInEditor(EffectBurst turretMuzzle, EffectBurst rifleMuzzle, EffectBurst shell, GameObject blood)
        {
            turretMuzzlePrefab = turretMuzzle;
            rifleMuzzlePrefab = rifleMuzzle;
            shellPrefab = shell;
            bloodPrefab = blood;
        }

        public void SetupRaidInEditor(RaiderController raiderController, GameObject template)
        {
            raiders = raiderController;
            raiderTemplate = template;
        }

        public void SetHordeModelsInEditor(HordeFigure.Look[] models) => hordeModels = models;

        public void SetRaiderModelsInEditor(params RaiderData[] models) => raiderModels = models;
#endif
    }
}
