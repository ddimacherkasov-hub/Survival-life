using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Окно мебели Дома: слева комната сверху, справа карточки новой мебели, наверху строка «что делать сейчас».
    /// Мебель в комнате тащат пальцем или мышью (или нажал на неё, потом на зелёную клетку), новую — так же с карточки.
    /// Повернуть — кнопка, R или правая кнопка мыши. Двигать и поворачивать бесплатно, «Убрать» возвращает всё потраченное.
    /// Открывают его панель Дома и кнопка «Расставить мебель» внутри (над «Выйти на улицу»). Окно строится кодом, в сцене его нет.
    /// </summary>
    public class InteriorWindow : MonoBehaviour, IEscapeWindow
    {
        /// <summary>Окно уже открывали: обучение про мебель больше не зовёт.</summary>
        public const string StatOpened = "furniture_opened";

        private const int Order = 62; // над кнопкой паузы (60): она лежала поверх окна
        private const float Margin = RoomKit.PlanMargin / 1.4f; // поле картинки комнаты в клетках
        private static Vector2 BoardArea => new Vector2(880f, 552f);

        private static Color FreeColor => new Color(0.42f, 0.95f, 0.42f, 0.38f);
        private static Color BadColor => new Color(1f, 0.25f, 0.2f, 0.5f);
        private static Color CellColor => new Color(1f, 1f, 1f, 0.07f);
        private static Color ChosenColor => new Color(1f, 0.79f, 0.36f, 0.95f);
        private static Color CardColor => new Color(0.25f, 0.28f, 0.26f, 1f);
        private static Color CardChosenColor => new Color(0.24f, 0.46f, 0.27f, 1f);
        private static Color CardOffColor => new Color(0.19f, 0.18f, 0.17f, 1f);
        private static Color StripColor => new Color(0.09f, 0.085f, 0.075f, 1f);

        [SerializeField] private CampController camp;
        [Tooltip("«Расставить мебель» — видна, пока герой внутри Дома (ребёнок кнопки «Выйти на улицу»)")]
        [SerializeField] private Button roomButton;
        [SerializeField] private Text roomLabel;

        private class Card
        {
            public FurnitureData Data;
            public Image Plate;
            public Text Name;
            public Text Count;
            public Text Effect;
            public Text Price;
        }

        private readonly List<Card> cards = new List<Card>();
        private readonly List<Image> cells = new List<Image>();
        private GameSession session;
        private ExpeditionController expeditions;
        private InputAction cancelAction;
        private InputAction rotateAction;
        private LivingRooms rooms;
        private Canvas canvas;
        private Text titleText;
        private Text hintText;
        private Text roomText;
        private RectTransform board;
        private RectTransform pieces;
        private RectTransform ghost;
        private Button rotateButton;
        private Button removeButton;

        private BuildingLot lot;
        private Vector2Int size;
        private float cell;
        private FurnitureData chosen; // карточка, которую ставим
        private bool turned;          // повёрнута ли она
        private int selected = -1;    // мебель в комнате
        private string message;
        private bool messageBad;
        private bool wasNear;
        private float nextCheck;

        // Перетаскивание
        private bool dragging;
        private bool cardDragged;
        private Vector2 grab; // за какую точку мебели взялись, в клетках от её центра
        private Vector2 pointer;
        private bool dragTurned;
        private Vector2Int dropPlace;
        private bool dropTurned;
        private bool dropOk;

        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;
        public BuildingLot Lot => lot;
        public FurnitureData SelectedFurniture => chosen;
        public int SelectedPiece => selected;
        public string Message => message;

        void IEscapeWindow.Escape() => Close();

        private void Awake()
        {
            if (camp == null)
            {
                camp = FindAnyObjectByType<CampController>();
            }
            rooms = FindAnyObjectByType<LivingRooms>();
            expeditions = FindAnyObjectByType<ExpeditionController>();
            cancelAction = new InputAction("CloseInterior", InputActionType.Button, "<Gamepad>/buttonEast");
            rotateAction = new InputAction("RotateFurniture", InputActionType.Button, "<Keyboard>/r");
            rotateAction.AddBinding("<Mouse>/rightButton");
            rotateAction.AddBinding("<Gamepad>/buttonWest");
        }

        private void OnEnable()
        {
            cancelAction.Enable();
            rotateAction.Enable();
            session = GameSession.Instance;
            session.StashChanged += Refresh;
            session.CarriedChanged += Refresh;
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
            Close(); // экран базы спрятан (ночной бой)
            cancelAction.Disable();
            rotateAction.Disable();
            if (session != null)
            {
                session.StashChanged -= Refresh;
                session.CarriedChanged -= Refresh;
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

        private void OnDestroy()
        {
            cancelAction.Dispose();
            rotateAction.Dispose();
        }

        private void Start()
        {
            if (roomButton != null)
            {
                roomButton.onClick.AddListener(() => Open(rooms != null ? rooms.InsideLot : null));
            }
            if (roomLabel != null)
            {
                roomLabel.text = Loc.Get("ui.interior.arrange");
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
            if (rotateAction.WasPressedThisFrame())
            {
                Rotate();
            }
            // Герой подошёл / отошёл — подсказка и зелёные клетки
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.25f;
                if (camp.IsHeroNear(lot) != wasNear)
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
            selected = -1;
            chosen = null;
            turned = false;
            dragging = false;
            cardDragged = false;
            message = null;
            if (canvas != null)
            {
                Destroy(canvas.gameObject); // уровень Дома мог вырасти: комната больше
            }
            Build();
            if (session.GetStat(StatOpened) == 0)
            {
                session.AddStat(StatOpened, 1);
            }
            Refresh();
        }

        public void Close()
        {
            if (canvas != null)
            {
                canvas.gameObject.SetActive(false);
                Destroy(canvas.gameObject);
                canvas = null;
            }
            dragging = false;
            lot = null;
        }

        // ---------- Что сделал игрок ----------

        /// <summary>Выбрать карточку новой мебели (ещё раз — передумал).</summary>
        public void SelectFurniture(FurnitureData data)
        {
            bool again = chosen == data;
            chosen = again ? null : data;
            turned = false;
            selected = -1;
            message = null;
            Refresh();
        }

        /// <summary>Выбрать мебель в комнате; -1 — снять выбор.</summary>
        public void SelectPiece(int index)
        {
            selected = index;
            chosen = null;
            message = null;
            Refresh();
        }

        /// <summary>Нажатие на клетку: мебель под ней — выбрать, свободная — поставить или передвинуть сюда выбранное.</summary>
        public void ClickCell(int x, int y)
        {
            if (lot == null || x < 0 || y < 0 || x >= size.x || y >= size.y)
            {
                return;
            }
            int index = PieceAt(x, y);
            if (chosen == null && index >= 0)
            {
                SelectPiece(index == selected ? -1 : index);
                return;
            }
            var target = new Vector2Int(x, y);
            if (chosen != null)
            {
                FurnitureCheck check = camp.CanAddFurniture(lot, chosen);
                if (check != FurnitureCheck.Ok)
                {
                    Say(Reason(check, chosen), true);
                }
                else if (camp.FindFurniturePlace(lot, chosen, target, turned, -1, target, out Vector2Int place, out bool turn))
                {
                    PutNew(chosen, place, turn);
                }
                else
                {
                    Say(Loc.Get("ui.interior.blocked"), true);
                }
            }
            else if (selected >= 0)
            {
                FurnitureState item = camp.FurnitureOf(lot)[selected];
                if (camp.FindFurniturePlace(lot, camp.FurnitureDataOf(lot, item), target, item.rotated, selected,
                        new Vector2Int(item.x, item.y), out Vector2Int place, out bool turn))
                {
                    MoveSelected(place, turn, "ui.interior.moved");
                }
                else
                {
                    Say(Loc.Get("ui.interior.blocked"), true);
                }
            }
        }

        /// <summary>Повернуть выбранную мебель; рядом со стеной она сама сдвигается туда, где помещается.</summary>
        public void Rotate()
        {
            if (lot == null)
            {
                return;
            }
            if (dragging)
            {
                dragTurned = !dragTurned;
                UpdateDrop();
                return;
            }
            if (chosen != null)
            {
                turned = !turned;
                message = null;
                Refresh();
                return;
            }
            if (selected < 0)
            {
                Say(Loc.Get("ui.interior.pick_first"), true);
                return;
            }
            FurnitureState item = camp.FurnitureOf(lot)[selected];
            FurnitureData data = camp.FurnitureDataOf(lot, item);
            Vector2Int best = default;
            int far = int.MaxValue;
            for (int x = item.x - 2; x <= item.x + 2; x++)
            {
                for (int y = item.y - 2; y <= item.y + 2; y++)
                {
                    int d = Mathf.Abs(x - item.x) + Mathf.Abs(y - item.y);
                    if (d < far && camp.FurnitureFits(lot, data, x, y, !item.rotated, selected) == FurnitureCheck.Ok)
                    {
                        far = d;
                        best = new Vector2Int(x, y);
                    }
                }
            }
            if (far < int.MaxValue)
            {
                MoveSelected(best, !item.rotated, "ui.interior.turned");
            }
            else
            {
                Say(Loc.Get("ui.interior.no_turn"), true);
            }
        }

        public void RemoveSelected()
        {
            if (lot == null || selected < 0)
            {
                return;
            }
            FurnitureData data = camp.FurnitureDataOf(lot, camp.FurnitureOf(lot)[selected]);
            int index = selected;
            FurnitureCheck check = camp.CanRemoveFurniture(lot, index);
            if (check == FurnitureCheck.Ok)
            {
                selected = -1; // раньше, чем уберут: возврат на склад сразу перерисовывает окно
            }
            if (check == FurnitureCheck.Ok && camp.TryRemoveFurniture(lot, index))
            {
                Say(Loc.Format("ui.interior.removed", Loc.Get(data.nameKey), UiFormat.Cost(data.cost, null)), false);
            }
            else
            {
                Say(Reason(check, data), true);
            }
        }

        private void PutNew(FurnitureData data, Vector2Int place, bool turn)
        {
            FurnitureCheck check = camp.CanPlaceFurniture(lot, data, place.x, place.y, turn);
            if (check != FurnitureCheck.Ok || !camp.TryPlaceFurniture(lot, data, place.x, place.y, turn))
            {
                Say(Reason(check, data), true);
                return;
            }
            chosen = null;
            selected = camp.FurnitureOf(lot).Count - 1; // сразу можно подвинуть
            Say(Loc.Format("ui.interior.placed", Loc.Get(data.nameKey), EffectText(data)), false);
        }

        private void MoveSelected(Vector2Int place, bool turn, string doneKey)
        {
            FurnitureCheck check = camp.CanMoveFurniture(lot, selected, place.x, place.y, turn);
            bool done = check == FurnitureCheck.Ok && camp.TryMoveFurniture(lot, selected, place.x, place.y, turn);
            Say(done ? Loc.Get(doneKey) : Reason(check, null), !done);
        }

        private void Say(string text, bool bad)
        {
            message = text;
            messageBad = bad;
            Refresh();
        }

        private void OnInteriorChanged(BuildingLot changed)
        {
            if (lot == null || changed != lot)
            {
                return;
            }
            if (!camp.HasInterior(lot))
            {
                Close();
                return;
            }
            if (camp.InteriorSize(lot) != size)
            {
                Open(lot); // Дом улучшился, пока окно открыто
                return;
            }
            if (selected >= camp.FurnitureOf(lot).Count)
            {
                selected = -1;
            }
            Refresh();
        }

        // ---------- Перетаскивание ----------

        private void BeginDragOnBoard(PointerEventData e)
        {
            Vector2 at = ToCells(e.pressPosition);
            int index = PieceAt(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y));
            if (lot == null || index < 0)
            {
                return;
            }
            if (selected != index || chosen != null)
            {
                SelectPiece(index);
            }
            FurnitureState item = camp.FurnitureOf(lot)[index];
            Vector2Int footprint = camp.FurnitureDataOf(lot, item).Size(item.rotated);
            grab = at - new Vector2(item.x + footprint.x * 0.5f, item.y + footprint.y * 0.5f);
            BeginDrag(item.rotated, e);
        }

        private void BeginDragOfCard(FurnitureData data, PointerEventData e)
        {
            if (lot == null)
            {
                return;
            }
            cardDragged = true;
            bool again = chosen == data && turned;
            chosen = data;
            turned = again;
            selected = -1;
            message = null;
            Refresh();
            FurnitureCheck check = camp.CanAddFurniture(lot, data);
            if (check != FurnitureCheck.Ok)
            {
                Say(Reason(check, data), true);
                return;
            }
            grab = Vector2.zero;
            BeginDrag(turned, e);
        }

        private void BeginDrag(bool turn, PointerEventData e)
        {
            dragging = true;
            dragTurned = turn;
            pointer = e.position;
            message = null;
            Refresh();
            UpdateDrop();
        }

        private void Drag(PointerEventData e)
        {
            if (dragging)
            {
                pointer = e.position;
                UpdateDrop();
            }
        }

        private void EndDrag(PointerEventData e)
        {
            cardDragged = false;
            if (!dragging)
            {
                return;
            }
            pointer = e.position;
            UpdateDrop();
            dragging = false;
            FurnitureData data = chosen;
            if (dropOk && data != null)
            {
                PutNew(data, dropPlace, dropTurned);
            }
            else if (dropOk)
            {
                FurnitureState item = camp.FurnitureOf(lot)[selected];
                if (item.x == dropPlace.x && item.y == dropPlace.y && item.rotated == dropTurned)
                {
                    Refresh();
                }
                else
                {
                    MoveSelected(dropPlace, dropTurned, "ui.interior.moved");
                }
            }
            else
            {
                Say(Loc.Get(OverBoard(ToCells(pointer)) ? "ui.interior.blocked" : "ui.interior.outside"), true);
            }
        }

        /// <summary>Куда встанет то, что тащат: ровно под палец, а если там не помещается — рядом, если надо, другим боком.</summary>
        private void UpdateDrop()
        {
            FurnitureData data = chosen != null ? chosen : camp.FurnitureDataOf(lot, camp.FurnitureOf(lot)[selected]);
            int ignore = chosen != null ? -1 : selected;
            Vector2 at = ToCells(pointer);
            Vector2Int footprint = data.Size(dragTurned);
            Vector2 corner = at - grab - new Vector2(footprint.x, footprint.y) * 0.5f;
            dropPlace = new Vector2Int(Mathf.RoundToInt(corner.x), Mathf.RoundToInt(corner.y));
            dropTurned = dragTurned;
            dropOk = OverBoard(at) && camp.FurnitureFits(lot, data, dropPlace.x, dropPlace.y, dragTurned, ignore) == FurnitureCheck.Ok;
            if (!dropOk && OverBoard(at))
            {
                var under = new Vector2Int(Mathf.Clamp(Mathf.FloorToInt(at.x), 0, size.x - 1), Mathf.Clamp(Mathf.FloorToInt(at.y), 0, size.y - 1));
                if (camp.FindFurniturePlace(lot, data, under, dragTurned, ignore, dropPlace, out Vector2Int place, out bool turn))
                {
                    dropPlace = place;
                    dropTurned = turn;
                    dropOk = true;
                }
            }
            PaintCells();
            ghost.gameObject.SetActive(true);
            ghost.SetAsLastSibling();
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)ghost.parent, pointer, null, out Vector2 local);
            ghost.anchoredPosition = local - grab * cell;
            ghost.sizeDelta = new Vector2(data.width, data.height) * cell;
            ghost.localRotation = Turn(dropOk ? dropTurned : dragTurned);
        }

        private bool OverBoard(Vector2 at) => at.x > -Margin && at.y > -Margin && at.x < size.x + Margin && at.y < size.y + Margin;

        /// <summary>Точка экрана в клетках комнаты (0,0 — угол у входа).</summary>
        private Vector2 ToCells(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(board, screen, null, out Vector2 local);
            return (local - board.rect.min) / cell - new Vector2(Margin, Margin);
        }

        private int PieceAt(int x, int y)
        {
            IReadOnlyList<FurnitureState> furniture = camp.FurnitureOf(lot);
            for (int i = 0; i < furniture.Count; i++)
            {
                FurnitureData data = camp.FurnitureDataOf(lot, furniture[i]);
                if (data == null)
                {
                    continue;
                }
                Vector2Int footprint = data.Size(furniture[i].rotated);
                if (x >= furniture[i].x && y >= furniture[i].y && x < furniture[i].x + footprint.x && y < furniture[i].y + footprint.y)
                {
                    return i;
                }
            }
            return -1;
        }

        // ---------- Постройка окна ----------

        private void Build()
        {
            size = camp.InteriorSize(lot);
            canvas = MenuUi.CreateCanvas(transform.parent, "FurnitureWindow", Order); // рядом, а не внутри: скрипт висит на холсте базы
            Transform root = canvas.transform;
            MenuUi.Dim(root, 0.72f);
            Transform panel = MenuUi.Panel(root, "Panel", new Vector2(1600f, 900f)).transform;
            panel.GetComponent<UiWindowFit>().Wide = true;
            titleText = MenuUi.Title(panel, Loc.Format("ui.interior.title", Loc.Get(lot.Building.nameKey)), 700f);

            Image strip = Box(panel, "Hint", new Vector2(0f, 326f), new Vector2(1520f, 88f), StripColor);
            UiSkin.Set(strip, UiPlate.Kind.Groove, 5f, false);
            hintText = MenuUi.Label(strip.transform, "Text", string.Empty, 29, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1480f, 84f));
            hintText.supportRichText = true;

            // Комната
            const float boardX = -320f;
            roomText = MenuUi.Label(panel, "Room", string.Empty, 25, TextAnchor.MiddleCenter, new Vector2(boardX, 254f), new Vector2(880f, 36f), MenuUi.DimTextColor);
            cell = Mathf.Floor(Mathf.Min(BoardArea.x / (size.x + 2f * Margin), BoardArea.y / (size.y + 2f * Margin)));
            var boardSize = new Vector2(size.x + 2f * Margin, size.y + 2f * Margin) * cell;
            Image floor = Box(panel, "Board", new Vector2(boardX, -46f), boardSize, new Color(0.3f, 0.24f, 0.17f, 1f));
            Sprite plan = rooms != null && rooms.Kit != null ? rooms.Kit.Plan(size) : null;
            if (plan != null)
            {
                floor.sprite = plan;
                floor.color = Color.white;
            }
            floor.raycastTarget = true;
            board = floor.rectTransform;
            var hand = floor.gameObject.AddComponent<InteriorHand>();
            hand.Clicked = e =>
            {
                if (e.button == PointerEventData.InputButton.Left)
                {
                    Vector2 at = ToCells(e.position);
                    ClickCell(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y));
                }
            };
            hand.DragBegun = BeginDragOnBoard;
            hand.Dragged = Drag;
            hand.DragEnded = EndDrag;

            cells.Clear();
            for (int i = 0; i < size.x * size.y; i++)
            {
                Image square = Box(board, "Cell", Vector2.zero, Vector2.one, CellColor);
                PlaceOnBoard(square.rectTransform, i % size.x, i / size.x, 1, 1, 3f);
                cells.Add(square);
            }
            Image door = cells[InteriorLayout.Door.x + InteriorLayout.Door.y * size.x];
            MenuUi.Heading(door.transform, "Door", Loc.Get("ui.interior.door"), 22, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(cell, cell));
            pieces = new GameObject("Pieces", typeof(RectTransform)).GetComponent<RectTransform>();
            pieces.SetParent(board, false);
            pieces.anchorMin = Vector2.zero;
            pieces.anchorMax = Vector2.one;
            pieces.offsetMin = Vector2.zero;
            pieces.offsetMax = Vector2.zero;

            // Кнопки под комнатой
            rotateButton = MenuUi.Button(panel, "Rotate", string.Empty, new Vector2(-600f, -388f), new Vector2(320f, 76f), Rotate, null, 30);
            removeButton = MenuUi.Button(panel, "Remove", string.Empty, new Vector2(-190f, -388f), new Vector2(460f, 76f), RemoveSelected, MenuUi.DangerColor, 28);
            MenuUi.Button(panel, "Close", Loc.Get("ui.interior.close"), new Vector2(460f, -388f), new Vector2(600f, 76f), Close, null, 34);

            // Карточки новой мебели
            MenuUi.Heading(panel, "NewTitle", Loc.Get("ui.interior.new"), 32, TextAnchor.MiddleLeft, new Vector2(460f, 254f), new Vector2(600f, 40f), MenuUi.TitleColor);
            cards.Clear();
            IReadOnlyList<FurnitureData> options = camp.FurnitureOptions(lot);
            float height = Mathf.Min(106f, (552f + 8f) / Mathf.Max(1, options.Count) - 8f);
            for (int i = 0; i < options.Count; i++)
            {
                BuildCard(panel, options[i], new Vector2(460f, 230f - height * 0.5f - i * (height + 8f)), new Vector2(600f, height));
            }

            var ghostImage = Box(panel, "Ghost", Vector2.zero, Vector2.one, Color.white);
            ghost = ghostImage.rectTransform;
            ghost.gameObject.SetActive(false);
        }

        private void BuildCard(Transform panel, FurnitureData data, Vector2 position, Vector2 box)
        {
            Button button = MenuUi.Button(panel, "Furniture_" + data.id, string.Empty, position, box, () =>
            {
                if (!cardDragged) // отпустил палец над той же карточкой — это не нажатие
                {
                    SelectFurniture(data);
                }
            }, CardColor, 24);
            var card = new Card { Data = data, Plate = button.image };
            UiSkin.Set(card.Plate, UiPlate.Kind.Row, 5f, false);
            var hand = button.gameObject.AddComponent<InteriorHand>();
            hand.DragBegun = e => BeginDragOfCard(data, e);
            hand.Dragged = Drag;
            hand.DragEnded = EndDrag;

            Image picture = Box(button.transform, "Picture", new Vector2(-box.x * 0.5f + 60f, 0f), new Vector2(data.width, data.height)
                * ((box.y - 14f) / Mathf.Max(data.width, data.height)), Color.white);
            Dress(picture, data, 0);
            const float x = 56f, width = 460f;
            card.Name = MenuUi.Heading(button.transform, "Name", Loc.Get(data.nameKey), 28, TextAnchor.MiddleLeft, new Vector2(x, box.y * 0.29f), new Vector2(width, 34f));
            card.Count = MenuUi.Label(button.transform, "Count", string.Empty, 22, TextAnchor.MiddleRight, new Vector2(x, box.y * 0.29f), new Vector2(width, 34f), MenuUi.DimTextColor);
            card.Effect = MenuUi.Label(button.transform, "Effect", EffectText(data), 21, TextAnchor.MiddleLeft, new Vector2(x, -1f), new Vector2(width, 28f));
            card.Price = MenuUi.Label(button.transform, "Price", string.Empty, 21, TextAnchor.MiddleLeft, new Vector2(x, -box.y * 0.29f), new Vector2(width, 28f));
            card.Price.supportRichText = true;
            foreach (Text line in new[] { card.Effect, card.Price })
            {
                line.resizeTextForBestFit = true; // длинные цены и переводы
                line.resizeTextMinSize = 15;
                line.resizeTextMaxSize = 21;
                line.verticalOverflow = VerticalWrapMode.Truncate;
            }
            cards.Add(card);
        }

        private static Image Box(Transform parent, string name, Vector2 position, Vector2 box, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            MenuUi.Rect(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, box);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Поставить прямоугольник на клетки комнаты.</summary>
        private void PlaceOnBoard(RectTransform rect, int x, int y, int w, int h, float gap)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(Margin + x + w * 0.5f, Margin + y + h * 0.5f) * cell;
            rect.sizeDelta = new Vector2(w, h) * cell - new Vector2(gap, gap);
        }

        private void Dress(Image image, FurnitureData data, int variant)
        {
            Sprite picture = rooms != null && rooms.Kit != null ? rooms.Kit.Picture(data.id, variant) : null;
            image.sprite = picture;
            image.color = picture != null ? Color.white : data.color;
        }

        private static Quaternion Turn(bool rotated) => Quaternion.Euler(0f, 0f, rotated ? -90f : 0f);

        // ---------- Отрисовка ----------

        private void Refresh()
        {
            if (!IsOpen || lot == null || camp == null)
            {
                return;
            }
            wasNear = camp.IsHeroNear(lot);
            roomText.text = Loc.Format("ui.interior.status", session.Camp.SurvivorsInBeds, camp.BedCapacity);
            RefreshPieces();
            PaintCells();
            foreach (Card card in cards)
            {
                RefreshCard(card);
            }
            ghost.gameObject.SetActive(dragging);
            if (dragging)
            {
                FurnitureData held = chosen != null ? chosen : camp.FurnitureDataOf(lot, camp.FurnitureOf(lot)[selected]);
                Dress(ghost.GetComponent<Image>(), held, chosen != null ? camp.FurnitureOf(lot).Count : selected);
            }

            bool touch = FindAnyObjectByType<TouchControlsVisibility>() != null;
            MenuUi.SetButtonText(rotateButton, Loc.Get(touch ? "ui.interior.rotate" : "ui.interior.rotate_key"));
            rotateButton.interactable = selected >= 0 || chosen != null;
            removeButton.interactable = selected >= 0;
            FurnitureData chosenPiece = selected >= 0 ? camp.FurnitureDataOf(lot, camp.FurnitureOf(lot)[selected]) : null;
            MenuUi.SetButtonText(removeButton, chosenPiece != null && chosenPiece.cost.Count > 0
                ? Loc.Get("ui.interior.remove") + "\n<size=21>" + Loc.Format("ui.interior.remove_back", UiFormat.Cost(chosenPiece.cost, null)) + "</size>"
                : Loc.Get("ui.interior.remove"));
            hintText.text = HintText(chosenPiece);
        }

        /// <summary>Строка сверху: что вышло и что делать дальше.</summary>
        private string HintText(FurnitureData piece)
        {
            string next;
            if (!wasNear)
            {
                return UiFormat.Warning(Loc.Get("ui.interior.come_closer"));
            }
            if (chosen != null)
            {
                FurnitureCheck check = camp.CanAddFurniture(lot, chosen);
                next = check == FurnitureCheck.Ok ? Loc.Format("ui.interior.hint_new", Loc.Get(chosen.nameKey)) : UiFormat.Warning(Reason(check, chosen));
                if (check != FurnitureCheck.Ok)
                {
                    return next;
                }
            }
            else if (piece != null)
            {
                next = Loc.Format("ui.interior.hint_piece", Loc.Get(piece.nameKey));
            }
            else
            {
                next = Loc.Get(camp.FurnitureOf(lot).Count > 0 ? "ui.interior.hint_idle" : "ui.interior.hint_empty");
            }
            if (string.IsNullOrEmpty(message))
            {
                return next;
            }
            string said = messageBad ? UiFormat.Warning(message) : "<color=#9fe08a>" + message + "</color>";
            return said + "\n<size=24>" + next + "</size>";
        }

        private void RefreshPieces()
        {
            for (int i = pieces.childCount - 1; i >= 0; i--)
            {
                Destroy(pieces.GetChild(i).gameObject);
            }
            IReadOnlyList<FurnitureState> furniture = camp.FurnitureOf(lot);
            for (int i = 0; i < furniture.Count; i++)
            {
                FurnitureState item = furniture[i];
                FurnitureData data = camp.FurnitureDataOf(lot, item);
                if (data == null)
                {
                    continue;
                }
                Vector2Int footprint = data.Size(item.rotated);
                if (i == selected)
                {
                    Image frame = Box(pieces, "Chosen", Vector2.zero, Vector2.one, ChosenColor);
                    PlaceOnBoard(frame.rectTransform, item.x, item.y, footprint.x, footprint.y, 0f);
                }
                Image image = Box(pieces, "Piece_" + i, Vector2.zero, Vector2.one, Color.white);
                Dress(image, data, i);
                PlaceOnBoard(image.rectTransform, item.x, item.y, footprint.x, footprint.y, 0f);
                image.rectTransform.sizeDelta = new Vector2(data.width, data.height) * cell - new Vector2(10f, 10f);
                image.rectTransform.localRotation = Turn(item.rotated);
                if (i == selected && dragging)
                {
                    image.color = new Color(1f, 1f, 1f, 0.35f); // само место, откуда взяли
                }
                Text label = MenuUi.Heading(pieces, "Name_" + i, Loc.Get(data.nameKey), 20, TextAnchor.LowerCenter, Vector2.zero, Vector2.one);
                PlaceOnBoard(label.rectTransform, item.x, item.y, footprint.x, footprint.y, 8f);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = 20;
            }
        }

        /// <summary>Зелёным — куда можно поставить выбранное; когда тащат — куда оно встанет (красным — не встанет).</summary>
        private void PaintCells()
        {
            FurnitureData data = null;
            int ignore = -1;
            bool turn = turned;
            var from = Vector2Int.zero;
            if (chosen != null)
            {
                data = camp.CanAddFurniture(lot, chosen) == FurnitureCheck.Ok ? chosen : null;
            }
            else if (selected >= 0 && wasNear)
            {
                FurnitureState item = camp.FurnitureOf(lot)[selected];
                data = camp.FurnitureDataOf(lot, item);
                ignore = selected;
                turn = item.rotated;
                from = new Vector2Int(item.x, item.y);
            }
            Vector2Int footprint = dragging && data != null ? data.Size(dropTurned) : Vector2Int.zero;
            for (int i = 0; i < cells.Count; i++)
            {
                int x = i % size.x, y = i / size.x;
                Color color = CellColor;
                if (x == InteriorLayout.Door.x && y == InteriorLayout.Door.y)
                {
                    color = new Color(0f, 0f, 0f, 0.35f);
                }
                else if (data != null)
                {
                    bool under = dragging && x >= dropPlace.x && y >= dropPlace.y && x < dropPlace.x + footprint.x && y < dropPlace.y + footprint.y;
                    if (under)
                    {
                        color = dropOk ? new Color(FreeColor.r, FreeColor.g, FreeColor.b, 0.8f) : BadColor;
                    }
                    else if ((PieceAt(x, y) < 0 || PieceAt(x, y) == ignore)
                             && camp.FindFurniturePlace(lot, data, new Vector2Int(x, y), turn, ignore, from, out _, out _))
                    {
                        color = FreeColor;
                    }
                }
                cells[i].color = color;
            }
        }

        private void RefreshCard(Card card)
        {
            FurnitureData data = card.Data;
            FurnitureCheck check = camp.CanAddFurniture(lot, data);
            int have = camp.FurnitureCount(data.id);
            card.Count.text = data.maxCount > 0 ? Loc.Format("ui.furniture.count", have, data.maxCount) : have > 0 ? Loc.Format("ui.furniture.have", have) : string.Empty;
            bool rules = check == FurnitureCheck.MaxCount || check == FurnitureCheck.BedLimit || check == FurnitureCheck.OutOfBounds;
            card.Price.text = rules ? UiFormat.Warning(Reason(check, data)) : Loc.Format("ui.interior.price", UiFormat.Cost(data.cost, session));
            card.Plate.color = data == chosen ? CardChosenColor : rules || check == FurnitureCheck.NotEnoughResources ? CardOffColor : CardColor;
        }

        /// <summary>Что даёт мебель человеческими словами.</summary>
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

        private string Reason(FurnitureCheck check, FurnitureData data)
        {
            switch (check)
            {
                case FurnitureCheck.OutOfBounds: return Loc.Get("ui.interior.no_room");
                case FurnitureCheck.Blocked: return Loc.Get("ui.interior.blocked");
                case FurnitureCheck.NotEnoughResources:
                    return data != null ? UiFormat.Missing(data.cost, session, expeditions != null ? expeditions.Settings : null) : Loc.Get("ui.interior.cant");
                case FurnitureCheck.TooFar: return Loc.Get("ui.interior.come_closer");
                case FurnitureCheck.BedInUse: return Loc.Get("ui.interior.bed_in_use");
                case FurnitureCheck.MaxCount: return Loc.Get("ui.interior.max_count");
                case FurnitureCheck.BedLimit:
                    int beds = lot.Building.GetLevel(lot.Level).interiorBeds;
                    for (int level = lot.Level + 1; level <= lot.Building.MaxLevel; level++)
                    {
                        if (lot.Building.GetLevel(level).interiorBeds > beds)
                        {
                            return Loc.Format("ui.interior.bed_next", beds, level);
                        }
                    }
                    return Loc.Format("ui.interior.bed_limit", beds);
                default: return Loc.Get("ui.interior.cant");
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller) => camp = controller;

        public void SetRoomButtonInEditor(Button button, Text label)
        {
            roomButton = button;
            roomLabel = label;
        }
#endif
    }

    /// <summary>Нажатия и перетаскивание для окна мебели.</summary>
    public class InteriorHand : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<PointerEventData> Clicked;
        public Action<PointerEventData> DragBegun;
        public Action<PointerEventData> Dragged;
        public Action<PointerEventData> DragEnded;

        void IPointerClickHandler.OnPointerClick(PointerEventData e)
        {
            if (!e.dragging)
            {
                Clicked?.Invoke(e);
            }
        }

        void IBeginDragHandler.OnBeginDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                DragBegun?.Invoke(e);
            }
        }

        void IDragHandler.OnDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                Dragged?.Invoke(e);
            }
        }

        void IEndDragHandler.OnEndDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                DragEnded?.Invoke(e);
            }
        }
    }
}
