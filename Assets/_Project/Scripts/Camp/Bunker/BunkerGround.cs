using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static SurvivalLife.Camp.BunkerSize;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Всё, что вокруг комнат бункера: порода, перекрытия, стены с проёмами, шахта лифта и раскопки. Строится в игре по сетке
    /// <see cref="BunkerGrid"/> тремя сетками, поэтому любую клетку можно выкопать. Порода чуть глубже бетона: где он есть, её не видно.
    /// </summary>
    public class BunkerGround : MonoBehaviour
    {
        private const float Behind = 0.05f, CaveH = 3.1f, CaveD = 3.4f, ShaftBack = 3f, Margin = 30f;

        private Mesh rock, concrete, plain;
        private readonly List<GameObject> things = new List<GameObject>();
        private readonly List<Rect> hollow = new List<Rect>();

        private void OnDestroy()
        {
            Destroy(rock);
            Destroy(concrete);
            Destroy(plain);
        }

        public void Rebuild(BunkerGrid grid)
        {
            if (rock == null)
            {
                rock = Part("Rock", grid.Kit.rock);
                concrete = Part("Concrete", grid.Kit.concrete);
                plain = Part("Shaft", grid.Kit.plain);
            }
            foreach (GameObject thing in things)
            {
                Destroy(thing);
            }
            things.Clear();
            hollow.Clear();
            hollow.Add(Rect.MinMaxRect(-LiftHalf, Y(grid.Depth), LiftHalf, 1f));
            if (grid.Pit > 0f)
            {
                hollow.Add(Rect.MinMaxRect(-LiftHalf, Y(grid.Depth) - grid.PitDrop, LiftHalf, Y(grid.Depth)));
            }
            foreach (BunkerCell cell in grid.Cells)
            {
                if (!cell.Rock)
                {
                    hollow.Add(new Rect(X(cell.place) - Half, Y(cell.floor), RoomW, RoomH));
                }
            }

            var stone = new BunkerMesh { Tile = 7f, Light = RockLight };
            var frame = new BunkerMesh { Tile = 5f, Cell = 1f, Light = CutLight };
            var steel = new BunkerMesh { Tile = 5f };
            Earth(grid, stone);
            Slabs(grid, frame);
            Walls(grid, frame);
            Shaft(grid, steel);
            if (grid.Pit > 0f)
            {
                Pit(grid, stone, steel);
            }
            foreach (BunkerCell cell in grid.Cells)
            {
                if (cell.Digging && grid.EntryOf(cell) >= 0)
                {
                    Cave(grid, cell, stone, frame, steel);
                }
            }
            stone.Fill(rock);
            frame.Fill(concrete);
            steel.Fill(plain);
        }

        private Mesh Part(string title, Material material)
        {
            var go = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = title };
            mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.GetComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.Off;
            return mesh;
        }

        private static Color Rgb(float r, float g, float b) => new Color(r, g, b);
        private static Color Soil => Rgb(1f, 0.90f, 0.78f);
        private static float Noise(float x, float y) => Mathf.PerlinNoise(x + 91.3f, y + 57.1f) * 2f - 1f;

        // ---------- Порода ----------

        /// <summary>Слои земли; светлее у комнат и у поверхности, в глубине темнота.</summary>
        private Color RockLight(Vector3 p, Vector3 n)
        {
            float near = Mathf.Max(0f, -p.y - 1f);
            foreach (Rect r in hollow)
            {
                float x = Mathf.Max(r.xMin - p.x, p.x - r.xMax, 0f), y = Mathf.Max(r.yMin - p.y, p.y - r.yMax, 0f);
                near = Mathf.Min(near, Mathf.Sqrt(x * x + y * y));
            }
            float layer = 1.10f + 0.20f * Mathf.Sin(p.y * 1.7f + Mathf.Sin(p.x * 0.21f) * 1.3f) + 0.14f * Noise(p.x * 0.45f, p.y * 0.8f);
            float side = n.z < -0.9f ? 1f : Mathf.Clamp(0.95f + n.y * 0.35f - n.x * 0.15f, 0.6f, 1.3f); // грани камней
            return Color.white * (layer * side * Mathf.Lerp(0.95f, 0.30f, Mathf.Clamp01(near / 11f)));
        }

        private static void Earth(BunkerGrid grid, BunkerMesh s)
        {
            float far = Reach + Margin, bottom = Y(Floors) - Slab;
            void Front(float x0, float y0, float x1, float y1, float cell)
            {
                s.Cell = cell;
                s.Panel(new Vector3(x0, y0, Behind), Vector3.right * (x1 - x0), Vector3.up * (y1 - y0), Vector3.back, Soil);
            }
            Front(-far, bottom, -Reach, 0f, 2f);
            Front(Reach, bottom, far, 0f, 2f);
            Front(-far, bottom - Margin, far, bottom, 2.5f);
            for (int floor = 1; floor <= Floors + 1; floor++)
            {
                // Полоса над этажом: сверху её закроет перекрытие, если рядом есть комната
                float y = floor > Floors ? bottom : Y(floor) + RoomH;
                bool shaft = floor <= grid.Depth;
                if (floor <= Floors)
                {
                    Front(-Reach, y, -LiftHalf, y + Slab, 1f);
                    Front(LiftHalf, y, Reach, y + Slab, 1f);
                    if (!shaft)
                    {
                        bool pit = floor == grid.Depth + 1 && grid.Pit > 0f; // здесь копают: порода осталась только под дном
                        if (!pit)
                        {
                            Front(-LiftHalf, y, LiftHalf, floor == grid.Depth + 1 ? y + Slab - 0.02f : y + Slab, 1f);
                        }
                        Front(-LiftHalf, Y(floor), LiftHalf, pit ? Y(grid.Depth) - grid.PitDrop : y, 1f);
                    }
                    for (int place = 1; place <= Places; place++)
                    {
                        if (grid.Cell(floor, place).Rock)
                        {
                            Front(X(place) - Half, Y(floor), X(place) + Half, y, 1f);
                            Stones(s, floor, place);
                        }
                    }
                    for (int side = 0; side <= Places + 1; side++)
                    {
                        if (!grid.IsDoor(floor, side))
                        {
                            Front(WallX(side), Y(floor), WallX(side) + Wall, y, 1f);
                        }
                    }
                }
            }
            s.Cell = 1f;
            Front(-Reach, bottom, Reach, bottom + Slab, 1f);
        }

        /// <summary>Камни в породе: у каждой клетки свои и всегда те же самые.</summary>
        private static void Stones(BunkerMesh s, int floor, int place)
        {
            var dice = new System.Random(floor * 31 + place * 7);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            for (int i = 0; i < 4; i++)
            {
                var at = new Vector3(X(place) + R(-3.5f, 3.5f), Y(floor) + R(0.2f, 3.2f), Behind);
                float w = R(0.22f, 0.75f), h = w * R(0.5f, 0.8f), spin = R(0f, 6f);
                Color tint = Color.Lerp(Rgb(0.95f, 0.88f, 0.80f), Rgb(1.25f, 1.20f, 1.12f), R(0f, 1f));
                var ring = new Vector3[7];
                var top = new Vector3[7];
                for (int k = 0; k < 7; k++)
                {
                    float a = spin + k * Mathf.PI * 2f / 7f, r = R(0.8f, 1.1f);
                    ring[k] = at + new Vector3(Mathf.Cos(a) * w * r, Mathf.Sin(a) * h * r, 0f);
                    top[k] = at + new Vector3(Mathf.Cos(a) * w * r * 0.6f, Mathf.Sin(a) * h * r * 0.6f, -w * 0.35f);
                }
                for (int k = 0; k < 7; k++)
                {
                    int next = (k + 1) % 7;
                    s.Facet(ring[k], ring[next], top[next], top[k], ring[k] - at + Vector3.back * 0.1f, tint);
                    s.Facet(top[k], top[next], at + Vector3.back * w * 0.4f, Vector3.back, tint);
                }
            }
        }

        // ---------- Бетон ----------

        /// <summary>Срез перекрытий и стен светлее породы, как на чертеже.</summary>
        private static Color CutLight(Vector3 p, Vector3 n) =>
            Color.white * (n.y > 0.5f ? 1.7f : n.y < -0.5f ? 0.7f : Mathf.Abs(n.x) > 0.5f ? 1.1f : 1.75f);

        private static Color Cut => Rgb(0.58f, 0.57f, 0.54f);

        private static void Slabs(BunkerGrid grid, BunkerMesh s)
        {
            for (int level = 0; level <= Floors; level++) // перекрытие под этажом level, нулевое — крыша
            {
                for (int place = 1; place <= Places; place++)
                {
                    bool floor = level > 0 && grid.IsOpen(level, place);
                    if (!floor && !(level < Floors && grid.IsOpen(level + 1, place)))
                    {
                        continue;
                    }
                    float x0 = X(place) - Half - Wall, x1 = X(place) + Half + Wall, y = Y(level);
                    s.Panel(new Vector3(x0, y - Slab, 0f), Vector3.right * (x1 - x0), Vector3.up * Slab, Vector3.back, Cut);
                    if (floor)
                    {
                        s.Box(new Vector3(x0, y - 0.07f, -0.05f), new Vector3(x1, y, 0.02f), Rgb(0.34f, 0.33f, 0.32f));
                    }
                }
            }
        }

        private static void Walls(BunkerGrid grid, BunkerMesh s)
        {
            Color frame = Rgb(0.86f, 0.62f, 0.18f), iron = Rgb(0.34f, 0.34f, 0.34f);
            for (int floor = 1; floor <= Floors; floor++)
            {
                for (int side = 0; side <= Places + 1; side++)
                {
                    int left = LeftOf(side), right = RightOf(side);
                    if (!(left >= 0 && grid.IsOpen(floor, left)) && !(right >= 0 && grid.IsOpen(floor, right)) || grid.IsJoined(floor, side))
                    {
                        continue;
                    }
                    float a = WallX(side), y = Y(floor);
                    bool door = grid.IsDoor(floor, side);
                    float bottom = door ? DoorH : 0f;
                    s.Panel(new Vector3(a, y + bottom, 0f), Vector3.right * Wall, Vector3.up * (RoomH - bottom), Vector3.back, Cut);
                    if (left == 0 || right == 0) // со стороны шахты
                    {
                        s.Panel(new Vector3(right == 0 ? a + Wall : a, y + bottom, 0f), Vector3.forward * ShaftBack, Vector3.up * (Storey - bottom), right == 0 ? Vector3.right : Vector3.left, Cut * 1.1f);
                    }
                    if (!door)
                    {
                        continue;
                    }
                    s.Panel(new Vector3(a, y, 0f), Vector3.right * Wall, Vector3.forward * DoorZ, Vector3.up, Cut * 0.8f);
                    s.Panel(new Vector3(a, y + DoorH, 0f), Vector3.right * Wall, Vector3.forward * DoorZ, Vector3.down, Cut);
                    s.Panel(new Vector3(a, y, DoorZ), Vector3.right * Wall, Vector3.up * DoorH, Vector3.back, Cut * 0.62f);
                    s.Box(new Vector3(a - 0.04f, y + DoorH - 0.12f, -0.04f), new Vector3(a + Wall + 0.04f, y + DoorH, DoorZ), frame);
                    s.Box(new Vector3(a - 0.04f, y, DoorZ - 0.10f), new Vector3(a + Wall + 0.04f, y + DoorH, DoorZ + 0.01f), iron);
                    foreach (float x in new[] { a - 0.05f, a + Wall - 0.07f })
                    {
                        s.Box(new Vector3(x, y, DoorZ - 0.13f), new Vector3(x + 0.12f, y + DoorH, DoorZ), frame);
                    }
                }
            }
        }

        // ---------- Шахта ----------

        /// <summary>Задняя стена, направляющие, лестница и номера этажей.</summary>
        private static void Shaft(BunkerGrid grid, BunkerMesh s)
        {
            int floors = grid.Depth;
            float bottom = Y(floors) - Slab;
            s.Light = (p, n) =>
            {
                float lamp = 0f;
                for (int f = 1; f <= floors; f++)
                {
                    lamp += 0.75f / (1f + Mathf.Pow((p.y - Y(f) - 2.9f) / 1.3f, 2f));
                }
                return Color.Lerp(Rgb(0.14f, 0.16f, 0.19f), Rgb(0.72f, 0.66f, 0.56f), Mathf.Clamp01(lamp)) * (Mathf.Abs(n.x) > 0.5f ? 0.8f : 1f);
            };
            Color wall = Rgb(0.44f, 0.46f, 0.47f), steel = Rgb(0.26f, 0.28f, 0.30f), yellow = Rgb(0.94f, 0.70f, 0.20f);
            s.Panel(new Vector3(-LiftHalf, bottom + Slab - 0.22f, ShaftBack), Vector3.right * LiftHalf * 2f, Vector3.up * (-bottom - Slab + 1.22f), Vector3.back, wall);
            bool open = grid.Pit > 0f; // под шахтой копают: вместо дна балки и люк спереди
            s.Box(new Vector3(-LiftHalf, open ? bottom + Slab - 0.40f : bottom, open ? 0.35f : 0f), new Vector3(LiftHalf, bottom + Slab - 0.22f, ShaftBack), open ? Rgb(0.46f, 0.33f, 0.20f) : Rgb(0.50f, 0.50f, 0.48f));
            for (int f = 1; f <= floors; f++) // служебная лестница перед кабиной: по ней спускаются копать
            {
                float low = f < floors ? Y(f + 1) : open ? Y(f) - grid.PitDrop : 0f;
                float x = grid.LadderAt(f) * 1.2f;
                if (low >= 0f || x == 0f)
                {
                    continue;
                }
                foreach (float side in new[] { -0.20f, 0.17f })
                {
                    s.Box(new Vector3(x + side, low, 0.15f), new Vector3(x + side + 0.035f, Y(f) + 0.35f, 0.19f), yellow * 0.8f);
                }
                for (float y = low + 0.25f; y < Y(f) + 0.3f; y += 0.32f)
                {
                    s.Box(new Vector3(x - 0.18f, y, 0.16f), new Vector3(x + 0.18f, y + 0.035f, 0.185f), yellow * 0.7f);
                }
            }
            foreach (float x in new[] { -1.34f, 1.22f })
            {
                s.Box(new Vector3(x, bottom + Slab, ShaftBack - 0.16f), new Vector3(x + 0.12f, 0.9f, ShaftBack - 0.02f), steel);
            }
            for (float y = bottom + Slab + 0.2f; y < 0.6f; y += 0.9f)
            {
                s.Box(new Vector3(-1.34f, y, ShaftBack - 0.10f), new Vector3(1.34f, y + 0.08f, ShaftBack - 0.03f), steel);
            }
            for (int f = 1; f <= floors; f++) // номер над кабиной: чёрточка и цифра
            {
                float y = Y(f) + 3.28f, x = 0.02f;
                void Bar(float x0, float y0, float x1, float y1) => s.Box(new Vector3(x + x0, y + y0, ShaftBack - 0.22f), new Vector3(x + x1, y + y1, ShaftBack - 0.17f), yellow);
                Bar(-0.42f, 0.24f, -0.16f, 0.31f);
                foreach (char part in Digit(f))
                {
                    switch (part)
                    {
                        case 'a': Bar(0f, 0.50f, 0.30f, 0.57f); break;
                        case 'b': Bar(0.23f, 0.27f, 0.30f, 0.57f); break;
                        case 'c': Bar(0.23f, 0f, 0.30f, 0.30f); break;
                        case 'd': Bar(0f, 0f, 0.30f, 0.07f); break;
                        case 'e': Bar(0f, 0f, 0.07f, 0.30f); break;
                        case 'f': Bar(0f, 0.27f, 0.07f, 0.57f); break;
                        case 'g': Bar(0f, 0.25f, 0.30f, 0.32f); break;
                    }
                }
            }
        }

        private static string Digit(int number) => number switch { 1 => "bc", 2 => "abged", 3 => "abgcd", 4 => "fgbc", _ => "afgcd" };

        // ---------- Раскопка ----------

        /// <summary>Забой: ход от двери вглубь клетки, рваный край, подпорки, лампа и обломки. Длина растёт вместе с долей готового.</summary>
        private void Cave(BunkerGrid grid, BunkerCell cell, BunkerMesh stone, BunkerMesh frame, BunkerMesh steel)
        {
            bool right = grid.EntryOnRight(cell);
            float way = right ? -1f : 1f, door = X(cell.place) - way * Half, floor = Y(cell.floor), deep = BunkerGrid.FaceOf(cell);
            float seed = cell.floor * 13f + cell.place * 5f;
            Vector3 World(float t, float y, float z) => new Vector3(door + way * t, floor + y, z);
            float Edge(float y, float z) => Mathf.Clamp(deep + 0.55f * Noise(y * 0.9f + seed, z * 0.9f + cell.dug * 2f) - 0.25f * z / CaveD, 0.5f, RoomW - 0.1f);
            Vector3 Rough(float t, float y, float z)
            {
                float up = y < 0.05f ? 0.04f : 0.22f, back = z < 0.05f ? 0f : 0.26f;
                return World(t, y + up * Noise(t * 1.1f + seed, z * 1.3f), z + back * Noise(t * 1.2f, y * 1.2f + seed));
            }

            System.Func<Vector3, Vector3, Color> outside = stone.Light;
            Vector3 lamp = World(Mathf.Min(1.5f, deep * 0.6f), 2.55f, 1.5f);
            Color warm = Rgb(1f, 0.80f, 0.55f);
            stone.Light = (p, n) =>
            {
                Vector3 to = lamp - p;
                float away = to.magnitude;
                return warm * (0.22f + 2.1f * (0.3f + 0.7f * Mathf.Clamp01(Vector3.Dot(n, to / Mathf.Max(0.01f, away)))) / (1f + away * away / 4.5f));
            };
            var ring = new List<Vector2>(); // z, y: пол, задняя стена, потолок
            const int parts = 5;
            for (int i = 0; i <= parts; i++) ring.Add(new Vector2(CaveD * i / parts, 0f));
            for (int i = 1; i <= parts; i++) ring.Add(new Vector2(CaveD, CaveH * i / parts));
            for (int i = 1; i <= parts; i++) ring.Add(new Vector2(CaveD * (parts - i) / parts, CaveH));
            int steps = Mathf.Max(2, Mathf.CeilToInt(deep / 0.7f));
            Vector3 At(int k, Vector2 u) => Rough(Edge(u.y, u.x) * k / steps, u.y, u.x);
            for (int k = 0; k < steps; k++)
            {
                for (int i = 0; i + 1 < ring.Count; i++)
                {
                    Vector3 a = At(k, ring[i]), c = At(k + 1, ring[i + 1]);
                    stone.Facet(a, At(k, ring[i + 1]), c, At(k + 1, ring[i]), World(deep * 0.5f, CaveH * 0.5f, 0.8f) - (a + c) * 0.5f, Soil);
                }
            }
            for (int i = 0; i < parts; i++) // сам забой
            {
                for (int j = 0; j < parts; j++)
                {
                    Vector2 U(int z, int y) => new Vector2(CaveD * z / parts, CaveH * y / parts);
                    stone.Facet(At(steps, U(i, j)), At(steps, U(i + 1, j)), At(steps, U(i + 1, j + 1)), At(steps, U(i, j + 1)), Vector3.right * -way + Vector3.back * 0.5f, Soil);
                }
            }
            stone.Light = outside;
            for (int j = 0; j < parts; j++) // порода спереди, которую ещё не сняли
            {
                Vector3 low = At(steps, new Vector2(0f, CaveH * j / parts)), high = At(steps, new Vector2(0f, CaveH * (j + 1) / parts));
                Skin(stone, low, new Vector3(door + way * RoomW, low.y, 0f), new Vector3(door + way * RoomW, high.y, 0f), high);
            }
            for (int k = 0; k < steps; k++)
            {
                Vector3 a = At(k, new Vector2(0f, CaveH)), b = At(k + 1, new Vector2(0f, CaveH));
                Skin(stone, a, b, new Vector3(b.x, floor + RoomH, 0f), new Vector3(a.x, floor + RoomH, 0f));
            }
            Vector3 top = At(steps, new Vector2(0f, CaveH));
            Skin(stone, top, new Vector3(door + way * RoomW, top.y, 0f), new Vector3(door + way * RoomW, floor + RoomH, 0f), new Vector3(top.x, floor + RoomH, 0f));

            // Стена комнаты со стороны забоя: над проёмом и за ним
            Vector3 face = Vector3.right * way, wallAt = World(0.01f, 0f, 0f);
            frame.Panel(wallAt + Vector3.up * DoorH, Vector3.forward * DoorZ, Vector3.up * (RoomH - DoorH), face, Cut * 0.8f);
            frame.Panel(wallAt + Vector3.forward * DoorZ, Vector3.forward * (CaveD + 0.4f - DoorZ), Vector3.up * RoomH, face, Cut * 0.8f);

            Color wood = Rgb(0.40f, 0.29f, 0.19f);
            System.Func<Vector3, Vector3, Color> shaft = steel.Light;
            steel.Light = (p, n) => warm * (0.45f + 1.2f / (1f + (lamp - p).sqrMagnitude / 3f));
            for (float t = 0.7f; t < deep - 0.5f; t += 2.2f)
            {
                void Beam(float y0, float z0, float y1, float z1)
                {
                    Vector3 a = World(t - 0.1f, y0, z0), b = World(t + 0.1f, y1, z1);
                    steel.Box(Vector3.Min(a, b), Vector3.Max(a, b), wood);
                }
                Beam(0f, 0.25f, 2.75f, 0.45f);
                Beam(0f, 2.75f, 2.75f, 2.95f);
                Beam(2.72f, 0.1f, 2.94f, 3.1f);
            }
            steel.Light = (p, n) => Color.white;
            steel.Box(lamp - new Vector3(0.012f, 0f, 0.012f), lamp + new Vector3(0.012f, 0.35f, 0.012f), Rgb(0.1f, 0.1f, 0.1f));
            steel.Box(lamp - new Vector3(0.08f, 0.2f, 0.08f), lamp + new Vector3(0.08f, 0f, 0.08f), Rgb(1f, 0.86f, 0.60f) * 1.8f);
            steel.Light = shaft;

            if (deep > 2.6f)
            {
                Thing(grid.Kit.rubble, World(deep - 1.0f, 0f, 2.0f), right ? 250f : 110f, 0.42f);
            }
            if (deep > 4.2f)
            {
                Thing(grid.Kit.cart, World(deep - 2.9f, 0f, 2.1f), right ? 75f : 105f, 0.85f);
            }
        }

        /// <summary>Раскопка под шахтой: рваный колодец, распорки и лампа; дно опускается вместе с долей готового.</summary>
        private static void Pit(BunkerGrid grid, BunkerMesh stone, BunkerMesh steel)
        {
            float top = Y(grid.Depth) - Slab + 0.30f, low = Y(grid.Depth) - grid.PitDrop, high = top - low;
            Vector3 lamp = new Vector3(-grid.LadderSide * 0.55f, top - 0.45f, 1.3f);
            Color warm = Rgb(1f, 0.80f, 0.55f);
            System.Func<Vector3, Vector3, Color> outside = stone.Light;
            stone.Light = (p, n) =>
            {
                Vector3 to = lamp - p;
                float away = to.magnitude;
                return warm * (0.24f + 2.0f * (0.3f + 0.7f * Mathf.Clamp01(Vector3.Dot(n, to / Mathf.Max(0.01f, away)))) / (1f + away * away / 4.5f));
            };
            // Кольцо по высоте: левая стена, задняя, правая
            var ring = new List<Vector2>();
            for (int i = 0; i <= 4; i++) ring.Add(new Vector2(-LiftHalf, CaveD * i / 4f));
            for (int i = 1; i <= 4; i++) ring.Add(new Vector2(-LiftHalf + LiftHalf * i / 2f, CaveD));
            for (int i = 1; i <= 4; i++) ring.Add(new Vector2(LiftHalf, CaveD * (4 - i) / 4f));
            int rows = Mathf.Max(2, Mathf.CeilToInt(high / 0.7f));
            Vector3 At(int row, Vector2 u)
            {
                float y = low + high * row / rows, rough = u.y < 0.05f ? 0.06f : 0.20f;
                return new Vector3(u.x + rough * Noise(y * 1.1f, u.y * 1.3f + u.x), y, u.y + (u.y < 0.05f ? 0f : 0.18f * Noise(u.x * 1.2f, y * 1.2f)));
            }
            var middle = new Vector3(0f, (top + low) * 0.5f, 1f);
            for (int row = 0; row < rows; row++)
            {
                for (int i = 0; i + 1 < ring.Count; i++)
                {
                    Vector3 a = At(row, ring[i]), c = At(row + 1, ring[i + 1]);
                    stone.Facet(a, At(row, ring[i + 1]), c, At(row + 1, ring[i]), middle - (a + c) * 0.5f, Soil);
                }
            }
            for (int i = 0; i < 4; i++) // дно
            {
                for (int k = 0; k < 4; k++)
                {
                    Vector3 P(int x, int z) => new Vector3(-LiftHalf - 0.05f + (LiftHalf * 2f + 0.1f) * x / 4f, low + (z == 0 ? 0f : 0.05f * Noise(x * 1.7f, z * 1.9f + low)), (CaveD + 0.2f) * z / 4f);
                    stone.Facet(P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1), Vector3.up, Soil);
                }
            }
            stone.Light = outside;

            System.Func<Vector3, Vector3, Color> shaft = steel.Light;
            Color wood = Rgb(0.40f, 0.29f, 0.19f);
            steel.Light = (p, n) => warm * (0.45f + 1.2f / (1f + (lamp - p).sqrMagnitude / 3f));
            for (float y = top - 0.25f; y > low + 1.9f; y -= 1.3f) // распорки у задней стены
            {
                steel.Box(new Vector3(-LiftHalf, y - 0.18f, 2.75f), new Vector3(LiftHalf, y, 2.95f), wood);
            }
            foreach (float x in new[] { -LiftHalf + 0.02f, LiftHalf - 0.20f })
            {
                steel.Box(new Vector3(x, low, 2.70f), new Vector3(x + 0.18f, top, 2.90f), wood);
            }
            steel.Light = (p, n) => Color.white;
            steel.Box(lamp + new Vector3(-0.012f, 0f, -0.012f), new Vector3(lamp.x + 0.012f, top, lamp.z + 0.012f), Rgb(0.1f, 0.1f, 0.1f));
            steel.Box(lamp - new Vector3(0.08f, 0.2f, 0.08f), lamp + new Vector3(0.08f, 0f, 0.08f), Rgb(1f, 0.86f, 0.60f) * 1.8f);
            steel.Light = shaft;
        }

        private static void Skin(BunkerMesh s, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => s.Facet(a, b, c, d, Vector3.back, Soil);

        private void Thing(GameObject prefab, Vector3 at, float yaw, float scale)
        {
            if (prefab == null)
            {
                return;
            }
            GameObject go = Instantiate(prefab, transform);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            things.Add(go);
        }
    }
}
