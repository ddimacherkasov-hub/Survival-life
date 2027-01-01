using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Вечерний рейс», финал «Списка Элиаса». Все дома, и Ада зовёт лодку за теми, кому на крышах не место. Герой зажигает фонарь у причала,
    /// и на свет лезет весь город: три волны с трёх мостков. Половина идёт на героя, половина — к людям у причала; у людей общее здоровье.
    /// Помогают спасённые, каждый один раз, надо подойти: Лукас перегораживает сетью один из двух мостков, Гордон роняет контейнер на третьи,
    /// Ирэн смывает всех, кто не на этой крыше, Марта лечит героя и людей. Отбились — подходит лодка, люди уезжают, задание готово сразу.
    /// Людей не удержали — никто не гибнет: лодка повернула, фонарь можно зажечь снова.
    /// Сухой город: лодки нет, последних уводит Ада, а вместо потока Ирэн рвёт бочки с топливом у мостков.
    /// Готовится только в начале рейда: чтобы кран и люди не появлялись на глазах.
    /// </summary>
    public partial class CityList
    {
        private const int South = 0, West = 1, East = 2;
        private const float StuckSeconds = 9f;
        private const float RailNorth = 6f;         // северный бортик крыши: за ним причалила лодка
        private const float WaveClose = 16f;        // ближе к герою не вылезают
        private const float FarAway = 60f, FarSeconds = 12f; // ушёл с крыш — рейс сорван
        private const int EveningXp = 400;

        [Serializable]
        public class EveningWave
        {
            public int walkers = 10, runners = 2, divers;
            [Tooltip("Откуда: 0 — юг, 1 — запад, 2 — восток")]
            public int[] sides = { 0 };
            [Tooltip("Через сколько секунд вылезает следующий")]
            public float every = 1.8f;
        }

        [Header("Вечерний рейс")]
        [Tooltip("Фонарь, лодка, сети — всё, что есть только к финалу")]
        [SerializeField] private GameObject eveningRoot;
        [Tooltip("Кран Гордона: остаётся и после")]
        [SerializeField] private GameObject eveningCrane;
        [SerializeField] private HoldSpot lantern;
        [SerializeField] private Light lanternLight;
        [Tooltip("Марта, Лукас, Гордон, Ирэн — где стоят в этом бою")]
        [SerializeField] private RoofCamp.Person[] helpers = new RoofCamp.Person[0];
        [Tooltip("Кого увозит лодка. Стоят у причала")]
        [SerializeField] private RoofCamp.Person[] travellers = new RoofCamp.Person[0];
        [SerializeField] private RoofCamp.Person adaDry;
        [SerializeField] private Transform crowdPlace;
        [SerializeField] private float crowdHealth = 420f, crowdRadius = 1.1f;
        [SerializeField] private HoldSpot healSpot, dropSpot, floodSpot;
        [Tooltip("Где можно натянуть сеть (юг, запад) и сами сети на мостках")]
        [SerializeField] private HoldSpot[] netSpots = new HoldSpot[0];
        [SerializeField] private GameObject[] netWalls = new GameObject[0];
        [SerializeField] private Transform container;
        [SerializeField] private GameObject containerBlock, containerRopes;
        [SerializeField] private Vector3 dropHalf = new Vector3(2.6f, 0f, 4f);
        [SerializeField] private FerryWave floodPrefab;
        [Tooltip("Где кончаются мостки у этой крыши: юг, запад, восток")]
        [SerializeField] private Vector3[] bridges = new Vector3[0];
        [SerializeField] private Transform boat;
        [SerializeField] private Vector3[] boatWay = new Vector3[0];
        [SerializeField] private float boatDeck = 0.88f, boatSpeed = 6f;
        [SerializeField] private Vector3 eveningDryWay;
        [SerializeField] private ZombieAI eveningDiver;
        [SerializeField] private ParticleSystem climbSplash;
        [Tooltip("Где вылезают: по три места на юг, запад, восток")]
        [SerializeField] private Vector3[] climbs = new Vector3[0];
        [SerializeField] private Rect eveningRoof;
        [Tooltip("Сколько живых сразу: телефон")]
        [SerializeField] private int mostAlive = 13;
        [SerializeField] private float prepareSeconds = 24f, restSeconds = 8f, waveLimit = 80f;
        [Tooltip("Доля врагов, что не выпутается из сети Лукаса")]
        [SerializeField] private float netShare = 0.5f;
        [SerializeField] private EveningWave[] waves = new EveningWave[0];

        private readonly List<ZombieAI> raiders = new List<ZombieAI>();
        private readonly List<ResidentFigure> leaving = new List<ResidentFigure>(), aboard = new List<ResidentFigure>();
        private readonly HashSet<ZombieAI> forCrowd = new HashSet<ZombieAI>();
        private Health crowd, heroHealth;
        private EveningHud hud;
        private bool eveningSet, battle, preparing, lost, healUsed, dropUsed, floodUsed;
        private int netSide = -1, wave, coming;
        private NavMeshPath way;
        private readonly Dictionary<ZombieAI, (Vector3 at, float since)> stood = new Dictionary<ZombieAI, (Vector3 at, float since)>();
        private float nextHerd, farSince, containerTop, lanternPower, nextMark;
        private readonly List<(HoldSpot spot, Transform mark)> marks = new List<(HoldSpot, Transform)>(); // «!» над тем, кто может помочь

        /// <summary>Для проверок.</summary>
        public bool EveningSet => eveningSet;
        public bool InBattle => battle;
        public int WaveNow => wave;
        public Health Crowd => crowd;
        public HoldSpot Lantern => lantern;
        public HoldSpot HealSpot => healSpot;
        public HoldSpot DropSpot => dropSpot;
        public HoldSpot FloodSpot => floodSpot;
        public HoldSpot[] NetSpots => netSpots;
        public Transform Boat => boat;

        /// <summary>Мотор лодки: слышно, пока она на воде (<see cref="WorldSounds"/>).</summary>
        public Transform Engine => boat != null && boat.gameObject.activeInHierarchy ? boat : null;
        public IReadOnlyList<ZombieAI> Raiders => raiders;

        private void HideEvening()
        {
            eveningRoot.SetActive(false);
            eveningCrane.SetActive(false);
        }

        private void SetEvening()
        {
            eveningSet = true;
            eveningRoot.SetActive(true);
            eveningCrane.SetActive(true);
            boat.gameObject.SetActive(false);
            containerBlock.SetActive(false);
            containerTop = container.position.y;
            lanternPower = lanternLight.intensity;
            lanternLight.gameObject.SetActive(false);
            foreach (GameObject wall in netWalls)
            {
                wall.SetActive(false);
            }
            hero.TryGetComponent(out heroHealth);
            martaHome = helpers[0]; // слова про письмо скажет там, где стоит сейчас
            foreach (RoofCamp.Person one in helpers)
            {
                roofs.Join(one, null, true);
            }
            foreach (RoofCamp.Person one in travellers)
            {
                ResidentFigure body = roofs.Join(one, null, true);
                if (body != null)
                {
                    leaving.Add(body);
                }
            }
            if (CityStory.IsDry)
            {
                roofs.Join(adaDry, null, true);
            }

            var target = new GameObject("Travellers") { layer = 2 }; // Ignore Raycast: свои пули пролетают
            target.transform.position = crowdPlace.position + Vector3.up;
            var body2 = target.AddComponent<CapsuleCollider>();
            body2.radius = crowdRadius;
            body2.height = 2f;
            body2.isTrigger = true;
            crowd = target.AddComponent<Health>();
            crowd.SetTeam(Team.Player);
            crowd.Configure(crowdHealth * RaidDanger.EnemyDamage, 0.1f); // на уровнях II и III бьют сильнее: иначе людей не удержать
            crowd.enabled = false; // пока боя нет, их не трогают
            crowd.Died += Lose;

            lantern.Allowed = () => !battle && !lost && CityStory.EveningReady && !roofs.IsTalking;
            lantern.Done += LightUp;
            healSpot.Allowed = () => battle && !healUsed && (heroHealth.Current < heroHealth.Max * 0.75f || crowd.Current < crowd.Max * 0.75f);
            healSpot.Done += MartaHeals;
            dropSpot.Allowed = () => battle && !preparing && !dropUsed;
            dropSpot.Done += () => StartCoroutine(DropContainer());
            floodSpot.Allowed = () => battle && !preparing && !floodUsed && Outside() > 0;
            floodSpot.Done += () => StartCoroutine(Flood());
            for (int i = 0; i < netSpots.Length; i++)
            {
                int side = i;
                netSpots[i].Allowed = () => battle && netSide < 0;
                netSpots[i].Done += () => PutNet(side);
            }
            foreach (HoldSpot spot in new[] { healSpot, dropSpot, floodSpot, netSpots[0], netSpots[1] })
            {
                Transform mark = Instantiate(sign, eveningRoot.transform).transform;
                mark.position = spot.Place + Vector3.up * 2.9f;
                mark.gameObject.SetActive(false);
                marks.Add((spot, mark));
            }
            MarkLantern(true);
            BeHeard();
        }

        private void MarkLantern(bool on)
        {
            if (on)
            {
                map.AddMark(lantern.transform, "lever", "ui.map.legend.evening");
            }
            else
            {
                map.RemoveMark(lantern.transform);
            }
        }

        private void LightUp()
        {
            if (!battle)
            {
                StartCoroutine(Battle());
            }
        }

        // ---------- Ход боя ----------

        private IEnumerator Battle()
        {
            battle = preparing = true;
            wave = 0;
            netSide = -1;
            healUsed = dropUsed = floodUsed = false;
            roofs.Battle = true;
            MarkLantern(false);
            lanternLight.gameObject.SetActive(true);
            SoundPlayer.PlayAt("switch_heavy", lantern.transform.position);
            if (!CityStory.IsDry)
            {
                SoundPlayer.PlayAt("boat_horn", hero.position + Flat(boatWay[0] - hero.position).normalized * 24f, 0.6f, 1f, 2.5f); // лодка ответила издали
            }
            crowd.ResetHealth();
            hud = EveningHud.Show(crowd);
            string dry = CityStory.IsDry ? "_dry" : "";
            StartCoroutine(Lines("ui.raid.evening_1" + dry, "ui.raid.evening_2", "ui.raid.evening_3" + dry));
            for (float left = prepareSeconds; left > 0f && battle; left -= Time.deltaTime)
            {
                hud.Say(Loc.Format("ui.raid.evening_soon", Mathf.CeilToInt(left)));
                yield return null;
            }
            if (!battle)
            {
                yield break; // ушёл с крыш, пока готовились
            }
            if (netSide < 0)
            {
                PutNet(West); // никто не показал — Лукас решил сам
            }
            preparing = false;
            crowd.enabled = true;
            for (wave = 1; wave <= waves.Length && battle; wave++)
            {
                EveningWave now = waves[wave - 1];
                RaidNotice.Show(Loc.Get("ui.raid.evening_wave_" + wave), 5f);
                SoundPlayer.PlayAt("dock_bell", lantern.transform.position);
                SoundPlayer.PlayAt("zombie_alert", bridges[now.sides[0]], 1f, 0.7f, 1.2f);
                StartCoroutine(SendWave(now));
                float until = Time.time + waveLimit;
                yield return null;
                while (battle && (coming > 0 || Alive() > 0) && Time.time < until)
                {
                    hud.Say(Loc.Format("ui.raid.evening_hud", wave, waves.Length, coming + Alive()));
                    yield return null;
                }
                if (!battle || wave == waves.Length)
                {
                    break;
                }
                crowd.Heal(crowd.Max * 0.25f);
                for (float left = restSeconds; left > 0f && battle; left -= Time.deltaTime)
                {
                    hud.Say(Loc.Format("ui.raid.evening_rest", Mathf.CeilToInt(left)));
                    yield return null;
                }
            }
            if (battle)
            {
                yield return Win();
            }
        }

        private IEnumerator SendWave(EveningWave now)
        {
            float more = Mathf.Min(1.3f, RaidDanger.Zombies); // на уровнях II и III больше, но в меру: телефон
            int walkers = Mathf.RoundToInt(now.walkers * more), runners = Mathf.RoundToInt(now.runners * more), all = walkers + runners + now.divers;
            var queue = new List<ZombieAI>();
            for (int i = 0; i < all; i++)
            {
                // Бегуны вразбивку, водолаз последним
                queue.Add(i >= walkers + runners ? eveningDiver : runners > 0 && i % Mathf.Max(2, (walkers + runners) / runners) == 1 ? waveRunner : waveWalker);
            }
            coming = all;
            int number = 0;
            float tangled = 0f;
            foreach (ZombieAI prefab in queue)
            {
                int side = now.sides[number % now.sides.Length];
                if (side == netSide)
                {
                    tangled += netShare; // часть так и осталась в сети
                    if (tangled >= 1f && prefab != eveningDiver)
                    {
                        tangled -= 1f;
                        number++;
                        coming--;
                        continue;
                    }
                }
                while (battle && Alive() >= mostAlive)
                {
                    yield return new WaitForSeconds(0.3f);
                }
                if (!battle)
                {
                    break;
                }
                Climb(prefab, side, number++);
                coming--;
                yield return new WaitForSeconds(now.every);
            }
            coming = 0;
        }

        /// <summary>Вылез из воды на соседнюю крышу. Закрытой стороной никто не идёт: лезут там, где открыто.</summary>
        private void Climb(ZombieAI prefab, int side, int number)
        {
            for (int k = 0; k < 3 && (side == netSide || side == East && containerBlock.activeSelf); k++)
            {
                side = (side + 1) % 3;
            }
            Vector3 at = climbs[side * 3 + number % 3];
            for (int k = 1; k < 3 && Flat(at - hero.position).magnitude < WaveClose; k++)
            {
                at = climbs[side * 3 + (number + k) % 3];
            }
            Vector2 off = Random.insideUnitCircle * 1.5f;
            if (!NavMesh.SamplePosition(at + new Vector3(off.x, 0f, off.y), out NavMeshHit hit, 5f, NavMesh.AllAreas) || !Reaches(hit.position) &&
                (!NavMesh.SamplePosition(climbs[side * 3], out hit, 5f, NavMesh.AllAreas) || !Reaches(hit.position)))
            {
                return; // отсюда к людям не дойти
            }
            float half = prefab.Data != null ? prefab.Data.scale : 1f;
            ZombieAI one = Instantiate(prefab, hit.position + Vector3.up * half, Quaternion.LookRotation(Flat(crowdPlace.position - hit.position)));
            one.name = prefab.name + "_Evening_" + number;
            raiders.Add(one);
            if (number % 2 == 1)
            {
                forCrowd.Add(one);
            }
            nextHerd = Mathf.Min(nextHerd, Time.time + 0.2f); // встанет на дорогу — и сразу в бой
            if (!CityStory.IsDry)
            {
                climbSplash.transform.position = new Vector3(hit.position.x, climbSplash.transform.position.y, hit.position.z);
                climbSplash.Play(true);
                SoundPlayer.PlayAt("step_water", hit.position, 1f, 0.7f);
            }
        }

        private bool Reaches(Vector3 from)
        {
            way ??= new NavMeshPath();
            return NavMesh.SamplePosition(crowdPlace.position, out NavMeshHit to, 4f, NavMesh.AllAreas) &&
                   NavMesh.CalculatePath(from, to.position, NavMesh.AllAreas, way) && way.status == NavMeshPathStatus.PathComplete;
        }

        private int Alive()
        {
            raiders.RemoveAll(one => one == null || one.IsDead);
            return raiders.Count;
        }

        /// <summary>Кто потерял дорогу, идёт снова: один на героя, другой к людям.</summary>
        private void Herd()
        {
            nextHerd = Time.time + 2.5f;
            foreach (ZombieAI one in raiders)
            {
                if (one == null || one.IsDead)
                {
                    continue;
                }
                if (containerBlock.activeSelf && one.transform.position.x > eveningRoof.xMax || Stuck(one))
                {
                    SwimAround(one);
                    continue;
                }
                if (one.IsBusy)
                {
                    continue;
                }
                if (forCrowd.Contains(one) && crowd.enabled && crowd.IsAlive)
                {
                    Vector2 aside = Random.insideUnitCircle * 1.6f;
                    one.WakeAndInvestigate(crowdPlace.position + new Vector3(aside.x, 0f, aside.y));
                    one.ApplyHaste(1.4f, 14f); // к людям идут, а не бредут
                }
                else
                {
                    one.HuntPlayer(30f);
                }
            }
        }

        /// <summary>Застрял по дороге: давно стоит на чужой крыше, и волна из-за него одного не кончается.</summary>
        private bool Stuck(ZombieAI one)
        {
            Vector3 at = one.transform.position;
            if (OnMain(at) || !stood.TryGetValue(one, out var last) || Flat(at - last.at).sqrMagnitude > 1f)
            {
                stood[one] = (at, Time.time);
                return false;
            }
            if (Time.time - last.since < StuckSeconds)
            {
                return false;
            }
            stood[one] = (at, Time.time);
            return true;
        }

        /// <summary>Остался за упавшим контейнером или застрял: переплывает и вылезает с юга.</summary>
        private void SwimAround(ZombieAI one)
        {
            Vector3 to = climbs[South * 3 + Random.Range(0, 3)];
            if (Flat(one.transform.position - hero.position).magnitude < WaveClose || !NavMesh.SamplePosition(to, out NavMeshHit hit, 5f, NavMesh.AllAreas) ||
                !one.TryGetComponent(out NavMeshAgent agent))
            {
                return; // на глазах у героя не пропадает
            }
            agent.Warp(hit.position);
            stood.Remove(one);
            nextHerd = Mathf.Min(nextHerd, Time.time + 0.3f);
        }

        private void TickEvening()
        {
            if (!eveningSet)
            {
                return;
            }
            if (lanternLight.gameObject.activeSelf)
            {
                lanternLight.intensity = lanternPower * (0.88f + 0.12f * Mathf.PerlinNoise(Time.time * 4f, 0f));
            }
            foreach (ResidentFigure one in aboard)
            {
                one.Show(false, false, false, WorkPose.None);
            }
            foreach (var (_, mark) in marks)
            {
                mark.Rotate(0f, 110f * Time.deltaTime, 0f, Space.World);
            }
            if (Time.time >= nextMark)
            {
                nextMark = Time.time + 0.2f;
                foreach (var (spot, mark) in marks)
                {
                    mark.gameObject.SetActive(spot.gameObject.activeSelf && spot.Allowed());
                }
            }
            if (!battle)
            {
                return;
            }
            if (!preparing && Time.time >= nextHerd)
            {
                Herd();
            }
            if (Near(crowdPlace, FarAway) || !heroHealth.IsAlive)
            {
                farSince = Time.time;
            }
            else if (Time.time - farSince > FarSeconds)
            {
                Lose();
            }
        }

        // ---------- Чем помогают ----------

        private void PutNet(int side)
        {
            netSide = side;
            netWalls[side].SetActive(true);
            foreach (HoldSpot spot in netSpots)
            {
                spot.gameObject.SetActive(false);
            }
            SoundPlayer.PlayAt("net_pull", netWalls[side].transform.position);
            RaidNotice.Show(Loc.Get("ui.raid.evening_net_" + side), 6f);
        }

        private void MartaHeals()
        {
            healUsed = true;
            heroHealth.Heal(heroHealth.Max);
            crowd.Heal(crowd.Max * 0.5f);
            healSpot.gameObject.SetActive(false);
            SoundPlayer.PlayAt("heal", hero.position);
            RaidNotice.Show(Loc.Get("ui.raid.evening_healed"), 5f);
        }

        /// <summary>Контейнер падает на восточные мостки: давит всех под собой и закрывает проход до конца боя.</summary>
        private IEnumerator DropContainer()
        {
            dropUsed = true;
            dropSpot.gameObject.SetActive(false);
            RaidNotice.Show(Loc.Get("ui.raid.evening_drop"), 5f);
            containerRopes.SetActive(false); // отцепили
            Vector3 top = container.position;
            for (float speed = 0f; container.position.y > 0f;)
            {
                speed += 26f * Time.deltaTime;
                container.position = new Vector3(top.x, Mathf.Max(0f, container.position.y - speed * Time.deltaTime), top.z);
                yield return null;
            }
            EffectPool.Stomp(container.position, 4.5f);
            IsometricCameraFollow.ShakeMain(0.35f, 0.5f);
            SoundPlayer.PlayAt("stomp", container.position);
            SoundPlayer.PlayAt("supply_land", container.position);
            foreach (ZombieAI one in raiders.ToArray())
            {
                if (one == null || one.IsDead)
                {
                    continue;
                }
                Vector3 d = Flat(one.transform.position - container.position);
                if (Mathf.Abs(d.x) < dropHalf.x && Mathf.Abs(d.z) < dropHalf.z)
                {
                    Kill(one, d);
                }
            }
            containerBlock.SetActive(true);
        }

        /// <summary>Сколько врагов смоет: все, кто ещё не на этой крыше.</summary>
        private int Outside()
        {
            int count = 0;
            foreach (ZombieAI one in raiders)
            {
                count += one != null && !one.IsDead && !OnMain(one.transform.position) ? 1 : 0;
            }
            return count;
        }

        private bool OnMain(Vector3 at) => eveningRoof.Contains(new Vector2(at.x, at.z));

        /// <summary>Ирэн открыла затвор: вода идёт по протокам вокруг крыши. В сухом городе вместо неё рвутся бочки у мостков.</summary>
        private IEnumerator Flood()
        {
            floodUsed = true;
            floodSpot.gameObject.SetActive(false);
            bool dry = CityStory.IsDry;
            RaidNotice.Show(Loc.Get(dry ? "ui.raid.evening_blast" : "ui.raid.evening_flood"), 5f);
            SoundPlayer.PlayAt("siren", floodSpot.transform.position, 0.6f);
            yield return new WaitForSeconds(1.4f);
            IsometricCameraFollow.ShakeMain(0.3f, 1.2f);
            if (dry)
            {
                foreach (Vector3 at in bridges)
                {
                    Vector3 out3 = at + Flat(at - new Vector3(eveningRoof.center.x, 0f, eveningRoof.center.y)).normalized * 6f;
                    EffectPool.Explosion(out3 + Vector3.up * 0.3f, 5f);
                    SoundPlayer.PlayAt("explosion", out3);
                    yield return new WaitForSeconds(0.25f);
                }
            }
            else
            {
                SoundPlayer.PlayAt("flood_rush", hero.position);
                float north = eveningRoof.yMax + 3f, south = eveningRoof.yMin;
                foreach (float x in new[] { eveningRoof.xMin - 7.4f, eveningRoof.xMin - 3.1f, eveningRoof.xMax + 2.4f, eveningRoof.xMax + 6.4f })
                {
                    Surge(new Vector3(x, 0f, north), Vector3.back, north - south + 8f);
                }
                foreach (float z in new[] { south - 2.6f, south - 7.1f })
                {
                    Surge(new Vector3(eveningRoof.xMin - 6f, 0f, z), Vector3.right, eveningRoof.width + 12f);
                }
                yield return new WaitForSeconds(0.9f);
            }
            foreach (ZombieAI one in raiders.ToArray())
            {
                if (one != null && !one.IsDead && !OnMain(one.transform.position))
                {
                    Kill(one, dry ? Flat(one.transform.position - crowdPlace.position) : Vector3.back);
                    yield return null;
                }
            }
        }

        private void Surge(Vector3 from, Vector3 way, float length) => Instantiate(floodPrefab).Run(from, way, length, 4.3f, 20f, null, null);

        private static void Kill(ZombieAI one, Vector3 way)
        {
            one.Shove(way.sqrMagnitude > 0.01f ? way.normalized : Vector3.back, 2.5f);
            if (one.TryGetComponent(out Health health))
            {
                health.TakeDamage(health.Current); // ровно сколько есть: иначе над врагом выскочит «99999»
                if (health.IsAlive)
                {
                    health.TakeDamage(99999f); // броня съела часть
                }
            }
        }

        // ---------- Чем кончилось ----------

        /// <summary>Людей не удержали или герой ушёл. Никто не погиб: лодка повернула, фонарь можно зажечь снова.</summary>
        private void Lose()
        {
            if (!battle)
            {
                return;
            }
            EndBattle();
            lost = true;
            RaidNotice.Show(Loc.Get(CityStory.IsDry ? "ui.raid.evening_lost_dry" : "ui.raid.evening_lost"), 9f);
            StartCoroutine(TryAgain());
        }

        private IEnumerator TryAgain()
        {
            lanternLight.gameObject.SetActive(false);
            yield return new WaitForSeconds(20f);
            for (float until = Time.time + 60f; Alive() > 0 && Time.time < until;) // сначала разберись с теми, кто уже здесь
            {
                yield return new WaitForSeconds(1f);
            }
            yield return LiftContainer();
            foreach (GameObject wall in netWalls)
            {
                wall.SetActive(false);
            }
            foreach (HoldSpot spot in new[] { healSpot, dropSpot, floodSpot, netSpots[0], netSpots[1] })
            {
                spot.gameObject.SetActive(true);
            }
            lost = false;
            MarkLantern(true);
        }

        private void EndBattle()
        {
            battle = preparing = false;
            coming = 0;
            crowd.enabled = false;
            roofs.Battle = false;
            forCrowd.Clear();
            if (hud != null)
            {
                hud.Close();
            }
        }

        private IEnumerator LiftContainer()
        {
            containerBlock.SetActive(false);
            containerRopes.SetActive(true);
            while (container.position.y < containerTop)
            {
                container.position = Vector3.MoveTowards(container.position, new Vector3(container.position.x, containerTop, container.position.z), 2.2f * Time.deltaTime);
                yield return null;
            }
        }

        private IEnumerator Win()
        {
            // Отбились — это уже навсегда, даже если герой не досмотрит
            Session.AddStat(CityStory.StatEvening);
            RaidXp.ReportXp(EveningXp);
            EndBattle();
            foreach (GameObject wall in netWalls)
            {
                wall.SetActive(false);
            }
            foreach (HoldSpot spot in new[] { healSpot, dropSpot, floodSpot })
            {
                spot.gameObject.SetActive(false);
            }
            StartCoroutine(LiftContainer());
            if (CityStory.IsDry)
            {
                yield return Lines("ui.raid.evening_won_dry");
                LeaveOnFoot();
            }
            else
            {
                StartCoroutine(Lines("ui.raid.evening_won"));
                yield return Sail();
            }
            yield return Lines("ui.raid.evening_gift_1", "ui.raid.evening_gift_2");
        }

        /// <summary>Лодка подходит к бортику, люди перелезают, лодка уходит той же дорогой.</summary>
        private IEnumerator Sail()
        {
            boat.gameObject.SetActive(true);
            boat.SetPositionAndRotation(boatWay[0], Quaternion.LookRotation(boatWay[1] - boatWay[0]));
            SoundPlayer.PlayAt("boat_horn", hero.position + Flat(boat.position - hero.position).normalized * 20f, 0.8f);
            for (int i = 1; i < boatWay.Length; i++)
            {
                yield return Steer(boatWay[i], i == boatWay.Length - 1);
            }
            for (int i = 0; i < leaving.Count; i++)
            {
                roofs.Release(leaving[i]);
                aboard.Add(leaving[i]);
                StartCoroutine(Board(leaving[i], i));
                yield return new WaitForSeconds(1.3f);
            }
            yield return new WaitForSeconds(3f);
            StartCoroutine(Lines("ui.raid.evening_leave"));
            SoundPlayer.PlayAt("boat_horn", boat.position);
            yield return Steer(boatWay[boatWay.Length - 1] + Vector3.left * 26f + Vector3.forward * 6f, false);
            yield return Steer(boatWay[boatWay.Length - 1] + Vector3.left * 60f + Vector3.forward * 26f, false);
            aboard.Clear();
            boat.gameObject.SetActive(false);
        }

        private IEnumerator Steer(Vector3 to, bool stop)
        {
            while (true)
            {
                Vector3 way = Flat(to - boat.position);
                if (way.magnitude < 0.3f)
                {
                    yield break;
                }
                float pace = stop ? Mathf.Clamp(way.magnitude * 0.7f, 0.8f, boatSpeed) : boatSpeed;
                boat.position = Vector3.MoveTowards(boat.position, new Vector3(to.x, boat.position.y, to.z), pace * Time.deltaTime);
                if (way.magnitude > 1f)
                {
                    boat.rotation = Quaternion.RotateTowards(boat.rotation, Quaternion.LookRotation(way), 40f * Time.deltaTime);
                }
                yield return null;
            }
        }

        /// <summary>Дошёл до бортика, перелез, встал на палубе.</summary>
        private IEnumerator Board(ResidentFigure body, int number)
        {
            Transform man = body.transform;
            Vector3 deck = new Vector3(0f, 1f, -1.9f + number * 1.15f), seat = boat.TransformPoint(deck);
            yield return Step(body, new Vector3(seat.x, 1f, RailNorth - 1f), 2f, 0f);
            yield return Step(body, new Vector3(seat.x, 1f, RailNorth + 0.6f), 1.4f, boatDeck + 0.35f);
            yield return Step(body, new Vector3(seat.x, 1f, seat.z), 1.4f, boatDeck);
            man.SetParent(boat, true);
        }

        private static IEnumerator Step(ResidentFigure body, Vector3 to, float pace, float height)
        {
            Transform man = body.transform;
            float from = body.Raised, length = Mathf.Max(0.1f, Flat(to - man.position).magnitude);
            while (Flat(to - man.position).magnitude > 0.05f)
            {
                Vector3 way = Flat(to - man.position);
                man.position = Vector3.MoveTowards(man.position, new Vector3(to.x, man.position.y, to.z), pace * Time.deltaTime);
                man.rotation = Quaternion.RotateTowards(man.rotation, Quaternion.LookRotation(way), 400f * Time.deltaTime);
                body.Raised = Mathf.Lerp(from, height, 1f - way.magnitude / length);
                yield return null;
            }
            body.Raised = height;
        }

        /// <summary>Сухой город: последние уходят пешком вслед за Адой.</summary>
        private void LeaveOnFoot()
        {
            if (roofs.AdaFigure != null)
            {
                leaving.Insert(0, roofs.AdaFigure);
            }
            foreach (ResidentFigure body in leaving)
            {
                roofs.Release(body);
                WalkAway(body, eveningDryWay, null);
            }
            leaving.Clear();
        }

#if UNITY_EDITOR
        /// <summary>Всё, что собрал генератор (<c>FloodCityListEvening.cs</c>).</summary>
        public class EveningParts
        {
            public GameObject root, crane, block, ropes;
            public HoldSpot lantern, heal, drop, flood;
            public Light light;
            public RoofCamp.Person[] helpers, travellers;
            public RoofCamp.Person ada;
            public Transform crowd, container, boat;
            public HoldSpot[] netSpots;
            public GameObject[] netWalls;
            public FerryWave surge;
            public Vector3[] bridges, boatWay, climbs;
            public Vector3 dryWay;
            public ZombieAI diver;
            public ParticleSystem splash;
            public Rect roof;
            public float deck;
            public EveningWave[] waves;
        }

        public void SetupEveningInEditor(EveningParts p)
        {
            eveningRoot = p.root;
            eveningCrane = p.crane;
            containerBlock = p.block;
            containerRopes = p.ropes;
            lantern = p.lantern;
            healSpot = p.heal;
            dropSpot = p.drop;
            floodSpot = p.flood;
            lanternLight = p.light;
            helpers = p.helpers;
            helpers[0].look = martaLook;
            helpers[1].look = lucasLook;
            helpers[2].look = gordonLook;
            helpers[3].look = ireneLook;
            travellers = p.travellers;
            adaDry = p.ada;
            foreach (RoofCamp.Person one in helpers)
            {
                one.stays = true;
            }
            foreach (RoofCamp.Person one in travellers)
            {
                one.stays = true;
            }
            crowdPlace = p.crowd;
            container = p.container;
            boat = p.boat;
            netSpots = p.netSpots;
            netWalls = p.netWalls;
            floodPrefab = p.surge;
            bridges = p.bridges;
            boatWay = p.boatWay;
            climbs = p.climbs;
            eveningDryWay = p.dryWay;
            eveningDiver = p.diver;
            climbSplash = p.splash;
            eveningRoof = p.roof;
            boatDeck = p.deck;
            waves = p.waves;
        }
#endif
    }
}
