using System;
using System.Collections.Generic;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.Camp
{
    /// <summary>Спальное место: в какой постройке и где лежит спящий.</summary>
    public struct BedSlot
    {
        public BuildingLot Lot;
        public Vector3 Position;
        public Quaternion Rotation;
    }

    /// <summary>
    /// Комнаты жилья (Дом, Палатки): строятся в игре в стороне от базы по интерьеру (кровати Дома — как расставлены
    /// в окне интерьера, у Палатки — по числу мест). Герой заходит («Зайти внутрь» у постройки) — переносится в комнату,
    /// камера следует за ним по комнате; выходит через дверь (или кнопкой). Ночью на кроватях спят выжившие (CampLife).
    /// </summary>
    [DefaultExecutionOrder(15)] // после CampController: постройки уже загружены, интерьеры расставлены
    public class LivingRooms : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private BaseCameraController cameraController;
        [Tooltip("Материал для стен, пола, кроватей (цвет задаётся блоком свойств)")]
        [SerializeField] private Material material;
        [Tooltip("Кнопка «Выйти на улицу» (видна, пока герой внутри)")]
        [SerializeField] private Button exitButton;
        [SerializeField] private Text exitLabel;

        [Header("Комнаты")]
        [Tooltip("Где строятся комнаты (далеко от базы, чтобы их не было видно)")]
        [SerializeField] private Vector3 roomsOrigin = new Vector3(300f, 0f, 300f);
        [SerializeField] private float roomSpacing = 30f;
        [Tooltip("Размер клетки интерьера в метрах (кровать 1×2 клетки)")]
        [SerializeField] private float cell = 1.4f;
        [SerializeField] private float wallHeight = 2.4f;
        [Tooltip("Высота стен со стороны камеры (юг и запад) — низкие, чтобы было видно комнату")]
        [SerializeField] private float lowWallHeight = 0.35f;
        [SerializeField] private Color houseFloor = new Color(0.45f, 0.33f, 0.22f);
        [SerializeField] private Color tentFloor = new Color(0.42f, 0.47f, 0.3f);
        [SerializeField] private Color wallColor = new Color(0.6f, 0.52f, 0.42f);
        [SerializeField] private Color tentWallColor = new Color(0.5f, 0.58f, 0.38f);
        [SerializeField] private Color lampColor = new Color(1f, 0.78f, 0.5f);

        private class Room
        {
            public BuildingLot Lot;
            public GameObject Root;
            public Vector3 Origin;
            public Vector2 Size;
            public readonly List<BedSlot> Beds = new List<BedSlot>();
        }

        private readonly List<Room> rooms = new List<Room>();
        private readonly List<BedSlot> slots = new List<BedSlot>();
        private MaterialPropertyBlock block;
        private GameObject roomsRoot;
        private Room inside;
        private bool dirty = true;
        private float zoomBeforeEnter;

        /// <summary>Комнаты перестроены (кровати могли сдвинуться).</summary>
        public event Action RoomsChanged;
        /// <summary>Герой зашёл (true) или вышел (false).</summary>
        public event Action<bool> InsideChanged;

        public bool HeroInside => inside != null;
        public BuildingLot InsideLot => inside != null ? inside.Lot : null;

        /// <summary>Все спальные места: сначала Дом, потом Палатки (по порядку участков).</summary>
        public IReadOnlyList<BedSlot> BedSlots
        {
            get
            {
                RebuildIfDirty();
                return slots;
            }
        }

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            if (cameraController == null)
            {
                cameraController = FindAnyObjectByType<BaseCameraController>();
            }
        }

        private void OnEnable()
        {
            if (camp != null)
            {
                camp.LotChanged += MarkDirty;
                camp.InteriorChanged += MarkDirty;
                camp.BedsChanged += MarkAllDirty;
            }
        }

        private void OnDisable()
        {
            if (camp != null)
            {
                camp.LotChanged -= MarkDirty;
                camp.InteriorChanged -= MarkDirty;
                camp.BedsChanged -= MarkAllDirty;
            }
        }

        private void Start()
        {
            if (exitButton != null)
            {
                exitButton.onClick.AddListener(Exit);
                exitButton.gameObject.SetActive(false);
            }
            if (exitLabel != null)
            {
                exitLabel.text = Localization.Loc.Get("ui.room.exit");
            }
            RebuildIfDirty();
        }

        private void MarkAllDirty() => dirty = true;

        private void MarkDirty(BuildingLot lot)
        {
            if (lot == null || lot.IsEmpty || lot.Building.category == BuildingCategory.Living || Find(lot) != null)
            {
                dirty = true;
            }
        }

        private void Update()
        {
            RebuildIfDirty();
            if (inside == null || camp == null || camp.Hero == null)
            {
                return;
            }
            // Вышел за порог (дверь в юго-западном углу, за ней крыльцо) — на улицу
            if (camp.Hero.position.z - inside.Origin.z < -0.35f)
            {
                Exit();
            }
        }

        // ---------- Вход и выход ----------

        public bool CanEnter(BuildingLot lot) => lot != null && !lot.IsEmpty && lot.Level > 0 &&
                                                 lot.Building.category == BuildingCategory.Living && camp.IsHeroNear(lot);

        /// <summary>Зайти в жильё: герой — в комнате у двери, камера ходит по комнате.</summary>
        public bool Enter(BuildingLot lot)
        {
            if (!CanEnter(lot))
            {
                return false;
            }
            RebuildIfDirty();
            Room room = Find(lot);
            if (room == null)
            {
                return false;
            }
            inside = room;
            camp.ClearSelection();
            Teleport(room.Origin + new Vector3(cell * 0.5f, 0f, cell * 0.5f), 45f);
            if (cameraController != null)
            {
                Vector2 center = new Vector2(room.Origin.x + room.Size.x * 0.5f, room.Origin.z + room.Size.y * 0.5f);
                cameraController.SetBoundsOverride(center - room.Size * 0.5f, center + room.Size * 0.5f);
                cameraController.SetFollowTarget(camp.Hero);
                zoomBeforeEnter = cameraController.Zoom;
                cameraController.Zoom = cameraController.MinZoom; // комната маленькая — ближе
            }
            if (exitButton != null)
            {
                exitButton.gameObject.SetActive(true);
            }
            Debug.Log("[Camp] Герой зашёл: " + lot.Building.id);
            if (lot.Building.id == "house")
            {
                Save.GameSession.Instance.AddStat(Save.GameSession.StatHouseEntered); // «Пустой дом» (личная история)
            }
            InsideChanged?.Invoke(true);
            return true;
        }

        /// <summary>Выйти на улицу — к двери постройки.</summary>
        public void Exit()
        {
            if (inside == null)
            {
                return;
            }
            BuildingLot lot = inside.Lot;
            inside = null;
            Teleport(DoorOutside(lot), 0f);
            if (cameraController != null)
            {
                cameraController.ClearBoundsOverride();
                cameraController.SetFollowTarget(camp.Hero);
                if (zoomBeforeEnter > 0f)
                {
                    cameraController.Zoom = zoomBeforeEnter;
                }
            }
            if (exitButton != null)
            {
                exitButton.gameObject.SetActive(false);
            }
            Debug.Log("[Camp] Герой вышел: " + lot.Building.id);
            InsideChanged?.Invoke(false);
        }

        /// <summary>Точка на улице перед постройкой (со стороны двора).</summary>
        public Vector3 DoorOutside(BuildingLot lot)
        {
            Vector3 center = lot.Center;
            Vector3 toYard = new Vector3(-center.x, 0f, -center.z);
            Vector2 half = lot.Footprint * 0.5f;
            // Выходим по той оси, где двор ближе всего к центру базы
            Vector3 dir = Mathf.Abs(toYard.x) / Mathf.Max(0.01f, half.x) > Mathf.Abs(toYard.z) / Mathf.Max(0.01f, half.y)
                ? new Vector3(Mathf.Sign(toYard.x), 0f, 0f)
                : new Vector3(0f, 0f, Mathf.Sign(toYard.z));
            float offset = (dir.x != 0f ? half.x : half.y) + 0.8f;
            return new Vector3(center.x, 0f, center.z) + dir * offset;
        }

        private void Teleport(Vector3 ground, float yaw)
        {
            Transform hero = camp.Hero;
            var controller = hero.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }
            float halfHeight = controller != null ? controller.height * 0.5f : 1f;
            hero.SetPositionAndRotation(ground + Vector3.up * (halfHeight + 0.05f), Quaternion.Euler(0f, yaw, 0f));
            if (controller != null)
            {
                controller.enabled = true;
            }
            Physics.SyncTransforms();
        }

        // ---------- Постройка комнат ----------

        private Room Find(BuildingLot lot) => rooms.Find(r => r.Lot == lot);

        private void RebuildIfDirty()
        {
            if (!dirty || camp == null)
            {
                return;
            }
            dirty = false;
            BuildingLot insideLot = InsideLot;

            if (roomsRoot != null)
            {
                Destroy(roomsRoot);
            }
            roomsRoot = new GameObject("LivingRooms");
            rooms.Clear();
            slots.Clear();
            // Тёмная «пустота» вокруг комнат
            CreateBox(roomsRoot.transform, "Void", roomsOrigin + new Vector3(roomSpacing * 4f, -0.35f, 5f),
                new Vector3(roomSpacing * 12f, 0.1f, 80f), new Color(0.05f, 0.05f, 0.06f), false);

            int index = 0;
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot.IsEmpty || lot.Level <= 0 || lot.Building.category != BuildingCategory.Living)
                {
                    continue;
                }
                Room room = BuildRoom(lot, roomsOrigin + Vector3.right * (roomSpacing * index++));
                rooms.Add(room);
            }
            // Сначала Дом (с интерьером), потом остальное жильё
            rooms.Sort((a, b) => (camp.HasInterior(b.Lot) ? 1 : 0).CompareTo(camp.HasInterior(a.Lot) ? 1 : 0));
            foreach (Room room in rooms)
            {
                slots.AddRange(room.Beds);
            }

            // Герой был внутри — комната перестроилась на том же месте, остаёмся в ней (постройки больше нет — выходим)
            if (insideLot != null)
            {
                inside = Find(insideLot);
                if (inside == null)
                {
                    inside = new Room { Lot = insideLot };
                    Exit();
                }
            }
            RoomsChanged?.Invoke();
        }

        private Room BuildRoom(BuildingLot lot, Vector3 origin)
        {
            bool house = camp.HasInterior(lot);
            Vector2Int grid;
            var beds = new List<(int x, int y, int w, int h, Color color)>();
            var things = new List<(int x, int y, int w, int h, Color color, float height)>(); // печь, стол, полки, верстак
            if (house)
            {
                grid = camp.InteriorSize(lot);
                foreach (FurnitureState item in camp.FurnitureOf(lot))
                {
                    FurnitureData data = camp.FurnitureDataOf(lot, item);
                    if (data == null)
                    {
                        continue;
                    }
                    Vector2Int size = data.Size(item.rotated);
                    if (data.beds <= 0)
                    {
                        things.Add((item.x, item.y, size.x, size.y, data.color, data.roomHeight)); // спать на печи нельзя
                        continue;
                    }
                    for (int b = 0; b < data.beds; b++)
                    {
                        beds.Add((item.x, item.y, size.x, size.y, data.color));
                    }
                }
            }
            else
            {
                // Палатка: раскладушки в ряд справа от двери
                int places = Mathf.Max(1, lot.Building.GetLevel(lot.Level).survivorSlots);
                grid = new Vector2Int(places + 1, 2);
                for (int i = 0; i < places; i++)
                {
                    beds.Add((i + 1, 0, 1, 2, new Color(0.35f, 0.45f, 0.3f)));
                }
            }

            var room = new Room
            {
                Lot = lot,
                Origin = origin,
                Size = new Vector2(grid.x * cell, grid.y * cell),
                Root = new GameObject("Room_" + lot.Id),
            };
            Transform root = room.Root.transform;
            root.SetParent(roomsRoot.transform, false);
            float w = room.Size.x;
            float d = room.Size.y;
            Color walls = house ? wallColor : tentWallColor;

            CreateBox(root, "Floor", origin + new Vector3(w * 0.5f, -0.1f, d * 0.5f), new Vector3(w, 0.2f, d),
                house ? houseFloor : tentFloor, true);
            // Крыльцо за дверью (выход)
            CreateBox(root, "Porch", origin + new Vector3(cell * 0.5f, -0.1f, -cell * 0.5f), new Vector3(cell, 0.2f, cell),
                houseFloor * 0.8f, true);
            const float t = 0.2f;
            CreateBox(root, "Wall_N", origin + new Vector3(w * 0.5f, wallHeight * 0.5f, d + t * 0.5f),
                new Vector3(w + t * 2f, wallHeight, t), walls, true);
            CreateBox(root, "Wall_E", origin + new Vector3(w + t * 0.5f, wallHeight * 0.5f, d * 0.5f),
                new Vector3(t, wallHeight, d), walls, true);
            CreateBox(root, "Wall_W", origin + new Vector3(-t * 0.5f, wallHeight * 0.5f, d * 0.5f),
                new Vector3(t, wallHeight, d), walls * 0.85f, true, lowWallHeight);
            // Южная стена — с проёмом двери в клетке (0,0)
            CreateBox(root, "Wall_S", origin + new Vector3(cell + (w - cell) * 0.5f, wallHeight * 0.5f, -t * 0.5f),
                new Vector3(w - cell + t, wallHeight, t), walls * 0.85f, true, lowWallHeight);
            CreateBox(root, "DoorMat", origin + new Vector3(cell * 0.5f, 0.01f, cell * 0.5f), new Vector3(cell * 0.8f, 0.02f, cell * 0.8f),
                new Color(0.75f, 0.6f, 0.25f), false);
            // Стенки по краям пустоты за крыльцом, чтобы не уйти мимо двери
            CreateBox(root, "Porch_W", origin + new Vector3(-t * 0.5f, 0.5f, -cell * 0.5f), new Vector3(t, 1f, cell), walls, true, lowWallHeight);
            CreateBox(root, "Porch_E", origin + new Vector3(cell + t * 0.5f, 0.5f, -cell * 0.5f), new Vector3(t, 1f, cell), walls, true, lowWallHeight);

            foreach (var (x, y, tw, th, color, height) in things)
            {
                Vector3 center = origin + new Vector3((x + tw * 0.5f) * cell, height * 0.5f, (y + th * 0.5f) * cell);
                CreateBox(root, "Furniture", center, new Vector3(tw * cell - 0.25f, height, th * cell - 0.25f), color, true);
            }

            foreach (var (x, y, bw, bh, color) in beds)
            {
                Vector3 center = origin + new Vector3((x + bw * 0.5f) * cell, 0f, (y + bh * 0.5f) * cell);
                bool alongZ = bh >= bw;
                var size = new Vector3(bw * cell - 0.25f, 0.45f, bh * cell - 0.25f);
                CreateBox(root, "Bed", center + Vector3.up * 0.225f, size, color, true);
                Vector3 head = alongZ ? new Vector3(0f, 0f, size.z * 0.5f - 0.3f) : new Vector3(size.x * 0.5f - 0.3f, 0f, 0f);
                CreateBox(root, "Pillow", center + head + Vector3.up * 0.5f,
                    alongZ ? new Vector3(size.x * 0.8f, 0.12f, 0.4f) : new Vector3(0.4f, 0.12f, size.z * 0.8f),
                    new Color(0.9f, 0.9f, 0.85f), false);
                room.Beds.Add(new BedSlot
                {
                    Lot = lot,
                    Position = center + Vector3.up * 0.75f,
                    // Капсула лёжа: ось вдоль кровати, голова к подушке
                    Rotation = alongZ ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.Euler(0f, 0f, -90f),
                });
            }

            var lampGo = new GameObject("Lamp");
            lampGo.transform.SetParent(root, false);
            lampGo.transform.position = origin + new Vector3(w * 0.5f, wallHeight, d * 0.5f);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = lampColor;
            lamp.range = Mathf.Max(w, d) * 1.3f;
            lamp.intensity = 4f;
            return room;
        }

        private void CreateBox(Transform parent, string name, Vector3 position, Vector3 size, Color color, bool collider,
            float visibleHeight = -1f)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            // Низкая стена: коллайдер на всю высоту (не выйти сквозь), а видно — только низ
            if (visibleHeight > 0f && visibleHeight < size.y)
            {
                var full = box.GetComponent<BoxCollider>();
                box.transform.position = new Vector3(position.x, visibleHeight * 0.5f, position.z);
                box.transform.localScale = new Vector3(size.x, visibleHeight, size.z);
                full.size = new Vector3(1f, size.y / visibleHeight, 1f);
                full.center = new Vector3(0f, (size.y / visibleHeight - 1f) * 0.5f, 0f);
            }
            else
            {
                box.transform.position = position;
                box.transform.localScale = size;
            }
            if (!collider)
            {
                Destroy(box.GetComponent<Collider>());
            }
            var renderer = box.GetComponent<Renderer>();
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }
            block ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, BaseCameraController cameraControl, Material roomMaterial,
            Button exit, Text exitText)
        {
            camp = controller;
            cameraController = cameraControl;
            material = roomMaterial;
            exitButton = exit;
            exitLabel = exitText;
        }
#endif
    }
}
