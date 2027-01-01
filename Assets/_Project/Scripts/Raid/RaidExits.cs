using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Выходы рейда. Пока локация не зачищена — один, рядом с местом, откуда герой пришёл, и только домой. Зачищена (в прошлый
    /// раз или босс убит только что) — открыты все, и на любом можно выбрать: домой или на другую зачищенную локацию
    /// (<see cref="ExitChoiceWindow"/>). Герой, пришедший с другой локации, получает здесь свой рюкзак, патроны и здоровье.
    /// В каждой сцене рейда появляется сам — пересоздавать сцены не нужно.
    /// </summary>
    public class RaidExits : MonoBehaviour
    {
        private const float CheckInterval = 1f;
        private const float NoticeDelay = 4f;   // сначала — надписи о победе над боссом
        private const float HomeDistance = 9f;  // выход домой — в стольких метрах от старта
        private const float NearEnough = 30f;   // стоит не дальше — не переносим (Окрестности фермы)
        private const float HomeClearance = 3f; // вокруг должно быть свободно

        private readonly List<ExtractionZone> zones = new List<ExtractionZone>();
        private ExitChoiceWindow choice;
        private bool arranged;
        private bool open;
        private bool dangerShown;
        private float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryCreate();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryCreate();

        private static void TryCreate()
        {
            GameObject hero = GameObject.FindWithTag("Player");
            if (hero == null || FindAnyObjectByType<RaidExits>() != null || FindAnyObjectByType<ExtractionZone>() == null)
            {
                return; // не рейд
            }
            // Сцена загружена, Awake прошли, Start ещё нет
            RaidTrip trip = GameSession.Instance.TakeTrip();
            if (trip != null)
            {
                trip.Apply(hero);
            }
            else
            {
                GameSession.Instance.ApplyHeroHealth(hero); // вышел с базы: раненый — раненым и начинает
            }
            GameSession.Instance.WatchHero(hero);
            new GameObject("RaidExits").AddComponent<RaidExits>();
        }

        private void Awake()
        {
            choice = gameObject.AddComponent<ExitChoiceWindow>();
            dangerShown = FindAnyObjectByType<LabFloor>() != null; // на этажах «Карьера-4» выход один — лифт, и говорит о нём сам этаж
        }

        private void Update()
        {
            if (!arranged)
            {
                // Не в Start: карта, стрелка и звуки сначала находят все выходы, и только потом лишние прячутся
                arranged = true;
                Arrange();
                return;
            }
            if (dangerShown || Time.time < nextCheck)
            {
                return;
            }
            nextCheck = Time.time + CheckInterval;
            if (!open && IsCleared)
            {
                Open();
                dangerShown = true; // об уровне скажет та же надпись
                StartCoroutine(Announce());
            }
            else if (open && NewDanger > 1)
            {
                dangerShown = true; // выходы были открыты с начала рейда: победа на II открыла III
                StartCoroutine(AnnounceDanger());
            }
        }

        private static bool IsCleared => GameSession.Instance.IsLocationPassed(GameSession.Instance.CurrentLocation) || NoBoss;

        /// <summary>Босса, который держит выходы, тут нет — открыты сразу все (кроме учебной фермы).</summary>
        private static bool NoBoss => GameSession.Instance.CurrentLocation is { HasBoss: false, oneTime: false };

        private void Arrange()
        {
            GameObject hero = GameObject.FindWithTag("Player");
            zones.AddRange(FindObjectsByType<ExtractionZone>());
            if (hero == null || zones.Count == 0)
            {
                return;
            }
            Vector3 start = hero.transform.position;
            zones.Sort((a, b) => FlatDistance(a, start).CompareTo(FlatDistance(b, start)));
            ExtractionZone home = zones[0];
            if (FlatDistance(home, start) > NearEnough && TryFindPlace(start, out Vector3 place))
            {
                home.gameObject.SetActive(false); // иначе дым шашки на миг тянется со старого места
                home.transform.position = place;
                home.gameObject.SetActive(true);
            }
            open = IsCleared;
            for (int i = 1; i < zones.Count; i++)
            {
                zones[i].gameObject.SetActive(open);
            }
        }

        private void Open()
        {
            open = true;
            foreach (ExtractionZone zone in zones)
            {
                if (zone != null)
                {
                    zone.gameObject.SetActive(true);
                }
            }
        }

        private IEnumerator Announce()
        {
            yield return new WaitForSeconds(NoticeDelay);
            string text = Loc.Get(GameSession.Instance.TravelTargets().Count > 0 ? "ui.raid.exits_open" : "ui.raid.exits_open_home");
            RaidNotice.Show(NewDanger > 1 ? text + "\n<size=28>" + DangerLine() + "</size>" : text);
        }

        private IEnumerator AnnounceDanger()
        {
            yield return new WaitForSeconds(NoticeDelay);
            RaidNotice.Show(DangerLine());
        }

        /// <summary>Уровень опасности, который открылся здесь в этом рейде; 0 — никакой.</summary>
        private static int NewDanger => GameSession.Instance.NewDanger(GameSession.Instance.CurrentLocation);

        private static string DangerLine() => Loc.Format("ui.danger.opened_here", RaidDangerText.Number(NewDanger));

        /// <summary>
        /// Свободное место рядом со стартом, куда можно дойти по прямой: сначала вбок, потом наискосок (в Карьере по бокам — опоры ворот).
        /// </summary>
        private static bool TryFindPlace(Vector3 start, out Vector3 place)
        {
            place = Vector3.zero;
            if (!NavMesh.SamplePosition(start, out NavMeshHit from, 3f, NavMesh.AllAreas))
            {
                return false;
            }
            Vector3[] sides =
            {
                Vector3.left, Vector3.right, new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f),
                new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), Vector3.back, Vector3.forward,
            };
            foreach (Vector3 side in sides)
            {
                Vector3 target = from.position + side.normalized * HomeDistance;
                if (NavMesh.Raycast(from.position, target, out _, NavMesh.AllAreas) ||
                    !NavMesh.SamplePosition(target, out NavMeshHit spot, 1f, NavMesh.AllAreas) ||
                    !NavMesh.FindClosestEdge(spot.position, out NavMeshHit edge, NavMesh.AllAreas) || edge.distance < HomeClearance)
                {
                    continue;
                }
                place = new Vector3(spot.position.x, 0f, spot.position.z);
                return true;
            }
            return false;
        }

        private static float FlatDistance(ExtractionZone zone, Vector3 from)
        {
            Vector3 offset = zone.transform.position - from;
            offset.y = 0f;
            return offset.magnitude;
        }

        /// <summary>Герой дождался выхода. Есть куда ещё пойти — спросить; нет — сразу домой.</summary>
        public static void Leave(ExtractionZone zone)
        {
            LabFloor floor = FindAnyObjectByType<LabFloor>();
            if (floor != null)
            {
                floor.AskLift(zone); // под землёй выход — это лифт: домой или ниже
                return;
            }
            RaidExits exits = FindAnyObjectByType<RaidExits>();
            List<LocationData> targets = GameSession.Instance.TravelTargets();
            if (exits == null || targets.Count == 0 || zone.HomeOnly)
            {
                zone.GoHome();
                return;
            }
            exits.choice.Open(zone, GameSession.Instance.OtherLocations(), targets);
        }
    }
}
