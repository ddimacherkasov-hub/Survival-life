using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Броневик — подарок за «Перекличку» (<see cref="LastingGifts.Apc"/>). Раз за рейд: Дойл едет 40 секунд, мотор слышат зомби. Место посадки
    /// видно сразу, красным кругом; приехал — круг зелёный, постоял в нём — уехал домой со всей добычей, как через обычный выход.
    /// Дорогу ищет <see cref="ApcRoad"/>. Под крышей, в тесноте и рядом с боем с боссом не приедет. Клавиша Z, кнопка «Вызов» (<see cref="RaidCalls"/>).
    /// Ставит себя на героя сам, пока подарка нет — не ставит.
    /// </summary>
    public class ApcCall : MonoBehaviour, IRaidCall
    {
        private const float TipAfter = 27f; // после подсказок ракетницы и «Рейса домой»
        private const float AskEvery = 5f;

        private ApcSettings settings;
        private InputAction action;
        private Health health;
        private EveningHud hud;
        private float left, total;

        public string GiftId => LastingGifts.Apc;
        public string KeyId => "apc";
        public Sprite Icon => settings.icon;
        public bool Used => GameSession.Instance.ApcUsed;
        /// <summary>Откуда слышно мотор; null — тихо.</summary>
        public Transform Motor { get; private set; }
        /// <summary>Место посадки. Для проверок.</summary>
        public ExtractionZone Zone { get; private set; }
        public WorksTruck Car { get; private set; }
        public float SecondsLeft => left;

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
            if (player == null || !scene.name.StartsWith("Raid_", StringComparison.Ordinal) || player.TryGetComponent(out ApcCall _) || !LastingGifts.Has(LastingGifts.Apc))
            {
                return;
            }
            var loaded = Resources.Load<ApcSettings>(ApcSettings.ResourcePath);
            if (loaded != null)
            {
                player.AddComponent<ApcCall>().settings = loaded;
                RaidCalls.Attach(player);
            }
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            action = new InputAction("ApcCall", InputActionType.Button);
            action.AddBinding("<Keyboard>/z");
            KeyBindings.Track(action);
        }

        private void OnEnable() => action.Enable();

        private void OnDisable() => action.Disable();

        private void OnDestroy() => action.Dispose();

        private IEnumerator Start()
        {
            Redraw();
            yield return new WaitForSeconds(TipAfter);
            if (!Used)
            {
                bool touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
                RaidNotice.ShowOnce("apc", touch ? Loc.Get("ui.apc.tip_touch") : Loc.Format("ui.apc.tip", KeyBindings.Label("apc")), 7f);
            }
        }

        private void Update()
        {
            if (action.WasPressedThisFrame())
            {
                TryCall();
            }
        }

        public bool TryCall()
        {
            if (Time.timeScale <= 0f || !health.IsAlive)
            {
                return false;
            }
            string no = Used ? "ui.apc.used" : !RaidEvents.SkyAbove(transform) ? "ui.apc.roof" : BossNear(transform.position) ? "ui.apc.boss" : null;
            Vector3[] road = null;
            if (no == null)
            {
                road = new ApcRoad(transform.position).Find();
                no = road == null ? "ui.apc.no_place" : null;
            }
            if (no != null)
            {
                RaidNotice.Show(Loc.Get(no), 5f);
                return false;
            }
            GameSession.Instance.ApcUsed = true;
            Redraw();
            StartCoroutine(Come(road));
            return true;
        }

        private bool BossNear(Vector3 at)
        {
            foreach (BossBase boss in FindObjectsByType<BossBase>())
            {
                if (boss.IsAwake && !boss.FightOver && RaidEvents.Flat(boss.transform.position - at) < settings.bossNear)
                {
                    return true;
                }
            }
            return false;
        }

        private IEnumerator Come(Vector3[] road)
        {
            Vector3 place = road[road.Length - 1];
            MarkPlace(place);
            RaidNotice.Show(Loc.Get("ui.apc.called"), 7f);
            SoundPlayer.PlayAt("apc_horn", road[0] + (road[0] - place).normalized * 12f, 0.7f); // отвечает издалека
            float way = 0f;
            for (int i = 1; i < road.Length; i++)
            {
                way += Vector3.Distance(road[i - 1], road[i]);
            }
            float drive = way / settings.pace + 1.5f;
            total = left = LastingGifts.Value(LastingGifts.Apc);
            float nextNoise = 0f;
            bool held = false;
            while (left > drive)
            {
                yield return null;
                bool boss = BossNear(place);
                if (boss != held)
                {
                    held = boss;
                    RaidNotice.Show(Loc.Get(boss ? "ui.apc.held" : "ui.apc.again"), 5f);
                }
                if (held)
                {
                    CloseHud(); // вверху — шкала босса
                    continue;
                }
                left -= Time.deltaTime;
                ShowHud();
                if (Motor == null && left < total - 8f)
                {
                    Motor = new GameObject("ApcMotor").transform;
                }
                if (Motor != null)
                {
                    Motor.position = road[0] + (road[0] - place).normalized * ((left - drive) * 0.6f); // мотор всё ближе
                }
                if (Time.time >= nextNoise)
                {
                    nextNoise = Time.time + settings.noiseEvery;
                    NoiseEvents.Emit(place, settings.noise);
                }
            }
            if (Motor != null)
            {
                Destroy(Motor.gameObject);
            }
            Car = Instantiate(settings.apc, road[0], Quaternion.LookRotation(road[1] - road[0])).GetComponent<WorksTruck>();
            Motor = Car.transform;
            bool came = false;
            Car.Arrived += () => came = true;
            Car.Drive(road, settings.pace, settings.noise);
            float waits = 0f, nextAsk = 0f;
            while (!came)
            {
                waits = Car.Now == WorksTruck.State.Waiting ? waits + Time.deltaTime : 0f;
                if (waits > 0.6f && Time.time >= nextAsk)
                {
                    nextAsk = Time.time + AskEvery; // герой встал на дороге или прямо в круге
                    SoundPlayer.PlayAt("apc_horn", Car.transform.position);
                    RaidNotice.Show(Loc.Get("ui.apc.move"), 4f);
                }
                left = Mathf.Max(0.5f, left - Time.deltaTime);
                ShowHud();
                yield return null;
            }
            left = 0f;
            Motor = null;
            CloseHud();
            Zone.SetClosed(false);
            SoundPlayer.PlayAt("apc_horn", Car.transform.position);
            RaidNotice.Show(Loc.Get("ui.apc.came"), 7f);
        }

        /// <summary>Круг посадки: тот же вид, что у обычного выхода, пока красный.</summary>
        private void MarkPlace(Vector3 place)
        {
            Zone = new GameObject("ApcExit").AddComponent<ExtractionZone>();
            Zone.transform.position = new Vector3(place.x, place.y, place.z);
            Transform ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
            Destroy(ring.GetComponent<Collider>());
            ring.name = "Ring";
            ring.SetParent(Zone.transform, false);
            ring.localPosition = new Vector3(0f, 0.02f, 0f);
            ring.localScale = new Vector3(1f, 0.02f, 1f);
            var disc = ring.GetComponent<Renderer>();
            disc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Zone.SetupRide(settings.circle, settings.boardSeconds, "ui.apc.boarding", ring);
            Zone.SetClosed(true);
            FindAnyObjectByType<ExtractionHud>()?.Add(Zone);
            FindAnyObjectByType<ExtractionPointer>()?.Add(Zone);
            foreach (RaidMap map in FindObjectsByType<RaidMap>())
            {
                if (map.IsReady && map.Covers(place))
                {
                    map.AddMark(Zone.transform, "truck", "ui.map.legend.apc");
                }
            }
        }

        private void ShowHud()
        {
            if (hud == null && FindAnyObjectByType<EveningHud>() == null)
            {
                hud = EveningHud.Show(() => 1f - left / total, "ui.apc.hud");
            }
            if (hud != null)
            {
                hud.Say(Loc.Format("ui.apc.left", Mathf.CeilToInt(left)));
            }
        }

        private void CloseHud()
        {
            if (hud != null)
            {
                hud.Close();
                hud = null;
            }
        }

        private static void Redraw()
        {
            var bar = FindAnyObjectByType<ItemBarHud>();
            if (bar != null)
            {
                bar.Redraw();
            }
        }
    }
}
