using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.UI;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Список Элиаса» — большое задание Затопленного города (Docs/05_Roadmap/Big_Quests_Plan.md). Паромщик в ночь потопа вычёркивал из
    /// журнала тех, кого снял с крыш; пятерых не успел. Ада просит закончить за него.
    /// Журнал лежит в кассе, пока его не нашли. Нашли — в городе ждут люди из списка:
    /// • Марта, медсестра, прячется в доме. Идёт за героем на крыши (сухой город — к выходу). Погибнуть не может: ранят — сядет, герой её поднимет.
    /// • Лукас, рыбак, на складе за рыночным шлюзом. На карте его нет: стучит по трубе, надпись говорит, где и как далеко. Просит три сети; собрал — уходит сам.
    /// • Гордон, крановщик, висит на крюке крана в порту (CityList.Port.cs). • Ирэн, инженер, сидит в клетке роты на плотине (CityList.Dam.cs).
    /// • Бенно, машинист насосов, не дожил: в тоннеле его жетон и письмо Марте (CityList.Tunnel.cs).
    /// Все дома — остался «Вечерний рейс»: бой на крышах, пока лодка не забрала последних (CityList.Evening.cs).
    /// Всё найденное сохраняется сразу, даже если герой не вернётся. Ставит себя сам, сцену пересоздавать не нужно.
    /// Префаб Resources/CityList собирает Survival Life → Flood → Build City List.
    /// </summary>
    public partial class CityList : MonoBehaviour
    {
        private const string ResourcePath = "CityList";
        private const float LineSeconds = 4.8f, TalkRadius = 3.2f, LeaveRadius = 14f;
        private const float KnockEvery = 5.5f, KnockHeard = 95f, KnockEar = 14f; // стук слышно со всего рынка: звук ставим ближе к герою
        private const float TellEvery = 14f;
        private const int RescueXp = 120, DryDead = 3;

        [SerializeField] private float reach = 2f;
        [Header("Журнал")]
        [SerializeField] private Transform journal;
        [Header("Марта")]
        [SerializeField] private Transform marta;
        [SerializeField] private string martaLook = "Ruth";
        [SerializeField] private float escortHealth = 90f, escortSpeed = 5.2f;
        [Tooltip("Кто спит под водой вокруг неё")]
        [SerializeField] private GameObject martaDead;
        [SerializeField] private RoofCamp.Person martaHome;
        [Header("Лукас")]
        [SerializeField] private Transform lucas;
        [SerializeField] private string lucasLook = "Clyde";
        [Tooltip("Сюда уходит, когда сети собраны")]
        [SerializeField] private Vector3 lucasWay;
        [SerializeField] private HoldSpot[] nets = new HoldSpot[0];
        [SerializeField] private RoofCamp.Person lucasHome;
        [Header("Вид")]
        [SerializeField] private SurvivorLooks looks;
        [Tooltip("Знак «!» над раненым")]
        [SerializeField] private GameObject sign;

        private Transform hero;
        private RaidMap map;
        private RoofCamp roofs;
        private readonly List<Escort> escorts = new List<Escort>();
        private readonly List<Walker> walkers = new List<Walker>();
        private ResidentFigure lucasBody;
        private bool listed, busy, speaking;
        private float nextKnock, nextTell;
        private string told;

        /// <summary>Кого герой ведёт сам. Ключи его слов начинаются с id.</summary>
        private class Escort
        {
            public string id, stat;
            public RescueSurvivor body;
            public RoofCamp.Person home;
            public bool warned;
        }

        /// <summary>Кто спасён и уходит своей дорогой.</summary>
        private class Walker
        {
            public ResidentFigure body;
            public NavMeshAgent agent;
            public RoofCamp.Person home;
        }

        /// <summary>Для проверок.</summary>
        public Transform Journal => journal;
        public RescueSurvivor Marta => Led("marta");
        public RescueSurvivor Irene => Led("irene");
        private RescueSurvivor Led(string id) => escorts.Find(e => e.id == id)?.body;
        public Transform Lucas => lucasBody != null ? lucasBody.transform : null;
        public HoldSpot[] Nets => nets;

        private static GameSession Session => GameSession.Instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                Adopt();
            }
        }

        private static void Adopt()
        {
            if (FindAnyObjectByType<FloodCity>() == null)
            {
                return;
            }
            var list = Resources.Load<CityList>(ResourcePath);
            if (list != null)
            {
                Instantiate(list);
            }
        }

        /// <summary>Что Ада скажет про список знакомому герою; null — нечего.</summary>
        public static string AdaWord()
        {
            if (!CityStory.Is(CityStory.StatList))
            {
                return "ui.raid.ada_list";
            }
            if (CityStory.ListDone)
            {
                CityList here = CityStory.EveningReady ? FindAnyObjectByType<CityList>() : null;
                return here == null ? null : !here.eveningSet ? "ui.raid.ada_evening_next" : CityStory.IsDry ? "ui.raid.ada_evening_dry" : "ui.raid.ada_evening";
            }
            return "ui.raid.ada_list_go";
        }

        private IEnumerator Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            journal.gameObject.SetActive(false);
            martaDead.SetActive(false);
            key.gameObject.SetActive(false);
            benno.gameObject.SetActive(false);
            MoveCradle(CityStory.Is(CityStory.StatGordon) ? 1f : 0f); // спасён — люлька стоит на земле
            foreach (HoldSpot net in nets)
            {
                net.gameObject.SetActive(false);
            }
            HideEvening();
            if (hero == null)
            {
                enabled = false;
                yield break;
            }
            yield return null; // крыши и карта рейда готовы
            roofs = FindAnyObjectByType<RoofCamp>();
            while (map == null || !map.IsReady)
            {
                map = FindAnyObjectByType<RaidMap>();
                yield return null;
            }
            if (CityStory.EveningReady)
            {
                listed = true;
                SetEvening();
                yield break;
            }
            foreach (var (stat, home) in new[] { (CityStory.StatMarta, martaHome), (CityStory.StatLucas, lucasHome), (CityStory.StatGordon, gordonHome), (CityStory.StatIrene, ireneHome) })
            {
                if (CityStory.Is(stat))
                {
                    roofs.Join(home);
                }
            }
            if (CityStory.Is(CityStory.StatList))
            {
                Open();
                yield break;
            }
            while (!CityStory.MetAda) // о списке рассказывает Ада
            {
                yield return new WaitForSeconds(0.5f);
            }
            journal.gameObject.SetActive(true);
            map.AddMark(journal, "page", "ui.map.legend.city_list");
        }

        /// <summary>Журнал найден: люди из списка ждут.</summary>
        private void Open()
        {
            listed = true;
            if (!CityStory.Is(CityStory.StatMarta))
            {
                SeatMarta();
            }
            if (!CityStory.Is(CityStory.StatLucas))
            {
                SeatLucas();
            }
            if (!CityStory.Is(CityStory.StatGordon))
            {
                SeatGordon();
            }
            if (!CityStory.Is(CityStory.StatIrene))
            {
                SeatIrene();
            }
            if (!CityStory.Is(CityStory.StatBenno))
            {
                ShowBenno();
            }
        }

        private void Update()
        {
            if (!listed)
            {
                if (journal.gameObject.activeSelf && Near(journal, reach))
                {
                    journal.gameObject.SetActive(false);
                    map.RemoveMark(journal);
                    Session.AddStat(CityStory.StatList);
                    SoundPlayer.PlayAt("pickup", journal.position);
                    StartCoroutine(Lines("ui.raid.list_1", "ui.raid.list_2", "ui.raid.list_3"));
                    Open();
                }
                return;
            }
            TickMarta();
            TickLucas();
            TickGordon();
            TickIrene();
            TickBenno();
            TickEscorts();
            TickWalkers();
            TickEvening();
        }

        // ---------- Марта ----------

        private void SeatMarta()
        {
            if (CityStory.IsDry)
            {
                for (int i = DryDead; i < martaDead.transform.childCount; i++)
                {
                    martaDead.transform.GetChild(i).gameObject.SetActive(false); // на сухом они встают сразу все
                }
            }
            martaDead.SetActive(true);
            Seat("marta", martaLook, marta, CityStory.StatMarta, martaHome);
        }

        private void TickMarta()
        {
            Escort one = escorts.Find(e => e.id == "marta");
            if (one != null && one.body.Locked && !busy && Near(one.body.transform, TalkRadius))
            {
                StartCoroutine(Take(one, CityStory.IsDry ? "ui.raid.marta_1_dry" : "ui.raid.marta_1", "ui.raid.marta_2"));
            }
        }

        // ---------- Кого ведёт герой ----------

        private void Seat(string id, string look, Transform place, string stat, RoofCamp.Person home)
        {
            GameObject root = Body(id, place, look, out SurvivorState person, out ResidentFigure figure);
            Transform mark = new GameObject("Marker").transform;
            mark.SetParent(root.transform, false);
            mark.localPosition = new Vector3(0f, 1.35f, 0f);
            Instantiate(sign, mark).transform.localPosition = Vector3.zero;
            var body = root.AddComponent<RescueSurvivor>();
            var one = new Escort { id = id, stat = stat, body = body, home = home };
            body.Hardy = body.Locked = true;
            body.Init(hero, person, figure, mark, escortHealth, 3f, escortSpeed);
            body.LowestHealth = 0.05f;
            body.Fell += () => RaidNotice.Show(Loc.Get("ui.raid." + id + "_down"), 7f);
            body.Freed += () =>
            {
                if (one.warned)
                {
                    RaidNotice.Show(Loc.Get("ui.raid." + id + "_up"), 5f);
                }
            };
            map.AddMark(root.transform, "talk", "ui.map.legend." + id);
            escorts.Add(one);
        }

        private IEnumerator Take(Escort one, params string[] words)
        {
            busy = true;
            yield return Lines(words);
            one.body.Follow();
            one.warned = true;
            RaidNotice.Show(Loc.Get("ui.raid." + one.id + (CityStory.IsDry ? "_go_dry" : "_go")), 8f);
            busy = false;
        }

        private void TickEscorts()
        {
            for (int i = escorts.Count - 1; i >= 0; i--)
            {
                Escort one = escorts[i];
                if (CityStory.IsDry || !one.body.IsFollowing || !roofs.OnRoofs(one.body.transform.position) || !roofs.OnRoofs(hero.position))
                {
                    continue;
                }
                Vector3 from = one.body.transform.position;
                Saved(one.stat);
                map.RemoveMark(one.body.transform);
                Destroy(one.body.gameObject);
                escorts.RemoveAt(i);
                roofs.Join(one.home, from);
                StartCoroutine(Lines("ui.raid." + one.id + "_home_1", "ui.raid." + one.id + "_home_2"));
            }
        }

        /// <summary>Герой уходит из рейда живым: кто рядом с ним — спасён. Зовёт выход (<see cref="ExtractionZone"/>).</summary>
        public void Leave(Vector3 heroPosition)
        {
            foreach (Escort one in escorts)
            {
                if (one.body.CanLeaveWith(heroPosition, LeaveRadius))
                {
                    one.body.MarkRescued();
                    Saved(one.stat);
                }
            }
        }

        private static void Saved(string stat)
        {
            RaidXp.ReportXp(RescueXp);
            Session.AddStat(stat);
        }

        // ---------- Лукас ----------

        private void SeatLucas()
        {
            Body("Lucas", lucas, lucasLook, out SurvivorState _, out lucasBody);
            if (CityStory.Is(CityStory.StatLucasMet))
            {
                map.AddMark(lucasBody.transform, "talk", "ui.map.legend.lucas");
                ShowNets();
            }
        }

        private void ShowNets()
        {
            for (int i = 0; i < nets.Length; i++)
            {
                HoldSpot net = nets[i];
                string stat = CityStory.StatNet + (i + 1);
                if (CityStory.Is(stat))
                {
                    continue;
                }
                if (NavMesh.SamplePosition(net.transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    net.transform.position = hit.position;
                }
                net.gameObject.SetActive(true);
                map.AddMark(net.transform, "net", "ui.map.legend.net");
                net.Done += () => TakeNet(net, stat);
            }
        }

        private void TakeNet(HoldSpot net, string stat)
        {
            Session.AddStat(stat);
            SoundPlayer.PlayAt("pickup", net.transform.position);
            map.RemoveMark(net.transform);
            net.gameObject.SetActive(false);
            int have = NetsTaken();
            RaidNotice.Show(have < CityStory.Nets ? Loc.Format("ui.raid.net", have, CityStory.Nets) : Loc.Get("ui.raid.net_all"), 6f);
        }

        private static int NetsTaken()
        {
            int have = 0;
            for (int i = 1; i <= CityStory.Nets; i++)
            {
                have += CityStory.Is(CityStory.StatNet + i) ? 1 : 0;
            }
            return have;
        }

        private void TickLucas()
        {
            if (lucasBody == null)
            {
                return;
            }
            lucasBody.Show(false, false, false, WorkPose.None);
            Transform body = lucasBody.transform;
            Vector3 way = Flat(hero.position - body.position);
            if (way.sqrMagnitude > 0.1f && way.magnitude < 9f)
            {
                body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(way), 260f * Time.deltaTime);
            }
            if (!CityStory.Is(CityStory.StatLucasMet))
            {
                Knock(way);
            }
            if (busy || way.magnitude > TalkRadius || !NavMesh.SamplePosition(body.position - Vector3.up, out NavMeshHit _, 1.5f, NavMesh.AllAreas))
            {
                return;
            }
            if (!CityStory.Is(CityStory.StatLucasMet))
            {
                StartCoroutine(MeetLucas());
            }
            else if (NetsTaken() >= CityStory.Nets)
            {
                StartCoroutine(FreeLucas());
            }
            else if (Time.time >= nextTell)
            {
                nextTell = Time.time + TellEvery;
                RaidNotice.Show(Loc.Get("ui.raid.lucas_wait"), 5f);
            }
        }

        /// <summary>Стучит по трубе. Звук — с нужной стороны, а надпись говорит то же словами: телефон бывает без звука.</summary>
        private void Knock(Vector3 toHero)
        {
            float far = toHero.magnitude;
            if (busy || speaking || Time.time < nextKnock || far > KnockHeard)
            {
                return;
            }
            nextKnock = Time.time + KnockEvery;
            Vector3 from = hero.position - toHero.normalized * Mathf.Min(far, KnockEar);
            SoundPlayer.PlayAt("pipe_knock", from, Mathf.Lerp(1f, 0.45f, far / KnockHeard));
            string distance = far < 14f ? "near" : far < 45f ? "mid" : "far";
            string now = distance == "near" ? distance : distance + Side(-toHero);
            if (now == told && Time.time < nextTell)
            {
                return;
            }
            told = now;
            nextTell = Time.time + TellEvery;
            RaidNotice.Show(distance == "near" ? Loc.Get("ui.raid.knock_near") : Loc.Format("ui.raid.knock_" + distance, Loc.Get("ui.raid.side_" + Side(-toHero))), 4f);
        }

        /// <summary>Сторона света: n, ne, e… Север карты — +Z.</summary>
        private static string Side(Vector3 way)
        {
            int part = Mathf.RoundToInt(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg / 45f) & 7;
            return part switch { 0 => "n", 1 => "ne", 2 => "e", 3 => "se", 4 => "s", 5 => "sw", 6 => "w", _ => "nw" };
        }

        private IEnumerator MeetLucas()
        {
            busy = true;
            yield return Lines("ui.raid.lucas_1", "ui.raid.lucas_2", "ui.raid.lucas_3");
            Session.AddStat(CityStory.StatLucasMet);
            map.AddMark(lucasBody.transform, "talk", "ui.map.legend.lucas");
            ShowNets();
            nextTell = Time.time + TellEvery;
            busy = false;
        }

        private IEnumerator FreeLucas()
        {
            busy = true;
            Saved(CityStory.StatLucas);
            map.RemoveMark(lucasBody.transform);
            yield return Lines("ui.raid.lucas_free_1", CityStory.IsDry ? "ui.raid.lucas_free_dry" : "ui.raid.lucas_free_2");
            WalkAway(lucasBody, lucasWay, lucasHome);
            lucasBody = null;
            busy = false;
        }

        // ---------- Кто уходит сам ----------

        private void WalkAway(ResidentFigure figure, Vector3 way, RoofCamp.Person home)
        {
            Transform body = figure.transform;
            var one = new Walker { body = figure, home = home };
            if (NavMesh.SamplePosition(body.position - Vector3.up, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                body.position = hit.position + Vector3.up;
                one.agent = body.gameObject.AddComponent<NavMeshAgent>();
                one.agent.baseOffset = 1f;
                one.agent.height = 2f;
                one.agent.radius = 0.35f;
                one.agent.speed = 2.6f;
                one.agent.angularSpeed = 300f;
                one.agent.SetDestination(way);
            }
            walkers.Add(one);
        }

        private void TickWalkers()
        {
            for (int i = walkers.Count - 1; i >= 0; i--)
            {
                Walker one = walkers[i];
                one.body.Show(false, false, false, WorkPose.None);
                if (Near(one.body.transform, 30f) && (one.agent == null || one.agent.pathPending || one.agent.remainingDistance > 1f))
                {
                    continue;
                }
                Destroy(one.body.gameObject); // дальше он на крышах
                walkers.RemoveAt(i);
                if (one.home != null)
                {
                    roofs.Join(one.home);
                }
            }
        }

        // ---------- Общее ----------

        private GameObject Body(string title, Transform place, string look, out SurvivorState person, out ResidentFigure figure)
        {
            person = new SurvivorState { id = look, name = look };
            var root = new GameObject(title) { layer = 2 }; // Ignore Raycast: свои пули пролетают
            Vector3 at = NavMesh.SamplePosition(place.position, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : place.position;
            root.transform.SetPositionAndRotation(new Vector3(at.x, 1f, at.z), place.rotation);
            var body = root.AddComponent<CapsuleCollider>();
            body.radius = 0.3f;
            body.height = 2f;
            figure = ResidentFigure.Attach(root, looks.SkinFor(person));
            looks.Dress(figure, person);
            return root;
        }

        private bool Near(Transform what, float distance) => Flat(hero.position - what.position).sqrMagnitude <= distance * distance;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Реплики по очереди: пока не договорили прошлые, новые ждут.</summary>
        private IEnumerator Lines(params string[] keys)
        {
            while (speaking)
            {
                yield return null;
            }
            speaking = true;
            foreach (string key in keys)
            {
                RaidNotice.Show(Loc.Get(key), LineSeconds + 0.4f);
                yield return new WaitForSeconds(LineSeconds);
            }
            speaking = false;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Transform page, Transform martaPlace, GameObject sleepers, RoofCamp.Person martaRoof, Transform lucasPlace, Vector3 way,
            HoldSpot[] lost, RoofCamp.Person lucasRoof, SurvivorLooks skins, GameObject bang)
        {
            journal = page;
            marta = martaPlace;
            martaDead = sleepers;
            martaHome = martaRoof;
            lucas = lucasPlace;
            lucasWay = way;
            nets = lost;
            lucasHome = lucasRoof;
            looks = skins;
            sign = bang;
            martaRoof.look = martaLook;
            lucasRoof.look = lucasLook;
        }
#endif
    }
}
