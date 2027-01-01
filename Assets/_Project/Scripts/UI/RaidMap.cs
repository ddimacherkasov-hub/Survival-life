using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Карта рейда (в каждой сцене рейда появляется сама — генератор трогать не нужно):
    /// • мини-карта слева сверху (под здоровьем): место вокруг героя крупно, ты в центре стрелкой, выход — флажок (за краем —
    ///   на ободке), босс и тайник — когда рядом, буквы сторон света; карта повёрнута как камера — «вверх по экрану» = «вверх
    ///   по карте»;
    /// • ящик появляется на картах, когда герой его увидел (<see cref="FindCrates"/>), и остаётся до конца рейда; обысканный —
    ///   серый, открытый, с галочкой;
    /// • большая карта — нажать на мини-карту или M: открывается крупно на герое, отдалить можно до всей локации. Приближать —
    ///   колёсико / щипок, двигать — тянуть, крутить — правая кнопка мыши / два пальца. Компас возвращает поворот, «К себе» —
    ///   обычный вид, «Закрыть» или M. Пока открыта — пауза, герой кнопок не слушает.
    /// Картинка — снимок локации сверху из Resources/Maps/&lt;имя сцены&gt; (меню Survival Life → Maps, переснимать после
    /// правок сцены). Нет снимка — схема по коллайдерам сцены (низкие укрытия светлее, стены и здания — тушью).
    /// Подписи районов — объекты-дети Environment с переводом ui.map.zone.&lt;имя&gt;.
    /// </summary>
    public class RaidMap : MonoBehaviour, IEscapeWindow
    {
        /// <summary>Папка снимков локаций внутри Resources.</summary>
        public const string PicturesFolder = "Maps";

        private const float PixelsPerMeter = 2.5f;
        private const int MaxTextureSize = 1536;
        private const float FogCell = 1f;
        private const float RevealRadius = 24f;
        private const float MiniSize = 270f;
        private const float MiniRadiusMeters = 19f;
        // Ящик найден: герой ближе этого, ящик в кадре и не за стеной
        private const float FindRadius = 13f;
        private const float EyeHeight = 1.5f;
        private const float LowCover = 0.7f; // столы, бочки и мешки не выше ящика на столько взгляду не мешают
        private const float FindHeight = 1.5f; // ящик на дне бассейна находится, когда герой туда спустился
        private const string IconsFolder = "UI/MapIcons/";

        private static Color Paper => new Color(0.86f, 0.80f, 0.66f);
        private static Color LowInk => new Color(0.56f, 0.49f, 0.39f);
        private static Color TallInk => new Color(0.17f, 0.14f, 0.12f);
        // Над схемой туман полупрозрачный, над снимком — сплошной: иначе видно неразведанные дома
        private byte FogAlpha => picture != null ? (byte)255 : (byte)215;

        private Bounds area;
        private Texture2D picture;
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
        private readonly List<EventMark> eventMarks = new List<EventMark>();
        private readonly List<CrateIcon> miniCrates = new List<CrateIcon>();
        private readonly List<CrateIcon> fullCrates = new List<CrateIcon>();
        private readonly List<PlaceName> placeNames = new List<PlaceName>();
        private readonly HashSet<LootContainer> found = new HashSet<LootContainer>();
        private readonly RaycastHit[] sightHits = new RaycastHit[16];
        private BossBase boss;
        private bool cityMapUsed;

        private RectTransform miniPivot;
        private RectTransform miniMap;
        private RectTransform miniArrow;
        private RectTransform[] compass;
        private RectTransform miniRect;
        /// <summary>Круглая карта в углу: место, которое занято на экране.</summary>
        public RectTransform Mini => miniRect;
        private Text closeLabel;
        private Vector2 miniPlace;
        private GameObject fullRoot;
        private RectTransform fullPivot;
        private RectTransform fullMap;
        private RectTransform fullArrow;
        private float fullScale = 1f;
        private float zoom = 1f;
        private float turn; // на сколько игрок повернул большую карту от вида камеры
        private float laidOutZoom;
        private RectTransform needle;
        private RectTransform needleLetter;
        private Text hint;
        private PauseMenu pause;
        private Behaviour[] stoppedHero = new Behaviour[0];
        private RectTransform fullCanvasRect;
        private Canvas fullCanvasComponent;
        private Vector2 lastPinchMid;
        private float lastPinchDistance;
        private float lastPinchAngle;
        private float pinchTurn;
        private bool turning;
        private int lastTouchCount;

        private const float OpenPixelsPerMeter = 10f;
        private const float MaxPixelsPerMeter = 14f;
        private const float TurnThreshold = 9f;      // градусов: обычный щипок карту не крутит
        private const float MouseTurnSpeed = 0.3f;   // градусов на пиксель интерфейса
        private float OpenZoom => Mathf.Max(1f, OpenPixelsPerMeter / fullScale);
        private float MaxZoom => Mathf.Max(2f, MaxPixelsPerMeter / fullScale);
        private InputAction toggleAction;
        private float savedTimeScale = 1f;
        private float nextReveal;
        private Sprite circle;
        private Sprite arrow;
        private Sprite crateSprite;
        private Sprite emptySprite;
        private Sprite exitSprite;
        private Sprite bossSprite;
        private Sprite stashSprite;

        /// <summary>Название места на большой карте: сдвигается выше или ниже, если под ним оказался значок.</summary>
        private class PlaceName
        {
            public RectTransform rect;
            public Text text;
            public Vector2 home;
            public float shift;
        }

        /// <summary>Значок ящика; несколько ящиков вплотную показывает один значок с числом.</summary>
        private class CrateIcon
        {
            public LootContainer crate;
            public Image icon;
            public Text count;
            public int merged;
        }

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
            if (floorReady == null)
            {
                area = FindAnyObjectByType<RuntimeNavMeshBaker>().Area;
            }
            circle = MakeCircleSprite();
            arrow = MakeArrowSprite();
            crateSprite = Resources.Load<Sprite>(IconsFolder + "crate");
            emptySprite = Resources.Load<Sprite>(IconsFolder + "crate_empty");
            exitSprite = Resources.Load<Sprite>(IconsFolder + "exit");
            bossSprite = Resources.Load<Sprite>(IconsFolder + "boss");
            stashSprite = Resources.Load<Sprite>(IconsFolder + "stash");
            pause = FindAnyObjectByType<PauseMenu>();

            picture = Resources.Load<Texture2D>(PicturesFolder + "/" + gameObject.scene.name + floorSuffix);
            if (picture != null)
            {
                mapTexture = picture;
            }
            else
            {
                BuildMapTexture();
            }
            BuildFog();
            BuildUi();

            toggleAction = new InputAction("RaidMap", InputActionType.Button);
            toggleAction.AddBinding("<Keyboard>/m");
            toggleAction.AddBinding("<Gamepad>/rightStickPress"); // не select: им экранная кнопка открывает рюкзак
            KeyBindings.Track(toggleAction);
            toggleAction.performed += _ => Toggle();
            toggleAction.Enable();
            floorReady?.Invoke();
        }

        private GameObject miniRoot;

        /// <summary>Нарисована: можно ставить метки.</summary>
        public bool IsReady => miniMap != null;

        // Пока герой на другом ярусе, показывают другую карту, а эта ждёт
        private void OnEnable() => ShowMini(true);

        private void OnDisable()
        {
            if (IsOpen)
            {
                Toggle();
            }
            ShowMini(false);
        }

        private void ShowMini(bool on)
        {
            if (miniRoot != null)
            {
                miniRoot.SetActive(on);
            }
            if (on)
            {
                toggleAction?.Enable();
            }
            else
            {
                toggleAction?.Disable();
            }
        }

        private string floorSuffix = string.Empty;
        private System.Action floorReady;

        /// <summary>Карта другого яруса (подземелье): своя область и свой снимок. Показывает её тот, кто попросил.</summary>
        public RaidMap Another(Bounds floor, string pictureSuffix, System.Action ready)
        {
            var other = new GameObject("RaidMap" + pictureSuffix).AddComponent<RaidMap>();
            other.area = floor;
            other.floorSuffix = pictureSuffix;
            other.floorReady = ready;
            return other;
        }

        /// <summary>На этом ли ярусе: чужих ящиков, выходов и названий на карте нет.</summary>
        public bool Covers(Vector3 place) => IsHere(place);

        private bool IsHere(Vector3 place) =>
            place.x >= area.min.x && place.x <= area.max.x && place.z >= area.min.z && place.z <= area.max.z;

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
            if (picture != null)
            {
                Resources.UnloadAsset(picture); // в памяти — только снимок текущей локации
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
            var fog = new Color32(28, 24, 22, FogAlpha);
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
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01((d - 0.75f) / 0.25f) * FogAlpha);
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
            miniRoot = canvasGo;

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

            const float miniPpm = (MiniSize * 0.5f - 6f) / MiniRadiusMeters;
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

            miniArrow = Icon("Player", mini, arrow, Color.white, 32f, centered: true);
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
            shadeImage.color = new Color(0.065f, 0.055f, 0.05f, 1f); // сплошной: игра под картой не видна

            fullPivot = NewRect("Pivot", fullCanvas.transform);
            fullPivot.anchorMin = fullPivot.anchorMax = new Vector2(0.5f, 0.5f);
            fullPivot.sizeDelta = Vector2.zero;
            AxisParts(CameraYaw(), out float cos, out float sin);
            float rotatedWidth = area.size.x * cos + area.size.z * sin;
            float rotatedHeight = area.size.x * sin + area.size.z * cos;
            fullScale = Mathf.Min(1700f / rotatedWidth, 830f / rotatedHeight); // снизу место под подсказку
            fullMap = BuildMapLayer(fullPivot, fullScale, true);
            fullMap.anchoredPosition = -FullSize * 0.5f;
            fullArrow = Icon("Player", fullMap, arrow, Color.white, 44f);

            BuildLegend(fullCanvas.transform);
            BuildCompass(fullCanvas.transform);
            closeLabel = MapButton(fullCanvas.transform, "Close", string.Empty, new Vector2(-40f, -40f), Toggle);
            MapButton(fullCanvas.transform, "Center", Loc.Get("ui.map.center"), new Vector2(-40f, -130f), CenterOnPlayer);
            fullRoot.SetActive(false);
        }

        /// <summary>Плашка внизу большой карты: значки с подписями и строка управления.</summary>
        private void BuildLegend(Transform parent)
        {
            RectTransform plate = NewRect("Legend", parent);
            plate.anchorMin = plate.anchorMax = plate.pivot = new Vector2(0.5f, 0f);
            plate.anchoredPosition = new Vector2(0f, 18f);
            Image back = plate.gameObject.AddComponent<Image>();
            back.color = new Color(0.16f, 0.13f, 0.11f, 0.95f);
            back.raycastTarget = false;
            UiSkin.Set(back, UiPlate.Kind.Row, 7f, true);
            var column = plate.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(28, 28, 10, 10);
            column.spacing = 2f;
            column.childAlignment = TextAnchor.MiddleCenter;
            column.childForceExpandWidth = column.childForceExpandHeight = false;
            var fit = plate.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform row = legendRow = Row("Icons", plate, 30f);
            LegendItem(row, exitSprite, "ui.map.legend.exit");
            if (FindAnyObjectByType<BossBase>() != null) // без босса и обещать его не надо
            {
                LegendItem(row, bossSprite, "ui.map.legend.boss");
            }
            LegendItem(row, stashSprite, "ui.map.legend.stash");
            LegendItem(row, crateSprite, "ui.map.legend.crate");
            LegendItem(row, emptySprite, "ui.map.legend.searched");
            hint = Label("Hint", plate, string.Empty, 22, new Color(0.8f, 0.74f, 0.64f)).GetComponent<Text>();
        }

        private static RectTransform Row(string name, Transform parent, float spacing)
        {
            RectTransform rect = NewRect(name, parent);
            var row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = spacing;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            return rect;
        }

        private static void LegendItem(Transform parent, Sprite sprite, string key)
        {
            RectTransform item = Row(key, parent, 8f);
            var size = Icon("Icon", item, sprite, Color.white, 42f).gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = size.preferredHeight = 42f;
            Label("Text", item, Loc.Get(key), 26, new Color(0.96f, 0.92f, 0.82f));
        }

        /// <summary>Компас большой карты: стрелка на север; нажать — вернуть обычный поворот.</summary>
        private void BuildCompass(Transform parent)
        {
            RectTransform rect = NewRect("Compass", parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(40f, -40f);
            rect.sizeDelta = new Vector2(124f, 124f);
            Image back = rect.gameObject.AddComponent<Image>();
            back.sprite = circle;
            back.color = new Color(0.16f, 0.13f, 0.11f, 1f);
            var button = rect.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => TurnTo(0f));
            RectTransform frame = NewRect("Frame", rect);
            Stretch(frame, -4f);
            Image frameImage = frame.gameObject.AddComponent<Image>();
            frameImage.raycastTarget = false;
            UiSkin.Set(frameImage, UiPlate.Kind.Rim, 10f, false);

            needle = NewRect("Needle", rect);
            needle.anchorMin = needle.anchorMax = new Vector2(0.5f, 0.5f);
            needle.sizeDelta = Vector2.zero;
            Icon("Arrow", needle, arrow, new Color(0.9f, 0.27f, 0.18f), 56f, centered: true).anchoredPosition = new Vector2(0f, -14f);
            needleLetter = Label("North", needle, Loc.Get("ui.map.north"), 28, new Color(1f, 0.95f, 0.85f), centered: true);
            needleLetter.anchoredPosition = new Vector2(0f, 30f);
            needleLetter.sizeDelta = new Vector2(60f, 34f);
        }

        /// <summary>Слой карты (картинка, туман, значки) на повороте; ppm — пикселей интерфейса на метр.</summary>
        private RectTransform legendRow;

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

            // Ящики — под остальными значками
            foreach (LootContainer crate in FindObjectsByType<LootContainer>())
            {
                if (!IsHere(crate.transform.position))
                {
                    continue;
                }
                RectTransform icon = Icon("Crate", map, crateSprite, Color.white, 40f);
                icon.anchoredPosition = ToPixel(crate.transform.position, ppm);
                RectTransform count = Label("Count", icon, string.Empty, 22, Color.white);
                count.anchorMin = count.anchorMax = new Vector2(0.92f, 0.12f);
                count.sizeDelta = new Vector2(30f, 26f);
                var ink = count.GetComponent<Outline>();
                ink.effectColor = Color.black;
                ink.effectDistance = new Vector2(2f, -2f);
                icon.gameObject.SetActive(false);
                (full ? fullCrates : miniCrates).Add(new CrateIcon
                {
                    crate = crate, icon = icon.GetComponent<Image>(), count = count.GetComponent<Text>(),
                });
            }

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
                        if (text == key || !TryDistrictCenter(district, out Vector3 center) || !IsHere(center))
                        {
                            continue;
                        }
                        RectTransform label = Label("Zone_" + district.name, map, text, 22,
                            picture != null ? new Color(1f, 0.96f, 0.85f) : new Color(0.25f, 0.18f, 0.12f));
                        label.sizeDelta = new Vector2(320f, 30f);
                        label.anchoredPosition = ToPixel(center, ppm);
                        if (picture != null)
                        {
                            var ink = label.GetComponent<Outline>(); // на пёстром снимке — обводка плотнее
                            ink.effectColor = new Color(0.05f, 0.04f, 0.03f, 0.95f);
                            ink.effectDistance = new Vector2(1.6f, -1.6f);
                        }
                        placeNames.Add(new PlaceName { rect = label, home = label.anchoredPosition, text = label.GetComponent<Text>() });
                    }
                }
            }

            // Выходы, босс, тайник
            foreach (ExtractionZone exit in FindObjectsByType<ExtractionZone>())
            {
                if (!IsHere(exit.transform.position))
                {
                    continue;
                }
                AddMarker(map, ppm, exit.transform, exitSprite, full ? 48f : 40f, full, true);
            }
            boss = FindAnyObjectByType<BossBase>();
            if (boss != null && IsHere(boss.transform.position))
            {
                AddMarker(map, ppm, boss.transform, bossSprite, full ? 50f : 40f, full, false);
                if (boss.Partner != null) // пока не вышел, выключен: значок появится вместе с ним
                {
                    AddMarker(map, ppm, boss.Partner.transform, bossSprite, full ? 50f : 40f, full, false);
                }
            }
            StashGate stash = System.Array.Find(FindObjectsByType<StashGate>(), gate => IsHere(gate.transform.position));
            if (stash != null)
            {
                AddMarker(map, ppm, stash.transform, stashSprite, full ? 46f : 38f, full, false);
            }

            return map;
        }

        /// <summary>
        /// Герой нашёл ящик: подошёл ближе <see cref="FindRadius"/>, ящик в кадре и не закрыт стеной или машиной.
        /// Дальние не проверяем; найденный остаётся на карте до конца рейда (в сохранение не пишется).
        /// </summary>
        private void FindCrates()
        {
            if (!cityMapUsed)
            {
                cityMapUsed = true; // «Карта Ады»: в Затопленном городе видно все ящики сразу
                if (LastingGifts.Has(LastingGifts.CityMap) && FindAnyObjectByType<FloodCity>() != null)
                {
                    fullCrates.ForEach(mark => found.Add(mark.crate));
                }
            }
            foreach (CrateIcon mark in fullCrates)
            {
                LootContainer crate = mark.crate;
                if (crate == null || found.Contains(crate))
                {
                    continue;
                }
                if (crate.IsSearched || (crate.gameObject.activeInHierarchy &&
                    Flat(crate.transform.position - player.position) <= FindRadius &&
                    Mathf.Abs(crate.transform.position.y - player.position.y) < FindHeight && InView(crate.transform.position) && CanSee(crate)))
                {
                    found.Add(crate);
                }
            }
        }

        private bool InView(Vector3 position)
        {
            if (viewCamera == null)
            {
                return false;
            }
            Vector3 view = viewCamera.WorldToViewportPoint(position);
            return view.x > 0f && view.x < 1f && view.y > 0f && view.y < 1f;
        }

        /// <summary>Виден хотя бы один край ящика или середина; закрывают стены и машины, низкие вещи — нет.</summary>
        private bool CanSee(LootContainer crate)
        {
            Vector3 target = crate.transform.position;
            target.y = Mathf.Max(target.y, 0.7f);
            var eye = new Vector3(player.position.x, EyeHeight, player.position.z);
            Vector3 side = Vector3.Cross(Vector3.up, target - eye).normalized * 0.4f;
            return IsClear(eye, target, crate) || IsClear(eye, target + side, crate) || IsClear(eye, target - side, crate);
        }

        private bool IsClear(Vector3 eye, Vector3 target, LootContainer crate)
        {
            Vector3 way = target - eye;
            float distance = way.magnitude;
            if (distance < 0.1f)
            {
                return true;
            }
            int count = Physics.RaycastNonAlloc(eye, way / distance, sightHits, distance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = sightHits[i].collider;
                if (c.bounds.max.y > crate.transform.position.y + LowCover && !crate.IsPartOf(c.transform) && c.GetComponentInParent<Health>() == null &&
                    c.GetComponentInParent<ItemPickup>() == null && c.GetComponentInParent<LootContainer>() == null)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Значки ящиков одного слоя: только найденные. Кто стоит вплотную (на экране — ближе размера значка), собран в один
        /// значок с числом; обысканный рядом с необысканным прячется под ним. ppm — пикселей экрана на метр.
        /// </summary>
        private void LayOutCrates(List<CrateIcon> marks, float ppm, float iconScale, float maxDistance)
        {
            foreach (CrateIcon mark in marks)
            {
                mark.merged = 0;
            }
            for (int pass = 0; pass < 2; pass++)
            {
                bool searched = pass == 1; // сначала необысканные: они важнее
                foreach (CrateIcon mark in marks)
                {
                    LootContainer crate = mark.crate;
                    if (crate == null || crate.IsSearched != searched || !found.Contains(crate) ||
                        !crate.gameObject.activeInHierarchy ||
                        Flat(crate.transform.position - player.position) > maxDistance)
                    {
                        continue;
                    }
                    float size = searched ? 30f : 40f;
                    CrateIcon near = NearestShown(marks, crate.transform.position, size * iconScale * 0.75f / ppm);
                    if (near == null)
                    {
                        mark.merged = 1;
                        mark.icon.sprite = searched ? emptySprite : crateSprite;
                        mark.icon.rectTransform.sizeDelta = new Vector2(size, size);
                    }
                    else if (near.crate.IsSearched == searched)
                    {
                        near.merged++;
                    }
                }
            }
            foreach (CrateIcon mark in marks)
            {
                bool shown = mark.merged > 0;
                if (mark.icon.gameObject.activeSelf != shown)
                {
                    mark.icon.gameObject.SetActive(shown);
                }
                if (shown)
                {
                    string text = mark.merged > 1 ? mark.merged.ToString() : string.Empty;
                    if (mark.count.text != text)
                    {
                        mark.count.text = text;
                    }
                }
            }
        }

        private static CrateIcon NearestShown(List<CrateIcon> marks, Vector3 position, float distance)
        {
            foreach (CrateIcon mark in marks)
            {
                if (mark.merged > 0 && Flat(mark.crate.transform.position - position) < distance)
                {
                    return mark;
                }
            }
            return null;
        }

        private void AddMarker(RectTransform map, float ppm, Transform target, Sprite sprite, float size,
            bool full, bool clampToRim)
        {
            RectTransform icon = Icon(target.name, map, sprite, Color.white, size);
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

        // ---------- События рейда ----------

        private const float MarkPulseSeconds = 6f;

        private class EventMark
        {
            public Transform target;
            public GameObject legend;
            public string legendKey;
            public float since;
            public bool quiet;
        }

        /// <summary>
        /// Значок события (ящик с припасами, сильный зомби): на мини-карте — и за краем, на ободке, на большой — с подписью внизу.
        /// Туман его не прячет. Сам исчезает вместе с целью. Размер — на мини-карте; <paramref name="pulse"/> — первые секунды пульсирует.
        /// </summary>
        public void AddMark(Transform target, string icon, string legendKey, float size = 46f, bool pulse = true)
        {
            if (miniMap == null || target == null || eventMarks.Exists(m => m.target == target))
            {
                return;
            }
            Sprite sprite = Resources.Load<Sprite>(IconsFolder + icon);
            AddMarker(miniMap, miniMap.sizeDelta.x / area.size.x, target, sprite, size, false, true);
            AddMarker(fullMap, fullScale, target, sprite, size + 8f, true, true);
            GameObject legend = eventMarks.Find(m => m.legendKey == legendKey)?.legend; // три страницы — одна подпись внизу
            if (legend == null)
            {
                LegendItem(legendRow, sprite, legendKey);
                legend = legendRow.GetChild(legendRow.childCount - 1).gameObject;
            }
            eventMarks.Add(new EventMark { target = target, since = Time.time, legend = legend, legendKey = legendKey, quiet = !pulse });
        }

        public void RemoveMark(Transform target)
        {
            int index = eventMarks.FindIndex(m => m.target == target);
            if (index < 0)
            {
                return;
            }
            EventMark gone = eventMarks[index];
            eventMarks.RemoveAt(index);
            if (!eventMarks.Exists(m => m.legend == gone.legend))
            {
                Destroy(gone.legend);
            }
            foreach (var marker in markers.FindAll(m => m.target == target))
            {
                Destroy(marker.mini.gameObject);
                Destroy(marker.full.gameObject);
                markers.Remove(marker);
            }
        }

        private void UpdateMarks()
        {
            for (int i = eventMarks.Count - 1; i >= 0; i--)
            {
                EventMark mark = eventMarks[i];
                if (mark.target == null)
                {
                    RemoveMark(mark.target);
                    continue;
                }
                if (mark.quiet)
                {
                    continue;
                }
                // Новый значок несколько секунд пульсирует — его видно краем глаза
                float age = Time.time - mark.since;
                float pulse = age < MarkPulseSeconds ? 0.4f * Mathf.Abs(Mathf.Sin(age * 4f)) * (1f - age / MarkPulseSeconds) : 0f;
                markers.Find(m => m.target == mark.target).mini.localScale = Vector3.one * (1f + pulse);
            }
        }

        private static float Flat(Vector3 offset) => new Vector2(offset.x, offset.z).magnitude;

        private static bool TryDistrictCenter(Transform district, out Vector3 center)
        {
            center = Vector3.zero;
            StashGate gate = district.GetComponentInChildren<StashGate>();
            if (gate != null)
            {
                center = gate.transform.position; // ключ от тайника лежит далеко и сдвинул бы середину
                return true;
            }
            if (district.childCount == 0)
            {
                center = district.position; // метка с названием: район без своих вещей
                return true;
            }
            bool any = false;
            var bounds = new Bounds();
            foreach (Renderer r in district.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                {
                    continue; // дым и искры разлетаются, их границы сдвигают название
                }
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
                FindCrates();
                LayOutCrates(miniCrates, miniMap.sizeDelta.x / area.size.x, 1f, MiniRadiusMeters * 1.1f);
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

            UpdateMarks();
            foreach (CrateIcon mark in miniCrates)
            {
                mark.icon.rectTransform.localEulerAngles = new Vector3(0f, 0f, -yaw);
            }
            float mapYaw = MapYaw;
            float rimMeters = MiniRadiusMeters * 0.8f; // значок выхода — внутри обода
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
                    marker.full.localEulerAngles = new Vector3(0f, 0f, -mapYaw);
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
                PlaceFull();
            }
        }

        /// <summary>Большая карта на экране: поворот, приближение, значки ровно и одного размера.</summary>
        private void PlaceFull()
        {
            float yaw = MapYaw;
            var upright = new Vector3(0f, 0f, -yaw);
            fullPivot.localEulerAngles = new Vector3(0f, 0f, yaw);
            fullPivot.localScale = Vector3.one * zoom;
            fullArrow.anchoredPosition = ToPixel(player.position, fullScale);
            fullArrow.localEulerAngles = new Vector3(0f, 0f, -player.eulerAngles.y);
            // Значки и подписи — одного размера при любом приближении, только на карте целиком чуть меньше
            float iconScale = Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(1f, 3f, zoom));
            fullArrow.localScale = Vector3.one * (Mathf.Max(0.8f, iconScale) / zoom);
            foreach (var marker in markers)
            {
                if (marker.full != null)
                {
                    marker.full.localScale = Vector3.one * (iconScale / zoom);
                    marker.full.localEulerAngles = upright;
                }
            }
            if (!Mathf.Approximately(laidOutZoom, zoom))
            {
                laidOutZoom = zoom;
                LayOutCrates(fullCrates, fullScale * zoom, iconScale, float.MaxValue);
            }
            foreach (CrateIcon mark in fullCrates)
            {
                mark.icon.rectTransform.localScale = Vector3.one * (iconScale / zoom);
                mark.icon.rectTransform.localEulerAngles = upright;
            }
            foreach (PlaceName place in placeNames)
            {
                PlaceBetweenIcons(place, yaw, iconScale);
            }
            needle.localEulerAngles = new Vector3(0f, 0f, yaw);
            needleLetter.localEulerAngles = upright;
        }

        private readonly float[] nameShifts = { 0f, -27f, 27f, -40f, 40f, -54f, 54f };

        /// <summary>Название места не закрывает значки: остаётся, где было, пока там свободно, иначе — чуть ниже или выше.</summary>
        private void PlaceBetweenIcons(PlaceName place, float yaw, float iconScale)
        {
            float halfWidth = place.text.preferredWidth * 0.5f;
            float least = Crowding(place, place.shift, halfWidth, yaw, iconScale) - 0.5f; // чуть лучше — не повод прыгать
            if (least > 0f)
            {
                foreach (float shift in nameShifts)
                {
                    float crowding = Crowding(place, shift, halfWidth, yaw, iconScale);
                    if (crowding < least)
                    {
                        least = crowding;
                        place.shift = shift;
                    }
                }
            }
            place.rect.anchoredPosition = place.home +
                (Vector2)(Quaternion.Euler(0f, 0f, -yaw) * new Vector3(0f, place.shift / zoom, 0f));
            place.rect.localEulerAngles = new Vector3(0f, 0f, -yaw);
            place.rect.localScale = Vector3.one / zoom;
        }

        /// <summary>Чем хуже место на этой высоте, тем больше: чужое название мешает сильнее значка, а далеко от своего
        /// места название подписало бы соседнее.</summary>
        private float Crowding(PlaceName place, float shift, float halfWidth, float yaw, float iconScale)
        {
            Quaternion rotation = Quaternion.Euler(0f, 0f, yaw);
            bool Covers(RectTransform icon)
            {
                Vector2 gap = rotation * (icon.anchoredPosition - place.home) * zoom;
                float half = icon.sizeDelta.x * iconScale * 0.45f;
                return Mathf.Abs(gap.x) < halfWidth + half && Mathf.Abs(gap.y - shift) < 13f + half;
            }
            float crowding = Mathf.Abs(shift) / 13f + (Covers(fullArrow) ? 2f : 0f);
            foreach (PlaceName other in placeNames)
            {
                if (other == place)
                {
                    break; // следующие подвинутся сами
                }
                Vector2 gap = rotation * (other.home - place.home) * zoom;
                if (Mathf.Abs(gap.x) < halfWidth + other.text.preferredWidth * 0.5f + 8f && Mathf.Abs(gap.y + other.shift - shift) < 26f)
                {
                    crowding += 10f;
                }
            }
            foreach (CrateIcon mark in fullCrates)
            {
                if (mark.merged > 0 && Covers(mark.icon.rectTransform))
                {
                    crowding += 3.2f;
                }
            }
            foreach (var marker in markers)
            {
                if (marker.full != null && marker.full.gameObject.activeSelf && Covers(marker.full))
                {
                    crowding += 9f; // флаг, босс, тайник
                }
            }
            return crowding;
        }

        // ---------- Приближение и перемещение большой карты ----------

        private Vector2 FullSize => new Vector2(area.size.x, area.size.z) * fullScale;

        /// <summary>Поворот большой карты сейчас: вид камеры плюс то, что накрутил игрок.</summary>
        private float MapYaw => CameraYaw() + turn;

        private static void AxisParts(float yaw, out float cos, out float sin)
        {
            cos = Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad));
            sin = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad));
        }

        private void HandleZoomPan()
        {
            float uiScale = fullCanvasComponent != null && fullCanvasComponent.scaleFactor > 0f ? fullCanvasComponent.scaleFactor : 1f;
            Touchscreen touch = Touchscreen.current;
            int touches = 0;
            Vector2 a = default, b = default, slide = default;
            if (touch != null)
            {
                foreach (var t in touch.touches)
                {
                    if (!t.press.isPressed)
                    {
                        continue;
                    }
                    if (touches == 0)
                    {
                        a = t.position.ReadValue();
                        slide = t.delta.ReadValue();
                    }
                    else if (touches == 1)
                    {
                        b = t.position.ReadValue();
                    }
                    touches++;
                }
            }

            if (touches >= 2)
            {
                // Два пальца: приближение и поворот вокруг середины между ними, перемещение — за серединой
                Vector2 mid = (a + b) * 0.5f;
                float distance = Vector2.Distance(a, b);
                float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                if (lastTouchCount >= 2 && lastPinchDistance > 1f)
                {
                    PanBy((mid - lastPinchMid) / uiScale);
                    ZoomAt(mid, zoom * distance / lastPinchDistance);
                    float step = Mathf.DeltaAngle(lastPinchAngle, angle);
                    pinchTurn += step;
                    if (turning)
                    {
                        TurnAt(mid, step);
                    }
                    turning |= Mathf.Abs(pinchTurn) > TurnThreshold; // дальше карта идёт за пальцами, без рывка
                }
                else
                {
                    pinchTurn = 0f;
                    turning = false;
                }
                lastPinchMid = mid;
                lastPinchDistance = distance;
                lastPinchAngle = angle;
            }
            else if (touches == 1)
            {
                if (lastTouchCount == 1)
                {
                    PanBy(slide / uiScale);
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
                if (mouse.rightButton.isPressed)
                {
                    if (!mouse.rightButton.wasPressedThisFrame)
                    {
                        TurnTo(turn + mouse.delta.ReadValue().x / uiScale * MouseTurnSpeed);
                    }
                }
                else if (mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame)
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

        /// <summary>Повернуть так, чтобы точка карты под экранной точкой осталась на месте.</summary>
        private void TurnAt(Vector2 screenPoint, float degrees)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(fullCanvasRect, screenPoint, null, out Vector2 cursor))
            {
                TurnAround(cursor, degrees);
            }
        }

        /// <summary>Повернуть вокруг центра экрана; 0 — обычный поворот, как у камеры.</summary>
        private void TurnTo(float newTurn) => TurnAround(Vector2.zero, newTurn - turn);

        private void TurnAround(Vector2 point, float degrees)
        {
            Vector2 arm = fullPivot.anchoredPosition - point;
            fullPivot.anchoredPosition = point + (Vector2)(Quaternion.Euler(0f, 0f, degrees) * arm);
            turn = Mathf.DeltaAngle(0f, turn + degrees);
        }

        /// <summary>
        /// Карту нельзя потерять: в центре экрана всегда какое-то её место. Чем дальше отдалена, тем ближе к середине —
        /// карта целиком стоит ровно посередине.
        /// </summary>
        private void ClampPan()
        {
            Quaternion rotation = Quaternion.Euler(0f, 0f, MapYaw);
            Vector2 center = Quaternion.Inverse(rotation) * -fullPivot.anchoredPosition;
            Vector2 limit = FullSize * (zoom * 0.5f * Mathf.InverseLerp(1f, 1.5f, zoom));
            center = new Vector2(Mathf.Clamp(center.x, -limit.x, limit.x), Mathf.Clamp(center.y, -limit.y, limit.y));
            fullPivot.anchoredPosition = -(Vector2)(rotation * center);
        }

        /// <summary>
        /// Обычный вид большой карты: крупно, поворот как у камеры, герой в центре. У края локации карта сдвинута так, чтобы
        /// за краем было меньше пустоты, но герой остаётся недалеко от середины.
        /// </summary>
        public void CenterOnPlayer()
        {
            if (player == null || fullPivot == null)
            {
                return;
            }
            turn = 0f;
            zoom = OpenZoom;
            Quaternion rotation = Quaternion.Euler(0f, 0f, MapYaw);
            Vector2 hero = (ToPixel(player.position, fullScale) - FullSize * 0.5f) * zoom;
            Vector2 half = fullCanvasRect.rect.size * 0.5f;
            AxisParts(MapYaw, out float cos, out float sin);
            Vector2 limit = Vector2.Max(FullSize * (zoom * 0.5f) - new Vector2(half.x * cos + half.y * sin, half.x * sin + half.y * cos),
                Vector2.zero);
            var center = new Vector2(Mathf.Clamp(hero.x, -limit.x, limit.x), Mathf.Clamp(hero.y, -limit.y, limit.y));
            Vector2 shift = rotation * (hero - center); // где на экране окажется герой
            float keep = Mathf.Min(1f, half.x * 0.5f / Mathf.Max(1f, Mathf.Abs(shift.x)), half.y * 0.35f / Mathf.Max(1f, Mathf.Abs(shift.y)));
            fullPivot.anchoredPosition = shift * keep - (Vector2)(rotation * hero);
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
                bool touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
                closeLabel.text = Loc.Get(touch ? "ui.common.close" : "ui.map.close");
                hint.text = Loc.Get(touch ? "ui.map.hint_touch" : "ui.map.hint_mouse");
                Canvas.ForceUpdateCanvases(); // размер экрана мог измениться, пока карта была закрыта
                laidOutZoom = 0f;
                CenterOnPlayer(); // каждый раз — обычный вид
                PlaceFull();
                lastTouchCount = 0;
                stoppedHero = PauseMenu.DisableHero(); // правая кнопка и клавиши не бросают гранату
                savedTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
                PauseMenu.EnableHero(stoppedHero);
                stoppedHero = new Behaviour[0];
            }
            if (pause != null)
            {
                pause.HideButton = open;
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

        /// <summary>Стрелка остриём вверх: треугольник с вырезом снизу, с тёмной каймой.</summary>
        private static Sprite MakeArrowSprite() => MakeOutlined("MapArrow", 6f, p =>
        {
            float u = p.x / 64f, v = p.y / 64f + 0.5f;
            return v > 0.1f && v < 0.9f && Mathf.Abs(u) < (0.9f - v) * 0.52f && !(v < 0.35f && Mathf.Abs(u) < (0.35f - v) * 0.9f);
        });

        /// <summary>Белая фигура (её красит Image.color) с чёрной каймой; точки — от центра картинки 64×64.</summary>
        private static Sprite MakeOutlined(string name, float outline, System.Func<Vector2, bool> inside)
        {
            const int size = 64;
            int r = Mathf.CeilToInt(outline) + 1;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, filterMode = FilterMode.Trilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f);
                    float nearest = float.MaxValue;
                    for (int dy = -r; dy <= r; dy++)
                    {
                        for (int dx = -r; dx <= r; dx++)
                        {
                            float d = dx * dx + dy * dy;
                            if (d < nearest && inside(p + new Vector2(dx, dy)))
                            {
                                nearest = d;
                            }
                        }
                    }
                    byte white = nearest <= 0f ? (byte)255 : (byte)0;
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(outline + 0.5f - Mathf.Sqrt(nearest)) * 255f);
                    pixels[y * size + x] = new Color32(white, white, white, alpha);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
