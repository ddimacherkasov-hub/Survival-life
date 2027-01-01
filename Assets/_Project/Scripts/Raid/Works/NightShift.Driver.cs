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
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// «Ночная смена», часть «Грузчик»: водитель Итан Харпер носит бочки в лагере роты под присмотром двоих.
    /// За штабелем его не видно: герой постоял рядом — увёл. Заметили раньше — тревога, Итан ждёт за бочками, увести
    /// всё равно можно. Увёл тихо — хватятся не сразу. Довёл до вагона (или до выхода из рейда) — спасён навсегда.
    /// </summary>
    public partial class NightShift
    {
        /// <summary>id задания и счётчик; ключи в сохранениях, не менять.</summary>
        public const string DriverQuest = "shift_driver", StatDriver = "shift_driver_saved";
        private const float HomeRadius = 9f, WatchDistance = 80f, HintDistance = 48f, LeaveRadius = 12f, KegHalf = 0.23f, KegMiddle = 0.34f;

        [Serializable]
        public class Sentry
        {
            public RaiderAI prefab;
            public Vector3 post;
            [Tooltip("Куда смотрит, пока водитель за штабелем")]
            public Vector3 idle;
        }

        [Header("Грузчик")]
        [Tooltip("Штабель и бочки: есть только пока водитель в лагере")]
        [SerializeField] private GameObject yard;
        [Tooltip("Путь с бочкой: первая точка за штабелем, последняя — куда складывает")]
        [SerializeField] private Vector3[] loadWay = new Vector3[0];
        [SerializeField] private HoldSpot call;
        [SerializeField] private Transform keg;
        [SerializeField] private GameObject[] stacked = new GameObject[0];
        [SerializeField] private Sentry[] sentries = new Sentry[0];
        [SerializeField] private GameObject sign;
        [Tooltip("Где стоит у вагона, когда спасён")]
        [SerializeField] private Worker driverHome;
        [SerializeField] private float loaderSpeed = 1.5f;
        [SerializeField] private float hideSeconds = 9f;
        [Tooltip("Через сколько секунд хватятся, если увёл тихо")]
        [SerializeField] private float missedAfter = 14f;
        [SerializeField] private float alarmRadius = 38f;
        [SerializeField] private float driverHealth = 140f;
        [SerializeField] private float driverSpeed = 5.4f;

        private readonly List<RaiderAI> guards = new List<RaiderAI>();
        private RescueSurvivor driver;
        private RestHands driverHands;
        private Coroutine loading;
        private bool hidden, alarm, hinted;
        private int spot, full;
        private float missedAt;

        /// <summary>Для проверок.</summary>
        public RescueSurvivor Driver => driver;
        public HoldSpot Call => call;
        public IReadOnlyList<RaiderAI> Guards => guards;
        public bool Hidden => hidden;
        public bool Alarmed => alarm;
        public Vector3 BehindStack => loadWay[0];

        private void StartDriver()
        {
            yard.SetActive(true);
            keg.gameObject.SetActive(false);
            Array.ForEach(stacked, s => s.SetActive(false));

            var person = new SurvivorState { id = driverHome.look, name = driverHome.look };
            var root = new GameObject("ShiftDriver") { layer = 2 }; // Ignore Raycast: свои пули пролетают
            root.transform.SetPositionAndRotation(loadWay[0] + Vector3.up, Quaternion.Euler(0f, 180f, 0f));
            var solid = root.AddComponent<CapsuleCollider>();
            solid.radius = 0.3f;
            solid.height = 2f;
            ResidentFigure figure = ResidentFigure.Attach(root, looks.SkinFor(person));
            looks.Dress(figure, person);
            driverHands = RestHands.Attach(root.GetComponentInChildren<CharacterVisual>());
            Transform mark = new GameObject("Marker").transform;
            mark.SetParent(root.transform, false);
            mark.localPosition = new Vector3(0f, 1.35f, 0f);
            Instantiate(sign, mark).transform.localPosition = Vector3.zero;
            driver = root.AddComponent<RescueSurvivor>();
            driver.Hardy = driver.Locked = driver.Busy = true;
            driver.Init(hero, person, figure, mark, driverHealth, 3f, driverSpeed);
            driver.LowestHealth = 0.05f;
            driver.Fell += () => RaidNotice.Show(Loc.Get("ui.raid.ethan_down"), 7f);

            call.transform.SetParent(root.transform, false);
            call.transform.localPosition = Vector3.down;
            call.gameObject.SetActive(true);
            call.Allowed = () => driver != null && driver.Busy;
            call.Done += TakeDriver;
            map.AddMark(root.transform, "talk", "ui.map.legend.driver");

            foreach (Sentry one in sentries)
            {
                float half = one.prefab.Data != null ? one.prefab.Data.scale : 1f;
                RaiderAI guard = Instantiate(one.prefab, one.post + Vector3.up * half, Quaternion.LookRotation(Flat(one.idle - one.post)));
                guard.name = one.prefab.name + "_Sentry";
                guard.Watch(one.post, () => hidden || driver == null ? one.idle : driver.transform.position);
                guards.Add(guard);
            }
            loading = StartCoroutine(Load());
        }

        // ---------- Работа ----------

        /// <summary>За штабелем отдышался — взял бочонок — отнёс — вернулся. При тревоге сидит за штабелем.</summary>
        private IEnumerator Load()
        {
            while (true)
            {
                hidden = true;
                for (float rest = 0f; rest < hideSeconds || alarm; rest += Time.deltaTime)
                {
                    TurnDriver(loadWay[0] + Vector3.back);
                    yield return null;
                }
                keg.position = driver.transform.position + driver.transform.forward * 0.5f + Vector3.down * (1f - KegMiddle);
                keg.gameObject.SetActive(true);
                if (driverHands != null)
                {
                    driverHands.Carry(keg, KegHalf);
                }
                yield return new WaitForSeconds(0.4f);
                hidden = false;
                yield return WalkTo(loadWay.Length - 1);
                PutKeg();
                yield return new WaitForSeconds(alarm ? 0f : 1.4f);
                yield return WalkTo(0);
            }
        }

        private void PutKeg()
        {
            if (!keg.gameObject.activeSelf)
            {
                return;
            }
            if (driverHands != null)
            {
                driverHands.Release();
            }
            if (spot == loadWay.Length - 1)
            {
                keg.gameObject.SetActive(false);
                if (full < stacked.Length)
                {
                    stacked[full++].SetActive(true);
                }
            }
            else
            {
                Vector3 at = driver.transform.position + driver.transform.forward * 0.6f; // бросил на полпути
                keg.SetPositionAndRotation(new Vector3(at.x, KegMiddle, at.z), Quaternion.identity);
            }
            SoundPlayer.PlayAt("hit_metal", keg.position, 0.5f, 0.7f);
        }

        private IEnumerator WalkTo(int last)
        {
            int step = last > spot ? 1 : -1;
            while (spot != last && !(alarm && step > 0))
            {
                while (!StepTo(loadWay[spot + step]))
                {
                    yield return null;
                }
                spot += step;
            }
        }

        private bool StepTo(Vector3 to)
        {
            if (call.Running || !Near(driver.transform.position, WatchDistance))
            {
                return false; // герой уже рядом и шепчет — остановился
            }
            TurnDriver(to);
            Vector3 at = driver.transform.position, next = new Vector3(to.x, at.y, to.z);
            driver.transform.position = Vector3.MoveTowards(at, next, loaderSpeed * (alarm ? 2.4f : 1f) * Time.deltaTime);
            return (driver.transform.position - next).sqrMagnitude < 0.001f;
        }

        private void TurnDriver(Vector3 to)
        {
            Vector3 way = Flat(to - driver.transform.position);
            if (way.sqrMagnitude > 0.01f)
            {
                driver.transform.rotation = Quaternion.RotateTowards(driver.transform.rotation, Quaternion.LookRotation(way), 360f * Time.deltaTime);
            }
        }

        // ---------- Побег ----------

        private void TakeDriver()
        {
            StopCoroutine(loading);
            PutKeg();
            hidden = true;
            driver.Follow();
            driver.Freed += () => RaidNotice.Show(Loc.Get("ui.raid.ethan_up"), 5f); // дальше — только когда поднимут раненого
            call.gameObject.SetActive(false);
            missedAt = Time.time + missedAfter;
            StartCoroutine(Lines(alarm ? "ui.raid.ethan_run" : "ui.raid.ethan_take", "ui.raid.ethan_go"));
        }

        private void TickDriver()
        {
            if (driver == null)
            {
                return;
            }
            if (!hinted && !alarm && driver.Busy && Near(loadWay[0], HintDistance))
            {
                hinted = true;
                RaidNotice.Show(Loc.Get("ui.raid.ethan_hint"), 8f);
            }
            if (!alarm)
            {
                foreach (RaiderAI guard in guards)
                {
                    if (guard != null && !guard.IsDead && guard.SeesHero)
                    {
                        Raise(driver.Busy ? "ui.raid.ethan_alarm" : "ui.raid.ethan_seen", hero.position);
                        break;
                    }
                }
                if (!alarm && !driver.Busy && Time.time >= missedAt && guards.Exists(g => g != null && !g.IsDead))
                {
                    Raise("ui.raid.ethan_missed", loadWay[0]);
                }
            }
            Vector3 wagon = Right.spot.transform.position;
            if (driver.IsFollowing && Near(wagon, HomeRadius + 5f) && Flat(driver.transform.position - wagon).sqrMagnitude < HomeRadius * HomeRadius)
            {
                BringDriver();
            }
        }

        private void Raise(string line, Vector3 where)
        {
            alarm = true;
            Vector3 yardAt = loadWay[0];
            SoundPlayer.PlayAt("siren", yardAt);
            var all = Health.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Health h = all[i];
                if (h != null && h.IsAlive && Flat(h.transform.position - yardAt).sqrMagnitude < alarmRadius * alarmRadius && h.TryGetComponent(out RaiderAI raider))
                {
                    raider.Alert(where);
                }
            }
            RaidNotice.Show(Loc.Get(line), 6f);
        }

        private void BringDriver()
        {
            DriverSaved();
            map.RemoveMark(driver.transform);
            Destroy(driver.gameObject);
            driver = null;
            SeatOne(driverHome, 0f);
            nextTell = Time.time + 5f * LineSeconds + TellEvery;
            StartCoroutine(DriverTells());
        }

        private IEnumerator DriverTells()
        {
            yield return Lines("ui.raid.ethan_home_1", "ui.raid.ethan_home_2", "ui.raid.ethan_home_3", "ui.raid.ethan_home_4");
            StartBattery();
        }

        private static void DriverSaved()
        {
            Session.AddStat(StatDriver);
            RaidXp.ReportXp(FoundXp);
        }

        /// <summary>Герой уходит из рейда живым, водитель рядом — тоже спасён. Зовёт выход (<see cref="ExtractionZone"/>).</summary>
        public void Leave(Vector3 heroPosition)
        {
            if (driver != null && driver.CanLeaveWith(heroPosition, LeaveRadius))
            {
                driver.MarkRescued();
                DriverSaved();
            }
        }

#if UNITY_EDITOR
        public void SetupDriverInEditor(GameObject place, Vector3[] way, HoldSpot whisper, Transform barrel, GameObject[] pile, Sentry[] watch, GameObject bang, Worker home)
        {
            yard = place;
            loadWay = way;
            call = whisper;
            keg = barrel;
            stacked = pile;
            sentries = watch;
            sign = bang;
            driverHome = home;
        }
#endif
    }
}
