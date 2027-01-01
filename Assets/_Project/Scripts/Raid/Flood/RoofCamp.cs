using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Причал»: люди на крышах Затопленного города. Врагов здесь нет, можно поговорить с Адой (после первого разговора она навсегда
    /// открывает мостки в порт) и раз за рейд перевязаться у врача. Громко шуметь нельзя: первый выстрел — предупреждение, второй —
    /// с героем не говорят и не лечат, пока он не помолчит <see cref="coolSeconds"/> секунд. Зомби, который влез на крышу, снимают
    /// часовые, и в это время стрелять можно. Воду спустили — крыши пустые.
    /// Люди — модели жителей базы (<see cref="ResidentFigure"/>), создаются в начале рейда и живут, только пока герой рядом.
    /// </summary>
    public class RoofCamp : MonoBehaviour
    {
        [Serializable]
        public class Person
        {
            [Tooltip("Чья модель и одежда: имя из SurvivorLooks. Пусто — Ада")]
            public string look;
            public Vector3 at;
            public float yaw;
            public WorkPose work;
            [Tooltip("Часовой с ружьём")]
            public bool guard;
            [Tooltip("Гуляет отсюда сюда и обратно (0 — стоит)")]
            public Vector3 walkTo;
            [Tooltip("Остаётся в бою за лодку («Вечерний рейс»), остальные прячутся")]
            public bool stays;
        }

        private class Figure
        {
            public Person who;
            public GameObject root;
            public ResidentFigure look;
            public NavMeshAgent agent;
            public float nextMove, nextShot;
            public bool there;
        }

        private const float Loud = 12f;           // плеск, шаги и ближний бой тише
        private const float TalkDistance = 3.6f, LineSeconds = 5.2f, WalkSpeed = 1.15f;
        private const float GateSeconds = 2.4f, GateDepth = 3.2f;
        private const float GuardReach = 34f, GuardDamage = 40f, BattlePause = 6f; // в бою за лодку часовые берегут патроны: отбивается герой

        [SerializeField] private Rect[] roofs = new Rect[0];
        [SerializeField] private Person[] people = new Person[0];
        [SerializeField] private SurvivorLooks looks;
        [SerializeField] private CharacterSkin ada;
        [SerializeField] private Transform gate;
        [Tooltip("Койка врача: постоял — перевязали")]
        [SerializeField] private HoldSpot medic;
        [SerializeField] private Material shotMaterial;
        [Tooltip("Столько секунд тишины, и на героя больше не злятся")]
        [SerializeField] private float coolSeconds = 60f;
        [Tooltip("Ближе этого люди есть, дальше их не видно и они не считаются")]
        [SerializeField] private float shown = 58f;
        [Tooltip("Записка на столе Ады: лежит, когда «Причал» ушёл")]
        [SerializeField] private GameObject farewell;

        private readonly List<Figure> figures = new List<Figure>();
        private Transform hero;
        private Health heroHealth;
        private Figure chief;
        private CharacterVisual chiefBody;
        private RaidMap map;
        private float nextLook, angryUntil, warnedUntil, saidAt;
        private bool talking, speaking, healed, near;

        /// <summary>Злятся: не говорят и не лечат.</summary>
        public bool IsAngry => Time.time < angryUntil;
        public bool HasHealed => healed;
        public bool IsTalking => talking;
        /// <summary>Идёт бой за лодку (<see cref="CityList"/>): на шум не злятся, не болтают, лишние прячутся, часовые стреляют реже.</summary>
        public bool Battle { get; set; }
        /// <summary>Сколько людей на крышах (0 — «Причал» ушёл).</summary>
        public int Count => figures.Count;
        public Transform Ada => chief?.root.transform;
        public HoldSpot Medic => medic;
        public Transform Gate => gate;

        private void OnEnable() => NoiseEvents.NoiseMade += OnNoise;
        private void OnDisable() => NoiseEvents.NoiseMade -= OnNoise;

        private IEnumerator Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            heroHealth = player != null ? player.GetComponent<Health>() : null;
            bool gone = CityStory.IsDry;
            gate.gameObject.SetActive(!gone && !CityStory.MetAda);
            farewell.SetActive(gone);
            medic.gameObject.SetActive(!gone);
            medic.Allowed = () => !healed && !Battle && !IsAngry && heroHealth != null && heroHealth.Current < heroHealth.Max - 0.5f;
            medic.Done += Heal;
            if (gone || hero == null)
            {
                yield break;
            }
            foreach (Person person in people)
            {
                Seat(person);
            }
            yield return null; // карта рейда готова
            map = FindAnyObjectByType<RaidMap>();
            if (map != null && chief != null)
            {
                map.AddMark(chief.root.transform, "talk", "ui.map.legend.ada");
            }
        }

        private void OnDestroy() => medic.Done -= Heal;

        private void Seat(Person person)
        {
            bool isAda = string.IsNullOrEmpty(person.look);
            var state = new SurvivorState { id = person.look, name = person.look };
            var root = new GameObject(isAda ? "AdaMarsh" : "Roof_" + person.look) { layer = 2 }; // Ignore Raycast: свои пули пролетают
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(person.at + Vector3.up, Quaternion.Euler(0f, person.yaw, 0f));
            var body = root.AddComponent<CapsuleCollider>();
            body.radius = 0.3f;
            body.height = 2f;
            ResidentFigure figure = ResidentFigure.Attach(root, isAda ? ada : looks.SkinFor(state), !isAda && looks.IsFighter(state));
            if (figure == null)
            {
                Destroy(root);
                return;
            }
            var one = new Figure { who = person, root = root, look = figure };
            if (isAda)
            {
                chief = one;
                chiefBody = root.GetComponentInChildren<CharacterVisual>(true);
            }
            else
            {
                looks.Dress(figure, state);
            }
            if (person.walkTo != Vector3.zero)
            {
                one.agent = root.AddComponent<NavMeshAgent>();
                one.agent.baseOffset = 1f;
                one.agent.height = 2f;
                one.agent.radius = 0.35f;
                one.agent.speed = WalkSpeed;
                one.agent.angularSpeed = 260f;
                one.agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            }
            figures.Add(one);
            root.SetActive(false);
        }

        /// <summary>Ещё один человек на крышах: спасённый из «Списка Элиаса» (<see cref="CityList"/>). Приходит из <paramref name="from"/> сам, null — уже на месте.</summary>
        /// <param name="always">Пришёл и на пустые крыши сухого города.</param>
        public ResidentFigure Join(Person person, Vector3? from = null, bool always = false)
        {
            int before = figures.Count;
            if (CityStory.IsDry && !always || hero == null)
            {
                return null; // крыши пустые
            }
            Seat(person);
            if (figures.Count == before)
            {
                return null;
            }
            Figure one = figures[figures.Count - 1];
            if (from != null)
            {
                one.root.transform.position = from.Value;
                one.there = true; // сначала к своему месту, потом гулять
            }
            nextLook = 0f;
            return one.look;
        }

        /// <summary>Дальше человека ведёт тот, кто попросил: уходит с крыш насовсем.</summary>
        public void Release(ResidentFigure figure)
        {
            if (chief != null && chief.look == figure)
            {
                chief = null;
            }
            figures.RemoveAll(one => one.look == figure);
            figure.gameObject.SetActive(true);
        }

        /// <summary>Модель Ады; null — её здесь нет.</summary>
        public ResidentFigure AdaFigure => chief?.look;

        public bool OnRoofs(Vector3 at)
        {
            foreach (Rect roof in roofs)
            {
                if (roof.Contains(new Vector2(at.x, at.z)))
                {
                    return true;
                }
            }
            return false;
        }

        // ---------- Тишина ----------

        private void OnNoise(Vector3 position, float radius)
        {
            if (Battle || radius < Loud || figures.Count == 0 || !OnRoofs(position) || Intruder(position, GuardReach) != null)
            {
                return; // тихо, не здесь или отбиваются от зомби: тут не до обид
            }
            if (Time.time < saidAt + 0.4f)
            {
                angryUntil = IsAngry ? Time.time + coolSeconds : angryUntil; // очередь — это один шум
                return;
            }
            saidAt = Time.time;
            if (Time.time < warnedUntil || IsAngry)
            {
                bool first = !IsAngry;
                angryUntil = Time.time + coolSeconds;
                warnedUntil = angryUntil;
                if (first)
                {
                    RaidNotice.Show(Loc.Get("ui.raid.roofs_angry"), 7f);
                    foreach (Figure one in figures)
                    {
                        if (one.who.guard && one.look.Shoots)
                        {
                            one.look.Aim();
                        }
                    }
                }
            }
            else
            {
                warnedUntil = Time.time + coolSeconds;
                RaidNotice.Show(Loc.Get("ui.raid.roofs_shot"), 6f);
            }
        }

        /// <summary>Ближайший живой враг на крышах.</summary>
        private Health Intruder(Vector3 from, float reach)
        {
            Health best = null;
            float least = reach * reach;
            foreach (Health one in Health.All)
            {
                if (one.Team != Team.Enemy || !one.IsAlive)
                {
                    continue;
                }
                float far = (one.transform.position - from).sqrMagnitude;
                if (far < least && OnRoofs(one.transform.position))
                {
                    least = far;
                    best = one;
                }
            }
            return best;
        }

        // ---------- Каждый кадр ----------

        private void Update()
        {
            if (hero == null || figures.Count == 0)
            {
                return;
            }
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.4f;
                near = false;
                foreach (Figure one in figures)
                {
                    bool close = Flat(one.root.transform.position - hero.position).sqrMagnitude < shown * shown &&
                                 (!Battle || one == chief || one.who.guard || one.who.stays);
                    if (one.root.activeSelf != close)
                    {
                        one.root.SetActive(close);
                    }
                    near |= close;
                }
            }
            if (!near)
            {
                return;
            }
            foreach (Figure one in figures)
            {
                if (one.root.activeSelf)
                {
                    Tick(one);
                }
            }
            if (chief != null && !Battle && !talking && Time.time >= chief.nextMove && Flat(chief.root.transform.position - hero.position).magnitude < TalkDistance)
            {
                StartCoroutine(Talk());
            }
        }

        private void Tick(Figure one)
        {
            Transform body = one.root.transform;
            Vector3 toHero = Flat(hero.position - body.position);
            WorkPose work = one.who.work;
            if (one.who.guard)
            {
                Guard(one, body);
                one.look.Show(false, true, true, WorkPose.None);
                return;
            }
            bool looksAtHero = one == chief ? toHero.magnitude < 9f : toHero.magnitude < 2.6f || IsAngry && toHero.magnitude < 16f;
            if (one.agent != null)
            {
                Walk(one, looksAtHero);
            }
            if (looksAtHero && toHero.sqrMagnitude > 0.05f)
            {
                work = WorkPose.None; // оторвался от дела, смотрит на героя
                Turn(body, Quaternion.LookRotation(toHero).eulerAngles.y);
            }
            else if (one.agent == null)
            {
                Turn(body, one.who.yaw);
            }
            one.look.Show(false, false, false, work != WorkPose.None && one.look.Can(work) ? work : WorkPose.None);
            if (one == chief)
            {
                chiefBody.SetFlag("Talk", speaking);
            }
        }

        private static void Turn(Transform body, float yaw) =>
            body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.Euler(0f, yaw, 0f), 220f * Time.deltaTime);

        private static void Walk(Figure one, bool stop)
        {
            if (!one.agent.isOnNavMesh)
            {
                return;
            }
            one.agent.isStopped = stop;
            one.agent.updateRotation = !stop;
            if (stop || Time.time < one.nextMove || one.agent.pathPending || one.agent.hasPath && one.agent.remainingDistance > 0.4f)
            {
                return;
            }
            one.there = !one.there;
            one.agent.SetDestination(one.there ? one.who.walkTo : one.who.at);
            one.nextMove = Time.time + UnityEngine.Random.Range(9f, 16f);
        }

        private void Guard(Figure one, Transform body)
        {
            Health target = Intruder(body.position, GuardReach);
            if (target == null)
            {
                Turn(body, IsAngry ? Quaternion.LookRotation(Flat(hero.position - body.position)).eulerAngles.y : one.who.yaw);
                return;
            }
            Vector3 way = Flat(target.transform.position - body.position);
            if (way.sqrMagnitude > 0.05f)
            {
                Turn(body, Quaternion.LookRotation(way).eulerAngles.y);
            }
            if (!one.look.Shoots || !one.look.Aim() || Time.time < one.nextShot || Vector3.Angle(body.forward, way) > 8f)
            {
                return;
            }
            one.nextShot = Time.time + UnityEngine.Random.Range(1.1f, 1.5f) * (Battle ? BattlePause : 1f);
            one.look.Fire(1.1f);
            SoundPlayer.PlayAt("shot_turret", body.position, 0.8f);
            StartCoroutine(Streak(one.look.Barrel, target.transform.position));
            target.TakeDamage(GuardDamage);
        }

        /// <summary>След пули часового.</summary>
        private IEnumerator Streak(Vector3 from, Vector3 to)
        {
            var line = new GameObject("GuardShot").AddComponent<LineRenderer>();
            line.sharedMaterial = shotMaterial;
            line.widthMultiplier = 0.06f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.SetPositions(new[] { from, to });
            yield return new WaitForSeconds(0.06f);
            Destroy(line.gameObject);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ---------- Ада ----------

        private IEnumerator Talk()
        {
            talking = true;
            if (IsAngry)
            {
                yield return Say("ui.raid.ada_angry");
            }
            else if (!CityStory.MetAda)
            {
                for (int i = 1; i <= 5; i++)
                {
                    yield return Say("ui.raid.ada_" + i);
                    if (IsAngry)
                    {
                        break; // выстрелил посреди разговора
                    }
                }
                if (!IsAngry)
                {
                    GameSession.Instance.AddStat(CityStory.StatAda);
                    yield return OpenGate();
                }
            }
            else
            {
                if (!CityStory.IsDry) // в сухой город она вернулась только за последними
                {
                    yield return Say(Word());
                }
                if (!IsAngry)
                {
                    string list = CityList.AdaWord();
                    if (list != null)
                    {
                        yield return Say(list);
                    }
                }
            }
            // Пока не отойдёт, второй раз не заговорит
            while (chief != null && Flat(chief.root.transform.position - hero.position).magnitude < TalkDistance + 2f)
            {
                yield return null;
            }
            if (chief != null)
            {
                chief.nextMove = Time.time + 4f;
            }
            talking = false;
        }

        /// <summary>Что скажет знакомому.</summary>
        private static string Word()
        {
            if (CityStory.IsKept)
            {
                return CityStory.BoatReady ? "ui.raid.ada_boat" : "ui.raid.ada_kept";
            }
            if (GameSession.Instance.IsBossDefeated(CityStory.LocationId))
            {
                return "ui.raid.ada_choice";
            }
            return GameSession.Instance.GetStat(CityStory.StatOrder) > 0 ? "ui.raid.ada_order" : "ui.raid.ada_boss";
        }

        private IEnumerator Say(string key)
        {
            speaking = key != "ui.raid.ada_2"; // вторую реплику говорит Вилли
            RaidNotice.Show(Loc.Get(key), LineSeconds + 0.4f);
            yield return new WaitForSeconds(LineSeconds);
            speaking = false;
        }

        private IEnumerator OpenGate()
        {
            RaidNotice.Show(Loc.Get("ui.raid.ada_gate"), 8f);
            SoundPlayer.PlayAt("gate_metal", gate.position);
            Vector3 from = gate.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / GateSeconds)
            {
                gate.position = from + Vector3.down * (GateDepth * t);
                yield return null;
            }
            gate.gameObject.SetActive(false);
        }

        // ---------- Врач ----------

        private void Heal()
        {
            healed = true;
            heroHealth.Heal(heroHealth.Max);
            SoundPlayer.PlayAt("pickup", hero.position);
            RaidNotice.Show(Loc.Get("ui.raid.roofs_healed"), 6f);
        }

#if UNITY_EDITOR
        public void SetupInEditor(Rect[] places, Person[] crowd, SurvivorLooks skins, CharacterSkin adaSkin, Transform barrier, HoldSpot doctor, Material shot, GameObject note)
        {
            roofs = places;
            people = crowd;
            looks = skins;
            ada = adaSkin;
            gate = barrier;
            medic = doctor;
            shotMaterial = shot;
            farewell = note;
        }
#endif
    }
}
