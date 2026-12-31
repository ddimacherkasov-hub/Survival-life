using System.Collections;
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
    /// Всё найденное сохраняется сразу, даже если герой не вернётся. Ставит себя сам, сцену пересоздавать не нужно.
    /// Префаб Resources/CityList собирает Survival Life → Flood → Build City List.
    /// </summary>
    public class CityList : MonoBehaviour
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
        [SerializeField] private float martaHealth = 90f, martaSpeed = 5.2f;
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
        [Tooltip("Знак «!» над раненой")]
        [SerializeField] private GameObject sign;

        private Transform hero;
        private RaidMap map;
        private RoofCamp roofs;
        private RescueSurvivor martaBody;
        private ResidentFigure lucasBody;
        private NavMeshAgent lucasWalk;
        private bool listed, busy, warned, speaking;
        private float nextKnock, nextTell;
        private string told;

        /// <summary>Для проверок.</summary>
        public Transform Journal => journal;
        public RescueSurvivor Marta => martaBody;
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
            return CityStory.Is(CityStory.StatMarta) && CityStory.Is(CityStory.StatLucas) ? null : "ui.raid.ada_list_go";
        }

        private IEnumerator Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            journal.gameObject.SetActive(false);
            martaDead.SetActive(false);
            foreach (HoldSpot net in nets)
            {
                net.gameObject.SetActive(false);
            }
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
            if (CityStory.Is(CityStory.StatMarta))
            {
                roofs.Join(martaHome);
            }
            if (CityStory.Is(CityStory.StatLucas))
            {
                roofs.Join(lucasHome);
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
            GameObject root = Body("Marta", marta, martaLook, out SurvivorState person, out ResidentFigure figure);
            Transform mark = new GameObject("Marker").transform;
            mark.SetParent(root.transform, false);
            mark.localPosition = new Vector3(0f, 1.35f, 0f);
            Instantiate(sign, mark).transform.localPosition = Vector3.zero;
            martaBody = root.AddComponent<RescueSurvivor>();
            martaBody.Hardy = martaBody.Locked = true;
            martaBody.Init(hero, person, figure, mark, martaHealth, 3f, martaSpeed);
            martaBody.LowestHealth = 0.05f;
            martaBody.Fell += OnMartaFell;
            martaBody.Freed += OnMartaFreed;
            map.AddMark(root.transform, "talk", "ui.map.legend.marta");
        }

        private void OnMartaFell() => RaidNotice.Show(Loc.Get("ui.raid.marta_down"), 7f);

        private void OnMartaFreed()
        {
            if (warned)
            {
                RaidNotice.Show(Loc.Get("ui.raid.marta_up"), 5f);
            }
        }

        private void TickMarta()
        {
            if (martaBody == null || busy)
            {
                return;
            }
            if (martaBody.Locked)
            {
                if (Near(martaBody.transform, TalkRadius))
                {
                    StartCoroutine(TakeMarta());
                }
                return;
            }
            if (!CityStory.IsDry && martaBody.IsFollowing && roofs.OnRoofs(martaBody.transform.position) && roofs.OnRoofs(hero.position))
            {
                Vector3 from = martaBody.transform.position;
                Saved(CityStory.StatMarta);
                map.RemoveMark(martaBody.transform);
                Destroy(martaBody.gameObject);
                martaBody = null;
                roofs.Join(martaHome, from);
                StartCoroutine(Lines("ui.raid.marta_home_1", "ui.raid.marta_home_2"));
            }
        }

        private IEnumerator TakeMarta()
        {
            busy = true;
            yield return Lines(CityStory.IsDry ? "ui.raid.marta_1_dry" : "ui.raid.marta_1", "ui.raid.marta_2");
            martaBody.Follow();
            warned = true;
            RaidNotice.Show(Loc.Get(CityStory.IsDry ? "ui.raid.marta_go_dry" : "ui.raid.marta_go"), 8f);
            busy = false;
        }

        /// <summary>Герой уходит из рейда живым: Марта рядом — спасена. Зовёт выход (<see cref="ExtractionZone"/>).</summary>
        public void Leave(Vector3 heroPosition)
        {
            if (martaBody != null && martaBody.CanLeaveWith(heroPosition, LeaveRadius))
            {
                martaBody.MarkRescued();
                Saved(CityStory.StatMarta);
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
            if (lucasWalk != null)
            {
                if (way.magnitude > 30f || !lucasWalk.pathPending && lucasWalk.remainingDistance < 1f)
                {
                    Destroy(lucasBody.gameObject); // ушёл своей дорогой: дальше он на крышах
                    lucasBody = null;
                    roofs.Join(lucasHome);
                }
                return;
            }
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
            SoundPlayer.PlayAt("far_knock", from, Mathf.Lerp(1f, 0.45f, far / KnockHeard));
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
            Transform body = lucasBody.transform;
            if (NavMesh.SamplePosition(body.position - Vector3.up, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                body.position = hit.position + Vector3.up;
                lucasWalk = body.gameObject.AddComponent<NavMeshAgent>();
                lucasWalk.baseOffset = 1f;
                lucasWalk.height = 2f;
                lucasWalk.radius = 0.35f;
                lucasWalk.speed = 2.6f;
                lucasWalk.angularSpeed = 300f;
                lucasWalk.SetDestination(lucasWay);
            }
            busy = false;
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
