using System.Collections.Generic;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Жизнь лагеря: каждый выживший — фигура на базе. Днём работник занят у своей постройки (CampLife.Work.cs), без работы — бродит по двору;
    /// вечером (DayCycle) все идут к своему жилью и ложатся на кровать в комнате (LivingRooms), утром выходят.
    /// Работники одной постройки болтают (реплики — SurvivorChatter), спящие бормочут, когда герой у них в комнате.
    /// Ходят по навигационной сетке, которая строится в игре по коллайдерам базы (и перестраивается после стройки).
    /// </summary>
    [DefaultExecutionOrder(30)] // после CampController, SurvivorController, LivingRooms
    public partial class CampLife : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private SurvivorController survivors;
        [SerializeField] private DayCycle dayCycle;
        [SerializeField] private LivingRooms rooms;
        [SerializeField] private SpeechBubbles bubbles;
        [SerializeField] private SurvivorChatter chatter;
        [Tooltip("Неактивная фигура выжившего (капсула без коллайдера)")]
        [SerializeField] private GameObject figureTemplate;
        [Tooltip("3D-модель деда вместо капсулы; пусто — капсула")]
        [SerializeField] private CharacterSkin grandpaSkin;
        [Tooltip("3D-модели остальных выживших; пусто — капсулы")]
        [SerializeField] private SurvivorLooks looks;
        [Tooltip("Посты охраны у ограды (порядок = номер охранника); у поста может быть свет — горит ночью")]
        [SerializeField] private Transform[] guardPosts;

        [Header("Движение")]
        [SerializeField] private float walkSpeed = 2.2f;
        [SerializeField] private float thinkInterval = 0.4f;
        [Tooltip("Двор для прогулок (XZ), безработные бродят тут")]
        [SerializeField] private Vector2 yardMin = new Vector2(-13f, -13f);
        [SerializeField] private Vector2 yardMax = new Vector2(13f, 13f);
        [Tooltip("Где строить навигационную сетку (база)")]
        [SerializeField] private Vector3 navCenter = new Vector3(0f, 1f, 0f);
        [SerializeField] private Vector3 navSize = new Vector3(40f, 8f, 40f);
        [Tooltip("Откуда приходят новенькие (у ворот, внутри ограды)")]
        [SerializeField] private Vector3 gatePoint = new Vector3(0f, 0f, -13f);

        private enum Activity
        {
            Walking,
            Working,
            Idle,
            Asleep,
            /// <summary>На вылазке — фигуры на базе нет.</summary>
            Away,
        }

        private class Figure
        {
            public SurvivorState Survivor;
            public GameObject Go;
            public NavMeshAgent Agent;
            /// <summary>3D-модель; null — капсула.</summary>
            public ResidentFigure Look;
            public Activity Activity;
            public Vector3 Target;
            public string TargetLotId;
            public float NextWander;
            public float NextMumble;
            /// <summary>Рабочее место, которое за ним сейчас (идёт туда или уже там); null — нет.</summary>
            public WorkRoute Route;
            /// <summary>Он внутри участка, у рабочего места: ходит сам, без сетки.</summary>
            public WorkRoute Inside;
            public int Step;
            public bool Leaving;
            public float NextShift;
            public bool Resting;
        }

        private readonly List<Figure> figures = new List<Figure>();
        private readonly Dictionary<string, float> nextChat = new Dictionary<string, float>();
        private readonly List<(float at, Figure who, string key)> pendingReplies = new List<(float, Figure, string)>();
        private MaterialPropertyBlock block;
        private NavMeshData navData;
        private NavMeshDataInstance navInstance;
        private bool navDirty = true;
        private float navRebuildAt;
        private float nextThink;
        private GameSession session;

        public int FigureCount => figures.Count;

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (survivors == null)
            {
                survivors = FindAnyObjectByType<SurvivorController>();
            }
            if (dayCycle == null)
            {
                dayCycle = FindAnyObjectByType<DayCycle>();
            }
            if (rooms == null)
            {
                rooms = FindAnyObjectByType<LivingRooms>();
            }
            if (bubbles == null)
            {
                bubbles = FindAnyObjectByType<SpeechBubbles>();
            }
            if (figureTemplate != null)
            {
                figureTemplate.SetActive(false);
            }
        }

        private void OnEnable()
        {
            session = GameSession.Instance;
            session.SurvivorsChanged += OnSurvivorsChanged;
            if (camp != null)
            {
                camp.LotChanged += OnLotChanged;
                camp.YardChanged += OnYardChanged;
            }
            if (rooms != null)
            {
                rooms.RoomsChanged += OnRoomsChanged;
            }
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.SurvivorsChanged -= OnSurvivorsChanged;
            }
            if (camp != null)
            {
                camp.LotChanged -= OnLotChanged;
                camp.YardChanged -= OnYardChanged;
            }
            if (rooms != null)
            {
                rooms.RoomsChanged -= OnRoomsChanged;
            }
        }

        private void OnDestroy()
        {
            if (navInstance.valid)
            {
                navInstance.Remove();
            }
        }

        private void Start()
        {
            BuildNavMesh();
            SyncFigures();
            SnapAll();
        }

        private void OnSurvivorsChanged()
        {
            SyncFigures();
            foreach (Figure figure in figures)
            {
                ShowWeapon(figure);
            }
        }

        private void SetPostLights(bool on)
        {
            if (guardPosts == null)
            {
                return;
            }
            foreach (Transform post in guardPosts)
            {
                Light light = post != null ? post.GetComponentInChildren<Light>(true) : null;
                if (light != null && light.enabled != on)
                {
                    light.enabled = on;
                }
            }
        }

        /// <summary>Вид 3D-модели по тому, чем житель занят.</summary>
        private void ShowLook(Figure figure)
        {
            if (figure.Look != null && figure.Activity != Activity.Away)
            {
                figure.Look.Show(figure.Activity == Activity.Asleep,
                    figure.Activity == Activity.Working && figure.Survivor.IsGuard,
                    camp != null && camp.HasWeapon(figure.Survivor), PoseOf(figure));
            }
        }

        /// <summary>Оружие в руках фигуры (ребёнок «Gun» образца) — если выдано.</summary>
        private void ShowWeapon(Figure figure)
        {
            Transform gun = figure.Go.transform.Find("Gun");
            if (gun != null)
            {
                gun.gameObject.SetActive(camp != null && camp.HasWeapon(figure.Survivor));
            }
        }

        private void OnLotChanged(BuildingLot lot)
        {
            // Стройка поменяла препятствия — пересобрать сетку чуть позже (несколько изменений подряд — один раз)
            navDirty = true;
            navRebuildAt = Time.unscaledTime + 0.5f;
        }

        /// <summary>Постройку поставили или передвинули: кто работал внутри — выходит, кто стоял на этом месте — отходит в сторону.</summary>
        private void OnYardChanged()
        {
            if (!navInstance.valid)
            {
                return; // база ещё загружается, жители не расставлены
            }
            Physics.SyncTransforms();
            BuildNavMesh();
            foreach (Figure figure in figures)
            {
                if (figure.Activity == Activity.Away || figure.Activity == Activity.Asleep)
                {
                    continue;
                }
                Vector3 at = figure.Go.transform.position;
                WorkRoute route = figure.Inside;
                BuildingLot work = route != null ? camp.GetLot(route.LotId) : null;
                if (route != null && (work == null || !StillThere(work, route)))
                {
                    figure.Route = null;
                    Free(figure, work != null ? CampController.RectOf(work) : default, at);
                    continue;
                }
                foreach (BuildingLot lot in camp.Lots)
                {
                    if (route == null && CampController.IsYardLot(lot) && CampController.RectOf(lot).Contains(new Vector2(at.x, at.z)))
                    {
                        Free(figure, CampController.RectOf(lot), at);
                        break;
                    }
                }
            }
        }

        /// <summary>Поставить жителя на свободную землю у ближайшего края прямоугольника.</summary>
        private void Free(Figure figure, Rect rect, Vector3 at)
        {
            const float gap = 0.5f;
            Vector3 best = at;
            float nearest = float.MaxValue;
            foreach (Vector3 side in new[]
                     {
                         new Vector3(rect.xMin - gap, 0f, at.z), new Vector3(rect.xMax + gap, 0f, at.z),
                         new Vector3(at.x, 0f, rect.yMin - gap), new Vector3(at.x, 0f, rect.yMax + gap),
                     })
            {
                float distance = (new Vector2(side.x, side.z) - new Vector2(at.x, at.z)).sqrMagnitude;
                if (rect.width > 0f && rect.Contains(new Vector2(at.x, at.z)) && distance < nearest)
                {
                    nearest = distance;
                    best = side;
                }
            }
            best.y = 0f;
            StandUp(figure, best);
            figure.Target = Vector3.zero;
            figure.Activity = Activity.Walking;
        }

        private void OnRoomsChanged()
        {
            // Кровати могли сдвинуться — спящих перекладываем
            foreach (Figure figure in figures)
            {
                if (figure.Activity == Activity.Asleep)
                {
                    LieDown(figure);
                }
            }
        }

        private void Update()
        {
            if (navDirty && !KeepNavMesh && Time.unscaledTime >= navRebuildAt)
            {
                BuildNavMesh();
            }
            if (Time.unscaledTime >= nextThink)
            {
                nextThink = Time.unscaledTime + thinkInterval;
                foreach (Figure figure in figures)
                {
                    Think(figure);
                }
                SetPostLights(IsNight);
            }
            foreach (Figure figure in figures)
            {
                Move(figure);
                ShowLook(figure);
            }
            UpdateChatter();
        }

        // ---------- Фигуры ----------

        /// <summary>Фигуры = выжившие в лагере (пришёл — появился, ушёл — пропал).</summary>
        public void SyncFigures()
        {
            if (figureTemplate == null || session == null)
            {
                return;
            }
            List<SurvivorState> list = session.Camp.survivors;
            for (int i = figures.Count - 1; i >= 0; i--)
            {
                if (!list.Contains(figures[i].Survivor))
                {
                    Destroy(figures[i].Go);
                    figures.RemoveAt(i);
                }
            }
            foreach (SurvivorState survivor in list)
            {
                if (figures.Exists(f => f.Survivor == survivor))
                {
                    continue;
                }
                GameObject go = Instantiate(figureTemplate, figureTemplate.transform.parent);
                go.name = "Survivor_" + survivor.name;
                go.SetActive(true);
                Tint(go, survivor);
                var figure = new Figure { Survivor = survivor, Go = go };
                figure.Look = ResidentFigure.Attach(go,
                    survivor.IsGrandpa ? grandpaSkin : looks != null ? looks.SkinFor(survivor) : null,
                    !survivor.IsGrandpa && looks != null && looks.IsFighter(survivor));
                if (!survivor.IsGrandpa && looks != null)
                {
                    looks.Dress(figure.Look, survivor);
                }
                figures.Add(figure);
                ShowWeapon(figure);
                // Новенький входит через ворота и идёт по своим делам (при входе на базу SnapAll расставит сразу)
                Place(figure, gatePoint);
            }
        }

        /// <summary>Сразу расставить всех по местам (вход на базу, отладочная перемотка времени).</summary>
        public void SnapAll()
        {
            foreach (Figure figure in figures)
            {
                Plan plan = PlanFor(figure);
                if (plan.Away)
                {
                    Hide(figure);
                }
                else if (plan.Sleep)
                {
                    Show(figure);
                    LieDown(figure);
                }
                else
                {
                    Show(figure);
                    StandUp(figure, plan.Point);
                    figure.Activity = plan.Working ? Activity.Working : Activity.Idle;
                    figure.Target = plan.Point;
                    figure.TargetLotId = plan.LotId;
                    if (plan.Route != null)
                    {
                        Enter(figure, plan.Route, true);
                    }
                    else if (plan.Working)
                    {
                        Face(figure, plan.Face);
                    }
                }
            }
        }

        private struct Plan
        {
            public bool Sleep;
            public bool Away;
            public bool Working;
            public Vector3 Point;
            public string LotId;
            public Vector3 Face;
            /// <summary>Рабочее место внутри участка; null — просто стоит у края.</summary>
            public WorkRoute Route;
        }

        /// <summary>Префикс «места работы» охранника: post:номер.</summary>
        private const string PostPrefix = "post:";

        /// <summary>Здесь ночует Нора.</summary>
        private const string WorkshopId = "workshop";

        private bool IsNight => dayCycle != null && dayCycle.IsNight;

        /// <summary>Где выжившему надо быть сейчас.</summary>
        private Plan PlanFor(Figure figure)
        {
            WorkRoute last = figure.Route;
            figure.Route = null;
            Plan plan = PlanFor(figure, last);
            figure.Route = plan.Route;
            return plan;
        }

        private Plan PlanFor(Figure figure, WorkRoute last)
        {
            BuildingLot home = HomeOf(figure);
            if (figure.Survivor.IsAway)
            {
                return new Plan { Away = true, Point = gatePoint };
            }
            // Раненый лежит в кровати и днём, и ночью
            if (figure.Survivor.IsInjuredNow && home != null)
            {
                return new Plan { Sleep = true, Point = rooms.DoorOutside(home), LotId = home.Id };
            }
            bool guard = figure.Survivor.IsGuard;
            // Охрана наоборот: спит днём, ночью на посту; днём бой (налёт рейдеров, 9.2) — тоже на пост
            bool sleepTime = guard ? !IsNight && !BattleMode : IsNight;
            if (sleepTime && home != null)
            {
                return new Plan { Sleep = true, Point = rooms.DoorOutside(home), LotId = home.Id };
            }
            if (guard && guardPosts != null && guardPosts.Length > 0)
            {
                int index = Mathf.Max(0, camp.Guards.IndexOf(figure.Survivor)) % guardPosts.Length;
                Transform post = guardPosts[index];
                return new Plan
                {
                    Working = true, Point = new Vector3(post.position.x, 0f, post.position.z), LotId = PostPrefix + index,
                    Face = post.position + post.forward * 5f, // смотрит за ограду
                };
            }
            // Управляющий днём у дома деда
            string lotId = figure.Survivor.IsManager ? ManagerLotId : figure.Survivor.WorkLotId;
            BuildingLot lot = lotId != null ? camp.GetLot(lotId) : null;
            if (lot != null && !lot.IsEmpty)
            {
                WorkRoute route = RouteTo(lot, figure, true, last);
                return new Plan
                {
                    Working = true, Point = route != null ? route.Way[0] : WorkSpot(lot, figure), LotId = lotId,
                    Face = lot.Center, Route = route,
                };
            }
            WorkRoute own = OwnWork(figure, last);
            if (own != null)
            {
                return new Plan { Working = true, Point = own.Way[0], LotId = own.LotId, Route = own };
            }
            return new Plan { Point = figure.Activity == Activity.Asleep || figure.Target == Vector3.zero
                ? RandomYardPoint() : figure.Target };
        }

        private string ManagerLotId
        {
            get
            {
                BuildingLot house = LotWith(CampController.HouseId);
                return house != null ? house.Id : null;
            }
        }

        private BuildingLot LotWith(string buildingId)
        {
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot != null && !lot.IsEmpty && lot.Building.id == buildingId)
                {
                    return lot;
                }
            }
            return null;
        }

        /// <summary>Кровать жильца. Дед и Нора кроватей не занимают (как в <see cref="CampState.SurvivorsInBeds"/>): у них — пусто.</summary>
        private BedSlot BedOf(Figure figure)
        {
            if (figure.Survivor.StaysHome)
            {
                return default;
            }
            int index = 0;
            foreach (SurvivorState other in session.Camp.survivors)
            {
                if (other == figure.Survivor)
                {
                    IReadOnlyList<BedSlot> beds = rooms != null ? rooms.BedSlots : null;
                    return beds != null && index < beds.Count ? beds[index] : default;
                }
                if (other != null && !other.StaysHome)
                {
                    index++;
                }
            }
            return default;
        }

        /// <summary>Где он ночует: жильё с его кроватью; Нора — в Мастерской, дед — в своём доме. null — негде.</summary>
        private BuildingLot HomeOf(Figure figure)
        {
            if (!figure.Survivor.StaysHome || rooms == null)
            {
                return BedOf(figure).Lot;
            }
            BuildingLot workshop = figure.Survivor.IsNora ? LotWith(WorkshopId) : null;
            return workshop != null ? workshop : LotWith(CampController.HouseId);
        }

        private void Think(Figure figure)
        {
            Plan plan = PlanFor(figure);
            if (figure.Inside != null)
            {
                ThinkInside(figure, plan.Route);
                return;
            }
            if (plan.Away)
            {
                // Уходит на вылазку: из жилья — к воротам, за ворота
                if (figure.Activity == Activity.Away)
                {
                    return;
                }
                if (figure.Activity == Activity.Asleep)
                {
                    BedSlot from = BedOf(figure);
                    StandUp(figure, from.Lot != null ? rooms.DoorOutside(from.Lot) : gatePoint);
                }
                if (Arrived(figure, gatePoint))
                {
                    Hide(figure);
                }
                else
                {
                    GoTo(figure, gatePoint, Activity.Walking, null);
                }
                return;
            }
            if (figure.Activity == Activity.Away)
            {
                // Вернулся с вылазки — входит через ворота
                Show(figure);
                StandUp(figure, gatePoint);
                figure.Activity = Activity.Walking;
            }
            if (plan.Sleep)
            {
                if (figure.Activity == Activity.Asleep)
                {
                    return;
                }
                // Идёт к своему жилью; дошёл — внутрь, на кровать
                if (Arrived(figure, plan.Point))
                {
                    LieDown(figure);
                }
                else
                {
                    GoTo(figure, plan.Point, Activity.Walking, plan.LotId);
                }
                return;
            }
            if (figure.Activity == Activity.Asleep)
            {
                // Утро: выходит из жилья
                BuildingLot home = HomeOf(figure);
                Show(figure);
                StandUp(figure, home != null ? rooms.DoorOutside(home) : RandomYardPoint());
                figure.Activity = Activity.Walking;
            }
            if (plan.Working)
            {
                if (plan.Route != null && Arrived(figure, plan.Point))
                {
                    Enter(figure, plan.Route, false);
                }
                else if (Arrived(figure, plan.Point))
                {
                    if (figure.Activity != Activity.Working)
                    {
                        figure.Activity = Activity.Working;
                        Face(figure, plan.Face);
                    }
                }
                else
                {
                    GoTo(figure, plan.Point, Activity.Walking, plan.LotId);
                }
                return;
            }
            // Без работы: бродит по двору
            if (Time.unscaledTime >= figure.NextWander || figure.Activity == Activity.Working)
            {
                figure.NextWander = Time.unscaledTime + Random.Range(5f, 11f);
                GoTo(figure, RandomYardPoint(), Activity.Walking, null);
            }
            else if (Arrived(figure, figure.Target))
            {
                figure.Activity = Activity.Idle;
            }
        }

        /// <summary>Место у постройки: на краю участка со стороны двора, работники — рядом друг с другом.</summary>
        private Vector3 WorkSpot(BuildingLot lot, Figure figure)
        {
            List<SurvivorState> workers = camp.WorkersOf(lot);
            int index = Mathf.Max(0, workers.IndexOf(figure.Survivor));
            Vector3 door = rooms != null ? rooms.DoorOutside(lot) : lot.Center;
            Vector3 along = Mathf.Abs(door.x - lot.Center.x) > Mathf.Abs(door.z - lot.Center.z) ? Vector3.forward : Vector3.right;
            float offset = (index - (workers.Count - 1) * 0.5f) * 1.1f;
            return door + along * offset;
        }

        private Vector3 RandomYardPoint()
        {
            for (int i = 0; i < 8; i++)
            {
                var point = new Vector3(Random.Range(yardMin.x, yardMax.x), 0f, Random.Range(yardMin.y, yardMax.y));
                if (NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }
            return new Vector3(0f, 0f, -6f);
        }

        // ---------- Движение ----------

        private void GoTo(Figure figure, Vector3 point, Activity activity, string lotId)
        {
            figure.Activity = activity;
            figure.TargetLotId = lotId;
            if ((figure.Target - point).sqrMagnitude < 0.01f && figure.Agent != null && figure.Agent.hasPath)
            {
                return;
            }
            figure.Target = point;
            if (figure.Agent != null && figure.Agent.enabled && figure.Agent.isOnNavMesh)
            {
                figure.Agent.SetDestination(point);
            }
        }

        private void Move(Figure figure)
        {
            if (figure.Inside != null)
            {
                WalkInside(figure);
                return;
            }
            if (figure.Activity == Activity.Asleep || figure.Activity == Activity.Away ||
                (figure.Agent != null && figure.Agent.enabled && figure.Agent.isOnNavMesh))
            {
                return;
            }
            // Без сетки — напрямик
            Vector3 position = figure.Go.transform.position;
            Vector3 target = new Vector3(figure.Target.x, position.y, figure.Target.z);
            figure.Go.transform.position = Vector3.MoveTowards(position, target, walkSpeed * Time.deltaTime);
        }

        private bool Arrived(Figure figure, Vector3 point)
        {
            Vector3 delta = figure.Go.transform.position - point;
            delta.y = 0f;
            return delta.magnitude < 0.7f;
        }

        private void Face(Figure figure, Vector3 point)
        {
            Vector3 dir = point - figure.Go.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                figure.Go.transform.rotation = Quaternion.LookRotation(dir);
            }
        }

        /// <summary>Поставить фигуру на землю в точку (включить ходьбу).</summary>
        private void Place(Figure figure, Vector3 ground)
        {
            StandUp(figure, ground);
            figure.Target = ground;
        }

        private void StandUp(Figure figure, Vector3 ground)
        {
            Transform t = figure.Go.transform;
            t.rotation = Quaternion.identity;
            figure.Inside = null;
            if (figure.Agent == null)
            {
                figure.Agent = figure.Go.GetComponent<NavMeshAgent>();
            }
            if (figure.Agent == null && navInstance.valid)
            {
                figure.Agent = figure.Go.AddComponent<NavMeshAgent>();
                figure.Agent.radius = 0.3f;
                figure.Agent.height = 2f;
                figure.Agent.baseOffset = 1f;
                figure.Agent.speed = walkSpeed;
                figure.Agent.angularSpeed = 540f;
                figure.Agent.acceleration = 12f;
                figure.Agent.stoppingDistance = 0.2f;
                figure.Agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            }
            if (figure.Agent != null)
            {
                figure.Agent.enabled = true;
                if (NavMesh.SamplePosition(ground, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                {
                    figure.Agent.Warp(hit.position);
                }
                else
                {
                    figure.Agent.enabled = false;
                    t.position = ground + Vector3.up;
                }
            }
            else
            {
                t.position = ground + Vector3.up;
            }
        }

        private void Hide(Figure figure)
        {
            figure.Go.SetActive(false);
            figure.Activity = Activity.Away;
            figure.Inside = null;
        }

        private void Show(Figure figure)
        {
            if (!figure.Go.activeSelf)
            {
                figure.Go.SetActive(true);
                ShowWeapon(figure);
            }
        }

        /// <summary>Лечь на свою кровать в комнате жилья. Нора и дед просто заходят к себе: до утра их не видно.</summary>
        private void LieDown(Figure figure)
        {
            if (figure.Survivor.StaysHome)
            {
                Hide(figure);
                figure.Activity = Activity.Asleep;
                return;
            }
            BedSlot bed = BedOf(figure);
            if (bed.Lot == null)
            {
                return;
            }
            if (figure.Agent != null)
            {
                figure.Agent.enabled = false;
            }
            figure.Inside = null;
            figure.Go.transform.SetPositionAndRotation(bed.Position, bed.Rotation);
            figure.Activity = Activity.Asleep;
            figure.NextMumble = Time.unscaledTime + Random.Range(1.5f, 5f);
        }

        // ---------- Сетка ----------

        private void BuildNavMesh()
        {
            navDirty = false;
            var bounds = new Bounds(navCenter, navSize);
            var sources = new List<NavMeshBuildSource>();
            // Герой (Ignore Raycast) — не препятствие
            int mask = ~(1 << 2);
            NavMeshBuilder.CollectSources(bounds, mask, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.3f;
            if (navData == null)
            {
                navData = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                navInstance = NavMesh.AddNavMeshData(navData);
            }
            else
            {
                NavMeshBuilder.UpdateNavMeshData(navData, settings, sources, bounds);
            }
        }

        // ---------- Разговоры ----------

        private void UpdateChatter()
        {
            if (chatter == null || bubbles == null)
            {
                return;
            }
            float now = Time.unscaledTime;
            // Ответы напарников
            for (int i = pendingReplies.Count - 1; i >= 0; i--)
            {
                if (now >= pendingReplies[i].at)
                {
                    var (_, who, key) = pendingReplies[i];
                    pendingReplies.RemoveAt(i);
                    if (who.Activity == Activity.Working)
                    {
                        Say(who, key, false);
                    }
                }
            }
            // Работники одной постройки
            var groups = new Dictionary<string, List<Figure>>();
            foreach (Figure figure in figures)
            {
                if (figure.Activity == Activity.Working && figure.TargetLotId != null)
                {
                    if (!groups.TryGetValue(figure.TargetLotId, out List<Figure> group))
                    {
                        groups[figure.TargetLotId] = group = new List<Figure>();
                    }
                    group.Add(figure);
                }
            }
            foreach (KeyValuePair<string, List<Figure>> pair in groups)
            {
                if (pair.Value.Count < 2)
                {
                    continue;
                }
                if (!nextChat.TryGetValue(pair.Key, out float at))
                {
                    nextChat[pair.Key] = now + Random.Range(1.5f, chatter.workInterval.x);
                    continue;
                }
                if (now >= at)
                {
                    ChatAt(pair.Value);
                    nextChat[pair.Key] = now + Random.Range(chatter.workInterval.x, chatter.workInterval.y);
                }
            }
            // Охрана на посту ночью иногда что-то говорит
            foreach (Figure figure in figures)
            {
                if (figure.Activity == Activity.Working && figure.TargetLotId != null &&
                    figure.TargetLotId.StartsWith(PostPrefix) && chatter.guardKeys.Count > 0 && !BattleMode)
                {
                    if (figure.NextMumble <= 0f)
                    {
                        figure.NextMumble = now + Random.Range(2f, chatter.guardInterval.x);
                    }
                    else if (now >= figure.NextMumble)
                    {
                        figure.NextMumble = now + Random.Range(chatter.guardInterval.x, chatter.guardInterval.y);
                        Say(figure, SurvivorChatter.Pick(chatter.guardKeys), false);
                    }
                }
            }

            // Спящие бормочут — только в комнате, где герой
            BuildingLot room = rooms != null ? rooms.InsideLot : null;
            if (room == null)
            {
                return;
            }
            foreach (Figure figure in figures)
            {
                if (figure.Activity == Activity.Asleep && BedOf(figure).Lot == room && now >= figure.NextMumble)
                {
                    figure.NextMumble = now + Random.Range(chatter.sleepInterval.x, chatter.sleepInterval.y);
                    Say(figure, SurvivorChatter.Pick(chatter.sleepKeys), true);
                }
            }
        }

        /// <summary>Кто-то из работников говорит; напарник, может быть, ответит.</summary>
        private void ChatAt(List<Figure> group)
        {
            Figure speaker = group[Random.Range(0, group.Count)];
            bool unhappy = survivors != null && survivors.IsUnhappy(speaker.Survivor) && chatter.unhappyKeys.Count > 0;
            string key = SurvivorChatter.Pick(unhappy && Random.value < 0.7f ? chatter.unhappyKeys : chatter.workKeys);
            Say(speaker, key, false);
            if (Random.value < chatter.replyChance)
            {
                Figure other = group[(group.IndexOf(speaker) + Random.Range(1, group.Count)) % group.Count];
                pendingReplies.Add((Time.unscaledTime + chatter.replyDelay, other, SurvivorChatter.Pick(chatter.replyKeys)));
            }
        }

        private void Say(Figure figure, string key, bool asleep)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }
            string text = Loc.Get(key);
            string line = asleep
                ? "<i>" + figure.Survivor.DisplayName + ": " + text + "</i>"
                : "<b>" + figure.Survivor.DisplayName + ":</b> " + text;
            bubbles.Say(figure.Go.transform, line, chatter.bubbleSeconds);
        }

        // ---------- Отладка и тесты ----------

        /// <summary>Отладка: сразу заговорить у постройки (если там двое и больше).</summary>
        public bool DebugChatNow(string lotId)
        {
            List<Figure> group = figures.FindAll(f => f.Activity == Activity.Working && f.TargetLotId == lotId);
            if (group.Count < 2 || chatter == null)
            {
                return false;
            }
            ChatAt(group);
            return true;
        }

        /// <summary>Отладка: спящие в комнате героя бормочут сейчас же.</summary>
        public void DebugMumbleNow()
        {
            foreach (Figure figure in figures)
            {
                figure.NextMumble = 0f;
            }
        }

        /// <summary>Идёт ночной бой (NightBattleView): охрана кричит свои реплики боя, а не обычные «на посту».</summary>
        public bool BattleMode { get; set; }

        /// <summary>Пока Вилли отбивает орду, ограда не мешает пулям (другой слой) — сетка собралась бы сквозь неё.</summary>
        public bool KeepNavMesh { get; set; }

        /// <summary>Охранник стоит на посту (ночью) — фигура для ночного боя; иначе null.</summary>
        public Transform GuardOnPost(SurvivorState survivor)
        {
            Figure figure = figures.Find(f => f.Survivor == survivor);
            return figure != null && survivor.IsGuard && figure.Activity == Activity.Working ? figure.Go.transform : null;
        }

        /// <summary>Сказать реплику (ключ Loc) от имени выжившего — пузырь над фигурой.</summary>
        public void SayLine(SurvivorState survivor, string key)
        {
            Figure figure = figures.Find(f => f.Survivor == survivor);
            if (figure != null && figure.Go.activeInHierarchy)
            {
                Say(figure, key, false);
            }
        }

        public string ActivityOf(SurvivorState survivor)
        {
            Figure figure = figures.Find(f => f.Survivor == survivor);
            return figure != null ? figure.Activity.ToString() : "None";
        }

        public Vector3 PositionOf(SurvivorState survivor)
        {
            Figure figure = figures.Find(f => f.Survivor == survivor);
            return figure != null ? figure.Go.transform.position : Vector3.zero;
        }

        private void Tint(GameObject go, SurvivorState survivor)
        {
            // Цвет одежды — по id, чтобы каждый был узнаваем
            int hash = (survivor.id ?? survivor.name).GetHashCode();
            Color color = Color.HSVToRGB(Mathf.Abs(hash % 360) / 360f, 0.45f, 0.8f);
            block ??= new MaterialPropertyBlock();
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name == "Gun")
                {
                    continue;
                }
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, SurvivorController survivorController, DayCycle cycle,
            LivingRooms livingRooms, SpeechBubbles speech, SurvivorChatter lines, GameObject template, Transform[] posts)
        {
            guardPosts = posts;
            camp = controller;
            survivors = survivorController;
            dayCycle = cycle;
            rooms = livingRooms;
            bubbles = speech;
            chatter = lines;
            figureTemplate = template;
        }

        public void SetGrandpaSkinInEditor(CharacterSkin skin) => grandpaSkin = skin;

        public void SetLooksInEditor(SurvivorLooks survivorLooks) => looks = survivorLooks;
#endif
    }
}
