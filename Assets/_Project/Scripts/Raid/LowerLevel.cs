using System;
using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Нижний ярус: лежит на той же карте в стороне, спуск — через затемнение (лифт, вентиляция). Внизу темно всегда, хоть днём:
    /// солнца нет, у героя загорается фонарь, дождь и туман остаются наверху. Свет включают по отсекам (<see cref="LowerPower"/>).
    /// Карта рейда у яруса своя (Resources/Maps/&lt;сцена&gt;_Under), стрелка выхода ведёт к лифту.
    /// </summary>
    public class LowerLevel : MonoBehaviour
    {
        /// <summary>Сколько раз герой спускался. Ключ в сохранениях, не менять.</summary>
        public const string StatDown = "lower_level";
        public const string PictureSuffix = "_Under";

        [Serializable]
        public class Way
        {
            public HoldSpot top, bottom;
            [Tooltip("Куда ставить героя")]
            public Vector3 topStand, bottomStand;
        }

        private const float FadeSeconds = 0.45f, DarkSeconds = 0.55f;

        private static readonly int FillId = Shader.PropertyToID("_SLFill"), DarkId = Shader.PropertyToID("_SLDark");
        private static readonly int GroundId = Shader.PropertyToID("_SLSeason"), HazeId = Shader.PropertyToID("_SLHazeColor");

        [SerializeField] private Way[] ways = new Way[0];
        [Tooltip("Весь ярус на карте сцены")]
        [SerializeField] private Bounds area;
        [Tooltip("Чёрная толща за стенами: видна только внизу")]
        [SerializeField] private GameObject beyond;
        [Tooltip("Рассеянный свет без тока и с током — доля дневного")]
        [SerializeField] private Color dark = new Color(0.15f, 0.18f, 0.24f), lit = new Color(0.44f, 0.46f, 0.47f);
        [SerializeField] private Vector3 darkFill = new Vector3(-0.86f, -0.82f, -0.72f);
        [Tooltip("Лампы, которые горят и без тока (аварийные)")]
        [SerializeField] private int alwaysGroup = 9;
        [Tooltip("Что сказать при первом спуске и при следующих")]
        [SerializeField] private string firstKey = "ui.raid.lower_first", againKey = "ui.raid.lower_again";
        [Tooltip("Счётчик спусков в сохранениях, не менять")]
        [SerializeField] private string stat = StatDown;
        [Tooltip("Под землёй вся сцена (этажи «Карьера-4»): наверх здесь не выйти, карта одна, дождя и ночи нет")]
        [SerializeField] private bool whole;
        [Tooltip("Ровный свет с потолка вместо солнца, без теней: без него пол там, куда не достают лампы, чёрный. Чёрный — света нет")]
        [SerializeField] private Color ceiling = Color.black;

        private Transform hero;
        private NightLamps lamps;
        private LowerPower[] powers;
        private HeroLamp torch;
        private NightShade shade;
        private RaidMap map, lowerMap;
        private bool busy, told;
        private float light;

        // Как было наверху
        private readonly List<(Light sun, Color color)> suns = new List<(Light, Color)>();
        private readonly List<GameObject> weather = new List<GameObject>();
        private AmbientMode mode;
        private Color ambient, back;
        private float reflection;
        private Vector4 fill, shadeDark, ground;
        private Color haze;
        private CameraClearFlags clear;
        private Camera view;

        public bool IsBelow { get; private set; }
        public Bounds Area => area;
        /// <summary>Группа ламп, которые внизу горят и без тока.</summary>
        public int AlwaysGroup => alwaysGroup;
        public Way[] Ways => ways;
        /// <summary>Вся сцена под землёй: погоды и времени суток здесь нет.</summary>
        public bool Whole => whole;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            view = Camera.main;
            lamps = FindAnyObjectByType<NightLamps>();
            powers = FindObjectsByType<LowerPower>();
            if (whole)
            {
                ShowBottom();
                return;
            }
            foreach (Way way in ways)
            {
                Way chosen = way;
                way.top.Done += () => Go(chosen, true);
                way.bottom.Done += () => Go(chosen, false);
                way.top.Allowed = way.bottom.Allowed = () => !busy;
            }
            StartCoroutine(MarkWays());
        }

        private IEnumerator MarkWays()
        {
            while ((map = FindAnyObjectByType<RaidMap>()) == null || !map.IsReady)
            {
                yield return null;
            }
            foreach (Way way in ways)
            {
                map.AddMark(way.top.transform, "lift", "ui.map.legend.lift");
            }
        }

        private void OnDestroy()
        {
            if (IsBelow)
            {
                ShowTop();
            }
        }

        private void Go(Way way, bool down)
        {
            if (!busy && hero != null)
            {
                busy = true;
                StartCoroutine(Travel(way, down));
            }
        }

        private IEnumerator Travel(Way way, bool down)
        {
            ScreenFade fade = ScreenFade.Create();
            Audio.SoundPlayer.Play("gate");
            hero.TryGetComponent(out PlayerMovement walk);
            if (walk != null)
            {
                walk.enabled = false;
            }
            yield return fade.To(1f, FadeSeconds);
            (down ? way.bottom : way.top).Disarm();
            Move(down ? way.bottomStand : way.topStand);
            if (down)
            {
                ShowBottom();
            }
            else
            {
                ShowTop();
            }
            yield return new WaitForSeconds(DarkSeconds);
            if (walk != null)
            {
                walk.enabled = true;
            }
            yield return fade.To(0f, FadeSeconds);
            Destroy(fade.gameObject);
            busy = false;
            if (down)
            {
                GameSession.Instance.AddStat(stat);
                RaidNotice.Show(Loc.Get(told ? againKey : firstKey), told ? 3f : 8f);
                told = true;
            }
        }

        /// <summary>Перенести героя и спасённого, который идёт следом.</summary>
        private void Move(Vector3 to)
        {
            var body = hero.GetComponent<CharacterController>();
            body.enabled = false;
            hero.position = new Vector3(to.x, hero.position.y, to.z);
            body.enabled = true;
            Physics.SyncTransforms();
            foreach (RescueSurvivor friend in FindObjectsByType<RescueSurvivor>())
            {
                if (friend.IsFollowing && friend.TryGetComponent(out NavMeshAgent agent) && NavMesh.SamplePosition(to + Vector3.left, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                }
            }
            if (view != null && view.TryGetComponent(out IsometricCameraFollow follow))
            {
                follow.SnapToTarget();
            }
        }

        // ---------- Свет ----------

        private void ShowBottom()
        {
            if (IsBelow)
            {
                return;
            }
            IsBelow = true;
            suns.Clear();
            foreach (Light sun in FindObjectsByType<Light>())
            {
                if (sun.type == LightType.Directional)
                {
                    suns.Add((sun, sun.color));
                    sun.color = Color.black;
                }
            }
            if (whole && suns.Count > 0)
            {
                Light main = suns[0].sun;
                foreach (var (sun, _) in suns)
                {
                    main = sun.intensity > main.intensity ? sun : main;
                }
                above = main;
                main.color = ceiling * GloomNow;
                main.shadows = LightShadows.None;
            }
            weather.Clear();
            var sky = FindAnyObjectByType<RaidWeatherView>();
            foreach (string part in new[] { "Rain", "Fog" })
            {
                Transform child = sky != null ? sky.transform.Find(part) : null;
                if (child != null)
                {
                    child.gameObject.SetActive(false);
                    weather.Add(child.gameObject);
                }
            }
            foreach (Visual.WindDrift wind in FindObjectsByType<Visual.WindDrift>())
            {
                wind.gameObject.SetActive(false);
                weather.Add(wind.gameObject);
            }
            if (beyond != null)
            {
                beyond.SetActive(true);
            }
            mode = RenderSettings.ambientMode;
            ambient = RenderSettings.ambientLight;
            reflection = RenderSettings.reflectionIntensity;
            fill = Shader.GetGlobalVector(FillId);
            shadeDark = Shader.GetGlobalVector(DarkId);
            ground = Shader.GetGlobalVector(GroundId);
            haze = Shader.GetGlobalColor(HazeId);
            back = view != null ? view.backgroundColor : Color.black;
            if (mode != AmbientMode.Flat)
            {
                var color = new Color[1];
                RenderSettings.ambientProbe.Evaluate(new[] { Vector3.up }, color);
                RenderSettings.ambientMode = AmbientMode.Flat;
                ambientDay = color[0].gamma;
            }
            else
            {
                Color air = GameSession.Instance.ConditionSettings.night.air;
                ambientDay = RaidConditions.Current.Night ? new Color(ambient.r / air.r, ambient.g / air.g, ambient.b / air.b) : ambient;
            }
            light = Lit ? 1f : 0f;
            Paint();
            Shader.SetGlobalVector(GroundId, Vector4.zero);
            Shader.SetGlobalColor(HazeId, Color.clear);
            if (view != null)
            {
                clear = view.clearFlags;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = Color.black;
            }

            RaidConditionSettings settings = GameSession.Instance.ConditionSettings;
            if (torch == null && FindAnyObjectByType<HeroLamp>() == null) // ночью фонарь уже есть
            {
                torch = gameObject.AddComponent<HeroLamp>();
                torch.Setup(hero, settings);
            }
            if (shade == null && FindAnyObjectByType<NightShade>() == null)
            {
                shade = gameObject.AddComponent<NightShade>();
                shade.Setup(hero, settings, true, true);
            }
            if (torch != null)
            {
                torch.enabled = true;
            }
            if (shade != null)
            {
                shade.enabled = true;
            }
            if (lamps != null)
            {
                lamps.Power(alwaysGroup, true);
            }
            SwapMap(true);
        }

        private Color ambientDay;
        private Light above;

        /// <summary>Сколько света осталось: 1 — как обычно.</summary>
        public float GloomNow { get; private set; } = 1f;

        /// <summary>Свет на этаже погас (зал Восьмого): рассеянный и потолочный — доля от обычных.</summary>
        public void Gloom(float share)
        {
            GloomNow = share;
            if (!IsBelow)
            {
                return;
            }
            if (above != null)
            {
                above.color = ceiling * share;
            }
            Paint();
        }

        private void ShowTop()
        {
            if (!IsBelow)
            {
                return;
            }
            IsBelow = false;
            foreach (var (sun, color) in suns)
            {
                if (sun != null)
                {
                    sun.color = color;
                }
            }
            foreach (GameObject part in weather)
            {
                if (part != null)
                {
                    part.SetActive(true);
                }
            }
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = ambient;
            RenderSettings.reflectionIntensity = reflection;
            Shader.SetGlobalVector(FillId, fill);
            Shader.SetGlobalVector(DarkId, shadeDark);
            Shader.SetGlobalVector(GroundId, ground);
            Shader.SetGlobalColor(HazeId, haze);
            if (view != null)
            {
                view.backgroundColor = back;
                view.clearFlags = clear;
            }
            if (beyond != null)
            {
                beyond.SetActive(false);
            }
            if (torch != null)
            {
                torch.enabled = false;
            }
            if (shade != null)
            {
                shade.enabled = false;
            }
            if (lamps != null)
            {
                lamps.Power(alwaysGroup, false);
            }
            SwapMap(false);
        }

        private bool Lit
        {
            get
            {
                foreach (LowerPower power in powers)
                {
                    if (power != null && power.IsOn && power.Area.Contains(new Vector2(hero.position.x, hero.position.z)))
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        private void Paint()
        {
            Color air = Color.Lerp(dark, lit, light) * GloomNow;
            RenderSettings.ambientLight = ambientDay * air;
            RenderSettings.reflectionIntensity = air.grayscale * 0.6f;
            Shader.SetGlobalVector(FillId, new Vector4(darkFill.x, darkFill.y, darkFill.z, fill.w));
            Shader.SetGlobalVector(DarkId, Vector4.one - (Vector4)Color.Lerp(air, Color.white, 0.1f));
        }

        private void Update()
        {
            if (!IsBelow)
            {
                return;
            }
            float want = Lit ? 1f : 0f;
            if (!Mathf.Approximately(light, want))
            {
                light = Mathf.MoveTowards(light, want, Time.deltaTime * 1.6f);
                Paint();
            }
        }

        // ---------- Карта ----------

        private void SwapMap(bool below)
        {
            if (whole)
            {
                return; // карта у сцены одна
            }
            if (map == null)
            {
                map = FindAnyObjectByType<RaidMap>();
            }
            if (map == null)
            {
                return;
            }
            if (lowerMap == null && below)
            {
                lowerMap = map.Another(area, PictureSuffix, () =>
                {
                    foreach (Way way in ways)
                    {
                        lowerMap.AddMark(way.bottom.transform, "lift", "ui.map.legend.lift");
                    }
                });
            }
            map.gameObject.SetActive(!below);
            if (lowerMap != null)
            {
                lowerMap.gameObject.SetActive(below);
            }
        }

        /// <summary>Куда вести к выходу снизу: ближайший подъём. null — герой наверху.</summary>
        public Transform WayUp()
        {
            if (!IsBelow)
            {
                return null;
            }
            Transform best = null;
            float near = float.MaxValue;
            foreach (Way way in ways)
            {
                float away = (way.bottom.transform.position - hero.position).sqrMagnitude;
                if (away < near)
                {
                    near = away;
                    best = way.bottom.transform;
                }
            }
            return best;
        }

#if UNITY_EDITOR
        public LowerLevel SetupInEditor(GameObject solid, Way[] all, Bounds whole)
        {
            beyond = solid;
            ways = all;
            area = whole;
            return this;
        }

        /// <summary>Под землёй вся сцена; air — рассеянный свет, доля дневного, fromAbove — ровный свет с потолка.</summary>
        public void SetWholeInEditor(GameObject solid, Bounds all, Color air, Color fromAbove)
        {
            ceiling = fromAbove;
            beyond = solid;
            area = all;
            dark = air;
            whole = true;
        }

        public void SetWordsInEditor(string first, string again, string counter)
        {
            firstKey = first;
            againKey = again;
            stat = counter;
        }
#endif
    }
}
