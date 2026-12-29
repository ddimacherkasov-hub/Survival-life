using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Участок на базе: место под одну постройку. Плита-подложка + (если построено) коробка-заглушка.
    /// Места у забора и на заставе расставляет генератор сцены базы (BaseSceneBuilder), место постройки двора появляется
    /// вместе с ней (<see cref="CampController.Yard"/>). id участка идёт в сохранение — не менять.
    /// Постройка ставится только на участок своего типа (<see cref="BuildingData.lotSize"/>).
    /// Только вид: что показывать, решает <see cref="CampController"/> по состоянию лагеря.
    /// </summary>
    public class BuildingLot : MonoBehaviour
    {
        [Tooltip("Уникальный id участка латиницей (lot_large_1...). Используется в сохранениях — не менять!")]
        [SerializeField] private string id = "lot";
        [SerializeField] private LotSize size = LotSize.Small;
        [Tooltip("Размер участка по X и Z в метрах")]
        [SerializeField] private Vector2 footprint = new Vector2(4f, 4f);

        [Header("Старт новой игры")]
        [Tooltip("Что стоит на участке с начала игры (дом, склад). Пусто — участок свободен")]
        [SerializeField] private BuildingData startBuilding;
        [Tooltip("С какого уровня Дома участок открыт под стройку (1 — с начала игры)")]
        [Min(1)] [SerializeField] private int homeLevel = 1;
        [Tooltip("Застава: открывается только после финала истории деда")]
        [SerializeField] private bool requiresFinale;

        [Header("Вид")]
        [SerializeField] private Renderer plate;
        [Tooltip("Материал коробок-заглушек построек (цвет берётся из BuildingData.prototypeColor)")]
        [SerializeField] private Material buildingMaterial;
        [SerializeField] private Color freeColor = new Color(0.78f, 0.72f, 0.55f);
        [SerializeField] private Color builtColor = new Color(0.45f, 0.42f, 0.36f);
        [SerializeField] private Color constructionColor = new Color(0.95f, 0.55f, 0.15f);
        [Tooltip("Подсветка участков, куда можно поставить выбранную в меню постройку (мигает)")]
        [SerializeField] private Color placementColor = new Color(0.35f, 0.95f, 0.45f);
        [Tooltip("То же для занятого участка: постройки поменяются местами")]
        [SerializeField] private Color swapColor = new Color(0.3f, 0.65f, 1f);
        [SerializeField] private Color selectedColor = new Color(1f, 0.85f, 0.25f);
        [Tooltip("Закрытый участок (нужен Дом выше)")]
        [SerializeField] private Color lockedColor = new Color(0.28f, 0.27f, 0.25f);
        [Tooltip("Знак на закрытом участке. Пусто — крест из двух брусков")]
        [SerializeField] private GameObject lockedPrefab;
        [Tooltip("Модели ловушек перед оградой: Trap_<id ловушки>. Нет нужной — ряд кольев из брусков")]
        [SerializeField] private GameObject[] trapPrefabs = new GameObject[0];
        [Tooltip("Детали строительных лесов; пусто — леса из простых брусков")]
        [SerializeField] private ScaffoldKit scaffoldKit;

        private MaterialPropertyBlock block;
        private GameObject visual;
        /// <summary>3D-модель постройки (если есть): коробка тогда невидима и остаётся только коллайдером.</summary>
        private GameObject model;
        private Renderer[] modelRenderers;
        private float modelTop;
        /// <summary>Место стрелка на площадке модели (вышка); null — стоит посередине крыши.</summary>
        private RoofPost post;

        // ---------- Стройка (18.12): леса, подъём из-под земли по готовности, пыль и «подпрыг» по окончании ----------
        private System.Func<float> progressSource;
        private GameObject scaffold;
        /// <summary>Сетка лесов из <see cref="scaffoldKit"/>: собрана на ходу, удаляем сами.</summary>
        private Mesh scaffoldMesh;
        /// <summary>Первая стройка без модели: коробка растёт по готовности.</summary>
        private GameObject risingBox;
        private float riseHeight;
        private float shownProgress = -1f;
        private bool shownOnce;
        private float hopStart = -1f;
        private Vector3 hopBaseScale;
        private Vector3 hopBasePosition;
        private const float HopTime = 0.35f;
        // Стволы турели (не дети коробки — та масштабирована)
        private GameObject barrels;
        private ReadyBadge readyMarker;
        /// <summary>«Сюда можно поставить»: место у ограды само закрыто забором, а значок над ним виден и нажимается.</summary>
        private ReadyBadge placeMarker;
        private bool ready;
        private bool selected;
        private bool placementHighlight;
        private bool nearby;
        private bool locked;
        // Знак «закрыто» на закрытом участке: косой крест из двух брусков
        private GameObject lockMark;

        public string Id => id;
        public LotSize Size => size;
        public Vector2 Footprint => footprint;
        public BuildingData StartBuilding => startBuilding;
        public int HomeLevel => homeLevel;
        public bool RequiresFinale => requiresFinale;
        /// <summary>Закрыт (свободен, но Дом ещё мал). Решает <see cref="CampController.IsLotOpen"/>.</summary>
        public bool IsLocked => locked;
        /// <summary>Постройка на участке (в том числе та, что ещё возводится впервые).</summary>
        public BuildingData Building { get; private set; }
        /// <summary>Достроенный уровень (0 — ещё строится впервые).</summary>
        public int Level { get; private set; }
        public bool IsConstructing { get; private set; }
        /// <summary>Ветка улучшения (турель 3 ур.); пусто — основные уровни.</summary>
        public string Branch { get; private set; }
        public bool IsEmpty => Building == null;

        /// <summary>Высота крыши над землёй: модели или коробки-заглушки (0 — ещё не построена).</summary>
        public float RoofTop => Level <= 0 ? 0f : model != null ? modelTop : visual != null ? visual.transform.localScale.y : 0f;

        /// <summary>Середина места, где стоит стрелок (<see cref="TowerSniper"/>): площадка модели или крыша.</summary>
        public Vector3 PostCenter => post != null ? post.transform.position : Center + Vector3.up * RoofTop;

        /// <summary>Насколько стрелок отходит от середины площадки (X, Z в мире, м); у модели нет места — запасное значение.</summary>
        public Vector2 PostReach(Vector2 fallback) => post != null ? post.WorldReach : fallback;

        /// <summary>Убрать ствол-заглушку с крыши: там стоит снайпер (<see cref="TowerSniper"/>). Вернётся, когда вид пересоберётся.</summary>
        public void HideBarrels()
        {
            if (barrels != null && barrels.activeSelf)
            {
                barrels.SetActive(false);
            }
        }

        /// <summary>Центр участка на земле — сюда наводится камера.</summary>
        public Vector3 Center => anchor ?? transform.position;

        private Vector3? anchor;

        /// <summary>Забор стоит вокруг всего двора: его «центр» — ближайшая к герою секция.</summary>
        public void SetAnchor(Vector3 point) => anchor = point;

        private void Start()
        {
            RefreshPlate();
        }

        /// <summary>Место под постройку двора: появляется вместе с ней (образец — на сцене базы).</summary>
        public void SetupYard(string lotId, LotSize lotSize, Vector2 lotFootprint)
        {
            id = lotId;
            name = lotId;
            size = lotSize;
            footprint = lotFootprint;
            if (plate != null)
            {
                plate.transform.localScale = new Vector3(footprint.x, plate.transform.localScale.y, footprint.y);
            }
        }

        private bool ghost;
        private bool ghostFits;

        /// <summary>Призрак постройки, пока выбирают место: зелёный — встанет, красный — нет. Столкновений у него нет.</summary>
        public void ShowGhost(BuildingData data, int level, string branch, bool fits)
        {
            ghost = true;
            ghostFits = fits;
            Show(data, level, false, branch);
            foreach (Collider solid in GetComponentsInChildren<Collider>(true))
            {
                solid.enabled = false;
            }
            Tint(fits ? new Color(0.45f, 0.95f, 0.5f) : new Color(0.95f, 0.3f, 0.25f), fits ? new Color(0.95f, 1.5f, 0.95f) : new Color(1.8f, 0.6f, 0.5f));
            RefreshPlate();
        }

        /// <summary>Постройку «подняли», её несёт призрак: на старом месте остаётся только земля.</summary>
        public void SetLifted(bool lifted)
        {
            foreach (Transform child in transform)
            {
                if (plate == null || child != plate.transform)
                {
                    child.gameObject.SetActive(!lifted);
                }
            }
            if (!lifted && readyMarker != null)
            {
                readyMarker.gameObject.SetActive(ready);
            }
            if (!lifted && placeMarker != null)
            {
                placeMarker.gameObject.SetActive(false);
            }
        }

        public bool CanHost(BuildingData data)
        {
            return data != null && data.lotSize == size;
        }

        /// <summary>
        /// Показать постройку: data = null — пусто; level = 0 и constructing — первая стройка;
        /// constructing при level ≥ 1 — идёт улучшение.
        /// </summary>
        public void Show(BuildingData data, int level, bool constructing, string branch = null)
        {
            if (data != null && !CanHost(data))
            {
                Debug.LogWarning($"[BuildingLot] {data.id} нельзя ставить на участок {id} ({size})", this);
                data = null;
            }

            // Ветка видна только выше основных уровней (на время переоборудования — основной вид)
            string shownBranch = data != null && level > data.levels.Count ? branch : null;
            bool changed = data != Building || level != Level || constructing != IsConstructing || shownBranch != Branch;
            // Достроили (а не загрузили сцену): пыль и «подпрыг»
            // (отмена стройки — тоже «стройки больше нет», но уровень не вырос и ветка та же — без пыли)
            bool finished = shownOnce && data != null && data == Building && IsConstructing && !constructing &&
                            (level > Level || shownBranch != Branch);
            Building = data;
            Level = data != null ? Mathf.Clamp(level, 0, Mathf.Max(1, data.MaxLevel)) : 0;
            IsConstructing = data != null && constructing;
            Branch = shownBranch;
            if (changed)
            {
                RebuildVisual();
            }
            if (finished)
            {
                Finished();
            }
            shownOnce = true;
            RefreshPlate();
        }

        /// <summary>Откуда брать готовность стройки 0..1 (CampController.Progress). Без него — подъём не анимируется.</summary>
        public void SetProgressSource(System.Func<float> source)
        {
            progressSource = source;
        }

        public void SetSelected(bool value)
        {
            selected = value;
            RefreshPlate();
        }

        /// <summary>Герой стоит рядом — участок чуть светлее.</summary>
        public void SetNearby(bool value)
        {
            nearby = value;
            RefreshPlate();
        }

        /// <summary>Закрыт ли участок: тёмная плита и крест из брусков.</summary>
        public void SetLocked(bool value)
        {
            locked = value && IsEmpty;
            if (locked && lockMark == null && lockedPrefab != null)
            {
                lockMark = Instantiate(lockedPrefab, transform, false);
                lockMark.name = "LockMark";
            }
            if (locked && lockMark == null)
            {
                lockMark = new GameObject("LockMark");
                lockMark.transform.SetParent(transform, false);
                float length = Mathf.Min(footprint.x, footprint.y) * 0.8f;
                for (int i = 0; i < 2; i++)
                {
                    GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bar.name = "Bar";
                    Destroy(bar.GetComponent<Collider>());
                    bar.transform.SetParent(lockMark.transform, false);
                    bar.transform.localPosition = new Vector3(0f, 0.1f, 0f);
                    bar.transform.localRotation = Quaternion.Euler(0f, i == 0 ? 45f : -45f, 0f);
                    bar.transform.localScale = new Vector3(length, 0.08f, 0.25f);
                    var barRenderer = bar.GetComponent<Renderer>();
                    if (buildingMaterial != null)
                    {
                        barRenderer.sharedMaterial = buildingMaterial;
                    }
                    SetColor(barRenderer, new Color(0.45f, 0.33f, 0.2f));
                }
            }
            if (lockMark != null)
            {
                lockMark.SetActive(locked);
            }
            RefreshPlate();
        }

        /// <summary>Подсветка «сюда можно поставить» в режиме выбора участка.</summary>
        public void SetPlacementHighlight(bool value)
        {
            placementHighlight = value; // занятый участок (обмен местами) мигает другим цветом
            if (value)
            {
                if (placeMarker == null)
                {
                    placeMarker = ReadyBadge.Create(transform);
                    placeMarker.name = "PlaceMarker";
                }
                placeMarker.ShowPlace(!IsEmpty);
            }
            else if (placeMarker != null)
            {
                placeMarker.gameObject.SetActive(false);
            }
            if (readyMarker != null)
            {
                readyMarker.gameObject.SetActive(ready && !value);
            }
            RefreshPlate();
        }

        /// <summary>Значок над постройкой «можно собрать»: иконка продукта.</summary>
        public void SetReadyMarker(ItemData item)
        {
            ready = item != null;
            if (item == null)
            {
                if (readyMarker != null)
                {
                    readyMarker.gameObject.SetActive(false);
                }
                return;
            }

            if (readyMarker == null)
            {
                readyMarker = ReadyBadge.Create(transform);
            }
            readyMarker.Show(item);
            readyMarker.gameObject.SetActive(!placementHighlight);
        }

        private void Update()
        {
            if (placementHighlight && !selected)
            {
                RefreshPlate(); // мигание
            }

            if (flashUntil > 0f && visual != null)
            {
                bool flashing = Time.time < flashUntil;
                Transform shaking = model != null ? model.transform : visual.transform;
                shaking.localPosition = new Vector3(flashing ? Random.Range(-0.05f, 0.05f) : 0f,
                    shaking.localPosition.y, 0f);
                if (!flashing)
                {
                    flashUntil = -1f;
                    Tint(DamagedColor, ModelDamagedColor);
                }
            }

            UpdateConstruction();
            UpdateHop();

            if (placementHighlight && placeMarker != null)
            {
                // Не ниже роста человека: значок — ещё и коллайдер для нажатия
                float bob = Mathf.Sin(Time.time * 4f) * 0.12f;
                placeMarker.transform.localPosition = new Vector3(0f, Mathf.Max(RoofTop, 1.6f) + 1.4f + bob, 0f);
            }

            if (readyMarker != null && readyMarker.gameObject.activeSelf)
            {
                // Покачивается над крышей, чтобы было заметно
                float top = model != null ? modelTop : visual != null ? visual.transform.localScale.y : 0f;
                float bob = Mathf.Sin(Time.time * 3f) * 0.15f;
                readyMarker.transform.localPosition = new Vector3(0f, top + 1.3f + bob, 0f);
            }
        }

        private void RebuildVisual()
        {
            if (visual != null)
            {
                Destroy(visual);
                visual = null;
            }
            if (barrels != null)
            {
                Destroy(barrels);
                barrels = null;
            }
            if (model != null)
            {
                Destroy(model);
                model = null;
                modelRenderers = null;
                post = null;
            }
            if (scaffold != null)
            {
                Destroy(scaffold);
                scaffold = null;
            }
            if (scaffoldMesh != null)
            {
                Destroy(scaffoldMesh);
                scaffoldMesh = null;
            }
            if (risingBox != null)
            {
                Destroy(risingBox);
                risingBox = null;
            }
            shownProgress = -1f;
            if (Building == null || size == LotSize.Fence) // вид забора — BaseFence и FenceBreach
            {
                return;
            }

            // Заглушка: коробка чуть меньше участка, растёт с уровнем; есть модель (meshy) — коробка невидима.
            // Первая стройка — низкий тёмный «фундамент», над ним по готовности поднимается постройка, вокруг — леса.
            bool foundation = Level == 0;
            visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = (foundation ? "Construction_" : "Building_") + Building.id;
            visual.transform.SetParent(transform, false);
            float fullHeight = Mathf.Max(0.2f, Building.prototypeHeight);
            float height = foundation ? Mathf.Min(0.15f, fullHeight) : fullHeight * (1f + 0.15f * (Level - 1));
            visual.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            visual.transform.localScale = new Vector3(footprint.x * 0.8f, height, footprint.y * 0.8f);

            var renderer = visual.GetComponent<Renderer>();
            if (buildingMaterial != null)
            {
                renderer.sharedMaterial = buildingMaterial;
            }
            SetColor(renderer, foundation ? Color.Lerp(BaseColor, Color.black, 0.5f) : BaseColor);
            if (foundation)
            {
                if (IsConstructing)
                {
                    // Будущая постройка 1 ур.: модель или коробка, поднимается из-под земли по готовности
                    if (BuildModel(1, Branch))
                    {
                        riseHeight = modelTop;
                        Tint(Color.white, new Color(0.85f, 0.82f, 0.78f)); // чуть «пыльная», пока строится
                    }
                    else
                    {
                        risingBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        risingBox.name = "Rising_" + Building.id;
                        Destroy(risingBox.GetComponent<Collider>());
                        risingBox.transform.SetParent(transform, false);
                        var rising = risingBox.GetComponent<Renderer>();
                        if (buildingMaterial != null)
                        {
                            rising.sharedMaterial = buildingMaterial;
                        }
                        SetColor(rising, Color.Lerp(BaseColor, new Color(0.6f, 0.5f, 0.38f), 0.35f));
                        riseHeight = fullHeight;
                    }
                    renderer.enabled = scaffoldKit == null; // с деталями вместо тёмной плиты — вскопанная земля и брусья
                    BuildScaffold(riseHeight);
                    UpdateConstruction();
                }
                return;
            }
            if (BuildModel(Level, Branch))
            {
                renderer.enabled = false; // коробка остаётся коллайдером (герой не проходит сквозь постройку)
                // У модели свои коллайдеры по форме — коробка не нужна
                visual.GetComponent<Collider>().enabled = !model.GetComponentInChildren<Collider>();
                Tint(DamagedColor, ModelDamagedColor);
            }
            else
            {
                BuildBarrels(height);
            }
            if (IsConstructing)
            {
                BuildScaffold(model != null ? modelTop : height); // улучшение: леса вокруг того, что стоит
            }
        }

        /// <summary>Подъём постройки по готовности стройки (только первая стройка).</summary>
        private void UpdateConstruction()
        {
            if (!IsConstructing || Level > 0 || progressSource == null || model == null && risingBox == null)
            {
                return;
            }
            float target = Mathf.Clamp01(progressSource());
            // Плавно догоняем (стройка идёт секундами — без рывков раз в секунду)
            shownProgress = shownProgress < 0f ? target : Mathf.MoveTowards(shownProgress, target, Time.deltaTime * 0.5f);
            float p = Mathf.Lerp(0.08f, 1f, shownProgress);
            if (model != null)
            {
                Vector3 position = model.transform.localPosition;
                model.transform.localPosition = new Vector3(position.x, -(1f - p) * riseHeight, position.z);
            }
            else
            {
                float h = riseHeight * p;
                risingBox.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                risingBox.transform.localScale = new Vector3(footprint.x * 0.72f, h, footprint.y * 0.72f);
            }
        }

        /// <summary>Леса: столбы, доски-ярусы по периметру и раскосы, по размеру участка — из деталей или простых брусков.</summary>
        private void BuildScaffold(float height)
        {
            float hx = footprint.x * 0.46f;
            float hz = footprint.y * 0.46f;
            float top = Mathf.Max(1f, height + 0.3f);
            // Ярусы досок по периметру (через ~1.2 м)
            int tiers = Mathf.Clamp(Mathf.RoundToInt(top / 1.2f), 1, 4);
            if (scaffoldKit != null)
            {
                scaffold = scaffoldKit.Build(transform, new Vector2(hx, hz), top, tiers,
                    Level == 0 ? footprint * 0.4f : Vector2.zero, out scaffoldMesh);
                return;
            }
            scaffold = new GameObject("Scaffold");
            scaffold.transform.SetParent(transform, false);
            Color wood = new Color(0.62f, 0.47f, 0.3f);
            Color plank = new Color(0.52f, 0.38f, 0.24f);
            const float pole = 0.12f;
            foreach (Vector2 corner in new[] { new Vector2(-hx, -hz), new Vector2(hx, -hz), new Vector2(hx, hz), new Vector2(-hx, hz) })
            {
                ScaffoldBar(new Vector3(corner.x, top * 0.5f, corner.y), new Vector3(pole, top, pole), wood);
            }
            for (int t = 1; t <= tiers; t++)
            {
                float y = top * t / (tiers + 0.3f);
                ScaffoldBar(new Vector3(0f, y, -hz), new Vector3(hx * 2f, 0.07f, 0.22f), plank);
                ScaffoldBar(new Vector3(0f, y, hz), new Vector3(hx * 2f, 0.07f, 0.22f), plank);
                ScaffoldBar(new Vector3(-hx, y, 0f), new Vector3(0.22f, 0.07f, hz * 2f), plank);
                ScaffoldBar(new Vector3(hx, y, 0f), new Vector3(0.22f, 0.07f, hz * 2f), plank);
            }
            // Раскосы на длинных сторонах
            float angle = Mathf.Atan2(top, hx * 2f) * Mathf.Rad2Deg;
            float diagonal = Mathf.Sqrt(top * top + hx * hx * 4f);
            ScaffoldBar(new Vector3(0f, top * 0.5f, -hz - 0.05f), new Vector3(diagonal, 0.06f, 0.06f), wood, new Vector3(0f, 0f, angle));
            ScaffoldBar(new Vector3(0f, top * 0.5f, hz + 0.05f), new Vector3(diagonal, 0.06f, 0.06f), wood, new Vector3(0f, 0f, -angle));
        }

        private void ScaffoldBar(Vector3 position, Vector3 size, Color color, Vector3 euler = default)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Bar";
            Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(scaffold.transform, false);
            bar.transform.localPosition = position;
            bar.transform.localEulerAngles = euler;
            bar.transform.localScale = size;
            var renderer = bar.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (buildingMaterial != null)
            {
                renderer.sharedMaterial = buildingMaterial;
            }
            SetColor(renderer, color);
        }

        /// <summary>Достроили: облако пыли у основания и короткий «подпрыг» постройки.</summary>
        /// <summary>Постройку переставили сюда: пыль и «подпрыг», как после стройки.</summary>
        public void PlayArrived() => Finished();

        private void Finished()
        {
            BuildDust.Spawn(transform.position, footprint);
            Transform target = model != null ? model.transform : visual != null ? visual.transform : null;
            if (target == null)
            {
                return;
            }
            if (hopStart >= 0f)
            {
                return;
            }
            hopStart = Time.time;
            hopBaseScale = target.localScale;
            hopBasePosition = target.localPosition;
        }

        private void UpdateHop()
        {
            if (hopStart < 0f)
            {
                return;
            }
            Transform target = model != null ? model.transform : visual != null ? visual.transform : null;
            float t = (Time.time - hopStart) / HopTime;
            if (target == null || t >= 1f)
            {
                if (target != null)
                {
                    target.localScale = hopBaseScale;
                    target.localPosition = hopBasePosition;
                }
                hopStart = -1f;
                return;
            }
            // Вверх с растяжением и обратно: y × (1 + 0.12·sin), xz чуть сжимаются
            float k = Mathf.Sin(t * Mathf.PI);
            target.localScale = new Vector3(hopBaseScale.x * (1f - 0.04f * k), hopBaseScale.y * (1f + 0.12f * k),
                hopBaseScale.z * (1f - 0.04f * k));
            // Коробка стоит центром на половине высоты — растём от земли
            float lift = model != null ? 0f : hopBasePosition.y * 0.12f * k;
            target.localPosition = new Vector3(hopBasePosition.x, hopBasePosition.y + lift, hopBasePosition.z);
        }

        /// <summary>
        /// Модель из meshy вместо коробки: разворот к двору или наружу (по 4 сторонам), пропорциональный масштаб под
        /// участок (Building.modelFill), центр — по центру участка, низ — на земле. Нет модели — false.
        /// </summary>
        private bool BuildModel(int level, string branch)
        {
            GameObject prefab = Building.ModelFor(level, branch);
            if (prefab == null)
            {
                return false;
            }
            model = new GameObject("Model_" + Building.id);
            model.transform.SetParent(transform, false);
            Vector3 center = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 dir = Building.modelFacing == ModelFacing.Outward ? center : -center;
            dir = Mathf.Abs(dir.x) > Mathf.Abs(dir.z)
                ? new Vector3(Mathf.Sign(dir.x), 0f, 0f)
                : new Vector3(0f, 0f, dir.z >= 0f ? 1f : -1f);
            if (Building.modelFacing == ModelFacing.Camera)
            {
                dir = Vector3.back;
            }
            model.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, Building.modelYaw, 0f);

            GameObject instance = Instantiate(prefab, model.transform, false);
            instance.name = prefab.name;
            if (Level == 0)
            {
                foreach (Collider extra in instance.GetComponentsInChildren<Collider>(true))
                {
                    DestroyImmediate(extra); // ещё поднимается из-под земли: столкновения — у низкого фундамента
                }
            }
            modelRenderers = instance.GetComponentsInChildren<Renderer>(true);
            if (!TryBounds(out Bounds bounds) || bounds.size.x < 0.01f || bounds.size.z < 0.01f)
            {
                Destroy(model);
                model = null;
                modelRenderers = null;
                return false;
            }
            // Участок не повёрнут: границы в мире выровнены по его сторонам (разворот модели — по 90°)
            float fill = Mathf.Max(0.1f, Building.modelFill);
            float scale = Mathf.Min(footprint.x * fill / bounds.size.x, footprint.y * fill / bounds.size.z);
            model.transform.localScale = Vector3.one * scale;
            TryBounds(out bounds);
            Vector3 shift = new Vector3(transform.position.x - bounds.center.x, transform.position.y - bounds.min.y,
                transform.position.z - bounds.center.z);
            instance.transform.position += shift;
            modelTop = bounds.size.y;
            post = instance.GetComponentInChildren<RoofPost>();
            return true;
        }

        private bool TryBounds(out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (Renderer r in modelRenderers)
            {
                if (r == null || r is ParticleSystemRenderer)
                {
                    continue;
                }
                if (any)
                {
                    bounds.Encapsulate(r.bounds);
                }
                else
                {
                    bounds = r.bounds;
                    any = true;
                }
            }
            return any;
        }

        /// <summary>Цвет повреждения: коробке — её цвет, модели — оттенок поверх текстуры (белый — без изменений).</summary>
        private void Tint(Color boxColor, Color modelColor)
        {
            if (model != null && modelRenderers != null)
            {
                bool clean = modelColor.r > 0.99f && modelColor.g > 0.99f && modelColor.b > 0.99f;
                foreach (Renderer r in modelRenderers)
                {
                    if (r == null)
                    {
                        continue;
                    }
                    if (clean)
                    {
                        r.SetPropertyBlock(null); // как в материале (текстура и цвет модели)
                    }
                    else
                    {
                        SetColor(r, MaterialColor(r) * modelColor);
                    }
                }
                return;
            }
            if (visual != null)
            {
                SetColor(visual.GetComponent<Renderer>(), boxColor);
            }
        }

        private static Color MaterialColor(Renderer r)
        {
            Material material = r.sharedMaterial;
            if (material == null)
            {
                return Color.white;
            }
            return material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                : material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
        }

        /// <summary>Модель темнеет и краснеет с повреждением (как коробка), без повреждений — как в текстуре.</summary>
        private Color ModelDamagedColor => Color.Lerp(Color.white, new Color(0.55f, 0.3f, 0.24f), damageFraction * 0.8f);

        /// <summary>Цвет заглушки: у ветки (огнемёт, миниган) — свой.</summary>
        private Color BaseColor
        {
            get
            {
                BuildingBranch branch = Building != null ? Building.GetBranch(Branch) : null;
                return branch != null ? branch.prototypeColor : Building != null ? Building.prototypeColor : Color.gray;
            }
        }

        /// <summary>Турель: стволы наружу от центра базы по стилю уровня (1, 2, кольцо из 6, сопло с баком).</summary>
        private void BuildBarrels(float top)
        {
            BuildingLevel level = Building.GetLevel(Level, Branch);
            if (level == null || level.defensePower <= 0)
            {
                return;
            }
            barrels = new GameObject("Barrels");
            barrels.transform.SetParent(transform, false);
            Vector3 outward = new Vector3(transform.position.x, 0f, transform.position.z);
            outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z)
                ? new Vector3(Mathf.Sign(outward.x), 0f, 0f)
                : new Vector3(0f, 0f, outward.z >= 0f ? 1f : -1f);
            barrels.transform.position = transform.position + Vector3.up * (top + 0.25f);
            barrels.transform.rotation = Quaternion.LookRotation(outward);
            Color steel = new Color(0.18f, 0.18f, 0.2f);
            switch (level.turretStyle)
            {
                case TurretStyle.Twin:
                    Barrel(new Vector3(-0.22f, 0f, 0.5f), 0.11f, 1.2f, steel);
                    Barrel(new Vector3(0.22f, 0f, 0.5f), 0.11f, 1.2f, steel);
                    break;
                case TurretStyle.Minigun:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        Barrel(new Vector3(Mathf.Cos(a) * 0.16f, Mathf.Sin(a) * 0.16f, 0.6f), 0.05f, 1.4f, steel);
                    }
                    Barrel(new Vector3(0f, 0f, 0.05f), 0.24f, 0.35f, steel); // казённик
                    break;
                case TurretStyle.Flamethrower:
                    Barrel(new Vector3(0f, 0f, 0.45f), 0.2f, 0.9f, steel);
                    Barrel(new Vector3(0f, 0f, 0.95f), 0.26f, 0.12f, new Color(0.9f, 0.45f, 0.1f)); // раструб
                    GameObject tank = Barrel(new Vector3(0f, 0.15f, -0.45f), 0.3f, 0.7f, new Color(0.7f, 0.15f, 0.1f));
                    tank.transform.localRotation = Quaternion.identity; // бак стоит
                    break;
                default:
                    Barrel(new Vector3(0f, 0f, 0.5f), 0.12f, 1.1f, steel);
                    break;
            }
        }

        private GameObject Barrel(Vector3 localPosition, float radius, float length, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            part.name = "Barrel";
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(barrels.transform, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // цилиндр вдоль Z
            part.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            var renderer = part.GetComponent<Renderer>();
            if (buildingMaterial != null)
            {
                renderer.sharedMaterial = buildingMaterial;
            }
            SetColor(renderer, color);
            return part;
        }

        private GameObject trapMark;
        private string shownTrap;

        /// <summary>Ловушка перед оградой снаружи участка (сгорает за ночь): модель по id или ряд кольев. Пусто — убрать.</summary>
        public void SetTrap(string trapId)
        {
            string wanted = !string.IsNullOrEmpty(trapId) ? trapId : null;
            if (wanted == shownTrap)
            {
                return;
            }
            shownTrap = wanted;
            if (trapMark != null)
            {
                Destroy(trapMark);
                trapMark = null;
            }
            if (wanted == null)
            {
                return;
            }
            trapMark = new GameObject("Trap");
            trapMark.transform.SetParent(transform, false);
            // Наружу от центра базы (как стволы турели)
            Vector3 outward = new Vector3(transform.position.x, 0f, transform.position.z);
            outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z)
                ? new Vector3(Mathf.Sign(outward.x), 0f, 0f)
                : new Vector3(0f, 0f, outward.z >= 0f ? 1f : -1f);
            trapMark.transform.position = transform.position;
            trapMark.transform.rotation = Quaternion.LookRotation(outward);
            float ahead = Mathf.Min(footprint.x, footprint.y) * 0.5f + 1.1f; // за оградой
            GameObject prefab = System.Array.Find(trapPrefabs, p => p != null && p.name == "Trap_" + trapId);
            if (prefab != null)
            {
                Instantiate(prefab, trapMark.transform, false).transform.localPosition = Vector3.forward * ahead;
                return;
            }
            float half = Mathf.Max(footprint.x, footprint.y) * 0.4f;
            for (int i = 0; i < 5; i++)
            {
                GameObject stake = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stake.name = "Stake";
                Destroy(stake.GetComponent<Collider>());
                stake.transform.SetParent(trapMark.transform, false);
                float x = Mathf.Lerp(-half, half, i / 4f);
                stake.transform.localPosition = new Vector3(x, 0.35f, ahead);
                stake.transform.localRotation = Quaternion.Euler(35f, 0f, 0f); // остриём наружу
                stake.transform.localScale = new Vector3(0.12f, 0.9f, 0.12f);
                var renderer = stake.GetComponent<Renderer>();
                if (buildingMaterial != null)
                {
                    renderer.sharedMaterial = buildingMaterial;
                }
                SetColor(renderer, new Color(0.45f, 0.32f, 0.2f));
            }
        }

        /// <summary>Повреждена (0..1): коробка темнеет и краснеет; 1 — разрушена.</summary>
        public void SetDamage(float fraction)
        {
            damageFraction = Mathf.Clamp01(fraction);
            if (visual == null || Building == null || IsConstructing && Level == 0)
            {
                return;
            }
            Tint(DamagedColor, ModelDamagedColor);
        }

        private float damageFraction;
        private float flashUntil = -1f;

        private Color DamagedColor => Color.Lerp(BaseColor, new Color(0.25f, 0.12f, 0.08f), damageFraction * 0.75f);

        /// <summary>Удар по постройке (ночной бой): коробка на миг вспыхивает красным и вздрагивает.</summary>
        public void FlashHit()
        {
            if (visual == null || Building == null)
            {
                return;
            }
            Tint(new Color(0.9f, 0.2f, 0.12f), new Color(1f, 0.45f, 0.38f));
            flashUntil = Time.time + 0.15f;
        }

        private void RefreshPlate()
        {
            if (plate == null)
            {
                return;
            }
            Color color = ghost ? (ghostFits ? placementColor : new Color(0.95f, 0.2f, 0.15f))
                : selected ? selectedColor
                : placementHighlight ? Color.Lerp(freeColor, IsEmpty ? placementColor : swapColor, 0.85f + 0.15f * Mathf.Sin(Time.time * 6f)) // не гаснет совсем: иначе место теряется
                : IsConstructing ? constructionColor
                : locked ? lockedColor
                : IsEmpty ? freeColor : builtColor;
            if (nearby && !selected)
            {
                color = Color.Lerp(color, Color.white, 0.45f);
            }
            SetColor(plate, color);
        }

        private void SetColor(Renderer target, Color color)
        {
            block ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color); // URP/Lit
            block.SetColor("_Color", color);     // запасной Standard
            target.SetPropertyBlock(block);
        }

#if UNITY_EDITOR
        public void SetPrefabsInEditor(GameObject lockSign, GameObject[] traps, ScaffoldKit scaffolds)
        {
            scaffoldKit = scaffolds;
            lockedPrefab = lockSign;
            trapPrefabs = traps;
        }

        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(string lotId, LotSize lotSize, Vector2 lotFootprint, Renderer plateRenderer,
            Material material, BuildingData start, int openAtHomeLevel = 1, bool finale = false)
        {
            homeLevel = Mathf.Max(1, openAtHomeLevel);
            requiresFinale = finale;
            id = lotId;
            size = lotSize;
            footprint = lotFootprint;
            plate = plateRenderer;
            buildingMaterial = material;
            startBuilding = start;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = size == LotSize.Large ? new Color(1f, 0.6f, 0.2f)
                : size == LotSize.Perimeter ? new Color(0.9f, 0.3f, 0.3f) : new Color(0.3f, 0.8f, 1f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.05f, new Vector3(footprint.x, 0.1f, footprint.y));
        }
#endif
    }
}
