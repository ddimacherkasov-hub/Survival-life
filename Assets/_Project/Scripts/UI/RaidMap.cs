using System.Collections.Generic;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Карта рейда (в каждой сцене рейда появляется сама — генератор трогать не нужно):
    /// • мини-карта слева сверху (под здоровьем): ты в центре стрелкой, выходы (зелёные; за краем — на ободке), арена босса,
    ///   тайник, ящики там, где герой уже был (синие — не обысканы, серые — пустые), буквы сторон света; карта повёрнута
    ///   как камера — «вверх по экрану» = «вверх по карте»;
    /// • большая карта — нажать на мини-карту или M: вся локация, подписи районов, выходы, ящики,
    ///   туман войны (видно только где был). Приближать — колёсико / щипок двумя пальцами, двигать — тянуть
    ///   мышью / пальцем (не крутится). «К себе» — центр на герое, «Закрыть» или M. Пока открыта — пауза.
    /// Картинка рисуется один раз при старте по коллайдерам сцены (низкие укрытия светлее, стены и здания — тушью).
    /// Подписи районов — объекты-дети Environment с переводом ui.map.zone.&lt;имя&gt;.
    /// </summary>
    public class RaidMap : MonoBehaviour, IEscapeWindow
    {
        private const float PixelsPerMeter = 2.5f;
        private const int MaxTextureSize = 1536;
        private const float FogCell = 2f;
        private const float RevealRadius = 24f;
        private const float MiniSize = 270f;
        private const float MiniRadiusMeters = 45f;

        private static Color Paper => new Color(0.86f, 0.80f, 0.66f);
        private static Color LowInk => new Color(0.56f, 0.49f, 0.39f);
        private static Color TallInk => new Color(0.17f, 0.14f, 0.12f);
        private static Color ExitColor => new Color(0.25f, 0.85f, 0.35f);
        private static Color BossColor => new Color(0.85f, 0.15f, 0.12f);
        private static Color StashColor => new Color(1f, 0.82f, 0.22f);
        private static Color CrateColor => new Color(0.12f, 0.45f, 0.95f);
        private static Color SearchedColor => new Color(0.42f, 0.39f, 0.36f, 0.95f);
        // Туман реже этого — место уже открыто
        private const byte SeenFog = 100;

        private Bounds area;
        private Texture2D mapTexture;
        private Texture2D fogTexture;
        private Color32[] fogPixels;
        private int fogWidth;
        private int fogHeight;
        private bool fogDirty;

        private Transform player;
        private Camera viewCamera;
        private readonly List<(Transform target, RectTransform mini, RectTransform full, bool clampToRim)> markers =
            new List<(Transform, RectTransform, RectTransform, bool)>();
        private readonly List<(LootContainer crate, Image icon, bool full)> crateIcons = new List<(LootContainer, Image, bool)>();
        private BossBase boss;

        private RectTransform miniPivot;
        private RectTransform miniMap;
        private RectTransform miniArrow;
        private RectTransform[] compass;
        private RectTransform miniRect;
        private Text closeLabel;
        private Vector2 miniPlace;
        private GameObject fullRoot;
        private RectTransform fullPivot;
        private RectTransform fullMap;
        private RectTransform fullArrow;
        private float fullScale = 1f;
        private float zoom = 1f;
        private RectTransform fullCanvasRect;
        private Canvas fullCanvasComponent;
        private Vector2 lastPinchMid;
        private float lastPinchDistance;
        private int lastTouchCount;

        private const float MaxZoom = 5f;
        private InputAction toggleAction;
        private float savedTimeScale = 1f;
        private float nextReveal;
        private Sprite circle;
        private Sprite arrow;

        public bool IsOpen => fullRoot != null && fullRoot.activeSelf;

        // ---------- Сам появляется в сценах рейда ----------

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
            if (FindAnyObjectByType<RaidMap>() != null || FindAnyObjectByType<ExtractionZone>() == null ||
                FindAnyObjectByType<RuntimeNavMeshBaker>() == null)
            {
                return; // не рейд (база, меню) или карта уже есть
            }
            new GameObject("RaidMap").AddComponent<RaidMap>();
        }

        // ---------- Построение ----------

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;
            viewCamera = Camera.main;
            area = FindAnyObjectByType<RuntimeNavMeshBaker>().Area;
            circle = MakeCircleSprite();
            arrow = MakeArrowSprite();

            BuildMapTexture();
            BuildFog();
            BuildUi();

            toggleAction = new InputAction("RaidMap", InputActionType.Button);
            toggleAction.AddBinding("<Keyboard>/m");
            toggleAction.AddBinding("<Gamepad>/rightStickPress"); // не select: им экранная кнопка открывает рюкзак
            KeyBindings.Track(toggleAction);
            toggleAction.performed += _ => Toggle();
            toggleAction.Enable();
        }

        /// <summary>
        /// С экранным стиком подсказок клавиш нет — карта выше, чтобы стик её не закрывал; у левши слева кнопки
        /// рюкзака и гранат — карта правее них.
        /// </summary>
        private void PlaceMini()
        {
            bool touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
            var place = new Vector2(touch && GameSettings.LeftHanded ? 178f : 40f, touch ? -138f : -185f);
            miniRect.anchoredPosition += place - miniPlace; // сдвиг от выреза экрана остаётся
            miniPlace = place;
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= PlaceMini;
            toggleAction?.Dispose();
            if (IsOpen)
            {
                Time.timeScale = savedTimeScale;
            }
        }

        private float MapPpm => Mathf.Min(PixelsPerMeter, MaxTextureSize / Mathf.Max(area.size.x, area.size.z));

        private Vector2 ToPixel(Vector3 world, float ppm) =>
            new Vector2((world.x - area.min.x) * ppm, (world.z - area.min.z) * ppm);

        /// <summary>Картинка карты: бумага, низкие укрытия светлой тушью, стены и здания — тёмной.</summary>
        private void BuildMapTexture()
        {
            float ppm = MapPpm;
            int width = Mathf.Max(8, Mathf.CeilToInt(area.size.x * ppm));
            int height = Mathf.Max(8, Mathf.CeilToInt(area.size.z * ppm));
            var pixels = new Color32[width * height];
            Color32 paper = Paper;
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = paper;
            }

            var low = new List<Collider>();
            var tall = new List<Collider>();
            foreach (Collider c in FindObjectsByType<Collider>())
            {
                if (!c.enabled || c.isTrigger || c is MeshCollider || c is TerrainCollider ||
                    c.attachedRigidbody != null || c is CharacterController ||
                    c.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() != null || c.GetComponentInParent<ItemPickup>() != null)
                {
                    continue;
                }
                Bounds b = c.bounds;
                if (b.size.y < 0.15f || b.size.x > area.size.x * 0.9f || b.size.z > area.size.z * 0.9f)
                {
                    continue; // земля
                }
                (b.max.y > 1.5f ? tall : low).Add(c);
            }
            foreach (Collider c in low)
            {
                Rasterize(pixels, width, height, ppm, c, LowInk);
            }
            foreach (Collider c in tall)
            {
                Rasterize(pixels, width, height, ppm, c, TallInk);
            }

            mapTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RaidMap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            mapTexture.SetPixels32(pixels);
            mapTexture.Apply(false, true);
        }

        private void Rasterize(Color32[] pixels, int width, int height, float ppm, Collider c, Color32 color)
        {
            Bounds b = c.bounds;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x - area.min.x) * ppm), 0, width - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((b.max.x - area.min.x) * ppm), 0, width - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((b.min.z - area.min.z) * ppm), 0, height - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((b.max.z - area.min.z) * ppm), 0, height - 1);
            var box = c as BoxCollider;
            Transform t = c.transform;
            float radius = Mathf.Max(b.extents.x, b.extents.z);
            Vector3 boxCenter = box != null ? t.TransformPoint(box.center) : b.center;
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var world = new Vector3(area.min.x + (x + 0.5f) / ppm, boxCenter.y, area.min.z + (z + 0.5f) / ppm);
                    bool inside;
                    if (box != null)
                    {
                        Vector3 local = t.InverseTransformPoint(world) - box.center;
                        inside = Mathf.Abs(local.x) <= box.size.x * 0.5f && Mathf.Abs(local.z) <= box.size.z * 0.5f;
                    }
                    else
                    {
                        float dx = world.x - b.center.x, dz = world.z - b.center.z;
                        inside = dx * dx + dz * dz <= radius * radius;
                    }
                    if (inside)
                    {
                        pixels[z * width + x] = color;
                    }
                }
            }
        }

        private void BuildFog()
        {
            fogWidth = Mathf.Max(4, Mathf.CeilToInt(area.size.x / FogCell));
            fogHeight = Mathf.Max(4, Mathf.CeilToInt(area.size.z / FogCell));
            fogPixels = new Color32[fogWidth * fogHeight];
            var fog = new Color32(28, 24, 22, 215);
            for (int i = 0; i < fogPixels.Length; i++)
            {
                fogPixels[i] = fog;
            }
            fogTexture = new Texture2D(fogWidth, fogHeight, TextureFormat.RGBA32, false)
            {
                name = "RaidMapFog", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            fogTexture.SetPixels32(fogPixels);
            fogTexture.Apply();
        }

        private void Reveal(Vector3 position)
        {
            int cx = Mathf.FloorToInt((position.x - area.min.x) / FogCell);
            int cz = Mathf.FloorToInt((position.z - area.min.z) / FogCell);
            int r = Mathf.CeilToInt(RevealRadius / FogCell);
            for (int z = cz - r; z <= cz + r; z++)
            {
                if (z < 0 || z >= fogHeight)
                {
                    continue;
                }
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= fogWidth)
                    {
                        continue;
                    }
                    int dx = x - cx, dz = z - cz;
                    float d = Mathf.Sqrt(dx * dx + dz * dz) / r;
                    if (d > 1f)
                    {
                        continue;
                    }
                    int index = z * fogWidth + x;
                    // Край круга — мягкий
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01((d - 0.75f) / 0.25f) * 215f);
                    if (alpha < fogPixels[index].a)
                    {
                        fogPixels[index].a = alpha;
                        fogDirty = true;
                    }
                }
            }
        }

        // ---------- Интерфейс ----------

        private void BuildUi()
        {
            GameObject canvasGo = MakeCanvas("RaidMapCanvas", 9);

            // Мини-карта: круг слева сверху, под здоровьем и опытом (справа — патроны, пауза и кнопки)
            var mini = NewRect("MiniMap", canvasGo.transform);
            mini.anchorMin = mini.anchorMax = mini.pivot = new Vector2(0f, 1f);
            bool touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
            miniRect = mini;
            PlaceMini();
            GameSettings.Changed += PlaceMini;
            mini.sizeDelta = new Vector2(MiniSize, MiniSize);
            Image rim = mini.gameObject.AddComponent<Image>();
            rim.sprite = circle;
            rim.color = new Color(0.12f, 0.1f, 0.09f, 0.9f);
            var openButton = mini.gameObject.AddComponent<Button>();
            openButton.transition = Selectable.Transition.None;
            openButton.onClick.AddListener(Toggle);

            var maskRect = NewRect("Mask", mini);
            Stretch(maskRect, 6f);
            Image maskImage = maskRect.gameObject.AddComponent<Image>();
            maskImage.sprite = circle;
            maskImage.raycastTarget = false;
            maskRect.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            float miniPpm = (MiniSize * 0.5f - 6f) / MiniRadiusMeters;
            miniPivot = NewRect("Pivot", maskRect);
            miniPivot.anchorMin = miniPivot.anchorMax = new Vector2(0.5f, 0.5f);
            miniPivot.sizeDelta = Vector2.zero;
            miniMap = BuildMapLayer(miniPivot, miniPpm, false);

            // Железный обод поверх карты: закрывает зубчатый край маски
            var frame = NewRect("Frame", mini);
            Stretch(frame, -4f);
            Image frameImage = frame.gameObject.AddComponent<Image>();
            frameImage.raycastTarget = false;
            UiSkin.Set(frameImage, UiPlate.Kind.Rim, 12f, false);

            miniArrow = Icon("Player", mini, arrow, Color.white, 26f, centered: true);
            miniArrow.anchoredPosition = Vector2.zero;

            // Буквы сторон света по ободку
            string[] letters = { Loc.Get("ui.map.north"), Loc.Get("ui.map.east"), Loc.Get("ui.map.south"), Loc.Get("ui.map.west") };
            compass = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                // Буква — на жетоне: прямо на ржавом ободе она терялась
                Color ink = i == 0 ? new Color(1f, 0.45f, 0.35f) : new Color(0.95f, 0.9f, 0.8f);
                compass[i] = NewRect("Compass_" + i, mini);
                compass[i].anchorMin = compass[i].anchorMax = new Vector2(0.5f, 0.5f);
                compass[i].sizeDelta = new Vector2(38f, 38f);
                Image token = compass[i].gameObject.AddComponent<Image>();
                token.color = i == 0 ? new Color(0.75f, 0.2f, 0.12f) : new Color(0.5f, 0.45f, 0.36f);
                token.raycastTarget = false;
                UiSkin.Set(token, UiPlate.Kind.Badge, 0f, false);
                Label("Text", compass[i], letters[i], 20, ink, centered: true).sizeDelta = new Vector2(60f, 32f);
            }

            // Большая карта
            GameObject fullCanvas = MakeCanvas("RaidMapFull", 35);
            fullRoot = fullCanvas;
            fullCanvasRect = (RectTransform)fullCanvas.transform;
            fullCanvasComponent = fullCanvas.GetComponent<Canvas>();
            var shade = NewRect("Shade", fullCanvas.transform);
            Stretch(shade, 0f);
            Image shadeImage = shade.gameObject.AddComponent<Image>();
            shadeImage.color = new Color(0.05f, 0.04f, 0.04f, 0.88f);

            fullPivot = NewRect("Pivot", fullCanvas.transform);
            fullPivot.anchorMin = fullPivot.anchorMax = new Vector2(0.5f, 0.5f);
            fullPivot.sizeDelta = Vector2.zero;
            float yaw = CameraYaw();
            float cos = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)), sin = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad));
            float rotatedWidth = area.size.x * cos + area.size.z * sin;
            float rotatedHeight = area.size.x * sin + area.size.z * cos;
            fullScale = Mathf.Min(1700f / rotatedWidth, 950f / rotatedHeight);
            fullMap = BuildMapLayer(fullPivot, fullScale, true);
            fullArrow = Icon("Player", fullMap, arrow, Color.white, 30f);

            var title = Label("Hint", fullCanvas.transform, Loc.Get("ui.map.hint"), 26, new Color(0.95f, 0.9f, 0.8f));
            title.anchorMin = title.anchorMax = new Vector2(0.5f, 0f);
            title.anchoredPosition = new Vector2(0f, 48f);
            title.sizeDelta = new Vector2(1500f, 76f); // управление и легенда — две строки
            closeLabel = MapButton(fullCanvas.transform, "Close", string.Empty, new Vector2(-40f, -40f), Toggle);
            MapButton(fullCanvas.transform, "Center", Loc.Get("ui.map.center"), new Vector2(-40f, -130f), CenterOnPlayer);
            fullRoot.SetActive(false);
        }

        /// <summary>Слой карты (картинка, туман, значки) на повороте; ppm — пикселей интерфейса на метр.</summary>
        private RectTransform BuildMapLayer(RectTransform pivot, float ppm, bool full)
        {
            var map = NewRect("Map", pivot);
            map.anchorMin = map.anchorMax = new Vector2(0.5f, 0.5f);
            map.pivot = Vector2.zero;
            map.sizeDelta = new Vector2(area.size.x * ppm, area.size.z * ppm);
            map.gameObject.AddComponent<RawImage>().texture = mapTexture;
            map.GetComponent<RawImage>().raycastTarget = false;

            var fog = NewRect("Fog", map);
            Stretch(fog, 0f);
            var fogImage = fog.gameObject.AddComponent<RawImage>();
            fogImage.texture = fogTexture;
            fogImage.raycastTarget = false;

            // Подписи районов (только на большой карте)
            if (full)
            {
                GameObject environment = GameObject.Find("Environment");
                if (environment != null)
                {
                    foreach (Transform district in environment.transform)
                    {
                        string key = "ui.map.zone." + district.name.ToLowerInvariant();
                        string text = Loc.Get(key);
                        if (text == key || !TryDistrictCenter(district, out Vector3 center))
                        {
                            continue;
                        }
                        RectTransform label = Label("Zone_" + district.name, map, text, 22, new Color(0.25f, 0.18f, 0.12f));
                        label.sizeDelta = new Vector2(320f, 30f);
                        label.anchoredPosition = ToPixel(center, ppm);
                        markers.Add((null, null, label, false)); // только поворот
                    }
                }
            }

            // Ящики — под остальными значками
            foreach (LootContainer crate in FindObjectsByType<LootContainer>())
            {
                RectTransform icon = Icon("Crate", map, circle, CrateColor, full ? 11f : 13f);
                icon.anchoredPosition = ToPixel(crate.transform.position, ppm);
                icon.gameObject.SetActive(false);
                crateIcons.Add((crate, icon.GetComponent<Image>(), full));
            }

            // Выходы, босс, тайник
            foreach (ExtractionZone exit in FindObjectsByType<ExtractionZone>())
            {
                AddMarker(map, ppm, exit.transform, circle, ExitColor, full ? 26f : 20f, full, true);
            }
            boss = FindAnyObjectByType<BossBase>();
            if (boss != null)
            {
                AddMarker(map, ppm, boss.transform, circle, BossColor, full ? 30f : 22f, full, false);
            }
            StashGate stash = FindAnyObjectByType<StashGate>();
            if (stash != null)
            {
                AddMarker(map, ppm, stash.transform, circle, StashColor, full ? 24f : 18f, full, false);
            }

            return map;
        }

        /// <summary>Ящики на карте: только там, где герой уже был; обысканный меняет цвет. На мини-карте — лишь те, что рядом.</summary>
        private void RefreshCrates()
        {
            const float near = MiniRadiusMeters * 1.1f;
            foreach (var (crate, icon, full) in crateIcons)
            {
                if (icon == null)
                {
                    continue;
                }
                bool visible = crate != null && crate.gameObject.activeInHierarchy;
                if (visible && !full)
                {
                    Vector3 offset = crate.transform.position - player.position;
                    visible = offset.x * offset.x + offset.z * offset.z <= near * near;
                }
                visible = visible && (crate.IsSearched || IsSeen(crate.transform.position));
                if (icon.gameObject.activeSelf != visible)
                {
                    icon.gameObject.SetActive(visible);
                }
                if (visible)
                {
                    icon.color = crate.IsSearched ? SearchedColor : CrateColor;
                }
            }
        }

        private bool IsSeen(Vector3 position)
        {
            int x = Mathf.FloorToInt((position.x - area.min.x) / FogCell);
            int z = Mathf.FloorToInt((position.z - area.min.z) / FogCell);
            return x >= 0 && z >= 0 && x < fogWidth && z < fogHeight && fogPixels[z * fogWidth + x].a < SeenFog;
        }

        private void AddMarker(RectTransform map, float ppm, Transform target, Sprite sprite, Color color, float size,
            bool full, bool clampToRim)
        {
            RectTransform icon = Icon(target.name, map, sprite, color, size);
            icon.anchoredPosition = ToPixel(target.position, ppm);
            if (full)
            {
                int index = markers.FindIndex(m => m.target == target);
                if (index >= 0)
                {
                    markers[index] = (target, markers[index].mini, icon, markers[index].clampToRim);
                    return;
                }
                markers.Add((target, null, icon, clampToRim));
            }
            else
            {
                markers.Add((target, icon, null, clampToRim));
            }
        }

        private static bool TryDistrictCenter(Transform district, out Vector3 center)
        {
            center = Vector3.zero;
            bool any = false;
            var bounds = new Bounds();
            foreach (Renderer r in district.GetComponentsInChildren<Renderer>())
            {
                if (!any)
                {
                    bounds = r.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            center = bounds.center;
            return any;
        }

        // ---------- Каждый кадр ----------

        private void Update()
        {
            if (player == null || miniPivot == null)
            {
                return;
            }
            if (Time.unscaledTime >= nextReveal)
            {
                nextReveal = Time.unscaledTime + 0.2f;
                Reveal(player.position);
                RefreshCrates();
                if (fogDirty)
                {
                    fogDirty = false;
                    fogTexture.SetPixels32(fogPixels);
                    fogTexture.Apply();
                }
            }

            float yaw = CameraYaw();
            float miniPpm = miniMap.sizeDelta.x / area.size.x;
            miniPivot.localEulerAngles = new Vector3(0f, 0f, yaw);
            miniMap.anchoredPosition = -ToPixel(player.position, miniPpm);
            miniArrow.localEulerAngles = new Vector3(0f, 0f, yaw - player.eulerAngles.y);

            // Стороны света на ободке: север на экране — направление «вверх по карте», повёрнутое как карта
            float rad = yaw * Mathf.Deg2Rad;
            var north = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
            var east = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            float rimRadius = MiniSize * 0.5f - 4f;
            Vector2[] dirs = { north, east, -north, -east };
            for (int i = 0; i < 4; i++)
            {
                compass[i].anchoredPosition = dirs[i] * rimRadius;
            }

            float rimMeters = MiniRadiusMeters * 0.82f; // значок выхода — внутри обода
            foreach (var marker in markers)
            {
                RectTransform mini = marker.mini;
                if (mini != null && marker.target != null)
                {
                    mini.localEulerAngles = new Vector3(0f, 0f, -yaw);
                    Vector3 offset = marker.target.position - player.position;
                    offset.y = 0f;
                    bool alive = marker.target.gameObject.activeInHierarchy;
                    float distance = offset.magnitude;
                    if (marker.clampToRim && distance > rimMeters)
                    {
                        // Выход за краем — значок на ободке в его сторону
                        Vector3 clamped = player.position + offset / distance * rimMeters;
                        mini.anchoredPosition = ToPixel(clamped, miniPpm);
                        mini.gameObject.SetActive(alive);
                    }
                    else
                    {
                        mini.anchoredPosition = ToPixel(marker.target.position, miniPpm);
                        mini.gameObject.SetActive(alive && distance <= rimMeters * 1.15f);
                    }
                }
                if (marker.full != null)
                {
                    marker.full.localEulerAngles = new Vector3(0f, 0f, -yaw);
                    if (marker.target != null)
                    {
                        marker.full.anchoredPosition = ToPixel(marker.target.position, fullScale);
                        marker.full.gameObject.SetActive(marker.target.gameObject.activeInHierarchy);
                    }
                }
            }
            if (boss != null && boss.IsFinished)
            {
                foreach (var marker in markers)
                {
                    if (marker.target == boss.transform)
                    {
                        if (marker.mini != null) marker.mini.gameObject.SetActive(false);
                        if (marker.full != null) marker.full.gameObject.SetActive(false);
                    }
                }
            }

            if (IsOpen)
            {
                HandleZoomPan();
                fullPivot.localEulerAngles = new Vector3(0f, 0f, yaw);
                fullPivot.localScale = Vector3.one * zoom;
                fullMap.anchoredPosition = -new Vector2(area.size.x, area.size.z) * fullScale * 0.5f;
                fullArrow.anchoredPosition = ToPixel(player.position, fullScale);
                fullArrow.localEulerAngles = new Vector3(0f, 0f, -player.eulerAngles.y);
                // Значки и подписи — одного размера при любом приближении
                Vector3 counter = Vector3.one / zoom;
                fullArrow.localScale = counter;
                foreach (var marker in markers)
                {
                    if (marker.full != null)
                    {
                        marker.full.localScale = counter;
                    }
                }
                foreach (var (_, icon, full) in crateIcons)
                {
                    if (full && icon != null)
                    {
                        icon.rectTransform.localScale = counter;
                    }
                }
            }
        }

        // ---------- Приближение и перемещение большой карты ----------

        private void HandleZoomPan()
        {
            float uiScale = fullCanvasComponent != null && fullCanvasComponent.scaleFactor > 0f ? fullCanvasComponent.scaleFactor : 1f;
            Touchscreen touch = Touchscreen.current;
            int touches = 0;
            if (touch != null)
            {
                foreach (var t in touch.touches)
                {
                    if (t.press.isPressed)
                    {
                        touches++;
                    }
                }
            }

            if (touches >= 2)
            {
                // Щипок: два пальца — приближение вокруг середины между ними, и перемещение за серединой
                Vector2 a = touch.touches[0].position.ReadValue();
                Vector2 b = touch.touches[1].position.ReadValue();
                Vector2 mid = (a + b) * 0.5f;
                float distance = Vector2.Distance(a, b);
                if (lastTouchCount >= 2 && lastPinchDistance > 1f)
                {
                    PanBy((mid - lastPinchMid) / uiScale);
                    ZoomAt(mid, zoom * distance / lastPinchDistance);
                }
                lastPinchMid = mid;
                lastPinchDistance = distance;
            }
            else if (touches == 1)
            {
                if (lastTouchCount == 1)
                {
                    PanBy(touch.touches[0].delta.ReadValue() / uiScale);
                }
            }
            else if (Mouse.current != null)
            {
                Mouse mouse = Mouse.current;
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    ZoomAt(mouse.position.ReadValue(), zoom * (scroll > 0f ? 1.15f : 1f / 1.15f));
                }
                if (mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame)
                {
                    PanBy(mouse.delta.ReadValue() / uiScale);
                }
            }
            lastTouchCount = touches;
            ClampPan();
        }

        private void PanBy(Vector2 delta) => fullPivot.anchoredPosition += delta;

        /// <summary>Приблизить так, чтобы точка карты под экранной точкой осталась на месте.</summary>
        private void ZoomAt(Vector2 screenPoint, float newZoom)
        {
            newZoom = Mathf.Clamp(newZoom, 1f, MaxZoom);
            if (Mathf.Approximately(newZoom, zoom) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(fullCanvasRect, screenPoint, null, out Vector2 cursor))
            {
                zoom = newZoom;
                return;
            }
            Vector2 pivot = fullPivot.anchoredPosition;
            fullPivot.anchoredPosition = cursor - (cursor - pivot) * (newZoom / zoom);
            zoom = newZoom;
        }

        /// <summary>Не даём утащить карту за край: центр карты — не дальше половины её размера от центра экрана.</summary>
        private void ClampPan()
        {
            float yaw = CameraYaw() * Mathf.Deg2Rad;
            float cos = Mathf.Abs(Mathf.Cos(yaw)), sin = Mathf.Abs(Mathf.Sin(yaw));
            float halfW = (area.size.x * cos + area.size.z * sin) * fullScale * zoom * 0.5f;
            float halfH = (area.size.x * sin + area.size.z * cos) * fullScale * zoom * 0.5f;
            Vector2 p = fullPivot.anchoredPosition;
            fullPivot.anchoredPosition = new Vector2(Mathf.Clamp(p.x, -halfW, halfW), Mathf.Clamp(p.y, -halfH, halfH));
        }

        /// <summary>Центр большой карты — на герое (приближение не меняется).</summary>
        public void CenterOnPlayer()
        {
            if (player == null || fullPivot == null)
            {
                return;
            }
            Vector2 local = fullMap.anchoredPosition + ToPixel(player.position, fullScale);
            Vector2 rotated = Quaternion.Euler(0f, 0f, CameraYaw()) * local;
            fullPivot.anchoredPosition = -rotated * zoom;
            if (zoom < 2f)
            {
                zoom = 2f;
                fullPivot.anchoredPosition = -rotated * zoom;
            }
        }

        private static Text MapButton(Transform parent, string name, string text, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(220f, 70f);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.22f, 0.18f, 0.15f, 0.95f);
            UiSkin.Set(image, UiPlate.Kind.Button, 7f, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.onClick.AddListener(action);
            RectTransform label = Label("Text", rect, text, 28, new Color(0.95f, 0.9f, 0.8f), centered: true);
            label.sizeDelta = new Vector2(220f, 70f);
            return label.GetComponent<Text>();
        }

        void IEscapeWindow.Escape() => Toggle();

        public void Toggle()
        {
            if (fullRoot == null)
            {
                return;
            }
            bool open = !fullRoot.activeSelf;
            if (open && Time.timeScale <= 0f)
            {
                return; // уже пауза или рюкзак — не мешаем
            }
            fullRoot.SetActive(open);
            if (open)
            {
                closeLabel.text = Loc.Get(FindAnyObjectByType<TouchControlsVisibility>() != null ? "ui.common.close" : "ui.map.close");
                // Каждый раз — вся карта целиком
                zoom = 1f;
                fullPivot.anchoredPosition = Vector2.zero;
                lastTouchCount = 0;
                savedTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
            }
        }

        private float CameraYaw()
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }
            return viewCamera != null ? viewCamera.transform.eulerAngles.y : 45f;
        }

        // ---------- Мелочи интерфейса ----------

        private static GameObject MakeCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return go;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        /// <param name="centered">От центра родителя (мини-карта), иначе — от левого нижнего угла (слой карты).</param>
        private static RectTransform Icon(string name, Transform parent, Sprite sprite, Color color, float size,
            bool centered = false)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = centered ? new Vector2(0.5f, 0.5f) : Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Label(string name, Transform parent, string text, int size, Color color,
            bool centered = false)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = centered ? new Vector2(0.5f, 0.5f) : Vector2.zero;
            var label = rect.gameObject.AddComponent<Text>();
            label.font = UiSkin.Heavy;
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = rect.gameObject.AddComponent<Outline>();
            // Тёмным названиям на светлой карте — светлая обводка: с чёрной буквы сливались
            outline.effectColor = color.grayscale < 0.35f ? new Color(0.93f, 0.87f, 0.72f, 0.75f) : new Color(0f, 0f, 0f, 0.6f);
            return rect;
        }

        private static Sprite MakeCircleSprite()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "MapCircle" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(size * 0.5f - d) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite MakeArrowSprite()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "MapArrow" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Стрелка остриём вверх: треугольник с вырезом снизу
                    float u = (x + 0.5f) / size - 0.5f, v = (y + 0.5f) / size;
                    bool inside = v > 0.08f && v < 0.95f && Mathf.Abs(u) < (0.95f - v) * 0.55f &&
                                  !(v < 0.35f && Mathf.Abs(u) < (0.35f - v) * 0.9f);
                    pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
