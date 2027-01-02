using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Сетка бункера: что в какой клетке. Клетку можно поменять во время игры (<see cref="Dig"/>, <see cref="Build"/>): комната
    /// встаёт из <see cref="BunkerKit"/>, породу, перекрытия и проёмы вокруг перестраивает <see cref="BunkerGround"/>.
    /// </summary>
    [RequireComponent(typeof(BunkerGround))]
    public class BunkerGrid : MonoBehaviour
    {
        [SerializeField] private BunkerKit kit;

        private readonly Dictionary<string, BunkerCell> cells = new Dictionary<string, BunkerCell>();
        private readonly Dictionary<string, Look> looks = new Dictionary<string, Look>();
        private readonly List<BunkerSpot> spots = new List<BunkerSpot>();
        private BunkerGround ground;

        private class Look
        {
            public string Name;
            public BunkerRoomView View;
            public readonly List<BunkerSpot> Spots = new List<BunkerSpot>();
        }

        public BunkerKit Kit => kit;
        /// <summary>До какого этажа доходит шахта лифта.</summary>
        public int Depth { get; private set; } = 1;
        public IReadOnlyList<BunkerSpot> Spots => spots;
        public IEnumerable<BunkerCell> Cells => cells.Values;
        /// <summary>Сколько выкопано под шахтой до следующего этажа, 0–1.</summary>
        public float Pit { get; private set; }
        /// <summary>Дно раскопки шахты ниже пола этажа, м: сразу во весь рост, в конце — новый этаж.</summary>
        public float PitDrop => Mathf.Lerp(2.15f, BunkerSize.Storey, Pit);
        /// <summary>С какой стороны шахты спускаются копать: −1 слева, 1 справа, 0 — у лифта нет открытой комнаты.</summary>
        public int LadderSide => LadderAt(Depth);
        /// <summary>Изменилась клетка: таблички и места надо прочитать заново.</summary>
        public event Action Changed;

        private void Awake() => ground = GetComponent<BunkerGround>();

        /// <summary>Поставить весь бункер заново. Чего в списке нет, то порода.</summary>
        public void Load(IEnumerable<BunkerCell> plan, int depth, float pit = 0f)
        {
            foreach (Look look in looks.Values)
            {
                Clear(look);
            }
            looks.Clear();
            cells.Clear();
            spots.Clear();
            Depth = Mathf.Clamp(depth, 1, BunkerSize.Floors);
            Pit = Mathf.Clamp(pit, 0f, 0.99f);
            for (int floor = 1; floor <= BunkerSize.Floors; floor++)
            {
                for (int place = 1; place <= BunkerSize.Places; place++)
                {
                    var cell = new BunkerCell { floor = floor, place = place, dug = 0f };
                    cells[cell.Id] = cell;
                }
            }
            foreach (BunkerCell cell in plan)
            {
                cells[cell.Id] = cell.Copy();
            }
            Refresh();
        }

        public BunkerCell Cell(int floor, int place) => cells.TryGetValue("room_" + floor + "_" + place, out BunkerCell cell) ? cell : null;

        public BunkerCell Cell(string id) => cells.TryGetValue(id, out BunkerCell cell) ? cell : null;

        public int LadderAt(int floor) => IsOpen(floor, BunkerSize.Places / 2) ? -1 : IsOpen(floor, BunkerSize.Places / 2 + 1) ? 1 : 0;

        /// <summary>Проход открыт: готовая комната или шахта на этом этаже.</summary>
        public bool IsOpen(int floor, int place) => place == 0 ? floor >= 1 && floor <= Depth : Cell(floor, place)?.Open ?? false;

        /// <summary>Сосед, от которого копают: 0 — шахта, −1 — подойти не с чего. Ближний к лифту сосед важнее.</summary>
        public int EntryOf(BunkerCell cell)
        {
            bool left = cell.place <= BunkerSize.Places / 2;
            int near = left ? cell.place == BunkerSize.Places / 2 ? 0 : cell.place + 1 : cell.place == BunkerSize.Places / 2 + 1 ? 0 : cell.place - 1;
            int far = left ? cell.place - 1 : cell.place + 1;
            return IsOpen(cell.floor, near) ? near : far >= 1 && far <= BunkerSize.Places && IsOpen(cell.floor, far) ? far : -1;
        }

        /// <summary>Вход в раскопку справа от неё.</summary>
        public bool EntryOnRight(BunkerCell cell)
        {
            int entry = EntryOf(cell);
            return entry == 0 ? cell.place <= BunkerSize.Places / 2 : entry > cell.place;
        }

        public bool CanDig(BunkerCell cell) => cell != null && !cell.Open && EntryOf(cell) >= 0;

        /// <summary>Сколько выкопано, 0–1. Единица — комната готова и пуста.</summary>
        public bool Dig(BunkerCell cell, float share)
        {
            if (!CanDig(cell))
            {
                return false;
            }
            cell.dug = Mathf.Clamp01(Mathf.Max(cell.dug, share));
            Refresh();
            return true;
        }

        /// <summary>Углубить шахту; единица открывает следующий этаж.</summary>
        public bool DigShaft(float share)
        {
            if (Depth >= BunkerSize.Floors || LadderSide == 0)
            {
                return false;
            }
            Pit = Mathf.Clamp01(Mathf.Max(Pit, share));
            if (Pit >= 1f)
            {
                Depth++;
                Pit = 0f;
            }
            Refresh();
            return true;
        }

        /// <summary>Длина хода от двери до забоя, м.</summary>
        public static float FaceOf(BunkerCell cell) => Mathf.Lerp(2f, BunkerSize.RoomW - 0.5f, cell.dug);

        /// <summary>Где стоит копатель номер index: у забоя, а пока ниши нет — у стены в соседней комнате.</summary>
        public void FaceSpot(BunkerCell cell, int index, BunkerSpot spot)
        {
            float way = EntryOnRight(cell) ? -1f : 1f, door = BunkerSize.X(cell.place) - way * BunkerSize.Half;
            float t = cell.Rock ? -1.5f - index * 0.9f : FaceOf(cell) - (index == 0 ? 1.45f : index == 1 ? 1.65f : 2.6f);
            spot.At = new Vector3(door + way * t, BunkerSize.Y(cell.floor), index == 0 ? 0.95f : index == 1 ? 2.35f : 1.55f);
            spot.Yaw = way * (index == 1 ? 78f : 96f);
            spot.Floor = cell.floor;
            spot.Ladder = 0;
        }

        /// <summary>Место копателя на дне шахты: туда спускаются по лестнице.</summary>
        public void PitSpot(int index, BunkerSpot spot)
        {
            int side = LadderSide;
            spot.At = new Vector3(side * (index == 0 ? 0.88f : index == 1 ? -0.92f : -0.05f), BunkerSize.Y(Depth), index == 0 ? 0.85f : index == 1 ? 1.45f : 2.4f);
            spot.Yaw = index == 2 ? 180f : side * (index == 0 ? -85f : 100f); // лицом друг к другу: роют дно, а не стены
            spot.Floor = Depth;
            spot.Ladder = side;
        }

        /// <summary>Построить или улучшить комнату; пустой вид — снести.</summary>
        public bool Build(BunkerCell cell, string kind, int level = 1)
        {
            if (cell == null || !cell.Open || !string.IsNullOrEmpty(kind) && kit.Find(kind, level) == null)
            {
                return false;
            }
            cell.stored = 0f;
            cell.sinceUtcTicks = 0;
            cell.kind = kind ?? "";
            cell.level = Mathf.Max(1, level);
            Refresh();
            return true;
        }

        /// <summary>Поднять уровень сразу всем комнатам, которые стоят вместе.</summary>
        public void Raise(BunkerCell cell, int level)
        {
            foreach (BunkerCell one in Group(cell))
            {
                one.level = Mathf.Max(one.level, level);
            }
            Refresh();
        }

        /// <summary>Комнаты номер a и b на этаже стоят рядом и стали одной: одинаковые, одного уровня, не через шахту.</summary>
        private bool Merged(int floor, int a, int b)
        {
            BunkerCell one = Cell(floor, a), two = Cell(floor, b);
            return one != null && two != null && a <= BunkerSize.Places / 2 == b <= BunkerSize.Places / 2 && one.Open && two.Open && one.kind == two.kind && one.level == two.level && kit.merging.Contains(one.kind);
        }

        /// <summary>Стены номер side нет: комнаты по обе стороны объединились.</summary>
        public bool IsJoined(int floor, int side) => BunkerSize.LeftOf(side) > 0 && BunkerSize.RightOf(side) > 0 && Merged(floor, BunkerSize.LeftOf(side), BunkerSize.RightOf(side));

        /// <summary>Комната и все, с кем она объединилась, слева направо: от одной до трёх.</summary>
        public List<BunkerCell> Group(BunkerCell cell)
        {
            int from = cell.place, to = cell.place;
            while (Merged(cell.floor, from - 1, from))
            {
                from--;
            }
            while (Merged(cell.floor, to, to + 1))
            {
                to++;
            }
            var group = new List<BunkerCell>();
            for (int place = from; place <= to; place++)
            {
                group.Add(Cell(cell.floor, place));
            }
            return group;
        }

        /// <summary>Рядом, на том же этаже, стоит такая же комната.</summary>
        public bool HasTwin(BunkerCell cell, string kind)
        {
            foreach (int step in new[] { -1, 1 })
            {
                BunkerCell near = Cell(cell.floor, cell.place + step);
                if (near != null && near.Open && near.kind == kind && near.place <= BunkerSize.Places / 2 == cell.place <= BunkerSize.Places / 2)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Табличка клетки; у породы и раскопки её нет.</summary>
        /// <summary>Это место из этой комнаты.</summary>
        public bool Has(BunkerCell cell, BunkerSpot spot) => looks.TryGetValue(cell.Id, out Look look) && look.Spots.Contains(spot);

        public string TitleOf(BunkerCell cell) => looks.TryGetValue(cell.Id, out Look look) && look.View != null ? look.View.title : null;

        private void Refresh()
        {
            foreach (BunkerCell cell in cells.Values)
            {
                Show(cell);
            }
            foreach (BunkerCell cell in cells.Values)
            {
                if (looks.TryGetValue(cell.Id, out Look look) && look.View != null)
                {
                    // Своя стена слева — номер места минус один, справа — следующая; после шахты номера на единицу больше
                    int side = cell.place <= BunkerSize.Places / 2 ? cell.place - 1 : cell.place;
                    look.View.SetSide(false, IsDoor(cell.floor, side), IsJoined(cell.floor, side));
                    look.View.SetSide(true, IsDoor(cell.floor, side + 1), IsJoined(cell.floor, side + 1));
                }
            }
            spots.Clear();
            foreach (Look look in looks.Values)
            {
                spots.AddRange(look.Spots);
            }
            ground.Rebuild(this);
            Changed?.Invoke();
        }

        /// <summary>Проём в стене номер side: с обеих сторон открыто, или из открытой комнаты копают соседнюю.</summary>
        public bool IsDoor(int floor, int side)
        {
            int left = BunkerSize.LeftOf(side), right = BunkerSize.RightOf(side);
            return left >= 0 && right >= 0 && (IsOpen(floor, left) ? IsOpen(floor, right) || IsFace(floor, right, left) : IsOpen(floor, right) && IsFace(floor, left, right));
        }

        private bool IsFace(int floor, int place, int from)
        {
            BunkerCell cell = place > 0 ? Cell(floor, place) : null;
            return cell != null && cell.Digging && EntryOf(cell) == from;
        }

        private void Show(BunkerCell cell)
        {
            looks.TryGetValue(cell.Id, out Look look);
            string name = cell.Open ? cell.Look + "_" + cell.level : null;
            if (look?.Name == name)
            {
                return;
            }
            if (look != null)
            {
                Clear(look);
                looks.Remove(cell.Id);
            }
            BunkerRoomView prefab = cell.Open ? kit.Find(cell.Look, cell.level) : null;
            if (prefab == null)
            {
                return;
            }
            look = new Look { Name = name, View = Instantiate(prefab, transform) };
            look.View.name = cell.Id + "_" + cell.Look;
            look.View.transform.localPosition = new Vector3(BunkerSize.X(cell.place), BunkerSize.Y(cell.floor), 0f);
            foreach (BunkerSpot spot in look.View.spots)
            {
                look.Spots.Add(new BunkerSpot
                {
                    At = look.View.transform.TransformPoint(spot.At), Yaw = spot.Yaw, Floor = cell.floor, Pose = spot.Pose, RoomKey = look.View.title,
                    DoingKey = spot.DoingKey, Trade = spot.Trade, Order = look.Spots.Count, Lie = spot.Lie, Turn = spot.Turn, Around = spot.Around == 0f ? 0f : BunkerSize.X(cell.place) + spot.Around,
                });
            }
            looks[cell.Id] = look;
        }

        private static void Clear(Look look)
        {
            foreach (BunkerSpot spot in look.Spots)
            {
                spot.Gone = true; // кто здесь был, пойдёт в другое место
            }
            if (look.View != null)
            {
                look.View.gameObject.SetActive(false); // Destroy сработает только в конце кадра
                Destroy(look.View.gameObject);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(BunkerKit set) => kit = set;
#endif
    }
}
