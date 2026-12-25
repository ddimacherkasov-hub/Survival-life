using System.Collections.Generic;
using System.Text;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно интерьера (Дом): схема «вид сверху» — сетка клеток, дверь в углу, мебель прямоугольниками.
    /// Выбрал мебель справа → нажал клетку (левый нижний угол) — поставить; нажал мебель → «Убрать».
    /// Ставить и убирать — подойдя к постройке или стоя внутри: там над «Выйти на улицу» есть своя кнопка.
    /// </summary>
    public class InteriorWindow : MonoBehaviour, IEscapeWindow
    {
        [SerializeField] private CampController camp;
        [SerializeField] private GameObject root;
        [SerializeField] private Text titleText;
        [SerializeField] private Text statusText;
        [Tooltip("Область схемы: клетки и мебель ставятся сюда (якорь — левый нижний угол)")]
        [SerializeField] private RectTransform gridArea;
        [Tooltip("Неактивный образец клетки (Button + Image, ребёнок Text)")]
        [SerializeField] private Button cellTemplate;
        [Tooltip("Неактивный образец мебели (Button + Image, ребёнок Text)")]
        [SerializeField] private Button pieceTemplate;
        [Tooltip("Неактивный образец кнопки выбора мебели (ребёнок Text)")]
        [SerializeField] private Button paletteTemplate;
        [SerializeField] private Button rotateButton;
        [SerializeField] private Text rotateLabel;
        [SerializeField] private Button removeButton;
        [SerializeField] private Text removeLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text closeLabel;
        [Tooltip("«Расставить мебель» — видна, пока герой внутри Дома (ребёнок кнопки «Выйти на улицу»)")]
        [SerializeField] private Button roomButton;
        [SerializeField] private Text roomLabel;
        [SerializeField] private Color cellColor = new Color(0.32f, 0.27f, 0.2f, 1f);
        [SerializeField] private Color doorColor = new Color(0.12f, 0.12f, 0.12f, 1f);
        [SerializeField] private Color paletteColor = new Color(0.25f, 0.3f, 0.35f, 0.95f);
        [SerializeField] private Color paletteSelectedColor = new Color(0.25f, 0.55f, 0.3f, 0.95f);
        [SerializeField] private float cellGap = 4f;

        private readonly List<Button> cells = new List<Button>();
        private readonly List<Button> pieces = new List<Button>();
        private readonly List<Button> palette = new List<Button>();
        private readonly StringBuilder builder = new StringBuilder();
        private GameSession session;
        private InputAction cancelAction;
        private LivingRooms rooms;
        private BuildingLot lot;
        private FurnitureData selectedFurniture;
        private bool rotated;
        private int selectedPiece = -1;
        private string message;
        private bool wasNear;
        private float nextCheck;

        public bool IsOpen => root != null && root.activeSelf;

        void IEscapeWindow.Escape() => Close();
        public BuildingLot Lot => lot;
        public FurnitureData SelectedFurniture => selectedFurniture;
        public int SelectedPiece => selectedPiece;
        public string Message => message;

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            rooms = FindAnyObjectByType<LivingRooms>();
            foreach (Button template in new[] { cellTemplate, pieceTemplate, paletteTemplate })
            {
                if (template != null)
                {
                    template.gameObject.SetActive(false);
                }
            }
            cancelAction = new InputAction("CloseInterior", InputActionType.Button, "<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            session = GameSession.Instance;
            session.StashChanged += Refresh;
            session.SurvivorsChanged += Refresh;
            if (camp != null)
            {
                camp.InteriorChanged += OnInteriorChanged;
                camp.LotChanged += OnInteriorChanged;
            }
            if (rooms != null)
            {
                rooms.InsideChanged += OnInsideChanged;
            }
        }

        private void OnDisable()
        {
            cancelAction.Disable();
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.SurvivorsChanged -= Refresh;
            }
            if (camp != null)
            {
                camp.InteriorChanged -= OnInteriorChanged;
                camp.LotChanged -= OnInteriorChanged;
            }
            if (rooms != null)
            {
                rooms.InsideChanged -= OnInsideChanged;
            }
        }

        /// <summary>Вошёл в Дом — кнопка «Расставить мебель»; вышел — окно, открытое изнутри, закрывается.</summary>
        private void OnInsideChanged(bool inside)
        {
            if (roomButton != null)
            {
                roomButton.gameObject.SetActive(inside && camp.HasInterior(rooms.InsideLot));
            }
            if (!inside)
            {
                Close();
            }
        }

        private void OnDestroy() => cancelAction.Dispose();

        private void Start()
        {
            if (rotateButton != null)
            {
                rotateButton.onClick.AddListener(() =>
                {
                    rotated = !rotated;
                    Refresh();
                });
            }
            if (removeButton != null)
            {
                removeButton.onClick.AddListener(RemoveSelected);
            }
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }
            if (roomButton != null)
            {
                roomButton.onClick.AddListener(() => Open(rooms != null ? rooms.InsideLot : null));
            }
            SetText(roomLabel, Loc.Get("ui.interior.arrange"));
            SetText(closeLabel, Loc.Get("ui.interior.close"));
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }
            if (cancelAction.WasPressedThisFrame())
            {
                Close();
                return;
            }
            // Герой подошёл / отошёл — кнопки и подсказка
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.25f;
                bool near = camp.IsHeroNear(lot);
                if (near != wasNear)
                {
                    Refresh();
                }
            }
        }

        public void Open(BuildingLot target)
        {
            if (camp == null || target == null || !camp.HasInterior(target))
            {
                return;
            }
            lot = target;
            selectedPiece = -1;
            message = null;
            IReadOnlyList<FurnitureData> options = camp.FurnitureOptions(lot);
            if (selectedFurniture == null || !ContainsFurniture(options, selectedFurniture))
            {
                selectedFurniture = options.Count > 0 ? options[0] : null;
            }
            if (root != null)
            {
                root.SetActive(true);
            }
            Refresh();
        }

        public void Close()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
            lot = null;
        }

        /// <summary>Нажатие на клетку: снять выделение мебели или поставить выбранную мебель (угол — эта клетка).</summary>
        public void ClickCell(int x, int y)
        {
            if (lot == null)
            {
                return;
            }
            if (selectedPiece >= 0)
            {
                selectedPiece = -1;
                message = null;
                Refresh();
                return;
            }
            if (selectedFurniture == null)
            {
                return;
            }
            FurnitureCheck check = camp.CanPlaceFurniture(lot, selectedFurniture, x, y, rotated);
            message = check == FurnitureCheck.Ok ? null : CheckText(check);
            if (check == FurnitureCheck.Ok)
            {
                camp.TryPlaceFurniture(lot, selectedFurniture, x, y, rotated);
            }
            Refresh();
        }

        /// <summary>Нажатие на мебель: выделить (ещё раз — снять выделение).</summary>
        public void ClickPiece(int index)
        {
            selectedPiece = selectedPiece == index ? -1 : index;
            message = null;
            Refresh();
        }

        public void SelectFurniture(FurnitureData data)
        {
            selectedFurniture = data;
            selectedPiece = -1;
            message = null;
            Refresh();
        }

        private void RemoveSelected()
        {
            if (lot == null || selectedPiece < 0)
            {
                return;
            }
            FurnitureCheck check = camp.CanRemoveFurniture(lot, selectedPiece);
            if (check == FurnitureCheck.Ok && camp.TryRemoveFurniture(lot, selectedPiece))
            {
                selectedPiece = -1;
                message = null;
            }
            else
            {
                message = CheckText(check);
            }
            Refresh();
        }

        private void OnInteriorChanged(BuildingLot changed)
        {
            if (lot != null && changed == lot)
            {
                if (!camp.HasInterior(lot))
                {
                    Close();
                    return;
                }
                if (selectedPiece >= camp.FurnitureOf(lot).Count)
                {
                    selectedPiece = -1;
                }
                Refresh();
            }
        }

        // ---------- Отрисовка ----------

        private void Refresh()
        {
            if (!IsOpen || lot == null || camp == null)
            {
                return;
            }
            wasNear = camp.IsHeroNear(lot);
            Vector2Int size = camp.InteriorSize(lot);
            SetText(titleText, Loc.Format("ui.interior.title", Loc.Get(lot.Building.nameKey), lot.Level, size.x, size.y));
            RefreshStatus();
            RefreshGrid(size);
            RefreshPalette();
            SetText(rotateLabel, Loc.Format("ui.interior.rotate",
                selectedFurniture != null ? FootprintText(selectedFurniture.Size(rotated)) : "—"));
            if (removeButton != null)
            {
                removeButton.interactable = selectedPiece >= 0;
            }
            SetText(removeLabel, Loc.Get(selectedPiece >= 0 ? "ui.interior.remove" : "ui.interior.remove_hint"));
        }

        /// <summary>Что даёт мебель: «кровать», «дров на обогрев −50%, настроение +1 за еду»...</summary>
        private static string EffectText(FurnitureData data)
        {
            var parts = new List<string>();
            if (data.beds > 0)
            {
                parts.Add(Loc.Format("ui.furniture.beds", data.beds));
            }
            if (data.heatingFactor > 0f && data.heatingFactor < 1f)
            {
                parts.Add(Loc.Format("ui.furniture.heating", Mathf.RoundToInt((1f - data.heatingFactor) * 100f)));
            }
            if (data.moodPerMeal > 0f)
            {
                parts.Add(Loc.Format("ui.furniture.mood", data.moodPerMeal.ToString("0.#")));
            }
            if (data.foodBoxBonus > 0 || data.waterBoxBonus > 0)
            {
                parts.Add(Loc.Format("ui.furniture.boxes", data.foodBoxBonus, data.waterBoxBonus));
            }
            if (data.craftSpeedBonus > 0f)
            {
                parts.Add(Loc.Format("ui.furniture.craft", Mathf.RoundToInt(data.craftSpeedBonus * 100f)));
            }
            return string.Join(", ", parts);
        }

        private void RefreshStatus()
        {
            builder.Clear();
            builder.Append(Loc.Format("ui.interior.status", camp.BedCapacity, session.SurvivorCount));
            if (selectedFurniture != null)
            {
                builder.Append('\n').Append(Loc.Format("ui.interior.selected", Loc.Get(selectedFurniture.nameKey),
                    FootprintText(selectedFurniture.Size(rotated)), UiFormat.Cost(selectedFurniture.cost, session)));
                string effect = EffectText(selectedFurniture);
                if (!string.IsNullOrEmpty(effect))
                {
                    builder.Append('\n').Append(effect);
                }
                if (selectedFurniture.maxCount > 0)
                {
                    builder.Append(' ').Append(Loc.Format("ui.furniture.count", camp.FurnitureCount(selectedFurniture.id),
                        selectedFurniture.maxCount));
                }
            }
            if (!camp.IsHeroNear(lot))
            {
                builder.Append('\n').Append(UiFormat.Warning(Loc.Get("ui.interior.come_closer")));
            }
            if (!string.IsNullOrEmpty(message))
            {
                builder.Append('\n').Append(UiFormat.Warning(message));
            }
            SetText(statusText, builder.ToString());
        }

        private void RefreshGrid(Vector2Int size)
        {
            if (gridArea == null || cellTemplate == null || size.x <= 0 || size.y <= 0)
            {
                return;
            }
            // Окно только что открыли: размеры ещё не посчитаны, и комната рисовалась крошечной в углу
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)root.transform);
            Vector2 area = gridArea.rect.size;
            float cell = Mathf.Floor(Mathf.Min(area.x / size.x, area.y / size.y));
            var origin = new Vector2((area.x - cell * size.x) * 0.5f, (area.y - cell * size.y) * 0.5f);

            int count = size.x * size.y;
            for (int i = 0; i < count; i++)
            {
                int x = i % size.x;
                int y = i / size.x;
                Button button = GetPooled(cells, cellTemplate, "Cell_", i);
                button.gameObject.SetActive(true);
                Place(button.GetComponent<RectTransform>(), origin, cell, x, y, 1, 1);
                bool door = x == InteriorLayout.Door.x && y == InteriorLayout.Door.y;
                button.image.color = door ? doorColor : cellColor;
                button.interactable = !door;
                button.GetComponentInChildren<Text>().text = door ? Loc.Get("ui.interior.door") : string.Empty;
                button.onClick.RemoveAllListeners();
                int cx = x, cy = y;
                button.onClick.AddListener(() => ClickCell(cx, cy));
            }
            for (int i = count; i < cells.Count; i++)
            {
                cells[i].gameObject.SetActive(false);
            }

            IReadOnlyList<FurnitureState> furniture = camp.FurnitureOf(lot);
            int shown = 0;
            for (int i = 0; i < furniture.Count; i++)
            {
                FurnitureData data = camp.FurnitureDataOf(lot, furniture[i]);
                if (data == null || pieceTemplate == null)
                {
                    continue;
                }
                Button piece = GetPooled(pieces, pieceTemplate, "Piece_", shown++);
                piece.gameObject.SetActive(true);
                piece.transform.SetAsLastSibling(); // поверх клеток
                Vector2Int footprint = data.Size(furniture[i].rotated);
                Place(piece.GetComponent<RectTransform>(), origin, cell, furniture[i].x, furniture[i].y, footprint.x, footprint.y);
                bool selected = i == selectedPiece;
                piece.image.color = selected ? Color.Lerp(data.color, Color.white, 0.45f) : data.color;
                piece.GetComponentInChildren<Text>().text = Loc.Get(data.nameKey);
                piece.onClick.RemoveAllListeners();
                int index = i;
                piece.onClick.AddListener(() => ClickPiece(index));
            }
            for (int i = shown; i < pieces.Count; i++)
            {
                pieces[i].gameObject.SetActive(false);
            }
        }

        private void Place(RectTransform rect, Vector2 origin, float cell, int x, int y, int w, int h)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = origin + new Vector2(x * cell + cellGap * 0.5f, y * cell + cellGap * 0.5f);
            rect.sizeDelta = new Vector2(w * cell - cellGap, h * cell - cellGap);
        }

        private void RefreshPalette()
        {
            if (paletteTemplate == null)
            {
                return;
            }
            IReadOnlyList<FurnitureData> options = camp.FurnitureOptions(lot);
            for (int i = 0; i < options.Count; i++)
            {
                FurnitureData data = options[i];
                Button button = GetPooled(palette, paletteTemplate, "Furniture_", i);
                button.gameObject.SetActive(true);
                button.image.color = data == selectedFurniture ? paletteSelectedColor : paletteColor;
                button.GetComponentInChildren<Text>().text = Loc.Format("ui.interior.option", Loc.Get(data.nameKey),
                    FootprintText(data.Size(false)), UiFormat.Cost(data.cost, session));
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => SelectFurniture(data));
            }
            for (int i = options.Count; i < palette.Count; i++)
            {
                palette[i].gameObject.SetActive(false);
            }
            FitSide();
        }

        /// <summary>Мебели больше, чем было задумано: кнопки «Повернуть» и «Закрыть» вылезали под окно. Окно растёт под столбик.</summary>
        private void FitSide()
        {
            var side = paletteTemplate.transform.parent as RectTransform;
            if (side == null || !side.TryGetComponent(out VerticalLayoutGroup column) || !side.TryGetComponent(out LayoutElement own)
                || !side.parent.TryGetComponent(out LayoutElement whole))
            {
                return;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(side);
            float height = Mathf.Max(500f, column.preferredHeight);
            own.preferredHeight = height;
            whole.minHeight = height;
            whole.preferredHeight = height;
        }

        private static Button GetPooled(List<Button> pool, Button template, string prefix, int index)
        {
            while (pool.Count <= index)
            {
                Button button = Instantiate(template, template.transform.parent);
                button.name = prefix + pool.Count;
                // Сразу за образцом, по порядку (выбор мебели — над «Повернуть»)
                button.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1 + pool.Count);
                pool.Add(button);
            }
            return pool[index];
        }

        private static bool ContainsFurniture(IReadOnlyList<FurnitureData> list, FurnitureData data)
        {
            foreach (FurnitureData item in list)
            {
                if (item == data)
                {
                    return true;
                }
            }
            return false;
        }

        private static string FootprintText(Vector2Int size) => size.x + "×" + size.y;

        private static string CheckText(FurnitureCheck check)
        {
            switch (check)
            {
                case FurnitureCheck.OutOfBounds: return Loc.Get("ui.interior.no_room");
                case FurnitureCheck.Blocked: return Loc.Get("ui.interior.blocked");
                case FurnitureCheck.NotEnoughResources: return Loc.Get("ui.interior.no_resources");
                case FurnitureCheck.TooFar: return Loc.Get("ui.interior.come_closer");
                case FurnitureCheck.BedInUse: return Loc.Get("ui.interior.bed_in_use");
                case FurnitureCheck.StashFull: return Loc.Get("ui.interior.stash_full");
                case FurnitureCheck.MaxCount: return Loc.Get("ui.interior.max_count");
                case FurnitureCheck.BedLimit: return Loc.Get("ui.interior.bed_limit");
                default: return Loc.Get("ui.interior.cant");
            }
        }

        private static void SetText(Text target, string value)
        {
            if (target != null)
            {
                target.text = value;
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, GameObject windowRoot, Text title, Text status, RectTransform area,
            Button cell, Button piece, Button paletteButton, Button rotate, Text rotateText, Button remove, Text removeText,
            Button close, Text closeText)
        {
            camp = controller;
            root = windowRoot;
            titleText = title;
            statusText = status;
            gridArea = area;
            cellTemplate = cell;
            pieceTemplate = piece;
            paletteTemplate = paletteButton;
            rotateButton = rotate;
            rotateLabel = rotateText;
            removeButton = remove;
            removeLabel = removeText;
            closeButton = close;
            closeLabel = closeText;
        }

        public void SetRoomButtonInEditor(Button button, Text label)
        {
            roomButton = button;
            roomLabel = label;
        }
#endif
    }
}
