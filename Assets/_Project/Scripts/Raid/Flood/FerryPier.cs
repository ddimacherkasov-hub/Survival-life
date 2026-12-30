using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Паромная пристань во время боя с Паромщиком и Капитаном.
    /// - Три вентиля спускают воду на <see cref="holdSeconds"/> секунд. Был Паромщик в это время под водой — остаётся на дне.
    /// - Проломы в настиле (<see cref="FerryHole"/>): ломает Паромщик, когда всплывает. Капитана они не держат.
    /// - Выход Капитана и очередь: двое не бьют в один миг, иначе уворачиваться некуда.
    /// Катер роты, пока идёт бой, не вмешивается.
    /// </summary>
    public class FerryPier : MonoBehaviour
    {
        [SerializeField] private FloodWater water;
        [SerializeField] private FerryValve[] valves = new FerryValve[0];
        [Tooltip("На сколько метров падает вода сверх шлюза")]
        [SerializeField] private float ebb = 1.25f;
        [SerializeField] private float holdSeconds = 12f;

        [Header("Проломы")]
        [SerializeField] private FerryHole holePrefab;
        [SerializeField] private int maxHoles = 7;

        [Header("Капитан")]
        [SerializeField] private Material telegraphMaterial;
        [Tooltip("Сколько секунд трещат доски до его выхода")]
        [SerializeField] private float arriveSeconds = 1.5f;
        [SerializeField] private float arriveRadius = 3.2f;
        [Tooltip("Пауза между замахами, когда бьют двое")]
        [SerializeField] private float turnPause = 0.9f;

        private readonly List<FerryHole> holes = new List<FerryHole>();
        private BossFerryman boss;
        private Transform hero;
        private bool called;
        private float turnAt;

        public FerryValve[] Valves => valves;
        public FloodWater Water => water;
        public IReadOnlyList<FerryHole> Holes => holes;

        private void Start()
        {
            boss = FindAnyObjectByType<BossFerryman>();
            foreach (FerryValve valve in valves)
            {
                valve.Allowed = () => boss != null && boss.IsAwake && !boss.IsDead && !water.Ebbing;
                valve.Turned += OnTurned;
            }
            if (boss == null)
            {
                return;
            }
            boss.Pier = this;
            boss.WaterGone = () => water.Ebbing;
            boss.Awakened += () =>
            {
                PatrolBoat boat = FindAnyObjectByType<PatrolBoat>();
                if (boat != null)
                {
                    boat.StandDown();
                }
            };
        }

        private void OnTurned(FerryValve valve)
        {
            water.Ebb(ebb, 1.1f, holdSeconds, 3f);
            if (!boss.Beach())
            {
                RaidNotice.Show(Loc.Get("ui.raid.ferry_early"), 4f);
            }
        }

        private Transform Hero
        {
            get
            {
                if (hero == null)
                {
                    GameObject found = GameObject.FindWithTag("Player");
                    hero = found != null ? found.transform : null;
                }
                return hero;
            }
        }

        /// <summary>Ближайшее место на настиле: добыча и сам Капитан не остаются в воде.</summary>
        public static Vector3 Dry(Vector3 at)
        {
            at.y = 0f;
            return NavMesh.SamplePosition(at, out NavMeshHit hit, 9f, NavMesh.AllAreas) ? new Vector3(hit.position.x, 0f, hit.position.z) : at;
        }

        // ---------- Очередь ударов ----------

        /// <summary>Можно ли замахнуться сейчас. Дерётся один — можно всегда.</summary>
        public bool TakeTurn()
        {
            bool two = boss != null && !boss.IsDead && boss.Partner != null && boss.Partner.IsAwake && !boss.Partner.IsDead;
            if (two && Time.time < turnAt)
            {
                return false;
            }
            turnAt = Time.time + turnPause;
            return true;
        }

        // ---------- Проломы ----------

        /// <summary>Доски ломаются до конца боя. Не у вентилей и не вплотную к старому пролому: пройти должно быть где.</summary>
        private bool CanBreak(Vector3 at)
        {
            if (holePrefab == null || holes.Count >= maxHoles)
            {
                return false;
            }
            foreach (FerryHole hole in holes)
            {
                if (Far(hole.transform.position, at) < hole.Radius * 2f + 2.2f)
                {
                    return false;
                }
            }
            foreach (FerryValve valve in valves)
            {
                if (Far(valve.transform.position, at) < 4.5f)
                {
                    return false;
                }
            }
            return true;
        }

        public void Break(Vector3 at)
        {
            if (!CanBreak(at))
            {
                return;
            }
            FerryHole made = Instantiate(holePrefab, new Vector3(at.x, 0f, at.z), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            made.Open(Hero, boss != null ? boss.transform : null, boss != null && boss.Partner != null ? boss.Partner.transform : null);
            holes.Add(made);
        }

        /// <summary>Пролом, у края которого доски не выдержат Капитана; null — держат.</summary>
        public FerryHole WeakPlanks(Vector3 at, float edge)
        {
            foreach (FerryHole hole in holes)
            {
                if (hole.Closed && Time.time >= hole.TrapReadyAt && Far(hole.transform.position, at) < hole.Radius + edge)
                {
                    return hole;
                }
            }
            return null;
        }

        private static float Far(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---------- Капитан ----------

        public void CallCaptain()
        {
            if (called || boss == null || boss.Partner == null)
            {
                return;
            }
            called = true;
            StartCoroutine(Arrive());
        }

        private IEnumerator Arrive()
        {
            yield return new WaitForSeconds(0.8f);
            Vector3 at = ArrivalPlace();
            TelegraphMarker.Spawn(at, arriveRadius, arriveSeconds, telegraphMaterial, null, true);
            SoundPlayer.PlayAt("step_water", at, 1f, 0.4f);
            IsometricCameraFollow.ShakeMain(0.15f, arriveSeconds);
            yield return new WaitForSeconds(arriveSeconds);
            Break(at);
            boss.CallPartner(at);
            NoiseEvents.Emit(at, 25f);
            IsometricCameraFollow.ShakeMain(0.5f, 0.5f);
        }

        /// <summary>В нескольких шагах от героя, на целых досках: так с его выходом появится и первый пролом.</summary>
        private Vector3 ArrivalPlace()
        {
            Vector3 center = Hero != null ? Hero.position : transform.position;
            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < 48; i++)
            {
                Vector3 at = center + Quaternion.Euler(0f, turn + i * 30f, 0f) * Vector3.forward * (7f + i / 12 * 1.8f);
                at.y = 0f;
                if (CanBreak(at) && NavMesh.SamplePosition(at, out NavMeshHit hit, 0.5f, NavMesh.AllAreas) && Far(hit.position, at) < 0.3f
                    && NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas) && edge.distance > 2.4f)
                {
                    return at;
                }
            }
            return Dry(center + Vector3.forward * 7f);
        }

#if UNITY_EDITOR
        public void SetupInEditor(FloodWater around, FerryValve[] all, FerryHole hole, Material mark)
        {
            water = around;
            valves = all;
            holePrefab = hole;
            telegraphMaterial = mark;
        }
#endif
    }
}
