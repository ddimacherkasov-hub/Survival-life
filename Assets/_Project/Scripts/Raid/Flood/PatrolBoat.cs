using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Катер роты: ходит туда и обратно по глубокой воде у пристани, на мачте прожектор (<see cref="Searchlight"/>), на палубе стрелок
    /// (<see cref="BoatGunner"/>). Догнать его нельзя. Поймал лучом или подошёл совсем близко — сбавляет ход и стреляет, пока видит.
    /// Помогает уйти за стену, разбить прожектор (тогда видит только вблизи) или снять стрелка: пустой катер останавливается.
    /// Ставит генератор (<c>FloodCityEnemies.cs</c>).
    /// </summary>
    public class PatrolBoat : MonoBehaviour
    {
        private const float Near = 7f;        // точка маршрута пройдена
        private const float CallRadius = 40f; // кому кричат на берегу
        private const float CallEvery = 1.5f;
        private const float Bob = 0.05f;

        [SerializeField] private BoatGunner gunner;
        [SerializeField] private Searchlight beam;
        [SerializeField] private Transform hull;
        [SerializeField] private ParticleSystem wake;
        [Tooltip("Точки маршрута по глубокой воде: дошёл до последней — идёт обратно")]
        [SerializeField] private Vector3[] route = new Vector3[0];
        [SerializeField] private float cruise = 5f;
        [Tooltip("Ход, пока стреляет")]
        [SerializeField] private float fightSpeed = 1.6f;
        [SerializeField] private float turnSpeed = 42f;
        [Tooltip("Видит и без прожектора, м")]
        [SerializeField] private float closeSight = 12f;
        [Tooltip("Сколько секунд помнит, что его обстреляли")]
        [SerializeField] private float angryTime = 5f;

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private Health hero;
        private int next = 1, step = 1;
        private float speed, angryUntil, nextLook, nextCall;
        private Quaternion hullRest;
        private Vector3 hullPlace, middle;
        private bool sees, away;

        public bool Quiet => gunner.Dead;
        public bool Fighting { get; private set; }
        public BoatGunner Gunner => gunner;

        /// <summary>На пристани дерутся с Паромщиком: гасит прожектор и держится в стороне. Сам обстреляет, только если тронуть.</summary>
        public void StandDown()
        {
            away = true;
            if (beam != null)
            {
                beam.CutPower();
            }
        }
        public Searchlight Beam => beam;

        private void Start()
        {
            GameObject go = GameObject.FindWithTag("Player");
            hero = go != null ? go.GetComponent<Health>() : null;
            hullRest = hull.localRotation;
            hullPlace = hull.localPosition;
            speed = cruise;
            foreach (Vector3 point in route)
            {
                middle += point / route.Length;
            }
            gunner.Health.Damaged += OnShot;
            gunner.Health.Died += OnGunnerDied;
            if (beam != null)
            {
                beam.Caught += OnCaught;
            }
        }

        private void OnDestroy()
        {
            if (gunner != null && gunner.Health != null)
            {
                gunner.Health.Damaged -= OnShot;
                gunner.Health.Died -= OnGunnerDied;
            }
            if (beam != null)
            {
                beam.Caught -= OnCaught;
            }
        }

        private void OnShot(float amount) => angryUntil = Time.time + angryTime;

        private void OnCaught(Searchlight light)
        {
            if (Quiet || Time.time < nextCall)
            {
                return;
            }
            nextCall = Time.time + CallEvery;
            RaidNotice.ShowOnce("boat_seen", Loc.Get("ui.raid.boat_seen"), 6f);
            Vector3 at = hero.transform.position;
            NoiseEvents.Emit(at, 20f);
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].TryGetComponent(out RaiderAI raider) && (raider.transform.position - at).sqrMagnitude < CallRadius * CallRadius)
                {
                    raider.Alert(at);
                }
            }
        }

        private void OnGunnerDied()
        {
            if (beam != null)
            {
                beam.CutPower();
            }
            RaidNotice.Show(Loc.Get("ui.raid.boat_quiet"));
        }

        private void Update()
        {
            if (hero == null || route.Length < 2)
            {
                return;
            }
            Vector3 way = hero.transform.position - transform.position;
            way.y = 0f;
            float distance = way.magnitude;
            if (!Quiet)
            {
                if (Time.time >= nextLook)
                {
                    nextLook = Time.time + 0.15f;
                    sees = hero.IsAlive && distance <= gunner.Range + 4f && Clear();
                }
                bool found = beam != null && beam.Hunting || Time.time < angryUntil || !away && distance < closeSight;
                Fighting = found && sees;
                gunner.Fight(Fighting ? hero : null);
                if (!away && distance < 42f)
                {
                    RaidNotice.ShowOnce("boat", Loc.Get("ui.raid.boat"), 9f);
                }
            }
            else
            {
                Fighting = false;
            }
            Sail();
        }

        /// <summary>Светит туда, где люди: на пристань, вокруг которой ходит.</summary>
        private void AimBeam()
        {
            if (beam != null)
            {
                beam.Side = transform.InverseTransformPoint(middle).x >= 0f ? 1f : -1f;
            }
        }

        private void Sail()
        {
            AimBeam();
            Vector3 to = route[next] - transform.position;
            to.y = 0f;
            if (to.magnitude < Near)
            {
                if (next + step < 0 || next + step >= route.Length)
                {
                    step = -step;
                }
                next += step;
                return;
            }
            float turn = Vector3.Angle(transform.forward, to);
            float want = Quiet ? 0f : (Fighting ? fightSpeed : cruise) * Mathf.Lerp(1f, 0.22f, Mathf.InverseLerp(20f, 80f, turn));
            speed = Mathf.MoveTowards(speed, want, Time.deltaTime * (Quiet ? 0.8f : 2.2f));
            if (speed > 0.05f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), turnSpeed * Mathf.Clamp01(speed) * Time.deltaTime);
                transform.position += transform.forward * (speed * Time.deltaTime);
            }
            hull.localPosition = hullPlace + Vector3.up * (Mathf.Sin(Time.time * 1.3f) * Bob);
            hull.localRotation = hullRest * Quaternion.Euler(-speed * 0.5f, 0f, Mathf.Sin(Time.time * 0.9f) * 1.6f);
            if (wake != null && speed > 0.6f != wake.isEmitting)
            {
                if (speed > 0.6f) wake.Play();
                else wake.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        /// <summary>Между стрелком и героем нет ничего высокого. Живые не мешают.</summary>
        private bool Clear()
        {
            Vector3 from = gunner.transform.position + Vector3.up * 0.4f, way = hero.transform.position - from;
            int count = Physics.RaycastNonAlloc(from, way.normalized, hits, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider body = hits[i].collider;
                if (!body.transform.IsChildOf(transform) && body.GetComponentInParent<Health>() == null && body.GetComponentInParent<NavMeshAgent>() == null)
                {
                    return false;
                }
            }
            return true;
        }

#if UNITY_EDITOR
        public void SetupInEditor(BoatGunner shooter, Searchlight light, Transform body, ParticleSystem foam, Vector3[] points)
        {
            gunner = shooter;
            beam = light;
            hull = body;
            wake = foam;
            route = points;
        }

        private void OnDrawGizmosSelected()
        {
            for (int i = 1; i < route.Length; i++)
            {
                Gizmos.DrawLine(route[i - 1], route[i]);
            }
        }
#endif
    }
}
