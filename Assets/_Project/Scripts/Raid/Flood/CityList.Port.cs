using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Гордон, крановщик. В ночь потопа спускался в люльке, и погас свет: с тех пор висит на крюке крана в порту. Герой заводит генератор
    /// у крана, люлька едет вниз, а на шум лезут утопленники. Едет, только пока герой рядом с генератором: ушёл — встала, вернулся — поехала
    /// дальше. Опустился — спасён сразу, на крыши уходит сам. Погиб герой раньше — в следующий раз сначала.
    /// </summary>
    public partial class CityList
    {
        private const float GordonCall = 26f, WinchNoise = 40f, WaveNear = 17f;
        private const float RailHalf = 1.25f, RailTop = 1f, RailGap = 0.27f; // поручень люльки (FloodCityListPeople.BuildCradle) и сколько от него до Гордона

        [Header("Гордон")]
        [SerializeField] private string gordonLook = "Hank";
        [Tooltip("Люлька на крюке: ездит вверх и вниз")]
        [SerializeField] private Transform cradle;
        [Tooltip("Тросы: растут от крюка вниз до люльки")]
        [SerializeField] private Transform[] cables = new Transform[0];
        [SerializeField] private float cradleTop = 6f, cradleFloor = 0.2f, hookHeight = 8f;
        [SerializeField] private HoldSpot winch;
        [Tooltip("Корпус генератора: трясётся, пока работает")]
        [SerializeField] private Transform winchBody;
        [SerializeField] private Vector3 gordonWay;
        [SerializeField] private RoofCamp.Person gordonHome;
        [Tooltip("Столько секунд едет вниз и так близко надо держаться")]
        [SerializeField] private float lowerSeconds = 34f, winchReach = 14f;
        [SerializeField] private ZombieAI waveWalker, waveRunner;
        [Tooltip("Сколько придёт на шум; каждый четвёртый бежит")]
        [SerializeField] private int waveCount = 12;
        [SerializeField] private Vector3[] waveSides = new Vector3[0];

        private ResidentFigure gordon;
        private float lowered, nextWinchNoise, nextWinchTell;
        private bool winding, called, halfway;
        private Vector3 gordonSide = Vector3.right; // у какого поручня стоит, в осях люльки

        /// <summary>Для проверок.</summary>
        public Transform Gordon => gordon != null ? gordon.transform : null;
        public HoldSpot Winch => winch;
        public float Lowered => lowered;

        /// <summary>Генератор крана тарахтит (<see cref="WorldSounds"/>).</summary>
        public Transform Loud => winding || winch != null && winch.Running ? winch.transform : null;

        private void SeatGordon()
        {
            GameObject root = Body("Gordon", cradle, gordonLook, out SurvivorState _, out gordon);
            root.transform.SetParent(cradle, true);
            root.transform.localPosition = Vector3.up;
            root.GetComponent<Collider>().enabled = false;
            winch.Allowed = () => gordon != null && !winding;
            winch.Done += StartWinch;
            map.AddMark(winch.transform, "lever", "ui.map.legend.gordon");
            MoveCradle(0f);
            BeHeard();
        }

        /// <summary>Генератор крана и мотор лодки слышно: <see cref="WorldSounds"/> спрашивает о них у нас.</summary>
        private void BeHeard()
        {
            WorldSounds sounds = FindAnyObjectByType<WorldSounds>();
            if (sounds != null)
            {
                sounds.Hear(this);
            }
        }

        private void MoveCradle(float share)
        {
            Vector3 p = cradle.position;
            p.y = Mathf.Lerp(cradleTop, cradleFloor, share);
            cradle.position = p;
            foreach (Transform cable in cables)
            {
                Vector3 s = cable.localScale;
                s.y = hookHeight - p.y;
                cable.localScale = s;
            }
            if (gordon != null)
            {
                gordon.Raised = p.y;
            }
        }

        private void TickGordon()
        {
            if (gordon == null)
            {
                return;
            }
            gordon.Show(false, false, false, WorkPose.None);
            Vector3 way = Flat(hero.position - cradle.position);
            LeanOnRail(cradle.InverseTransformDirection(way));
            if (!called && way.magnitude < GordonCall)
            {
                called = true;
                StartCoroutine(Lines("ui.raid.gordon_1", "ui.raid.gordon_2"));
            }
            if (winding)
            {
                Wind();
            }
        }

        /// <summary>Стоит у того поручня, который ближе к герою, и держится за него. С задней стороны поручня нет.</summary>
        private void LeanOnRail(Vector3 hero)
        {
            foreach (Vector3 side in new[] { Vector3.right, Vector3.left, Vector3.forward })
            {
                if (Vector3.Dot(side, hero) > Vector3.Dot(gordonSide, hero) + hero.magnitude * 0.25f)
                {
                    gordonSide = side;
                }
            }
            Transform body = gordon.transform;
            Vector3 place = gordonSide * (RailHalf - RailGap) + Vector3.up;
            body.localPosition = Vector3.MoveTowards(body.localPosition, place, 1.1f * Time.deltaTime);
            body.localRotation = Quaternion.RotateTowards(body.localRotation, Quaternion.LookRotation(gordonSide), 200f * Time.deltaTime);
            if ((body.localPosition - place).sqrMagnitude < 0.01f)
            {
                gordon.HoldRail(cradle, gordonSide * RailHalf + Vector3.up * RailTop, gordonSide);
            }
            else
            {
                gordon.LetGo();
            }
        }

        private void StartWinch()
        {
            winding = true;
            SoundPlayer.PlayAt("switch_heavy", winch.transform.position);
            RaidNotice.Show(Loc.Get("ui.raid.gordon_start"), 6f);
            StartCoroutine(Wave());
        }

        private void Wind()
        {
            if (!Near(winch.transform, winchReach))
            {
                winchBody.localPosition = Vector3.zero;
                if (Time.time >= nextWinchTell)
                {
                    nextWinchTell = Time.time + 8f;
                    RaidNotice.Show(Loc.Get("ui.raid.gordon_stuck"), 5f);
                }
                return;
            }
            lowered = Mathf.Clamp01(lowered + Time.deltaTime / lowerSeconds);
            MoveCradle(lowered);
            winchBody.localPosition = new Vector3(Random.Range(-0.03f, 0.03f), 0f, Random.Range(-0.03f, 0.03f));
            if (Time.time >= nextWinchNoise)
            {
                nextWinchNoise = Time.time + 1.5f;
                NoiseEvents.Emit(winch.transform.position, WinchNoise);
            }
            if (!halfway && lowered > 0.55f)
            {
                halfway = true;
                RaidNotice.Show(Loc.Get("ui.raid.gordon_half"), 5f);
            }
            if (lowered >= 1f)
            {
                winding = false;
                winchBody.localPosition = Vector3.zero;
                map.RemoveMark(winch.transform);
                Saved(CityStory.StatGordon);
                ResidentFigure free = gordon;
                gordon = null;
                free.Raised = 0f;
                free.LetGo();
                free.transform.SetParent(null, true);
                StartCoroutine(FreeGordon(free));
            }
        }

        private IEnumerator FreeGordon(ResidentFigure free)
        {
            var talk = StartCoroutine(Lines("ui.raid.gordon_free_1", CityStory.IsDry ? "ui.raid.gordon_free_dry" : "ui.raid.gordon_free_2"));
            free.Show(false, false, false, WorkPose.None);
            yield return talk;
            WalkAway(free, gordonWay, gordonHome);
        }

        /// <summary>Лезут на шум по одному, пока люлька едет: с разных сторон и не ближе <see cref="WaveNear"/> к герою.</summary>
        private IEnumerator Wave()
        {
            int all = Mathf.RoundToInt(waveCount * Mathf.Min(1.4f, RaidDanger.Zombies)); // на уровнях II и III больше, но в меру: телефон
            float every = lowerSeconds * 0.75f / all;
            for (int i = 0; i < all; i++)
            {
                yield return new WaitForSeconds(every);
                Vector3 side = waveSides[i % waveSides.Length];
                for (int k = 1; k < waveSides.Length && Flat(side - hero.position).magnitude < WaveNear; k++)
                {
                    side = waveSides[(i + k) % waveSides.Length];
                }
                Vector2 off = Random.insideUnitCircle * 2.5f;
                if (NavMesh.SamplePosition(side + new Vector3(off.x, 0f, off.y), out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    ZombieAI prefab = i % 4 == 3 ? waveRunner : waveWalker;
                    float half = prefab.Data != null ? prefab.Data.scale : 1f;
                    ZombieAI one = Instantiate(prefab, hit.position + Vector3.up * half, Quaternion.LookRotation(Flat(cradle.position - hit.position)));
                    one.name = prefab.name + "_Crane_" + i;
                    one.gameObject.AddComponent<HuntOnStart>().Seconds = 60f;
                }
            }
        }

#if UNITY_EDITOR
        public void SetupPortInEditor(Transform platform, Transform[] ropes, float top, float floor, float hook, HoldSpot generator, Transform engine, Vector3 way,
            RoofCamp.Person roof, ZombieAI slow, ZombieAI fast, Vector3[] from)
        {
            cradle = platform;
            cables = ropes;
            cradleTop = top;
            cradleFloor = floor;
            hookHeight = hook;
            winch = generator;
            winchBody = engine;
            gordonWay = way;
            gordonHome = roof;
            gordonHome.look = gordonLook;
            waveWalker = slow;
            waveRunner = fast;
            waveSides = from;
        }
#endif
    }
}
