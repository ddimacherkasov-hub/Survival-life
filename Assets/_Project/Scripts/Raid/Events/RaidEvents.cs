using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Ведущий событий рейда: при загрузке локации решает, будет ли событие, какое и когда, и запускает его
    /// (<see cref="RaidEventData.Begin"/>). Ставится сам, сцены пересоздавать не нужно. Событиям помогает найти место,
    /// собрать толпу и поставить значок на карту. В сохранение не пишется: каждый заход на локацию решается заново.
    /// </summary>
    public class RaidEvents : MonoBehaviour
    {
        private const string RaidScenePrefix = "Raid_";
        private const string FloorPrefix = "Floor_";
        private const float FromBoss = 30f;    // событие не заводит героя к боссу
        private const float FromExit = 9f;
        private const float SkyHeight = 28f;
        private const float GatherRadius = 45f;
        private const float GatherPath = 50f;     // дальше идти слишком долго: герой успеет уйти
        private const float GatherHurry = 1.5f;   // на такой шум идут быстрее обычного
        private const float GatherHurrySeconds = 15f;

        private readonly List<(RaidEventData data, float at)> plan = new List<(RaidEventData, float)>();
        private readonly List<Bounds> floors = new List<Bounds>();
        private RaidEventSettings settings;
        private NavMeshPath path;
        private BossBase boss;
        private ExtractionZone[] exits;
        private LowerLevel lower;
        private RaidMap map;

        public Transform Hero { get; private set; }
        public string LocationId { get; private set; }

        /// <summary>Какая по счёту локация: 0 — ферма, 1 — Свалка… Дальше — враги события крепче.</summary>
        public int LocationOrder { get; private set; }

        /// <summary>Что и когда задумано (для проверок).</summary>
        public IReadOnlyList<(RaidEventData data, float at)> Plan => plan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                Adopt(scene);
            }
        }

        private static void Adopt(Scene scene)
        {
            GameObject player = GameObject.FindWithTag("Player");
            var loaded = Resources.Load<RaidEventSettings>(RaidEventSettings.ResourcePath);
            if (player == null || loaded == null || !scene.name.StartsWith(RaidScenePrefix, StringComparison.Ordinal)
                || FindAnyObjectByType<LabFloor>() != null) // под землю ни ящик с неба, ни Дорожник не попадут
            {
                return;
            }
            var events = new GameObject("RaidEvents").AddComponent<RaidEvents>();
            events.Hero = player.transform;
            events.settings = loaded;
        }

        private void Start()
        {
            GameSession session = GameSession.Instance;
            LocationId = RaidStats.CurrentLocationId();
            LocationData location = session.Locations != null && LocationId != null ? session.Locations.GetById(LocationId) : null;
            LocationOrder = location != null ? location.order : 0;
            path = new NavMeshPath();
            boss = FindAnyObjectByType<BossBase>();
            exits = FindObjectsByType<ExtractionZone>();
            lower = FindAnyObjectByType<LowerLevel>();
            var sky = Resources.Load<RaidConditionSettings>("RaidConditions"); // дворы и площадки тоже Floor_…, но крыши там нет — как для дождя
            string[] open = sky != null ? sky.openFloors : Array.Empty<string>();
            foreach (Renderer part in FindObjectsByType<MeshRenderer>())
            {
                if (part.name.StartsWith(FloorPrefix, StringComparison.Ordinal) &&
                    !Array.Exists(open, name => part.name.StartsWith(name, StringComparison.Ordinal)))
                {
                    floors.Add(part.bounds);
                }
            }
            if (session.GetStat(GameSession.StatRaidsSurvived) >= settings.quietRaids)
            {
                MakePlan(RaidDanger.Level);
            }
        }

        private void MakePlan(int level)
        {
            if (Random.value >= RaidEventSettings.ForLevel(settings.chance, level))
            {
                return;
            }
            float at = Time.timeSinceLevelLoad + Random.Range(settings.firstDelay.x, settings.firstDelay.y);
            RaidEventData first = Pick(null);
            if (first == null)
            {
                return;
            }
            plan.Add((first, at));
            RaidEventData second = Random.value < RaidEventSettings.ForLevel(settings.secondChance, level) ? Pick(first) : null;
            if (second != null)
            {
                plan.Add((second, at + Random.Range(settings.secondDelay.x, settings.secondDelay.y)));
            }
        }

        private RaidEventData Pick(RaidEventData except)
        {
            float total = 0f;
            foreach (RaidEventData data in settings.events)
            {
                total += data != except ? WeightOf(data) : 0f;
            }
            float roll = Random.value * total;
            foreach (RaidEventData data in settings.events)
            {
                float weight = data != except ? WeightOf(data) : 0f;
                if (weight > 0f && (roll -= weight) <= 0f)
                {
                    return data;
                }
            }
            return null;
        }

        private float WeightOf(RaidEventData data)
        {
            if (data == null || !data.FitsLocation(LocationId))
            {
                return 0f;
            }
            RaidCondition now = RaidConditions.Current;
            return data.weight * (now.Night ? data.nightWeight : 1f) * (now.Weather == RaidWeather.Fog ? data.fogWeight : 1f);
        }

        private void Update()
        {
            if (plan.Count == 0 || Time.timeSinceLevelLoad < plan[0].at)
            {
                return;
            }
            RaidEventData next = plan[0].data;
            plan.RemoveAt(0);
            if (IsBusy() || !next.Begin(this))
            {
                plan.Insert(0, (next, Time.timeSinceLevelLoad + settings.retry));
            }
        }

        /// <summary>Не под руку: герой погиб или уже выходит, идёт бой с боссом.</summary>
        private bool IsBusy()
        {
            if (Hero == null || !Hero.TryGetComponent(out Health health) || !health.IsAlive || (BossAlive && boss.IsAwake) || (lower != null && lower.IsBelow))
            {
                return true;
            }
            foreach (ExtractionZone exit in exits)
            {
                if (exit != null && exit.isActiveAndEnabled && exit.PlayerInside)
                {
                    return true;
                }
            }
            return false;
        }

        private bool BossAlive => boss != null && !boss.FightOver;

        // ---------- Помощь событиям ----------

        /// <summary>
        /// Место на земле в кольце min…max метров от точки: туда можно дойти, вокруг на <paramref name="room"/> метров
        /// свободно, босс и выход не рядом. <paramref name="openSky"/> — ещё и не в помещении и не под навесом.
        /// </summary>
        public bool TryFindPlace(Vector3 around, float min, float max, float room, bool openSky, out Vector3 place, float fromHero = 0f)
        {
            place = around;
            if (Hero == null || !NavMesh.SamplePosition(Hero.position, out NavMeshHit from, 3f, NavMesh.AllAreas))
            {
                return false;
            }
            for (int attempt = 0; attempt < 40; attempt++)
            {
                Vector2 ring = Random.insideUnitCircle.normalized * Random.Range(min, max);
                var candidate = new Vector3(around.x + ring.x, from.position.y, around.z + ring.y);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y - from.position.y) > 1.2f ||
                    Flat(hit.position - Hero.position) < fromHero ||
                    (BossAlive && Flat(hit.position - boss.transform.position) < FromBoss) ||
                    (room > 0f && NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas) && edge.distance < room) ||
                    NearExit(hit.position) || (openSky && !UnderOpenSky(hit.position)) ||
                    !NavMesh.CalculatePath(from.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                {
                    continue;
                }
                place = hit.position;
                return true;
            }
            return false;
        }

        private bool NearExit(Vector3 point) =>
            Array.Exists(exits, exit => exit != null && exit.isActiveAndEnabled && Flat(exit.transform.position - point) < FromExit);

        /// <summary>Над героем открытое небо: не дом, не навес и не подземелье (ракетница, «Рейс домой»).</summary>
        public static bool SkyAbove(Transform hero)
        {
            var raid = FindAnyObjectByType<RaidEvents>();
            var below = FindAnyObjectByType<LowerLevel>();
            return raid != null && (below == null || !below.IsBelow) && raid.UnderOpenSky(hero.position + Vector3.down * hero.position.y, hero);
        }

        /// <param name="who">Кто там стоит: себя самого крышей не считать.</param>
        public bool UnderOpenSky(Vector3 point, Transform who = null)
        {
            foreach (Bounds floor in floors)
            {
                if (point.x > floor.min.x && point.x < floor.max.x && point.z > floor.min.z && point.z < floor.max.z)
                {
                    return false;
                }
            }
            return Physics.Raycast(point + Vector3.up * SkyHeight, Vector3.down, out RaycastHit first, SkyHeight + 1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && (first.point.y < point.y + 0.4f || who != null && first.transform.IsChildOf(who));
        }

        /// <summary>
        /// Толпа идёт к точке: ближайшие свободные зомби, а кого не хватило — выходят из-за края экрана.
        /// Рейдеров не трогаем: одна тревога подняла бы сиреной весь их лагерь.
        /// </summary>
        public void GatherCrowd(Vector3 point, int count)
        {
            var near = new List<ZombieAI>();
            foreach (ZombieAI zombie in FindObjectsByType<ZombieAI>())
            {
                if (!zombie.IsDead && !zombie.IsBusy && zombie.isActiveAndEnabled && !zombie.TryGetComponent(out RoamingElite _) &&
                    Flat(zombie.transform.position - point) < GatherRadius)
                {
                    near.Add(zombie);
                }
            }
            near.Sort((a, b) => Flat(a.transform.position - point).CompareTo(Flat(b.transform.position - point)));
            int called = 0;
            for (int i = 0; i < near.Count && called < count; i++)
            {
                // Кто заперт (зомби в клетке, за воротами), до ящика не дойдёт — его не считаем
                if (CanWalk(near[i].transform.position, point))
                {
                    Call(near[i], point);
                    called++;
                }
            }
            if (called < count)
            {
                StartCoroutine(BringMore(point, count - called));
            }
        }

        private IEnumerator BringMore(Vector3 point, int count)
        {
            var fresh = new List<ZombieAI>();
            var zones = FindAnyObjectByType<ZombieZoneSpawner>();
            var spawner = FindAnyObjectByType<ZombieSpawner>();
            for (int attempt = 0; attempt < count * 3 && fresh.Count < count; attempt++)
            {
                if (!TryFindPlace(point, 18f, 34f, 0f, false, out Vector3 place, 20f) || !CanWalk(place, point))
                {
                    continue;
                }
                ZombieAI zombie = zones != null ? zones.SpawnGuest(place) : spawner != null ? spawner.SpawnGuest(place) : null;
                if (zombie != null)
                {
                    fresh.Add(zombie);
                }
                yield return null; // по одному за кадр: появление модели — работа для телефона
            }
            yield return null;
            foreach (ZombieAI zombie in fresh)
            {
                if (zombie != null)
                {
                    Call(zombie, point);
                }
            }
        }

        private static void Call(ZombieAI zombie, Vector3 point)
        {
            Vector2 aside = Random.insideUnitCircle * 2.5f; // не все в одну точку
            zombie.WakeAndInvestigate(point + new Vector3(aside.x, 0f, aside.y));
            zombie.ApplyHaste(GatherHurry, GatherHurrySeconds);
        }

        private bool CanWalk(Vector3 start, Vector3 point)
        {
            if (!NavMesh.SamplePosition(start, out NavMeshHit from, 3f, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(from.position, point, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }
            float length = 0f;
            Vector3[] corners = path.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
            }
            return length < GatherPath;
        }

        /// <summary>Значок события на мини-карте (за краем — на ободке) и на большой карте.</summary>
        public void Mark(Transform target, RaidEventData data)
        {
            if (map == null)
            {
                map = FindAnyObjectByType<RaidMap>();
            }
            if (map != null)
            {
                map.AddMark(target, data.mapIcon, data.legendKey);
            }
        }

        public void Unmark(Transform target)
        {
            if (map != null)
            {
                map.RemoveMark(target);
            }
        }

        public static float Flat(Vector3 offset) => new Vector2(offset.x, offset.z).magnitude;

#if UNITY_EDITOR
        /// <summary>Проверки в редакторе: начать событие сейчас (true — началось), остальные задуманные отменить.</summary>
        public bool DebugBegin(RaidEventData data)
        {
            plan.Clear();
            return data.Begin(this);
        }

        public void DebugPlan(int level)
        {
            plan.Clear();
            MakePlan(level);
        }
#endif
    }
}
