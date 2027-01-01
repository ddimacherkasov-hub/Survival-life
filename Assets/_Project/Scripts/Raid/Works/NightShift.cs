using System;
using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Ночная смена» — большое задание завода (Docs/05_Roadmap/Works_Military_Quests_Plan.md). Начинается, когда сдана «Последняя смена».
    /// • Проходная: связка Тома висит на щите. С ней открывается его шкафчик, внутри вырванный лист и номер вагона.
    /// • Третий путь: шесть похожих вагонов, номера на бортах. Открыл не тот — оттуда вываливаются рабочие. В нужном сидит ночная смена
    ///   и ждёт Тома; открытым вагон остаётся и в следующих рейдах.
    /// • Лагерь роты: увести водителя (NightShift.Driver.cs). • Подстанция и гараж: донести аккумулятор (NightShift.Battery.cs).
    /// • Финал: довести грузовик с людьми от гаража до главных ворот и открыть их (NightShift.Gate.cs).
    /// Всё найденное сохраняется сразу, даже если герой не вернётся. Ставит себя сам, сцену пересоздавать не нужно.
    /// Префаб Resources/NightShift собирает Survival Life → Raid → Build Night Shift.
    /// </summary>
    public partial class NightShift : MonoBehaviour
    {
        /// <summary>id первого задания и счётчики; ключи в сохранениях, не менять.</summary>
        public const string FirstQuest = "shift_page", StatKeys = "shift_keys", StatPage = "shift_night8", StatWagon = "shift_wagon_found";
        private const string ResourcePath = "NightShift", SceneName = "Raid_Industrial", OldWagon = "Boxcar_";
        private const float LineSeconds = 4.8f, TalkRadius = 5f, TellEvery = 20f, NameRadius = 2.7f;
        private const float DoorTime = 0.9f, DropTime = 0.45f, DropEvery = 0.55f;
        private const float KnockRadius = 11f, KnockEvery = 6f;
        private const int FoundXp = 120;

        [Serializable]
        public class Wagon
        {
            public string number;
            public HoldSpot spot;
            public Transform door;
            [Tooltip("Сколько рабочих внутри; 0 — здесь ночная смена")]
            public int dead;
            [NonSerialized] public bool open, said;
        }

        [Serializable]
        public class Locker
        {
            public Vector3 place;
            [Tooltip("Что написано на дверце")]
            public string nameKey;
            [NonSerialized] public bool said;
        }

        [Serializable]
        public class Worker
        {
            [Tooltip("Имя из SurvivorLooks: по нему выбирается вид")]
            public string look;
            [Tooltip("Место внутри вагона")]
            public Vector3 at;
            public float yaw;
            public bool sits;
        }

        [Header("Проходная")]
        [SerializeField] private Transform keys;
        [SerializeField] private float reach = 2f;
        [SerializeField] private Locker[] lockers = new Locker[0];
        [SerializeField] private HoldSpot tomLocker;
        [SerializeField] private Transform tomDoor;
        [Tooltip("Темнота и лист за дверцей")]
        [SerializeField] private GameObject tomInside;
        [Header("Третий путь")]
        [SerializeField] private Transform trackSign;
        [SerializeField] private Wagon[] wagons = new Wagon[0];
        [SerializeField] private Vector3 doorSlide = new Vector3(2.05f, 0f, -0.1f);
        [SerializeField] private ZombieAI dead;
        [Tooltip("Куда падают, от середины вагона")]
        [SerializeField] private Vector3[] deadSpots = new Vector3[0];
        [SerializeField] private float noise = 24f;
        [Header("Ночная смена")]
        [SerializeField] private Worker[] people = new Worker[0];
        [SerializeField] private float floor = 1.3f;
        [SerializeField] private GameObject lamp;
        [SerializeField] private SurvivorLooks looks;

        private Transform hero, speaker;
        private RaidMap map;
        private bool speaking, ready;
        private float nextKnock, nextTell;

        /// <summary>Для проверок.</summary>
        public Transform Keys => keys;
        public HoldSpot TomLocker => tomLocker;
        public Wagon[] Wagons => wagons;
        public Transform Speaker => speaker;

        private static GameSession Session => GameSession.Instance;
        private static bool Is(string stat) => Session.GetStat(stat) > 0;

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
                !session.Camp.quests.Exists(q => q.id == FirstQuest))
            {
                return;
            }
            var shift = Resources.Load<NightShift>(ResourcePath);
            if (shift != null)
            {
                Instantiate(shift).name = ResourcePath;
            }
        }

        private IEnumerator Start()
        {
            hero = GameObject.FindWithTag("Player").transform;
            TakeOverWagons();
            keys.gameObject.SetActive(!Is(StatKeys));
            tomInside.SetActive(false);
            lamp.SetActive(false);
            yard.SetActive(false);
            call.gameObject.SetActive(false);
            batteryPlace.SetActive(false);
            tomLocker.Allowed = () => Is(StatKeys) && !Is(StatPage);
            tomLocker.Done += () => StartCoroutine(OpenLocker());
            foreach (Wagon wagon in wagons)
            {
                Wagon one = wagon;
                one.spot.Allowed = () => Is(StatPage) && !Is(StatWagon) && !one.open; // нашёл своих — чужие двери больше не трогает
                one.spot.Done += () => StartCoroutine(OpenWagon(one));
            }
            while (map == null || !map.IsReady)
            {
                map = FindAnyObjectByType<RaidMap>();
                yield return null;
            }
            if (Is(StatWagon))
            {
                Wagon home = Array.Find(wagons, w => w.dead == 0);
                home.open = true;
                home.door.localPosition += doorSlide;
                if (Is(StatGate))
                {
                    FindAnyObjectByType<WorksConvoy>()?.LeftBefore(); // все уехали: вагон пуст, ворота открыты
                }
                else if (Is(StatBattery) && Is(StatDriver))
                {
                    StartGate(false);
                }
                else
                {
                    SeatPeople(home);
                    if (!Is(StatDriver))
                    {
                        StartDriver();
                    }
                    else
                    {
                        SeatOne(driverHome, 0f);
                        StartBattery();
                    }
                }
            }
            else if (Is(StatPage))
            {
                MarkTrack();
            }
            else if (!Is(StatKeys))
            {
                map.AddMark(keys, "key", "ui.map.legend.tom_keys");
            }
            ready = true;
        }

        /// <summary>Вагоны сцены цельные: вид берём свой, с дверью и номером, а стенки для пуль и шагов остаются прежние.</summary>
        private void TakeOverWagons()
        {
            foreach (LODGroup old in FindObjectsByType<LODGroup>())
            {
                if (!old.name.StartsWith(OldWagon, StringComparison.Ordinal) ||
                    !Array.Exists(wagons, w => Flat(w.spot.transform.position - old.transform.position).sqrMagnitude < 1f))
                {
                    continue;
                }
                old.enabled = false;
                foreach (Renderer part in old.GetComponentsInChildren<Renderer>())
                {
                    part.enabled = false;
                }
            }
        }

        private void Update()
        {
            if (!ready || hero == null)
            {
                return;
            }
            if (!Is(StatKeys) && Near(keys.position, reach))
            {
                TakeKeys();
            }
            if (!Is(StatPage))
            {
                ReadNames();
            }
            else if (!Is(StatWagon))
            {
                ReadNumbers();
            }
            TickDriver();
            TickSpeaker();
            TickGate();
        }

        // ---------- Проходная ----------

        private void TakeKeys()
        {
            Session.AddStat(StatKeys);
            SoundPlayer.PlayAt("pickup", keys.position);
            map.RemoveMark(keys);
            keys.gameObject.SetActive(false);
            StartCoroutine(Lines("ui.raid.shift_keys_1", "ui.raid.shift_keys_2"));
        }

        /// <summary>Подошёл к шкафчику — видно фамилию на дверце.</summary>
        private void ReadNames()
        {
            foreach (Locker locker in lockers)
            {
                bool near = Near(locker.place, NameRadius);
                if (near && !locker.said && !speaking)
                {
                    RaidNotice.Show(Loc.Get(locker.nameKey), 3.5f);
                }
                locker.said = near && (locker.said || !speaking);
            }
        }

        private IEnumerator OpenLocker()
        {
            Session.AddStat(StatPage);
            tomInside.SetActive(true);
            SoundPlayer.PlayAt("gate_metal", tomDoor.position, 0.6f, 1.3f);
            Quaternion from = tomDoor.localRotation, to = Quaternion.identity; // распахнутая стоит ровно
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
            {
                tomDoor.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            tomDoor.localRotation = to;
            yield return Lines("ui.raid.shift_page_1", "ui.raid.shift_page_2", "ui.raid.shift_page_3");
            SoundPlayer.PlayAt("pickup", tomDoor.position);
            MarkTrack();
            RaidNotice.Show(Loc.Format("ui.raid.shift_wagon_go", Right.number), 8f);
        }

        // ---------- Третий путь ----------

        private Wagon Right => Array.Find(wagons, w => w.dead == 0);

        private void MarkTrack()
        {
            if (!Is(StatWagon))
            {
                map.AddMark(trackSign, "wagon", "ui.map.legend.track3");
            }
        }

        /// <summary>Взялся за дверь — пишем номер: есть время отойти, если вагон не тот.</summary>
        private void ReadNumbers()
        {
            foreach (Wagon wagon in wagons)
            {
                bool tries = wagon.spot.Running;
                if (tries && !wagon.said)
                {
                    RaidNotice.Show(Loc.Format("ui.raid.shift_wagon_try", wagon.number), 3f);
                }
                wagon.said = tries;
            }
            if (Time.time >= nextKnock)
            {
                nextKnock = Time.time + KnockEvery;
                Knock();
            }
        }

        /// <summary>Из ближнего закрытого вагона стучат: смена — три ровных удара, рабочие — вразнобой.</summary>
        private void Knock()
        {
            Wagon near = null;
            float least = KnockRadius;
            foreach (Wagon wagon in wagons)
            {
                float far = Flat(wagon.spot.transform.position - hero.position).magnitude;
                if (!wagon.open && far < least)
                {
                    least = far;
                    near = wagon;
                }
            }
            if (near != null)
            {
                SoundPlayer.PlayAt(near.dead == 0 ? "wagon_knock" : "far_knock", near.door.position);
            }
        }

        private IEnumerator OpenWagon(Wagon wagon)
        {
            wagon.open = true;
            bool right = wagon.dead == 0;
            if (right)
            {
                Session.AddStat(StatWagon);
                RaidXp.ReportXp(FoundXp);
                map.RemoveMark(trackSign);
                nextTell = Time.time + 5f * LineSeconds + TellEvery; // сначала рассказ, напоминания потом
                SeatPeople(wagon);
            }
            SoundPlayer.PlayAt("gate_metal", wagon.door.position);
            NoiseEvents.Emit(wagon.spot.transform.position, noise);
            Vector3 from = wagon.door.localPosition;
            for (float t = 0f; t < 1f; t += Time.deltaTime / DoorTime)
            {
                wagon.door.localPosition = from + doorSlide * Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            wagon.door.localPosition = from + doorSlide;
            if (right)
            {
                yield return Lines("ui.raid.shift_found_1", "ui.raid.shift_found_2", "ui.raid.shift_found_3", "ui.raid.shift_found_4");
                StartDriver();
                RaidNotice.Show(Loc.Get("ui.raid.ethan_find"), 7f);
                yield break;
            }
            RaidNotice.Show(Loc.Format("ui.raid.shift_wagon_wrong", wagon.number, Right.number), 5f);
            for (int i = 0; i < wagon.dead; i++)
            {
                DropOne(wagon, deadSpots[i % deadSpots.Length]);
                yield return new WaitForSeconds(DropEvery);
            }
        }

        private void DropOne(Wagon wagon, Vector3 offset)
        {
            Vector3 middle = wagon.spot.transform.position;
            if (!NavMesh.SamplePosition(middle + offset, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                return;
            }
            float half = dead.Data != null ? dead.Data.scale : 1f;
            ZombieAI one = Instantiate(dead, hit.position + Vector3.up * half, Quaternion.LookRotation(Vector3.back));
            one.name = dead.name + "_Wagon";
            one.gameObject.AddComponent<HuntOnStart>().Seconds = 60f;
            StartCoroutine(Fall(one, new Vector3(middle.x, 0f, middle.z - 0.9f)));
        }

        /// <summary>Сам зомби уже на земле, а его вид прыгает из двери.</summary>
        private IEnumerator Fall(ZombieAI one, Vector3 door)
        {
            yield return null; // модель ставит себя в Start
            var visual = one != null ? one.GetComponentInChildren<CharacterVisual>() : null;
            if (visual == null || visual.Model == null)
            {
                yield break;
            }
            Transform body = visual.Model;
            Vector3 home = body.localPosition, jump = Flat(door - one.transform.position);
            for (float t = 0f; t < 1f && body != null; t += Time.deltaTime / DropTime)
            {
                Vector3 lift = jump * (1f - t) + Vector3.up * (floor * (1f - t * t));
                body.localPosition = home + body.parent.InverseTransformVector(lift);
                yield return null;
            }
            if (body != null)
            {
                body.localPosition = home;
            }
        }

        // ---------- Ночная смена ----------

        private void SeatPeople(Wagon wagon)
        {
            Transform middle = wagon.spot.transform;
            lamp.transform.position = middle.position + lamp.transform.localPosition;
            lamp.SetActive(true);
            foreach (Worker one in people)
            {
                Transform body = SeatOne(one, floor);
                if (body != null && !one.sits)
                {
                    speaker = body;
                }
            }
            map.AddMark(wagon.spot.transform, "talk", "ui.map.legend.night_shift");
        }

        /// <summary>Посадить человека смены; raised — высота пола под ним.</summary>
        private Transform SeatOne(Worker one, float raised)
        {
            Transform body = Person(one, Right.spot.transform.position + one.at, one.yaw, raised);
            if (body == null)
            {
                return null;
            }
            seated.Add(body.gameObject);
            if (one.sits)
            {
                body.GetComponent<ResidentFigure>().Sit();
            }
            return body;
        }

        private Transform Person(Worker one, Vector3 at, float yaw, float raised)
        {
            var person = new SurvivorState { id = one.look, name = one.look };
            var root = new GameObject("Shift_" + one.look) { layer = 2 }; // Ignore Raycast
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(new Vector3(at.x, at.y + 1f, at.z), Quaternion.Euler(0f, yaw, 0f));
            ResidentFigure figure = ResidentFigure.Attach(root, looks.SkinFor(person));
            if (figure == null)
            {
                Destroy(root);
                return null;
            }
            looks.Dress(figure, person);
            figure.Raised = raised;
            figure.Show(false, false, false, WorkPose.None);
            return root.transform;
        }

        /// <summary>Старшая поворачивается к герою; подошёл снова — напоминает, чего они ждут.</summary>
        private void TickSpeaker()
        {
            if (speaker == null)
            {
                return;
            }
            Vector3 way = Flat(hero.position - speaker.position);
            if (way.sqrMagnitude > 0.1f && way.z < 0f && way.magnitude < 12f)
            {
                speaker.rotation = Quaternion.RotateTowards(speaker.rotation, Quaternion.LookRotation(way), 200f * Time.deltaTime);
            }
            if (!(driver != null && !driver.Busy) && !speaking && Time.time >= nextTell && way.magnitude < TalkRadius)
            {
                nextTell = Time.time + TellEvery;
                StartCoroutine(Lines(!Is(StatDriver) ? "ui.raid.shift_wait_driver" : !Is(StatBattery) ? "ui.raid.shift_wait_battery" : "ui.raid.shift_wait"));
            }
        }

        private bool Near(Vector3 what, float distance) => Flat(hero.position - what).sqrMagnitude <= distance * distance;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Реплики по очереди: пока не договорили прошлые, новые ждут.</summary>
        private IEnumerator Lines(params string[] lines)
        {
            while (speaking)
            {
                yield return null;
            }
            speaking = true;
            foreach (string key in lines)
            {
                RaidNotice.Show(Loc.Get(key), LineSeconds + 0.4f);
                yield return new WaitForSeconds(LineSeconds);
            }
            speaking = false;
        }

#if UNITY_EDITOR
        public void SetupOfficeInEditor(Transform bunch, Locker[] names, HoldSpot locker, Transform leaf, GameObject inside)
        {
            keys = bunch;
            lockers = names;
            tomLocker = locker;
            tomDoor = leaf;
            tomInside = inside;
        }

        public void SetupTrackInEditor(Transform sign, Wagon[] all, ZombieAI worker, Vector3[] spots, Worker[] shift, GameObject light, SurvivorLooks skins)
        {
            trackSign = sign;
            wagons = all;
            dead = worker;
            deadSpots = spots;
            people = shift;
            lamp = light;
            looks = skins;
        }
#endif
    }
}
