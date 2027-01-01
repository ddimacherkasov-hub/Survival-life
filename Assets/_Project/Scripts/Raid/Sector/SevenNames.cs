using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Семь имён» — большое задание Военского сектора (Docs/05_Roadmap/Works_Military_Quests_Plan.md). Начинается, когда Нора дома.
    /// • Штаб: папка приёма на столе. Взял — сирена, рота бежит к штабу, с ней приходит караул.
    /// • Южное минное поле: шесть вещей беженцев закопаны между мин, в каждом рейде на новых местах. Щуп Норы пищит чаще, когда вещь ближе;
    ///   постоял над рыхлой землёй — выкопал. Имена потом раскладывают на базе (<see cref="NamesWindow"/>).
    /// • Нижний ярус: вывести из камеры сержанта Дойла, не зажигая света (SevenNames.Doyle.cs).
    /// • Снова штаб: Дойл читает семь имён по громкой связи, и рота расходится (SevenNames.Call.cs).
    /// Найденное сохраняется сразу, даже если герой не вернётся. Ставит себя сам, сцену пересоздавать не нужно.
    /// Префаб Resources/SevenNames собирает Survival Life → Raid → Build Seven Names.
    /// </summary>
    public partial class SevenNames : MonoBehaviour
    {
        /// <summary>id заданий и счётчики; ключи в сохранениях, не менять.</summary>
        public const string FolderQuest = "names_folder", ThingsQuest = "names_things", MatchQuest = "names_match",
            StatFolder = "names_folder", StatThings = "names_things", StatThing = "names_item:", StatKnown = "names_known";
        private const string ResourcePath = "SevenNames", SceneName = "Raid_Military";
        private const float LineSeconds = 4.8f;
        private const int FolderXp = 120, ThingXp = 40;

        [Header("Штаб")]
        [SerializeField] private GameObject folder;
        [SerializeField] private HoldSpot desk;
        [Tooltip("Караул: приходит на сирену")]
        [SerializeField] private RaiderAI[] squad = new RaiderAI[0];
        [Tooltip("Откуда он выходит: первые два места, которых герой не видит. Сначала те, что на пути к выходам")]
        [SerializeField] private Vector3[] squadGates = new Vector3[0];
        [SerializeField] private float unseen = 30f;
        [SerializeField] private float alarmSeconds = 32f, alarmEvery = 4f;
        [Tooltip("Кого поднимает сирена и как далеко от штаба роте говорят, где герой")]
        [SerializeField] private float callRadius = 130f, chaseRadius = 60f;
        [Header("Минное поле")]
        [SerializeField] private Rect field = new Rect(84f, -221f, 62f, 43f);
        [SerializeField] private BuriedThing[] things = new BuriedThing[0];
        [SerializeField] private Transform fieldMark;
        [Tooltip("До ближней мины: ближе копать опасно, дальше скучно")]
        [SerializeField] private float mineMin = 2.7f, mineMax = 6.5f;
        [SerializeField] private float apart = 9f;
        [Header("Щуп")]
        [SerializeField] private float hears = 24f;
        [SerializeField] private float shows = 2.5f;
        [SerializeField] private float slowBeep = 1.5f, fastBeep = 0.14f;

        private readonly List<RaiderAI> called = new List<RaiderAI>();
        private readonly Queue<string> queue = new Queue<string>();
        private Transform hero;
        private RaidMap map;
        private EveningHud probe;
        private bool ready, searching, speaking;
        private float nextBeep, signal;
        private int said;

        /// <summary>Для проверок.</summary>
        public HoldSpot Desk => desk;
        public BuriedThing[] Things => things;
        public IReadOnlyList<RaiderAI> Squad => called;
        public bool Searching => searching;
        public float Signal => signal;

        private static GameSession Session => GameSession.Instance;
        private static bool Is(string stat) => Session.GetStat(stat) > 0;
        private bool AllFound => Session.GetStat(StatThings) >= things.Length;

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
            GameSession session = GameSession.Instance;
            if (scene.name != SceneName || session == null || GameObject.FindWithTag("Player") == null ||
                !session.Camp.quests.Exists(q => q.id == FolderQuest))
            {
                return;
            }
            var names = Resources.Load<SevenNames>(ResourcePath);
            if (names != null)
            {
                Instantiate(names).name = ResourcePath;
            }
        }

        private IEnumerator Start()
        {
            hero = GameObject.FindWithTag("Player").transform;
            folder.SetActive(!Is(StatFolder));
            cage.gameObject.SetActive(false);
            desk.Allowed = () => !Is(StatFolder);
            desk.Done += () => StartCoroutine(TakeFolder());
            foreach (BuriedThing thing in things)
            {
                thing.gameObject.SetActive(false);
            }
            while (map == null || !map.IsReady)
            {
                map = FindAnyObjectByType<RaidMap>();
                yield return null;
            }
            if (!Is(StatFolder))
            {
                map.AddMark(desk.transform, "page", "ui.map.legend.names_folder");
            }
            else if (!AllFound)
            {
                StartField();
            }
            StartDoyle();
            StartCall();
            ready = true;
        }

        private void Update()
        {
            if (!ready || hero == null)
            {
                return;
            }
            if (searching)
            {
                TickProbe();
            }
            TickDoyle();
            TickCall();
        }

        // ---------- Штаб ----------

        private IEnumerator TakeFolder()
        {
            Session.AddStat(StatFolder);
            RaidXp.ReportXp(FolderXp);
            SoundPlayer.PlayAt("pickup", desk.transform.position);
            folder.SetActive(false);
            map.RemoveMark(desk.transform);
            StartCoroutine(Alarm());
            yield return Lines("ui.raid.names_folder_1", "ui.raid.names_folder_2", "ui.raid.names_folder_3");
            StartField();
            RaidNotice.Show(Loc.Get("ui.raid.names_field"), 8f);
        }

        /// <summary>Сирена над штабом: рота со всей базы бежит сюда. Пока герой рядом со штабом, ей подсказывают, где он.</summary>
        private IEnumerator Alarm()
        {
            Vector3 centre = desk.transform.position;
            StartCoroutine(SendSquad());
            for (float left = alarmSeconds; left > 0f; left -= alarmEvery)
            {
                SoundPlayer.PlayAt("siren", centre, 0.9f);
                if (Flat(hero.position - centre).magnitude < chaseRadius)
                {
                    Rally(centre);
                }
                yield return new WaitForSeconds(alarmEvery);
            }
        }

        private void Rally(Vector3 centre)
        {
            NoiseEvents.Emit(centre, 45f);
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health one = all[i];
                if (one != null && one.IsAlive && one.TryGetComponent(out RaiderAI raider) && map.Covers(one.transform.position) &&
                    Flat(one.transform.position - centre).magnitude < callRadius)
                {
                    raider.Alert(hero.position);
                }
            }
        }

        private IEnumerator SendSquad()
        {
            yield return new WaitForSeconds(1.5f);
            var gates = new List<Vector3>(squadGates);
            gates.RemoveAll(g => Flat(g - hero.position).magnitude < unseen);
            for (int i = 0; i < squad.Length && gates.Count > 0; i++)
            {
                Vector3 at = gates[i % Mathf.Min(2, gates.Count)] + new Vector3(i * 1.3f - 2f, 0f, 0f);
                if (!NavMesh.SamplePosition(at, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    continue;
                }
                float half = squad[i].Data != null ? squad[i].Data.scale : 1f;
                RaiderAI man = Instantiate(squad[i], hit.position + Vector3.up * half, Quaternion.LookRotation(Flat(hero.position - hit.position)));
                man.name = squad[i].name + "_Alarm";
                called.Add(man);
                yield return null; // рейдер встаёт на землю в Start
                if (man != null)
                {
                    man.Alert(hero.position);
                }
            }
        }

        // ---------- Минное поле ----------

        private void StartField()
        {
            if (searching || AllFound)
            {
                return;
            }
            Bury();
            searching = true;
            map.AddMark(fieldMark, "suitcase", "ui.map.legend.names_things");
        }

        /// <summary>Каждой ещё не найденной вещи — новое место: рядом с миной, но копать можно.</summary>
        private void Bury()
        {
            var mines = new List<Vector3>();
            foreach (LandMine mine in FindObjectsByType<LandMine>())
            {
                mines.Add(mine.transform.position);
            }
            var crates = new List<Vector3>();
            foreach (LootContainer crate in FindObjectsByType<LootContainer>())
            {
                crates.Add(crate.transform.position);
            }
            var taken = new List<Vector3>();
            float look = Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f; // чемодан — лицом к камере
            for (int i = 0; i < things.Length; i++)
            {
                if (Is(StatThing + i))
                {
                    continue;
                }
                BuriedThing thing = things[i];
                Vector3 place = FindPlace(mines, crates, taken);
                taken.Add(place);
                thing.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, look + Random.Range(-25f, 25f), 0f));
                thing.gameObject.SetActive(true);
                thing.Bury();
                int number = i;
                thing.Spot.Allowed = () => thing.Shown;
                thing.Spot.Done += () => StartCoroutine(Dig(number));
            }
        }

        private Vector3 FindPlace(List<Vector3> mines, List<Vector3> crates, List<Vector3> taken)
        {
            Vector3 best = fieldMark.position;
            for (int attempt = 0; attempt < 400; attempt++)
            {
                float ease = attempt < 200 ? 1f : 0.6f; // тесно — согласны поближе друг к другу
                var at = new Vector3(Random.Range(field.xMin + 3f, field.xMax - 3f), 0f, Random.Range(field.yMin + 4f, field.yMax - 3f));
                if (!NavMesh.SamplePosition(at, out NavMeshHit hit, 0.6f, NavMesh.AllAreas) ||
                    !NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas) || edge.distance < 0.9f ||
                    Nearest(hit.position, crates) < 3.5f || Nearest(hit.position, taken) < apart * ease)
                {
                    continue;
                }
                float mine = Nearest(hit.position, mines);
                if (mine < mineMin)
                {
                    continue;
                }
                best = new Vector3(hit.position.x, 0f, hit.position.z);
                if (mine <= mineMax)
                {
                    break;
                }
            }
            return best;
        }

        private static float Nearest(Vector3 at, List<Vector3> all)
        {
            float best = float.MaxValue;
            foreach (Vector3 one in all)
            {
                best = Mathf.Min(best, Flat(one - at).magnitude);
            }
            return best;
        }

        private void TickProbe()
        {
            Vector3 me = hero.position;
            bool inside = me.x > field.xMin - 5f && me.x < field.xMax + 5f && me.z > field.yMin - 5f && me.z < field.yMax + 5f;
            if (!inside || AllFound)
            {
                if (probe != null)
                {
                    probe.Close();
                    probe = null;
                }
                signal = 0f;
                return;
            }
            if (probe == null)
            {
                probe = EveningHud.Show(() => signal, "ui.raid.probe");
                RaidNotice.ShowOnce("probe", Loc.Get("ui.raid.probe_tip"), 9f);
            }
            BuriedThing close = null;
            float away = float.MaxValue;
            foreach (BuriedThing thing in things)
            {
                if (!thing.gameObject.activeSelf || thing.Dug)
                {
                    continue;
                }
                float d = Flat(thing.transform.position - me).magnitude;
                if (d < away)
                {
                    away = d;
                    close = thing;
                }
            }
            if (close == null)
            {
                signal = 0f;
                return;
            }
            if (away < shows)
            {
                close.Show();
            }
            signal = Mathf.Clamp01(1f - (away - 1f) / hears);
            probe.Say(Loc.Format(close.Spot.Running ? "ui.raid.probe_dig" : away < shows ? "ui.raid.probe_here" : away < 7f ? "ui.raid.probe_close" : away < 15f ? "ui.raid.probe_near" : "ui.raid.probe_far",
                Session.GetStat(StatThings), things.Length));
            if (Time.time >= nextBeep && !close.Spot.Running)
            {
                nextBeep = Time.time + Mathf.Lerp(slowBeep, fastBeep, signal * signal);
                SoundPlayer.PlayAt("probe_beep", me, Mathf.Lerp(0.55f, 1f, signal), Mathf.Lerp(0.85f, 1.25f, signal));
            }
        }

        private IEnumerator Dig(int number)
        {
            BuriedThing thing = things[number];
            thing.Dig();
            Session.AddStat(StatThing + number, 1, false);
            Session.AddStat(StatThings);
            RaidXp.ReportXp(ThingXp);
            SoundPlayer.PlayAt("crate_open", thing.transform.position);
            nextBeep = Time.time + 2f;
            bool last = AllFound;
            if (last)
            {
                searching = false;
                map.RemoveMark(fieldMark);
                if (probe != null)
                {
                    probe.Close();
                    probe = null;
                }
            }
            yield return last ? Lines(NamesList.Thing(number), "ui.raid.names_done_1", "ui.raid.names_done_2") : Lines(NamesList.Thing(number));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Реплики по порядку: новые встают в конец очереди.</summary>
        private IEnumerator Lines(params string[] lines)
        {
            int mine = said + queue.Count + lines.Length;
            foreach (string key in lines)
            {
                queue.Enqueue(key);
            }
            if (!speaking)
            {
                StartCoroutine(Speak());
            }
            while (said < mine)
            {
                yield return null;
            }
        }

        private IEnumerator Speak()
        {
            speaking = true;
            while (queue.Count > 0)
            {
                RaidNotice.Show(Loc.Get(queue.Peek()), LineSeconds + 0.4f);
                yield return new WaitForSeconds(LineSeconds);
                queue.Dequeue();
                said++;
            }
            speaking = false;
        }

#if UNITY_EDITOR
        public void SetupInEditor(GameObject papers, HoldSpot table, RaiderAI[] men, Vector3[] gates, Rect mines, BuriedThing[] all, Transform mark)
        {
            folder = papers;
            desk = table;
            squad = men;
            squadGates = gates;
            field = mines;
            things = all;
            fieldMark = mark;
        }
#endif
    }
}
