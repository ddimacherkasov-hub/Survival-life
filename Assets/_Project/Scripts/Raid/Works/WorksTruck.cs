using System;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Грузовик роты: едет по своей дороге, только пока герой рядом. Дорога — точки для задней оси, углы скругляет сам. Героя и врагов
    /// отодвигает от бортов, на героя впереди не наезжает. Мотор слышат зомби и хватаются за борта («поручни», <see cref="Handles"/>):
    /// облепили — едет тише, облепили всерьёз — глохнет, и заводить его надо заново (<see cref="Stalled"/>). Сломать его нельзя. Где встать и когда ехать дальше, решает <see cref="WorksConvoy"/>.
    /// Модель и колёса собирает Survival Life → Models → Build Company Truck, на завод ставит генератор (<c>IndustrialConvoy.cs</c>).
    /// </summary>
    public class WorksTruck : MonoBehaviour
    {
        private const float Step = 0.25f;      // шаг точек дороги, м
        private const float Skin = 0.45f;      // столько места оставляем героям и врагам у борта
        private const float LookEvery = 0.25f;

        public enum State
        {
            /// <summary>Мотор выключен.</summary>
            Off,
            Driving,
            /// <summary>Герой отошёл или стоит под колёсами.</summary>
            Waiting,
            /// <summary>Доехал до места, где надо встать.</summary>
            Held,
            /// <summary>Заглох: облепили.</summary>
            Stalled,
            Arrived,
        }

        [Tooltip("Дорога задней оси")]
        [SerializeField] private Vector3[] route = new Vector3[0];
        [Tooltip("Радиус поворота, м")]
        [SerializeField] private float bend = 6.5f;
        [Tooltip("Где задняя ось, если смотреть от середины машины, м")]
        [SerializeField] private float axle = -1.8f;
        [SerializeField] private float speed = 1.7f, pickUp = 1.1f;
        [Tooltip("Дальше этого от борта герой — грузовик ждёт")]
        [SerializeField] private float follow = 8f;
        [Tooltip("Пол-размера кузова: ширина, высота, длина")]
        [SerializeField] private Vector3 half = new Vector3(1.5f, 1.7f, 3.6f);
        [Header("Враги у бортов")]
        [SerializeField] private float gripReach = 1.9f;
        [Tooltip("На сколько каждый замедляет")]
        [SerializeField] private float gripSlow = 0.12f;
        [Tooltip("Столько врагов и столько секунд — заглох")]
        [SerializeField] private int gripCount = 5;
        [SerializeField] private float gripSeconds = 1.6f;
        [Header("Мотор")]
        [SerializeField] private float noise = 26f, noiseEvery = 2.2f;
        [Header("Колёса: первые два рулят")]
        [SerializeField] private Transform[] wheels = new Transform[0];
        [SerializeField] private float wheelRadius = 0.63f;
        [Tooltip("Сколько первых колёс рулят: у броневика две оси")]
        [SerializeField] private int steering = 2;

        private readonly List<Vector3> road = new List<Vector3>();
        private readonly List<NavMeshAgent> near = new List<NavMeshAgent>();
        private Transform hero;
        private CharacterController heroBody;
        private float now, roll, steer, nextLook, nextNoise, gripSince;
        private bool engine, leaving;
        private float pace; // едет сам, с такой скоростью (броневик); 0 — грузовик
        private Transform handles;

        public State Now { get; private set; }
        /// <summary>Сколько проехал, м.</summary>
        public float Travelled { get; private set; }
        public float Length => Mathf.Max(0f, (road.Count - 1) * Step);
        /// <summary>Дальше не ехать, пока не разрешат.</summary>
        public float StopAt { get; set; } = float.MaxValue;
        /// <summary>Сколько врагов держится за борта.</summary>
        public int Grip { get; private set; }
        public float Speed => now;
        public bool Engine => engine;
        public float HeroAway => hero != null ? Away(hero.position) : float.MaxValue;

        public event Action Stalled, Arrived;
        /// <summary>Герой отошёл, и грузовик встал.</summary>
        public event Action LeftBehind;

        private void Awake()
        {
            BuildRoad();
            Place(0f);
        }

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                hero = player.transform;
                heroBody = player.GetComponent<CharacterController>();
            }
        }

        /// <summary>Завести (или завести снова).</summary>
        public void StartEngine()
        {
            if (!engine)
            {
                SoundPlayer.PlayAt("truck_start", transform.position);
            }
            engine = true;
            gripSince = 0f;
            Handles();
            Now = State.Driving;
        }

        /// <summary>
        /// За что хватаются зомби: они бьют ближайшего живого из наших, вот по бортам и стоят невидимые цели без урона. Появляются
        /// с мотором, то есть заведомо позже героя: боссы и зомби берут героем первого в списке. Рейдеров не занимают.
        /// </summary>
        private void Handles()
        {
            if (handles != null)
            {
                return;
            }
            handles = new GameObject("Handles").transform;
            handles.SetParent(transform, false);
            float side = half.x + 0.25f;
            foreach (Vector3 at in new[]
                     {
                         new Vector3(side, 1f, 2f), new Vector3(side, 1f, 0f), new Vector3(side, 1f, -2.2f), new Vector3(0f, 1f, -half.z - 0.25f),
                         new Vector3(-side, 1f, 2f), new Vector3(-side, 1f, 0f), new Vector3(-side, 1f, -2.2f),
                     })
            {
                var one = new GameObject("Handle");
                one.transform.SetParent(handles, false);
                one.transform.localPosition = at;
                var body = one.AddComponent<Health>();
                body.SetTeam(Team.Player);
                body.Untouchable = true;
            }
        }

        /// <summary>Заглох сейчас же: у открытых ворот его облепили.</summary>
        public void Choke()
        {
            engine = false;
            now = 0f;
            Now = State.Stalled;
            SoundPlayer.PlayAt("truck_stall", transform.position);
            Stalled?.Invoke();
        }

        /// <summary>Ворота открыты: уезжает сам, герой больше не нужен.</summary>
        public void Farewell()
        {
            leaving = true;
            handles.gameObject.SetActive(false);
            StopAt = float.MaxValue;
            StartEngine();
        }

        /// <summary>Броневик: едет сам по этим точкам и мягко встаёт в последней.</summary>
        public void Drive(Vector3[] points, float metersPerSecond, float loud)
        {
            route = points;
            pace = metersPerSecond;
            noise = loud;
            pickUp = 3.5f;
            leaving = true;
            now = pace;
            Travelled = 0f;
            BuildRoad();
            Place(0f);
            engine = true;
            Now = State.Driving;
        }

        /// <summary>На каком метре дороги ближайшая к этому месту точка (место — для задней оси).</summary>
        public float MetersAt(Vector3 place)
        {
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < road.Count; i++)
            {
                float far = (road[i] - place).sqrMagnitude;
                if (far < least)
                {
                    least = far;
                    best = i;
                }
            }
            return best * Step;
        }

        private void Update()
        {
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + LookEvery;
                LookAround();
            }
            State was = Now;
            Now = Decide();
            if (Now != was && Now == State.Waiting && HeroAway > follow)
            {
                LeftBehind?.Invoke();
            }
            float want = Now == State.Driving ? pace > 0f ? Mathf.Min(pace, 0.5f + Mathf.Sqrt(5f * (Length - Travelled))) : speed * (leaving ? 2.4f : Mathf.Max(0.25f, 1f - Grip * gripSlow)) : 0f;
            now = Mathf.MoveTowards(now, want, pickUp * (want < now ? 3f : 1f) * Time.deltaTime);
            if (now > 0f)
            {
                Travelled = Mathf.Min(Travelled + now * Time.deltaTime, Mathf.Min(StopAt, Length));
                Place(now * Time.deltaTime);
            }
            if (engine && Now != State.Arrived && Time.time >= nextNoise)
            {
                nextNoise = Time.time + noiseEvery;
                NoiseEvents.Emit(transform.position, noise);
            }
            if (Now == State.Arrived && was != State.Arrived)
            {
                engine = false;
                Arrived?.Invoke();
            }
        }

        private State Decide()
        {
            if (!engine || Now == State.Arrived)
            {
                return Now;
            }
            if (Travelled >= Length - 0.01f)
            {
                return State.Arrived;
            }
            if (Grip >= gripCount && Now != State.Held && !leaving)
            {
                gripSince += Time.deltaTime;
                if (gripSince >= gripSeconds)
                {
                    gripSince = 0f;
                    engine = false;
                    now = 0f;
                    SoundPlayer.PlayAt("truck_stall", transform.position);
                    Stalled?.Invoke();
                    return State.Stalled;
                }
            }
            else
            {
                gripSince = 0f;
            }
            if (Travelled >= StopAt - 0.01f)
            {
                return State.Held;
            }
            return (HeroAway > follow && !leaving) || HeroAhead() ? State.Waiting : State.Driving;
        }

        private bool HeroAhead()
        {
            if (hero == null)
            {
                return false;
            }
            Vector3 at = transform.InverseTransformPoint(hero.position);
            return Mathf.Abs(at.x) < half.x + Skin && at.z > half.z - 0.2f && at.z < half.z + 2f;
        }

        /// <summary>Сколько от этой точки до борта; внутри — 0.</summary>
        private float Away(Vector3 place)
        {
            Vector3 at = transform.InverseTransformPoint(place);
            float x = Mathf.Max(0f, Mathf.Abs(at.x) - half.x), z = Mathf.Max(0f, Mathf.Abs(at.z) - half.z);
            return Mathf.Sqrt(x * x + z * z);
        }

        private void LookAround()
        {
            near.Clear();
            Grip = 0;
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health one = all[i];
                if (one == null || !one.IsAlive || one.Team != Team.Enemy)
                {
                    continue;
                }
                float away = Away(one.transform.position);
                if (away > gripReach + 1f || !one.TryGetComponent(out NavMeshAgent agent))
                {
                    continue;
                }
                near.Add(agent);
                if (away <= gripReach && one.TryGetComponent(out ZombieAI _))
                {
                    Grip++;
                }
            }
        }

        private void LateUpdate()
        {
            if (heroBody != null && heroBody.enabled && Out(hero.position, out Vector3 push))
            {
                heroBody.Move(push);
            }
            for (int i = 0; i < near.Count; i++)
            {
                if (near[i] != null && near[i].enabled && near[i].isOnNavMesh && Out(near[i].transform.position, out push))
                {
                    near[i].Move(push);
                }
            }
        }

        /// <summary>Кто оказался в кузове — куда его вытолкнуть: к ближнему борту, из-под капота тоже вбок.</summary>
        private bool Out(Vector3 place, out Vector3 push)
        {
            push = default;
            Vector3 at = transform.InverseTransformPoint(place);
            float x = half.x + Skin - Mathf.Abs(at.x), z = half.z + Skin - Mathf.Abs(at.z);
            if (x <= 0f || z <= 0f)
            {
                return false;
            }
            bool back = at.z < 0f && z < x;
            push = transform.TransformDirection(back ? new Vector3(0f, 0f, -z) : new Vector3(at.x < 0f ? -x : x, 0f, 0f));
            push = Vector3.ClampMagnitude(push, 6f * Time.deltaTime);
            return true;
        }

        private void Place(float moved)
        {
            if (road.Count < 2)
            {
                return;
            }
            Vector3 here = At(Travelled), way = At(Travelled + Step) - At(Travelled - Step);
            Quaternion turn = Quaternion.LookRotation(way);
            transform.SetPositionAndRotation(here - turn * new Vector3(0f, 0f, axle), turn);
            if (moved <= 0f || wheels.Length == 0)
            {
                return;
            }
            Vector3 ahead = At(Travelled + 3f) - At(Travelled + 2.5f);
            steer = Mathf.MoveTowards(steer, Mathf.Clamp(Vector3.SignedAngle(way, ahead, Vector3.up) * 1.3f, -32f, 32f), 40f * Time.deltaTime);
            roll = Mathf.Repeat(roll + moved / wheelRadius * Mathf.Rad2Deg, 360f);
            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i].localRotation = Quaternion.Euler(0f, i < steering ? i < 2 ? steer : steer * 0.6f : 0f, 0f) * Quaternion.Euler(roll, 0f, 0f);
            }
        }

        /// <summary>Точка дороги; за её концами — прямо дальше.</summary>
        private Vector3 At(float meters)
        {
            float f = meters / Step;
            if (f <= 0f)
            {
                return road[0] + (road[0] - road[1]) * -f;
            }
            int last = road.Count - 1;
            if (f >= last)
            {
                return road[last] + (road[last] - road[last - 1]) * (f - last);
            }
            int i = (int)f;
            return Vector3.Lerp(road[i], road[i + 1], f - i);
        }

        private void BuildRoad()
        {
            road.Clear();
            if (route.Length < 2)
            {
                return;
            }
            // Ломаная со скруглёнными углами, потом ровные шаги
            var rough = new List<Vector3> { route[0] };
            for (int i = 1; i < route.Length - 1; i++)
            {
                Vector3 a = (route[i - 1] - route[i]).normalized, b = (route[i + 1] - route[i]).normalized;
                float corner = Vector3.Angle(a, b) * 0.5f * Mathf.Deg2Rad, room = Mathf.Min(Vector3.Distance(route[i - 1], route[i]), Vector3.Distance(route[i], route[i + 1]));
                float radius = Mathf.Min(bend, room * 0.48f * Mathf.Tan(corner)), cut = radius / Mathf.Tan(corner); // короткий отрезок — поворот круче
                Vector3 centre = route[i] + (a + b).normalized * (radius / Mathf.Sin(corner));
                Vector3 from = route[i] + a * cut - centre, to = route[i] + b * cut - centre;
                for (int k = 0; k <= 24; k++)
                {
                    rough.Add(centre + Vector3.Slerp(from, to, k / 24f));
                }
            }
            rough.Add(route[route.Length - 1]);
            road.Add(rough[0]);
            float rest = Step;
            for (int i = 1; i < rough.Count; i++)
            {
                Vector3 from = rough[i - 1];
                float piece = Vector3.Distance(from, rough[i]);
                while (piece >= rest)
                {
                    from = Vector3.MoveTowards(from, rough[i], rest);
                    piece -= rest;
                    road.Add(from);
                    rest = Step;
                }
                rest -= piece;
            }
        }

#if UNITY_EDITOR
        public void SetupWheelsInEditor(Transform[] all, float radius, int turning = 2)
        {
            wheels = all;
            wheelRadius = radius;
            steering = turning;
        }

        /// <summary>Машина другого размера: где задняя ось и пол-размера кузова.</summary>
        public void SetupBodyInEditor(float rearAxle, Vector3 halfSize)
        {
            axle = rearAxle;
            half = halfSize;
        }

        public void SetupRouteInEditor(params Vector3[] points)
        {
            route = points;
            BuildRoad();
            Place(0f);
        }

        private void OnDrawGizmosSelected()
        {
            BuildRoad();
            Gizmos.color = Color.yellow;
            for (int i = 1; i < road.Count; i++)
            {
                Gizmos.DrawLine(road[i - 1] + Vector3.up * 0.2f, road[i] + Vector3.up * 0.2f);
            }
        }
#endif
    }
}
