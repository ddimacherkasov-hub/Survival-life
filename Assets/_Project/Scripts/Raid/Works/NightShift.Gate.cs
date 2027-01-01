using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Ночная смена», финал «Открыть ворота»: смена садится в грузовик роты, Итан за руль, герой провожает их от гаража до главных ворот.
    /// Дорогу, остановки и мотор ведёт <see cref="WorksConvoy"/>, здесь — люди, волны рабочих, заслон роты, табличка и развязка.
    /// Потерять людей нельзя: герой погиб или ушёл — в новом рейде грузовик снова ждёт в гараже. Уехали — навсегда.
    /// </summary>
    public partial class NightShift
    {
        /// <summary>id задания и счётчик; ключи в сохранениях, не менять.</summary>
        public const string GateQuest = "shift_gate", StatGate = "shift_gate_open";
        private const int GateXp = 350;
        private const float ComeFrom = 34f, ComeSpeed = 3.2f, ClimbTime = 0.9f, OutOfSight = 21f, LongestWay = 60f, RoadHerd = 2.5f, AtSides = 9f, ExitAtGate = 30f, ExitShut = 14f;

        /// <summary>Кто выходит на дорогу, когда грузовик проехал столько метров.</summary>
        [Serializable]
        public class RoadWave
        {
            public float at;
            public int walkers, runners;
            [Tooltip("Пауза между ними, с")]
            public float every = 0.7f;
        }

        [Header("Дорога к воротам")]
        [SerializeField] private RoadWave[] roadWaves = new RoadWave[0];
        [Tooltip("Последняя волна, когда ворота открылись")]
        [SerializeField] private RoadWave gateWave = new RoadWave();
        [SerializeField] private ZombieAI roadRunner;
        [Tooltip("Кто держит заслон на повороте")]
        [SerializeField] private Sentry[] blockade = new Sentry[0];
        [Tooltip("Больше стольких разом на дороге не бывает: телефон")]
        [SerializeField] private int mostOnRoad = 12;
        [Tooltip("Где ждёт водитель и где залезают в кузов, от середины грузовика")]
        [SerializeField] private Vector3 cabDoor = new Vector3(-2.3f, 0f, 2.1f), tailDoor = new Vector3(-2.2f, 0f, -2.9f);

        private readonly List<ZombieAI> onRoad = new List<ZombieAI>();
        private readonly List<GameObject> seated = new List<GameObject>();
        private readonly List<RaiderAI> block = new List<RaiderAI>();
        private WorksConvoy convoy;
        private ResidentFigure ethan;
        private EveningHud roadHud;
        private bool exitShut;
        private NavMeshPath roadPath;
        private int waveNext, coming, aboard, spawned;
        private float nextRoadHerd;
        private bool lastWave;

        /// <summary>Для проверок.</summary>
        public WorksConvoy Convoy => convoy;
        public IReadOnlyList<RaiderAI> Blockade => block;
        public int OnRoad => LeftOnRoad();

        /// <summary>Аккумулятор на месте. <paramref name="come"/> — люди ещё у вагона: пусть придут; иначе уже сидят в кузове.</summary>
        private void StartGate(bool come)
        {
            convoy = FindAnyObjectByType<WorksConvoy>();
            if (convoy == null)
            {
                return;
            }
            map.RemoveMark(Right.spot.transform);
            seated.ForEach(Destroy);
            seated.Clear();
            speaker = null;
            lamp.SetActive(false);
            convoy.Crowd = LeftOnRoad;
            convoy.GateOpened += () =>
            {
                lastWave = true;
                StartCoroutine(SendOnRoad(gateWave));
            };
            convoy.Freed += Freed;
            convoy.Gone += () => map.RemoveMark(convoy.Truck.transform);
            if (come)
            {
                StartCoroutine(Come());
                return;
            }
            Transform body = Person(driverHome, convoy.Truck.transform.TransformPoint(cabDoor), convoy.Truck.transform.eulerAngles.y, 0f);
            ethan = body != null ? body.GetComponent<ResidentFigure>() : null;
            ReadyToGo("ui.raid.convoy_wait");
        }

        private void ReadyToGo(params string[] lines)
        {
            map.AddMark(convoy.Truck.transform, "truck", "ui.map.legend.truck");
            convoy.Prepare();
            StartCoroutine(Lines(lines));
        }

        // ---------- Люди ----------

        /// <summary>Смена приходит в гараж той же дорогой, что и герой: последние метры пути от вагона, раненых ведут под руки.</summary>
        private IEnumerator Come()
        {
            yield return Lines("ui.raid.convoy_come");
            Transform truck = convoy.Truck.transform;
            Vector3 tail = truck.TransformPoint(tailDoor), cab = truck.TransformPoint(cabDoor);
            List<Vector3> way = LastMeters(Right.spot.Place, tail, ComeFrom);
            var crew = new List<Worker>(people) { driverHome };
            aboard = 0;
            for (int i = 0; i < crew.Count; i++)
            {
                bool drives = i == crew.Count - 1;
                Transform body = Person(crew[i], new Vector3(way[0].x, 0f, way[0].z), 0f, 0f);
                if (body == null)
                {
                    aboard++;
                    continue;
                }
                StartCoroutine(WalkToTruck(body.GetComponent<ResidentFigure>(), way, drives ? cab : tail, drives));
                yield return new WaitForSeconds(0.85f);
            }
            for (float until = Time.time + 40f; aboard < crew.Count && Time.time < until;)
            {
                yield return null;
            }
            ReadyToGo("ui.raid.convoy_ready_1", "ui.raid.convoy_ready_2");
        }

        private IEnumerator WalkToTruck(ResidentFigure body, List<Vector3> way, Vector3 last, bool drives)
        {
            for (int i = 1; i < way.Count; i++)
            {
                yield return WalkBody(body, i == way.Count - 1 ? last : way[i]);
            }
            if (drives)
            {
                ethan = body;
            }
            else
            {
                yield return ClimbIn(body, new Vector3(0f, 0f, tailDoor.z));
            }
            aboard++;
        }

        private static IEnumerator WalkBody(ResidentFigure body, Vector3 to)
        {
            Transform man = body.transform;
            while (Flat(to - man.position).magnitude > 0.05f)
            {
                Vector3 way = Flat(to - man.position);
                man.SetPositionAndRotation(Vector3.MoveTowards(man.position, new Vector3(to.x, man.position.y, to.z), ComeSpeed * Time.deltaTime),
                    Quaternion.RotateTowards(man.rotation, Quaternion.LookRotation(way), 400f * Time.deltaTime));
                body.Show(false, false, false, WorkPose.None);
                yield return null;
            }
        }

        /// <summary>Залез в грузовик (<paramref name="inside"/> — место внутри) и пропал под тентом.</summary>
        private IEnumerator ClimbIn(ResidentFigure body, Vector3 inside)
        {
            Transform man = body.transform, truck = convoy.Truck.transform;
            Vector3 from = man.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / ClimbTime)
            {
                Vector3 to = truck.TransformPoint(inside), way = Flat(to - from);
                man.SetPositionAndRotation(new Vector3(Mathf.Lerp(from.x, to.x, t), man.position.y, Mathf.Lerp(from.z, to.z, t)), Quaternion.LookRotation(way));
                body.Raised = Mathf.SmoothStep(0f, 1.1f, t * 1.6f);
                body.Show(false, false, false, WorkPose.None);
                yield return null;
            }
            Destroy(man.gameObject);
        }

        /// <summary>Последние метры пути: от места, где их ещё не видно.</summary>
        private static List<Vector3> LastMeters(Vector3 from, Vector3 to, float meters)
        {
            var result = new List<Vector3> { to };
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, 4f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out NavMeshHit b, 4f, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(b.position, a.position, NavMesh.AllAreas, path) || path.corners.Length < 2)
            {
                result.Insert(0, to + Vector3.forward * 20f);
                return result;
            }
            Vector3[] corners = path.corners;
            for (int i = 1; i < corners.Length && meters > 0f; i++)
            {
                float piece = Vector3.Distance(corners[i - 1], corners[i]);
                result.Insert(0, piece > meters ? Vector3.MoveTowards(corners[i - 1], corners[i], meters) : corners[i]);
                meters -= piece;
            }
            return result;
        }

        // ---------- Дорога ----------

        private void TickGate()
        {
            if (convoy == null)
            {
                return;
            }
            if (ethan != null && (convoy.StartSpot.Running || convoy.Now > WorksConvoy.Stage.Engine))
            {
                StartCoroutine(ClimbIn(ethan, new Vector3(0f, 0f, cabDoor.z)));
                ethan = null;
            }
            bool rolling = convoy.Now > WorksConvoy.Stage.Engine && convoy.Now < WorksConvoy.Stage.Leaving;
            if (rolling && roadHud == null)
            {
                roadHud = EveningHud.Show(() => convoy.Share, "ui.raid.convoy_road");
                PostBlockade();
            }
            else if (!rolling && roadHud != null)
            {
                roadHud.Close();
                roadHud = null;
                CloseExit(false);
            }
            if (!rolling)
            {
                return;
            }
            roadHud.Say(RoadState());
            CloseExit(Flat(hero.position - convoy.Truck.transform.position).magnitude < ExitShut);
            while (waveNext < roadWaves.Length && convoy.Truck.Travelled >= roadWaves[waveNext].at)
            {
                StartCoroutine(SendOnRoad(roadWaves[waveNext++]));
            }
            if (Time.time >= nextRoadHerd)
            {
                nextRoadHerd = Time.time + RoadHerd;
                HerdToTruck();
            }
        }

        /// <summary>Выход у главных ворот стоит на самой дороге: рядом с грузовиком он закрыт, иначе уйдёшь домой случайно. Отошёл от грузовика — открыт.</summary>
        private void CloseExit(bool closed)
        {
            if (exitShut == closed)
            {
                return;
            }
            exitShut = closed;
            foreach (ExtractionZone exit in FindObjectsByType<ExtractionZone>())
            {
                if (Flat(exit.transform.position - convoy.GateSpot.Place).magnitude < ExitAtGate)
                {
                    exit.SetClosed(closed);
                }
            }
        }

        private string RoadState()
        {
            WorksTruck truck = convoy.Truck;
            int left = LeftOnRoad();
            if (lastWave && left > 1)
            {
                return Loc.Format("ui.raid.convoy_left", left);
            }
            if (truck.Now == WorksTruck.State.Stalled)
            {
                return Loc.Get("ui.raid.convoy_stalled");
            }
            return convoy.Now switch
            {
                WorksConvoy.Stage.Barricade => Loc.Get("ui.raid.convoy_shields"),
                WorksConvoy.Stage.Gate => Loc.Get("ui.raid.convoy_lock"),
                _ => truck.Now == WorksTruck.State.Waiting ? Loc.Get("ui.raid.convoy_waits") : Loc.Format("ui.raid.convoy_meters", Mathf.CeilToInt(truck.StopAt - truck.Travelled)),
            };
        }

        private void PostBlockade()
        {
            foreach (Sentry one in blockade)
            {
                float half = one.prefab.Data != null ? one.prefab.Data.scale : 1f;
                RaiderAI man = Instantiate(one.prefab, one.post + Vector3.up * half, Quaternion.LookRotation(Flat(one.idle - one.post)));
                man.name = one.prefab.name + "_Sentry";
                man.Watch(one.post, () => one.idle);
                block.Add(man);
            }
        }

        private IEnumerator SendOnRoad(RoadWave now)
        {
            float more = Mathf.Min(1.3f, RaidDanger.Zombies); // на уровнях II и III больше, но в меру: телефон
            int runners = Mathf.RoundToInt(now.runners * more), all = Mathf.RoundToInt(now.walkers * more) + runners;
            coming += all;
            for (int i = 0; i < all; i++)
            {
                while (LeftOnRoad() - coming >= mostOnRoad)
                {
                    yield return new WaitForSeconds(0.3f);
                }
                ComeOut(runners > 0 && i % Mathf.Max(2, all / runners) == 1 ? roadRunner : dead);
                coming--;
                yield return new WaitForSeconds(now.every);
            }
        }

        /// <summary>Выходит из-за края экрана, откуда до грузовика можно дойти.</summary>
        private void ComeOut(ZombieAI prefab)
        {
            Transform truck = convoy.Truck.transform;
            roadPath ??= new NavMeshPath();
            if (!NavMesh.SamplePosition(hero.position, out NavMeshHit to, 4f, NavMesh.AllAreas))
            {
                return;
            }
            for (int attempt = 0; attempt < 30; attempt++)
            {
                float turn = UnityEngine.Random.value * Mathf.PI * 2f, far = UnityEngine.Random.Range(OutOfSight, OutOfSight + 10f);
                Vector3 at = truck.position + new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * far;
                if (!NavMesh.SamplePosition(new Vector3(at.x, to.position.y, at.z), out NavMeshHit hit, 2f, NavMesh.AllAreas) || Flat(hit.position - hero.position).magnitude < OutOfSight ||
                    Mathf.Abs(hit.position.y - to.position.y) > 1.2f || !NavMesh.CalculatePath(hit.position, to.position, NavMesh.AllAreas, roadPath) || roadPath.status != NavMeshPathStatus.PathComplete ||
                    PathLength(roadPath) > LongestWay)
                {
                    continue;
                }
                float half = prefab.Data != null ? prefab.Data.scale : 1f;
                ZombieAI one = Instantiate(prefab, hit.position + Vector3.up * half, Quaternion.LookRotation(Flat(truck.position - hit.position)));
                one.name = prefab.name + "_Road_" + spawned++;
                onRoad.Add(one);
                nextRoadHerd = Mathf.Min(nextRoadHerd, Time.time + 0.2f);
                return;
            }
        }

        private static float PathLength(NavMeshPath path)
        {
            float length = 0f;
            Vector3[] corners = path.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
            }
            return length;
        }

        /// <summary>Сколько ещё отбивать: кто вышел и кто на подходе.</summary>
        private int LeftOnRoad()
        {
            onRoad.RemoveAll(one => one == null || one.IsDead);
            return onRoad.Count + coming;
        }

        /// <summary>Каждый второй идёт к бортам, остальные — на героя.</summary>
        private void HerdToTruck()
        {
            LeftOnRoad();
            Transform truck = convoy.Truck.transform;
            for (int i = 0; i < onRoad.Count; i++)
            {
                ZombieAI one = onRoad[i];
                if (one.IsBusy && one.CurrentState != ZombieAI.State.Investigate)
                {
                    continue;
                }
                if (i % 2 == 0)
                {
                    if (Flat(one.transform.position - truck.position).magnitude > AtSides * 0.5f)
                    {
                        one.WakeAndInvestigate(truck.TransformPoint(new Vector3(i % 4 == 0 ? 2.2f : -2.2f, 0f, UnityEngine.Random.Range(-3f, 2.5f))));
                        one.ApplyHaste(1.3f, RoadHerd + 0.5f);
                    }
                }
                else
                {
                    one.HuntPlayer(20f);
                }
            }
        }

        // ---------- Развязка ----------

        /// <summary>Грузовик завёлся у открытых ворот — люди спасены навсегда, даже если герой не досмотрит.</summary>
        private void Freed()
        {
            Session.AddStat(StatGate);
            RaidXp.ReportXp(GateXp);
            StartCoroutine(Lines("ui.raid.convoy_free_1", "ui.raid.convoy_free_2", "ui.raid.convoy_free_3"));
        }

#if UNITY_EDITOR
        public void SetupGateInEditor(RoadWave[] waves, RoadWave last, ZombieAI runner, Sentry[] wall)
        {
            roadWaves = waves;
            gateWave = last;
            roadRunner = runner;
            blockade = wall;
        }
#endif
    }
}
