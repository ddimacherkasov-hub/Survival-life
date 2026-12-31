using System.Collections;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Волна на шум генератора «Карьера-4»: только он затарахтел — с двух сторон бегут ходоки и пара бегунов. Один раз за рейд:
    /// генератор заглох и заводят снова — второй раз уже никто не придёт. Ставит генератор сцены (<c>ScienceEnemies.cs</c>).
    /// </summary>
    public class LabWave : MonoBehaviour
    {
        [SerializeField] private HoldSpot spot;
        [SerializeField] private ZombieAI walker, runner;
        [SerializeField] private int walkers = 10, runners = 2;
        [Tooltip("Откуда бегут: по очереди, поровну")]
        [SerializeField] private Transform[] sides = new Transform[0];
        [SerializeField] private float delay = 1.5f, every = 0.35f, huntSeconds = 60f;
        [Tooltip("Ближе этого к герою не появляются")]
        [SerializeField] private float leastDistance = 24f;

        private Transform hero;
        private bool called;

        /// <summary>Сколько уже прибежало.</summary>
        public int Came { get; private set; }
        public bool Called => called;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
        }

        private void Update()
        {
            if (!called && hero != null && spot.Running)
            {
                called = true;
                StartCoroutine(Run());
            }
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(delay);
            RaidNotice.Show(Loc.Get("ui.raid.lab_wave"), 5f);
            int all = Mathf.RoundToInt((walkers + runners) * Mathf.Min(1.4f, RaidDanger.Zombies)); // на уровнях II и III больше, но в меру: телефон
            int fast = Mathf.RoundToInt(all * (float)runners / (walkers + runners));
            for (int i = 0; i < all; i++)
            {
                Transform side = sides[i % sides.Length];
                if (TooClose(side.position))
                {
                    side = sides[(i + 1) % sides.Length];
                }
                Vector3 at = side.position + side.right * Random.Range(-3.5f, 3.5f) + side.forward * Random.Range(-2f, 2f);
                if (NavMesh.SamplePosition(at, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                {
                    ZombieAI prefab = i >= all - fast ? runner : walker; // бегуны последними: догонят
                    ZombieAI one = Instantiate(prefab, hit.position + Vector3.up, side.rotation);
                    one.name = prefab.name + "_Wave_" + i;
                    one.gameObject.AddComponent<HuntOnStart>().Seconds = huntSeconds;
                    Came++;
                }
                yield return new WaitForSeconds(every);
            }
        }

        private bool TooClose(Vector3 place)
        {
            Vector3 away = place - hero.position;
            away.y = 0f;
            return away.sqrMagnitude < leastDistance * leastDistance;
        }

#if UNITY_EDITOR
        public void SetupInEditor(HoldSpot generator, ZombieAI slow, ZombieAI fast, Transform[] from)
        {
            spot = generator;
            walker = slow;
            runner = fast;
            sides = from;
        }
#endif
    }
}
