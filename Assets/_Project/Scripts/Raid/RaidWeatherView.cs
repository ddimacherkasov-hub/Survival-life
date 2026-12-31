using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Ночь, дождь и туман в рейде. При загрузке сцены включает правила (<see cref="RaidConditions"/>) и, если это не ясный
    /// день, перекрашивает свет локации, даёт герою фонарь, пускает дождь или туман. Ставится сам: сцены пересоздавать не нужно.
    /// Помещения находит по полам (объекты «Floor_…») — дождь туда не попадает.
    /// </summary>
    public class RaidWeatherView : MonoBehaviour
    {
        private const string RaidScenePrefix = "Raid_";
        private const string FloorPrefix = "Floor_";
        private const int DryMax = 12;          // как DRY_MAX в шейдере дождя
        private const float RainHalfArea = 17f; // дальше — за краем кадра (камеру можно отдалить на 30 %)
        private const float WallHeight = 3f;    // над полом у дальней стены тоже сухо: дождь не идёт поверх её внутренней стороны
        private const float NoticeSeconds = 7f;

        private const float FigureLight = 0.12f; // люди и зомби чуть светлее места вокруг: ночью их должно быть видно

        private static readonly int FillId = Shader.PropertyToID("_SLFill");
        private static readonly int GroundId = Shader.PropertyToID("_SLSeason");
        private static readonly int DarkId = Shader.PropertyToID("_SLDark");
        private static readonly int HazeId = Shader.PropertyToID("_SLHazeColor");

        private RaidConditionSettings settings;
        private RaidCondition condition;
        private Transform hero;
        private Camera view;
        private Material fog;
        private Material rain;
        private Mesh fogMesh;
        private Mesh rainMesh;
        private RainTop rainTop;
        private Texture2D noise;
        private readonly List<Rect> rooms = new List<Rect>();
        private readonly Vector4[] dry = new Vector4[DryMax];
        private float groundHeight;
        private float nextRooms;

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

        /// <summary>После Awake и до Start всех объектов сцены: зомби расставляются уже по новым правилам.</summary>
        private static void Adopt(Scene scene)
        {
            RaidConditions.Clear();
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null || !scene.name.StartsWith(RaidScenePrefix, System.StringComparison.Ordinal))
            {
                return;
            }
            GameSession session = GameSession.Instance;
            RaidCondition condition = session.CurrentCondition;
            if (condition.IsPlain || FindAnyObjectByType<LowerLevel>() is { Whole: true }) // под землёй ни дождя, ни ночи
            {
                RaidNotice.ShowOpening(DangerNotice(), NoticeSeconds); // уровень I — пусто, надписи не будет
                return;
            }
            RaidConditions.Set(condition, session.ConditionSettings.RulesFor(condition));
            new GameObject("RaidWeather").AddComponent<RaidWeatherView>().Setup(player.transform, condition, session.ConditionSettings);
        }

        private void Setup(Transform player, RaidCondition now, RaidConditionSettings conditionSettings)
        {
            hero = player;
            condition = now;
            settings = conditionSettings;
            view = Camera.main;
            groundHeight = hero.TryGetComponent(out CharacterController body) ? body.bounds.min.y : 0f;

            gameObject.AddComponent<NightShade>().Setup(hero, settings, condition.Night, condition.Night);
            if (condition.Night)
            {
                Relight(settings.night);
                gameObject.AddComponent<HeroLamp>().Setup(hero, settings);
            }
            if (condition.Weather == RaidWeather.Rain)
            {
                Relight(settings.rain);
                StartRain();
            }
            else if (condition.Weather == RaidWeather.Fog)
            {
                Relight(settings.fog);
                StartFog();
            }
        }

        /// <summary>«Уровень опасности II» и чем он грозит; на первом — пусто.</summary>
        private static string DangerNotice() => RaidDanger.Level > 1
            ? RaidDangerText.Title(RaidDanger.Level) + "\n<size=26>" + Loc.Get("ui.danger.notice") + "</size>"
            : string.Empty;

        private void Start() => RaidNotice.ShowOpening((RaidDanger.Level > 1 ? DangerNotice() + "\n" : string.Empty) + RaidConditionText.Title(condition) + "\n<size=26>" + RaidConditionText.Rules(condition) + "</size>", NoticeSeconds);

        private void OnDestroy()
        {
            Shader.SetGlobalVector(GroundId, Vector4.zero);
            Shader.SetGlobalVector(DarkId, Vector4.zero);
            rainTop?.Release();
            foreach (Object made in new Object[] { fog, rain, fogMesh, rainMesh, noise })
            {
                if (made != null)
                {
                    Destroy(made);
                }
            }
        }

        // ---------- Свет ----------

        /// <summary>Перекрасить свет локации. Ночь и погода накладываются друг на друга.</summary>
        private void Relight(RaidLight look)
        {
            foreach (Light sun in FindObjectsByType<Light>())
            {
                if (sun.type == LightType.Directional)
                {
                    sun.color *= look.sun;
                    sun.shadowStrength *= look.shadows;
                }
            }

            if (RenderSettings.ambientMode != AmbientMode.Flat)
            {
                // Небо сцены → ровный цвет: его можно перекрасить сразу, без пересчёта
                var up = new[] { Vector3.up };
                var color = new Color[1];
                RenderSettings.ambientProbe.Evaluate(up, color);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = color[0].gamma;
            }
            RenderSettings.ambientLight *= look.air;
            RenderSettings.reflectionIntensity *= look.air.grayscale;

            Vector4 fill = Shader.GetGlobalVector(FillId);
            Shader.SetGlobalVector(FillId, new Vector4(Mathf.Min(fill.x, look.fill.x), Mathf.Min(fill.y, look.fill.y),
                Mathf.Min(fill.z, look.fill.z), fill.w));
            Vector4 dark = Vector4.one - Shader.GetGlobalVector(DarkId);
            Shader.SetGlobalVector(DarkId, Vector4.one - Vector4.Scale(dark, Color.Lerp(look.air, Color.white, FigureLight)));
            Color haze = Shader.GetGlobalColor(HazeId);
            Color tinted = haze * look.air;
            tinted.a = haze.a;
            Shader.SetGlobalColor(HazeId, tinted);
            Vector4 ground = Shader.GetGlobalVector(GroundId);
            Shader.SetGlobalVector(GroundId, ground + (Vector4)look.ground);
            foreach (WindDrift wind in FindObjectsByType<WindDrift>())
            {
                wind.SetAir(look.air, condition.Weather != RaidWeather.Clear);
            }
            if (view != null)
            {
                view.backgroundColor *= look.air;
            }
        }

        // ---------- Туман ----------

        private void StartFog()
        {
            fogMesh = new Mesh { name = "RaidFog" };
            fogMesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            fogMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            fog = Overlay("Fog", "Shaders/RaidFog", fogMesh);
            if (fog == null)
            {
                return;
            }
            noise = Noise(64);
            fog.SetTexture("_Noise", noise);
            fog.SetColor("_RaidFogColor", (condition.Night ? settings.fogNightColor : settings.fogColor).linear);
            fog.SetVector("_RaidFogRange", new Vector4(settings.fogRange.x, settings.fogRange.y, groundHeight, 0f));
        }

        /// <summary>Мягкие пятна, которые стыкуются краями.</summary>
        private static Texture2D Noise(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "RaidFogNoise", wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[size * size];
            const float scale = 4f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float Wave(float a, float b) => Mathf.PerlinNoise(a * scale + 7.3f, b * scale + 2.9f);
                    float value = Mathf.Lerp(Mathf.Lerp(Wave(u, v), Wave(u - 1f, v), u), Mathf.Lerp(Wave(u, v - 1f), Wave(u - 1f, v - 1f), u), v);
                    byte grey = (byte)(Mathf.Clamp01((value - 0.5f) * 1.6f + 0.5f) * 255f);
                    pixels[y * size + x] = new Color32(grey, grey, grey, 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        // ---------- Дождь ----------

        private void StartRain()
        {
            int quality = Mathf.Clamp(GameSettings.Quality, 0, 2);
            rainMesh = RainMesh(settings.rainDrops[quality]);
            rain = Overlay("Rain", "Shaders/RaidRain", rainMesh);
            if (rain == null)
            {
                return;
            }
            rainTop = new RainTop();
            rain.SetColor("_RainColor", (condition.Night ? settings.rainNightColor : settings.rainColor).linear);
            var place = FindAnyObjectByType<RaidLocation>();
            foreach (RaidRoom room in settings.rooms)
            {
                if (place != null && room.locationId == place.LocationId)
                {
                    rooms.Add(room.area);
                }
            }
            foreach (Renderer part in FindObjectsByType<MeshRenderer>())
            {
                if (part.name.StartsWith(FloorPrefix, System.StringComparison.Ordinal) &&
                    !System.Array.Exists(settings.openFloors, open => part.name.StartsWith(open, System.StringComparison.Ordinal)))
                {
                    Bounds box = part.bounds;
                    rooms.Add(new Rect(box.min.x, box.min.z, box.size.x, box.size.z));
                }
            }
        }

        /// <summary>Карта высот для дождя (для проверок).</summary>
        public RainTop Top => rainTop;

        /// <summary>Внутри ли точка помещения (для проверок).</summary>
        public bool IsDry(Vector3 point) => rooms.Exists(room => room.Contains(new Vector2(point.x, point.z)));

        /// <summary>На каждую каплю — полоска, брызги и круг на земле; куда и когда падать, решает шейдер по случайным числам.</summary>
        private static Mesh RainMesh(int drops)
        {
            var seeds = new List<Vector3>(drops * 12);
            var corners = new List<Vector4>(drops * 12);
            var triangles = new List<int>(drops * 18);
            for (int i = 0; i < drops * 3; i++)
            {
                Random.State before = Random.state;
                Random.InitState(i % drops);
                var seed = new Vector3(Random.value, Random.value, Random.value);
                float extra = Random.value;
                Random.state = before;
                int first = seeds.Count;
                for (int k = 0; k < 4; k++)
                {
                    seeds.Add(seed);
                    corners.Add(new Vector4(k == 1 || k == 2 ? 1f : -1f, k >= 2 ? 1f : -1f, i / drops, extra));
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            var mesh = new Mesh { name = "RaidRain" };
            mesh.SetVertices(seeds);
            mesh.SetUVs(0, corners);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        /// <summary>Комнаты рядом с героем — в шейдер. Пол вытянут от камеры на высоту стены.</summary>
        private void UpdateRooms()
        {
            if (Time.time < nextRooms || view == null)
            {
                return;
            }
            nextRooms = Time.time + 0.3f;
            Vector3 look = view.transform.forward;
            Vector2 wall = new Vector2(look.x, look.z) * (WallHeight / Mathf.Max(0.2f, -look.y));
            var near = new Rect(hero.position.x - RainHalfArea, hero.position.z - RainHalfArea, RainHalfArea * 2f, RainHalfArea * 2f);
            int count = 0;
            foreach (Rect room in rooms)
            {
                if (count < DryMax && room.Overlaps(near))
                {
                    dry[count++] = new Vector4(room.x + Mathf.Min(0f, wall.x), room.y + Mathf.Min(0f, wall.y),
                        room.width + Mathf.Abs(wall.x), room.height + Mathf.Abs(wall.y));
                }
            }
            rain.SetVectorArray("_RainDry", dry);
            rain.SetFloat("_RainDryCount", count);
        }

        // ---------- Общее ----------

        private Material Overlay(string title, string shaderPath, Mesh mesh)
        {
            var shader = Resources.Load<Shader>(shaderPath);
            if (shader == null)
            {
                return null;
            }
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f); // место решает шейдер — за кадр не выпадает
            var go = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var part = go.GetComponent<MeshRenderer>();
            part.shadowCastingMode = ShadowCastingMode.Off;
            part.receiveShadows = false;
            var material = new Material(shader) { name = title };
            part.sharedMaterial = material;
            return material;
        }

        private void LateUpdate()
        {
            if (hero == null)
            {
                return;
            }
            if (fog != null)
            {
                fog.SetVector("_RaidFogHero", new Vector4(hero.position.x, hero.position.z, 0f, 0f));
            }
            if (rain != null)
            {
                rain.SetVector("_RainArea", new Vector4(hero.position.x, hero.position.z, RainHalfArea, groundHeight));
                rainTop.Follow(hero.position, rain);
                UpdateRooms();
            }
        }
    }
}
