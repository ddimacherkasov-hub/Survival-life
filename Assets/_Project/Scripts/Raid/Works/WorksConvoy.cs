using System;
using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Дорога грузовика с людьми ночной смены, конец задания завода (Docs/05_Roadmap/Works_Military_Quests_Plan.md):
    /// завести в гараже → доехать до заслона роты и растащить его → доехать до главных ворот и открыть их → грузовик уезжает.
    /// Сам не начинается: пока задания нет, грузовик стоит в гараже, заслона нет, ворота закрыты. Начинает <see cref="Prepare"/>.
    /// На сцену ставит генератор завода (<c>IndustrialConvoy.cs</c>).
    /// </summary>
    public class WorksConvoy : MonoBehaviour
    {
        public enum Stage
        {
            Idle,
            Engine,
            ToBarricade,
            Barricade,
            ToGate,
            Gate,
            /// <summary>Ворота открыты, но грузовик облепили и он заглох.</summary>
            Choked,
            Leaving,
            Gone,
        }

        private const float ChokeWait = 14f;
        private const int ChokeGrip = 3;

        [SerializeField] private WorksTruck truck;
        [SerializeField] private WorksGate gate;
        [Tooltip("Завести в гараже и завести снова, если заглох")]
        [SerializeField] private HoldSpot start, restart;
        [SerializeField] private HoldSpot barricade, gateLock;
        [Tooltip("Щиты заслона: пока задания нет, их нет")]
        [SerializeField] private Transform[] shields = new Transform[0];
        [Tooltip("Куда отъезжает каждый щит, когда заслон растащили")]
        [SerializeField] private Vector3[] aside = new Vector3[0];
        [Tooltip("Где встаёт задняя ось: у заслона и у ворот")]
        [SerializeField] private Vector3 barricadeStop, gateStop;

        private GameObject wall;

        public Stage Now { get; private set; }
        public WorksTruck Truck => truck;
        public WorksGate Gate => gate;
        public HoldSpot StartSpot => start;
        public HoldSpot RestartSpot => restart;
        public HoldSpot BarricadeSpot => barricade;
        public HoldSpot GateSpot => gateLock;

        /// <summary>Какую часть дороги до ворот проехали, 0…1.</summary>
        public float Share => Mathf.Clamp01(truck.Travelled / Mathf.Max(1f, truck.MetersAt(gateStop)));
        /// <summary>Сколько врагов ещё отбивать у открытых ворот: пока их больше одного, не завестись.</summary>
        public Func<int> Crowd { get; set; }

        /// <summary>Ключ повернулся, ворота пошли.</summary>
        public event Action GateOpened;
        /// <summary>Завёлся у открытых ворот: людей уже не догнать.</summary>
        public event Action Freed;
        /// <summary>Грузовик уехал за ворота.</summary>
        public event Action Gone;

        private void Awake()
        {
            wall = barricade.gameObject;
            wall.SetActive(false);
            start.Allowed = () => Now == Stage.Engine;
            restart.Allowed = () => truck.Now == WorksTruck.State.Stalled && truck.Grip <= 1 && (Now != Stage.Choked || Crowd == null || Crowd() <= 1);
            barricade.Allowed = () => Now == Stage.Barricade;
            gateLock.Allowed = () => Now == Stage.Gate;
            start.Done += () => Drive(Stage.ToBarricade, barricadeStop);
            restart.Done += Restart;
            barricade.Done += () => StartCoroutine(ClearWay());
            gateLock.Done += () => StartCoroutine(OpenGate());
            truck.Stalled += () => RaidNotice.Show(Loc.Get("ui.raid.truck_stalled"), 5f);
            truck.LeftBehind += () => RaidNotice.ShowOnce("truck_waits", Loc.Get("ui.raid.truck_waits"), 5f);
            truck.Arrived += Leave;
        }

        /// <summary>В этом рейде людей везут: можно заводить, на дороге стоит заслон.</summary>
        public void Prepare()
        {
            if (Now != Stage.Idle)
            {
                return;
            }
            Now = Stage.Engine;
            wall.SetActive(true);
        }

        /// <summary>Людей увезли в прошлых рейдах: грузовика нет, ворота стоят открытые.</summary>
        public void LeftBefore()
        {
            truck.gameObject.SetActive(false);
            gate.Open();
            Now = Stage.Gone;
        }

        private void Restart()
        {
            if (Now != Stage.Choked)
            {
                truck.StartEngine();
                return;
            }
            SetOff();
        }

        private void SetOff()
        {
            Now = Stage.Leaving;
            truck.Farewell();
            SoundPlayer.PlayAt("truck_horn", truck.transform.position, 1f, 1f, 1.2f);
            Freed?.Invoke();
        }

        private void Drive(Stage stage, Vector3 stop)
        {
            Now = stage;
            truck.StopAt = truck.MetersAt(stop);
            truck.StartEngine();
            if (stage == Stage.ToBarricade)
            {
                RaidNotice.Show(Loc.Get("ui.raid.truck_started"), 6f);
            }
        }

        private void Update()
        {
            if (truck.Now != WorksTruck.State.Held)
            {
                return;
            }
            if (Now == Stage.ToBarricade)
            {
                Now = Stage.Barricade;
                RaidNotice.Show(Loc.Get("ui.raid.truck_barricade"), 6f);
            }
            else if (Now == Stage.ToGate)
            {
                Now = Stage.Gate;
                RaidNotice.Show(Loc.Get("ui.raid.truck_gate"), 6f);
            }
        }

        private IEnumerator ClearWay()
        {
            NoiseEvents.Emit(barricade.transform.position, 30f);
            SoundPlayer.PlayAt("barricade_drag", barricade.transform.position);
            var from = new Vector3[shields.Length];
            for (int i = 0; i < shields.Length; i++)
            {
                from[i] = shields[i].position;
            }
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.6f)
            {
                for (int i = 0; i < shields.Length; i++)
                {
                    shields[i].position = Vector3.Lerp(from[i], aside[i], Mathf.SmoothStep(0f, 1f, t));
                }
                yield return null;
            }
            Drive(Stage.ToGate, gateStop);
        }

        private IEnumerator OpenGate()
        {
            gate.Open();
            SoundPlayer.PlayAt("gate_big", gateLock.transform.position);
            GateOpened?.Invoke();
            RaidNotice.Show(Loc.Get("ui.raid.truck_gate_open"), 6f);
            while (!gate.IsWide)
            {
                yield return null;
            }
            // Толпа бежит на открытые ворота: добежала до бортов — мотор глохнет, перебил её на подходе — едут сразу
            float until = Time.time + ChokeWait;
            while (Crowd != null && Crowd() > 1)
            {
                if (truck.Grip >= ChokeGrip || Time.time > until)
                {
                    Now = Stage.Choked;
                    truck.Choke();
                    yield break;
                }
                yield return null;
            }
            SetOff();
        }

        private void Leave()
        {
            truck.gameObject.SetActive(false);
            Now = Stage.Gone;
            Gone?.Invoke();
        }

#if UNITY_EDITOR
        public void SetupInEditor(WorksTruck car, WorksGate gates, HoldSpot[] spots, Transform[] walls, Vector3[] pushed, Vector3 stopAtWall, Vector3 stopAtGate)
        {
            truck = car;
            gate = gates;
            start = spots[0];
            restart = spots[1];
            barricade = spots[2];
            gateLock = spots[3];
            shields = walls;
            aside = pushed;
            barricadeStop = stopAtWall;
            gateStop = stopAtGate;
        }
#endif
    }
}
