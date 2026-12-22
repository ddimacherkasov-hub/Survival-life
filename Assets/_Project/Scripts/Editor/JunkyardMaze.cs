using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Лабиринт машин Свалки по текстовой карте (север сверху, клетка 10,5 × 10,4 м, x −105…105, z −172…−57,6).
    /// «--» и «|» — стена из машин бампер к бамперу, «!» — в этой стене машина с сигнализацией, «*» — завал, который сносит взрыв (бочка у «o»),
    /// «x» — тупик с ящиком, «X» — тупик с наградой и охраной, «~~» — внутренний забор с воротами, «:» — ограда.
    /// Стену можно убрать или добавить прямо в карте: машины встанут сами.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const int MazeColumns = 20, MazeRows = 11;
        private const float MazeCellX = 10.5f, MazeCellZ = 10.4f, MazeSouthZ = -172f;
        private const float MazeHalfCar = 0.955f;

        private static readonly string[] JunkMazeMap =
        {
            "+--+--+--+--+--+  +--+--+--+--+  +--+--+--+--+  +--+--+--+--+",
            ":           |                 |  !                 |   x |x :",
            "+  +--+  +  +  +!-+--+--+  +  +  +  +--+--+--+--+  +  +!-+  +",
            ":        |  |     |        |  |  |  |     |     |           :",
            "+--+  +--+  +--+  +  +  +--+  +  +  +  +  +  +  +--+  +  +  +",
            ":     |X |     |           |X |  |     |          o*x |     :",
            "+  +--+  +--+  +--+--+--+  +--+  +--+--+--+--+--+  +--+  +--+",
            ":  |     |        |                    |      X |     |     :",
            "+  +  +  +  +  +  +  +--+  +  +  +--+  +  +--+--+  +  +--+  +",
            ":     |  |     |  |        !     *xo|  |  |           |     :",
            "+  +--+  +--+--+  +  +--+--+--+--+  +  +  +  +--+  +--+  +  +",
            ":        |        |     |   x |     |     |        |     |  :",
            "+--+--+  +  +--+--+  +  +  +--+  +  +--+--+  +  +--+  +--+  +",
            ":X       |           |     |        |X |x       |x          :",
            "+--+--+--+--+  +  +--+  +  +  +--+--+  +--+  +--+--+  +--+!-+",
            ":x |        |X |     |  |x |     |           |     |        :",
            "+  +  +--+  +--+  +  +  +--+  +  +  +--+--+--+  +  +--+  +  +",
            ":  |           |  |     |x |  |     |        |  |        |  :",
            "+  +  +--+  +  +  +  +--+  +  +  +  +  +  +  +  +  +--+  +  +",
            ":  |  |     |  |  |  !        |        |        |           :",
            "+  +  +  +--+  +  +  +  +  +--+--+  +  +--+  +--+--+  +--+  +",
            ":        |        |        |        !                 !x    :",
            "+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+~~+",
        };

        private static float MazeX(int column) => -JunkHalfWidth + column * MazeCellX;
        private static float MazeZ(int row) => MazeSouthZ + row * MazeCellZ;
        private static Vector3 MazeCentre(int column, int row) => new Vector3(MazeX(column) + MazeCellX * 0.5f, 0f, MazeZ(row) + MazeCellZ * 0.5f);
        private static char MazeMarkX(int column, int row) => row >= 0 && row < MazeRows && column > 0 && column < MazeColumns
            ? JunkMazeMap[(MazeRows - row) * 2 - 1][column * 3] : ' ';
        private static char MazeMarkZ(int column, int row) => column >= 0 && column < MazeColumns && row > 0
            ? JunkMazeMap[(MazeRows - row) * 2][column * 3 + 1] : ' ';
        private static char MazeMarkCell(int column, int row) => JunkMazeMap[(MazeRows - row) * 2 - 1][column * 3 + 1];

        /// <summary>Стена на линии x = MazeX(column), сбоку от ряда row.</summary>
        private static bool MazeWallX(int column, int row) => MazeMarkX(column, row) != ' ';

        /// <summary>Стена на линии z = MazeZ(row), снизу от ряда row.</summary>
        private static bool MazeWallZ(int column, int row) => MazeMarkZ(column, row) != ' ';

        // Стена вдоль X занимает угол или перекрёсток, кроме места, где стена вдоль Z идёт насквозь, а эта в неё упирается
        private static bool MazeNodeAlongX(int column, int row)
        {
            bool west = MazeWallZ(column - 1, row), east = MazeWallZ(column, row);
            return west && east || (west || east) && !(MazeWallX(column, row - 1) && MazeWallX(column, row));
        }

        /// <summary>Ставит все машины лабиринта; alarms — места машин с сигнализацией, blocks — середины завалов и сторона бочки («o» на карте).</summary>
        private static int BuildJunkMazeCars(Transform carsRoot, List<Transform> alarms, List<(Vector3 middle, float barrelSide)> blocks)
        {
            var rng = new System.Random(110);
            int index = 0;
            // Вдоль X: сплошные отрезки
            for (int row = 1; row <= MazeRows; row++)
                for (int c = 0; c < MazeColumns; c++)
                {
                    if (!MazeWallZ(c, row) || MazeWallZ(c - 1, row)) continue;
                    int end = c;
                    while (MazeWallZ(end, row)) end++;
                    var blocked = new List<float>();
                    var marks = new List<float>();
                    for (int k = c; k <= end; k++)
                    {
                        if (MazeWallX(k, row - 1) || MazeWallX(k, row)) blocked.Add(MazeX(k));
                        if (k < end && MazeMarkZ(k, row) == '!') marks.Add(MazeX(k) + MazeCellX * 0.5f);
                    }
                    float from = MazeEndX(c, row, -1f, out bool freeA), to = MazeEndX(end, row, 1f, out bool freeB);
                    FillMazeWall(carsRoot, rng, ref index, true, MazeZ(row), from, to, freeA, freeB, blocked, marks, alarms);
                }
            // Вдоль Z: отрезки между стенами, которым принадлежат перекрёстки
            for (int c = 1; c < MazeColumns; c++)
                for (int row = 0; row < MazeRows; row++)
                {
                    if (!MazeWallX(c, row) || row > 0 && MazeWallX(c, row - 1) && !MazeNodeAlongX(c, row)) continue;
                    int end = row + 1;
                    while (MazeWallX(c, end) && !MazeNodeAlongX(c, end)) end++;
                    var blocked = new List<float>();
                    var marks = new List<float>();
                    for (int k = row; k <= end; k++)
                    {
                        if (MazeWallZ(c - 1, k) || MazeWallZ(c, k)) blocked.Add(MazeZ(k));
                        if (k < end && MazeMarkX(c, k) == '!') marks.Add(MazeZ(k) + MazeCellZ * 0.5f);
                    }
                    bool ownA = row > 0 && MazeNodeAlongX(c, row), ownB = MazeNodeAlongX(c, end);
                    float from = MazeZ(row) + (row == 0 ? 0.2f : ownA ? MazeHalfCar + 0.05f : 0f);
                    float to = MazeZ(end) - (ownB ? MazeHalfCar + 0.05f : 0f);
                    if (MazeMarkX(c, row) == '*')
                    {
                        // Завал: машина и рядом два столба спрессованных кузовов (4,1 м), их сносит взрыв
                        CreateJunkyardCar(carsRoot, new Vector3(MazeX(c), 0f, from + 2.15f), 87f, false, index++);
                        blocks.Add((new Vector3(MazeX(c), 0f, to - 2.05f), JunkMazeMap[(MazeRows - row) * 2 - 1][c * 3 - 1] == 'o' ? -2.7f : 3.2f));
                        continue;
                    }
                    FillMazeWall(carsRoot, rng, ref index, false, MazeX(c), from, to, row > 0 && !ownA, !ownB, blocked, marks, alarms);
                }
            return carsRoot.childCount;
        }

        private static float MazeEndX(int column, int row, float outward, out bool free)
        {
            free = false;
            float x = MazeX(column);
            if (column == 0 || column == MazeColumns) return x - outward * 0.2f; // до ограды
            bool below = MazeWallX(column, row - 1), above = MazeWallX(column, row);
            if (below && above) return x - outward * (MazeHalfCar + 0.05f); // упирается в стену вдоль Z
            free = !below && !above;
            return free ? x : x + outward * MazeHalfCar; // угол
        }

        /// <summary>Ставит машины бампер к бамперу от from до to: a вдоль стены, b поперёк, s штабелей, чтобы щели были уже четверти метра.</summary>
        private static void FillMazeWall(Transform root, System.Random rng, ref int index, bool alongX, float line, float from, float to,
            bool freeA, bool freeB, List<float> blocked, List<float> marks, List<Transform> alarms)
        {
            const float single = 4.26f, across = 1.93f, stack = 4.88f;
            float length = to - from, bestCost = float.MaxValue, stretch = 0f;
            int bestA = 0, bestB = 0, bestS = 0;
            bool wantStack = rng.NextDouble() < 0.4;
            for (int a = 0; a <= 60; a++)
                for (int b = 0; b <= 2; b++)
                    for (int s = 0; s <= 1; s++)
                    {
                        int n = a + b + s;
                        float slack = length - a * single - b * across - s * stack;
                        if (n == 0) continue;
                        float free = 0f; // свободный конец стены может быть чуть короче или длиннее
                        if (freeA || freeB) { free = Mathf.Clamp(slack, -1.2f, 0.7f); slack -= free; }
                        float gap = slack / (n + 1);
                        if (gap < -0.24f || gap > 0.13f) continue;
                        float cost = Mathf.Abs(gap) * 8f + b * 0.9f + Mathf.Abs(free) * 0.8f + (wantStack == (s == 1) ? 0f : 0.7f);
                        if (cost >= bestCost) continue;
                        bestCost = cost; bestA = a; bestB = b; bestS = s; stretch = free;
                    }
            if (bestCost == float.MaxValue)
                throw new System.InvalidOperationException("Лабиринт: машины не помещаются, длина " + length);

            int total = bestA + bestB + bestS;
            float used = bestA * single + bestB * across + bestS * stack;
            if (freeA && freeB) { from += stretch * 0.5f; to -= stretch * 0.5f; }
            else if (freeA) from += stretch;
            else if (freeB) to -= stretch;
            float step = (to - from - used) / (total + 1);

            // Порядок: машины поперёк — только там, где к стене не подходит другая
            int[] order = null;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                order = Enumerable.Repeat(0, bestA).Concat(Enumerable.Repeat(1, bestB)).Concat(Enumerable.Repeat(2, bestS))
                    .OrderBy(_ => rng.Next()).ToArray();
                float p = from + step;
                bool good = true;
                foreach (int kind in order)
                {
                    float size = kind == 0 ? single : kind == 1 ? across : stack;
                    if (kind == 1 && blocked.Any(x => Mathf.Abs(x - p - size * 0.5f) < 2.1f)) good = false;
                    p += size + step;
                }
                if (good) break;
            }

            float at = from + step;
            var placed = new List<(float middle, int kind, Transform car)>();
            foreach (int kind in order)
            {
                float size = kind == 0 ? single : kind == 1 ? across : stack;
                float middle = at + size * 0.5f, side = line + ((float)rng.NextDouble() - 0.5f) * 0.2f;
                float angle = ((float)rng.NextDouble() - 0.5f) * (kind == 1 ? 8f : 4f) + (alongX == (kind != 1) ? 0f : 90f);
                Transform car = null;
                for (int attempt = 0; attempt < 6; attempt++) // соседние машины разного цвета
                {
                    if (car) Object.DestroyImmediate(car.gameObject);
                    CreateJunkyardCar(root, alongX ? new Vector3(middle, 0f, side) : new Vector3(side, 0f, middle), angle, kind == 2, index++);
                    car = root.GetChild(root.childCount - 1);
                    if (placed.Count == 0 || placed[placed.Count - 1].car.GetChild(0).name != car.GetChild(0).name) break;
                }
                placed.Add((middle, kind, car));
                at += size + step;
            }
            foreach (float mark in marks)
                alarms.Add(placed.Where(p => p.kind == 0).OrderBy(p => Mathf.Abs(p.middle - mark)).First().car);
        }

        /// <summary>Четыре спрессованных кузова: два столба по два. Общий родитель, чтобы взрыв убирал их разом.</summary>
        private static Transform CreateMazeBlock(Transform parent, string name, Vector3 position)
        {
            var block = new GameObject(name).transform;
            block.SetParent(parent, false);
            block.localPosition = position;
            string[] bales = { "Bale_A", "Bale_B", "Bale_C", "Bale_A" };
            for (int i = 0; i < 4; i++)
            {
                var at = new Vector3(i == 3 ? 0.15f : 0f, i < 2 ? 0f : 1.2f, (i % 2 == 0 ? -1.02f : 1.02f) * (i < 2 ? 1f : 0.98f));
                var model = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(CrushedCarFolder + bales[i] + ".prefab"), block);
                model.transform.localPosition = at;
                model.transform.localRotation = Quaternion.Euler(0f, 90f * i, 0f);
                var box = block.gameObject.AddComponent<BoxCollider>();
                box.center = at + Vector3.up * 0.6f;
                box.size = new Vector3(2f, 1.2f, 2f);
            }
            return block;
        }

        /// <summary>Тупики карты: место ящика в глубине, подальше от стены, которая ближе к камере.</summary>
        private static List<(Vector3 spot, bool reward)> JunkMazeCrateSpots()
        {
            var spots = new List<(Vector3, bool)>();
            for (int row = 0; row < MazeRows; row++)
                for (int c = 0; c < MazeColumns; c++)
                {
                    char mark = MazeMarkCell(c, row);
                    if (mark != 'x' && mark != 'X') continue;
                    bool west = c > 0 && !MazeWallX(c, row), east = c < MazeColumns - 1 && !MazeWallX(c + 1, row);
                    bool south = row > 0 && !MazeWallZ(c, row);
                    float dx = west ? 2.6f : east ? -1.6f : 1.8f, dz = south ? 2.6f : west || east ? 1.6f : -1.6f;
                    if (MazeMarkX(c, row) == '*' || MazeMarkX(c + 1, row) == '*') // рядом завал: ящик в стороне от взрыва и прохода
                    {
                        dx = MazeMarkX(c, row) == '*' ? 1.8f : -1.6f;
                        dz = -1.6f;
                    }
                    spots.Add((MazeCentre(c, row) + new Vector3(dx, 0f, dz), mark == 'X'));
                }
            return spots;
        }

        /// <summary>Низкие укрытия из покрышек у стен проходов: проход рядом остаётся шире пяти метров.</summary>
        private static List<Vector3> JunkMazeTireSpots(int count, List<Vector3> busy)
        {
            var rng = new System.Random(4110);
            var spots = new List<Vector3>();
            for (int guard = 0; spots.Count < count && guard < 5000; guard++)
            {
                int c = rng.Next(MazeColumns), row = rng.Next(MazeRows);
                Vector3 p = MazeCentre(c, row) + new Vector3(rng.Next(2) == 0 ? 2.7f : -2.7f, 0f, rng.Next(2) == 0 ? 2.7f : -2.7f);
                if (busy.Any(q => (q - p).sqrMagnitude < 36f) || spots.Any(q => (q - p).sqrMagnitude < 200f)) continue;
                spots.Add(p);
            }
            return spots;
        }
    }
}
