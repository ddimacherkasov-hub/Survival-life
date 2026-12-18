using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Хозяйственные постройки: Дровяник, Огород, Колодец, Лазарет, Генератор, Радиовышка, Палатка, Тир, Грузовик.
    /// Размеры — в метрах, примерно под участок (маленький 4×4, большой 8×6, у ограды 3×1.5, гараж 7×3.6).
    /// </summary>
    public static partial class ProceduralBuildings
    {
        /// <summary>Односкатная крыша из разноцветных досок с зазорами и неровным краем.</summary>
        private static void PlankRoof(Kit k, float x0, float x1, float zBack, float zFront, float yBack, float yFront, int seed)
        {
            int[] mats = { Wood, Deck, Barn, Paint, Wood, Barn, Deck };
            int n = Mathf.Max(3, Mathf.RoundToInt((x1 - x0) / 0.43f));
            float pw = (x1 - x0) / n;
            for (int i = 0; i < n; i++)
            {
                float a = x0 + i * pw + 0.015f, b = a + pw - 0.03f;
                float dz = ((i * 37 + seed) % 5 - 2) * 0.035f, dy = (i % 2) * 0.015f;
                ShedRoof(k, a, b, zBack + dz * 0.5f, zFront + dz, yBack + dy, yFront + dy, mats[(i * 5 + seed) % mats.Length], 0.06f);
            }
        }

        // ---------- Дровяник ----------

        /// <summary>1 — навес с поленницей, колода с топором, куча чурбаков. 2 — навес шире, козлы, тачка с дровами.</summary>
        private static Kit Woodpile(int level)
        {
            var k = new Kit();
            var rnd = new System.Random(21);
            float hw = level >= 2 ? 2.2f : 1.6f;
            const float zb = -1.2f, zf = 0.6f;
            // Крыша из разноцветных досок; передний край короче — поленницу видно с камеры
            foreach (float x in level >= 2 ? new[] { -hw, 0f, hw } : new[] { -hw, hw })
            {
                Post(k, new Vector3(x, 0f, zb), 2.4f);
                Post(k, new Vector3(x, 0f, zf - 0.25f), 2.0f);
            }
            PlankRoof(k, -hw - 0.3f, hw + 0.3f, zb - 0.3f, zf - 0.1f, 2.45f, 2.0f, level);
            k.Box(Wood, new Vector3(0f, 2.33f, zb), new Vector3(hw * 2f + 0.2f, 0.14f, 0.12f));
            k.Box(Wood, new Vector3(0f, 1.93f, zf - 0.25f), new Vector3(hw * 2f + 0.2f, 0.14f, 0.12f));
            k.Box(Barn, new Vector3(0f, 1.1f, zb - 0.05f), new Vector3(hw * 2f, 2.2f, 0.06f));
            // Спина: раскосы крест-накрест, пила и моток верёвки на гвоздях, брёвна вдоль стены
            foreach (float sx in new[] { -1f, 1f })
            {
                float a = Mathf.Atan2(2.0f, hw) * Mathf.Rad2Deg;
                k.Box(Wood, new Vector3(sx * hw / 2f, 1.1f, zb - 0.1f), new Vector3(Mathf.Sqrt(hw * hw + 4f), 0.1f, 0.05f),
                    Quaternion.Euler(0f, 0f, sx * a));
            }
            k.Box(Wood, new Vector3(0f, 1.1f, zb - 0.11f), new Vector3(hw * 2f, 0.1f, 0.05f));
            Vector3 saw = new Vector3(-hw * 0.5f, 1.65f, zb - 0.14f);
            k.Box(Metal, saw, new Vector3(0.9f, 0.1f, 0.02f));
            k.Box(Wood, saw + new Vector3(0f, 0.17f, 0f), new Vector3(0.9f, 0.04f, 0.03f));
            foreach (float sx in new[] { -1f, 1f })
            {
                k.Box(Wood, saw + new Vector3(sx * 0.44f, 0.08f, 0f), new Vector3(0.05f, 0.3f, 0.03f));
            }
            k.Ring(Rope, new Vector3(hw * 0.5f, 1.55f, zb - 0.16f), Quaternion.LookRotation(Vector3.back), 0.2f, 0.035f, 12);
            k.Ring(Rope, new Vector3(hw * 0.5f + 0.04f, 1.5f, zb - 0.19f), Quaternion.LookRotation(Vector3.back), 0.17f, 0.03f, 12);
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = new Vector3(-hw + 0.1f + i * 0.2f, 0.12f + (i == 2 ? 0.2f : 0f), zb - 0.3f + (i == 2 ? 0.1f : -i * 0.12f));
                k.Tube(Wood, a, a + Vector3.right * (hw * 1.3f), 0.12f, 0.11f, 7);
            }

            // Поленница: торцы смотрят во двор
            int rows = 8;
            for (int r = 0; r < rows; r++)
            {
                float y = 0.12f + r * 0.2f;
                for (float x = -hw + 0.2f + (r % 2) * 0.11f; x < hw - 0.15f; x += 0.22f)
                {
                    float zj = (float)rnd.NextDouble() * 0.12f;
                    float rr = 0.08f + (float)rnd.NextDouble() * 0.04f;
                    Vector3 a = new Vector3(x, y, zb + 0.4f + zj), b = new Vector3(x, y, zb + 1.2f + zj);
                    k.Tube(Wood, a, b, rr, rr, 6);
                    k.Tube(CanvasTan, b, b + Vector3.forward * 0.01f, rr * 0.85f, rr * 0.85f, 6);
                }
            }
            // Колода с топором
            Vector3 block = new Vector3(hw - 0.3f, 0f, 1.6f);
            k.Tube(Wood, block, block + Vector3.up * 0.5f, 0.28f, 0.26f, 10);
            k.Tube(CanvasTan, block + Vector3.up * 0.5f, block + Vector3.up * 0.51f, 0.24f, 0.24f, 10);
            Vector3 axeHead = block + new Vector3(0.05f, 0.58f, 0f);
            k.Box(Metal, axeHead, new Vector3(0.22f, 0.12f, 0.04f), Quaternion.Euler(0f, 0f, -20f));
            k.Tube(Wood, axeHead, axeHead + new Vector3(-0.5f, 0.45f, 0.1f), 0.025f, 0.025f, 5);
            // Чурбаки и щепа
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = block + new Vector3(-0.8f + (float)rnd.NextDouble() * 1.4f, 0f, -0.4f + (float)rnd.NextDouble() * 0.9f);
                if (i % 2 == 0)
                {
                    k.Tube(Wood, p + Vector3.up * 0.1f, p + new Vector3(0.45f, 0.1f, 0.15f), 0.1f, 0.1f, 6);
                }
                else
                {
                    k.Box(CanvasTan, p + Vector3.up * 0.03f, new Vector3(0.25f, 0.05f, 0.08f), Yaw(i * 47f));
                }
            }
            // Куча брёвен сбоку
            Vector3 pile = new Vector3(-hw - 0.2f, 0f, 1.3f);
            for (int r = 0; r < 3; r++)
            {
                for (int i = 0; i < 3 - r; i++)
                {
                    Vector3 a = pile + new Vector3(-0.7f, 0.14f + r * 0.24f, (i - (2 - r) / 2f) * 0.27f);
                    k.Tube(Wood, a, a + Vector3.right * 1.5f, 0.13f, 0.13f, 7);
                }
            }
            if (level >= 2)
            {
                // Козлы с бревном
                Vector3 s = new Vector3(0.2f, 0f, 1.8f);
                foreach (float x in new[] { -0.45f, 0.45f })
                {
                    k.Box(Wood, s + new Vector3(x, 0.38f, 0f), new Vector3(0.07f, 0.9f, 0.07f), Quaternion.Euler(25f, 0f, 0f));
                    k.Box(Wood, s + new Vector3(x, 0.38f, 0f), new Vector3(0.07f, 0.9f, 0.07f), Quaternion.Euler(-25f, 0f, 0f));
                }
                k.Tube(Wood, s + new Vector3(-0.8f, 0.72f, 0f), s + new Vector3(0.9f, 0.72f, 0f), 0.12f, 0.12f, 7);
                // Тачка с поленьями
                Vector3 wb = new Vector3(-1.1f, 0f, 2.1f);
                Quaternion t = Yaw(-20f);
                Tire(k, wb + t * new Vector3(0.55f, 0.2f, 0f), t * Vector3.forward, 0.2f, 0.1f);
                k.Box(Red, wb + t * new Vector3(0f, 0.45f, 0f), new Vector3(0.9f, 0.3f, 0.6f), t * Quaternion.Euler(0f, 0f, 6f));
                foreach (float z in new[] { -0.25f, 0.25f })
                {
                    k.Tube(Wood, wb + t * new Vector3(0.5f, 0.25f, z), wb + t * new Vector3(-0.9f, 0.5f, z), 0.025f, 0.025f, 5);
                    k.Box(Wood, wb + t * new Vector3(-0.2f, 0.15f, z), new Vector3(0.05f, 0.35f, 0.05f), t);
                }
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = wb + t * new Vector3(-0.3f, 0.66f + (i / 2) * 0.12f, -0.12f + (i % 2) * 0.22f);
                    k.Tube(Wood, a, a + t * new Vector3(0.6f, 0f, 0f), 0.06f, 0.06f, 6);
                }
                // Второй малый стеллаж со своей крышей
                float rx0 = hw + 0.6f, rx1 = hw + 1.8f, rzb = -0.9f, rzf = 0.3f;
                foreach (float x in new[] { rx0, rx1 })
                {
                    Post(k, new Vector3(x, 0f, rzb), 1.8f, 0.12f);
                    Post(k, new Vector3(x, 0f, rzf), 1.6f, 0.12f);
                }
                PlankRoof(k, rx0 - 0.2f, rx1 + 0.2f, rzb - 0.2f, rzf + 0.2f, 1.85f, 1.6f, 3);
                for (int r = 0; r < 6; r++)
                {
                    for (float x = rx0 + 0.15f + (r % 2) * 0.1f; x < rx1 - 0.1f; x += 0.21f)
                    {
                        float rr = 0.08f + (float)rnd.NextDouble() * 0.04f;
                        Vector3 a = new Vector3(x, 0.12f + r * 0.2f, rzb + 0.1f), b = new Vector3(x, 0.12f + r * 0.2f, rzf - 0.05f + (float)rnd.NextDouble() * 0.1f);
                        k.Tube(Wood, a, b, rr, rr, 6);
                        k.Tube(CanvasTan, b, b + Vector3.forward * 0.01f, rr * 0.85f, rr * 0.85f, 6);
                    }
                }
            }
            return k;
        }

        // ---------- Огород ----------

        /// <summary>1 — штакетник, две грядки с капустой, лейка. 2 — помидоры на кольях, бочка-дождевик.
        /// 3 — теплица, пугало, шланг.</summary>
        private static Kit Garden(int level)
        {
            var k = new Kit();
            const float hs = 1.75f;
            // Штакетник с калиткой спереди
            Vector3[] corners = { new(-hs, 0f, -hs), new(hs, 0f, -hs), new(hs, 0f, hs), new(-hs, 0f, hs) };
            for (int s = 0; s < 4; s++)
            {
                Vector3 a = corners[s], b = corners[(s + 1) % 4];
                Vector3 d = (b - a).normalized;
                float len = Vector3.Distance(a, b);
                Quaternion rot = Quaternion.LookRotation(d);
                Post(k, a, 0.95f, 0.1f);
                int pk = 0;
                for (float t = 0.12f; t < len - 0.06f; t += 0.17f)
                {
                    Vector3 p = a + d * t;
                    pk++;
                    if (s == 2 && Mathf.Abs(p.x) < 0.45f)
                    {
                        continue; // калитка
                    }
                    // 1 ур. — разнобойный: разная высота и ширина, часть досок покосилась
                    float hh = Hash(s * 31 + pk, 5), wh = Hash(s * 31 + pk, 9);
                    float h = level == 1 ? 0.6f + hh * 0.4f : 0.72f + Mathf.Sin(t * 13f) * 0.04f;
                    float pw = level == 1 ? 0.06f + wh * 0.06f : 0.09f;
                    Quaternion lean = rot * Quaternion.Euler(0f, 0f, level == 1 && hh > 0.88f ? (wh > 0.5f ? 12f : -10f) : 0f);
                    k.Box(Barn, p + lean * (Vector3.up * (h / 2f)), new Vector3(0.025f, h, pw), lean);
                    k.Box(Barn, p + lean * (Vector3.up * h), new Vector3(0.025f, pw * 0.72f, pw * 0.72f), lean * Quaternion.Euler(45f, 0f, 0f));
                }
                foreach (float y in new[] { 0.2f, 0.58f })
                {
                    if (s == 2)
                    {
                        k.Box(Wood, new Vector3((hs + 0.45f) / 2f, y, hs - 0.04f), new Vector3(hs - 0.45f, 0.06f, 0.04f));
                        k.Box(Wood, new Vector3(-(hs + 0.45f) / 2f, y, hs - 0.04f), new Vector3(hs - 0.45f, 0.06f, 0.04f));
                    }
                    else
                    {
                        k.Box(Wood, (a + b) / 2f + Vector3.up * y - Vector3.Cross(Vector3.up, d) * 0.04f, new Vector3(0.04f, 0.06f, len), rot);
                    }
                }
            }
            // Калитка открыта внутрь — не торчит за участок
            k.Box(Barn, new Vector3(0.45f, 0.4f, hs - 0.38f), new Vector3(0.06f, 0.7f, 0.75f));

            float bw = level == 1 ? 1.5f : 1.4f, bd = level == 1 ? 1.2f : 1.0f;
            float zBack = level == 1 ? -0.3f : -0.8f, zFront = 0.55f;

            void Bed(Vector3 c, int crop)
            {
                k.Box(Soil, c + Vector3.up * 0.17f, new Vector3(bw - 0.06f, 0.05f, bd - 0.06f));
                foreach (float sz in new[] { -1f, 1f })
                {
                    k.Box(Barn, c + new Vector3(0f, 0.11f, sz * bd / 2f), new Vector3(bw, 0.22f, 0.05f));
                }
                foreach (float sx in new[] { -1f, 1f })
                {
                    k.Box(Barn, c + new Vector3(sx * bw / 2f, 0.11f, 0f), new Vector3(0.05f, 0.22f, bd));
                }
                if (crop == 0)
                {
                    // Кочаны: шар + 4 отогнутых листа
                    for (int i = 0; i < 3; i++)
                    {
                        for (int j = 0; j < 2; j++)
                        {
                            Vector3 p = c + new Vector3((i - 1) * bw * 0.3f, 0.19f, (j - 0.5f) * bd * 0.45f);
                            k.Cylinder(Leaf, p, 0.14f, 0.16f, 9, 0.35f);
                            k.Cylinder(Leaf, p + Vector3.up * 0.1f, 0.09f, 0.1f, 7, 0.4f);
                            for (int l = 0; l < 4; l++)
                            {
                                Quaternion lr = Yaw(l * 90f + i * 20f + j * 35f);
                                k.Box(Leaf, p + lr * new Vector3(0f, 0.06f, 0.15f), new Vector3(0.14f, 0.02f, 0.12f), lr * Quaternion.Euler(-35f, 0f, 0f));
                            }
                        }
                    }
                }
                else
                {
                    // Помидоры на кольях: перекладина, кусты из листьев, круглые плоды
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 p = c + new Vector3(-0.42f + i * 0.42f, 0.19f, 0f);
                        k.Tube(Wood, p, p + Vector3.up * 1.15f, 0.025f, 0.025f, 4);
                        for (int l = 0; l < 6; l++)
                        {
                            Quaternion lr = Yaw(l * 60f + i * 25f);
                            k.Box(Leaf, p + Vector3.up * (0.25f + l * 0.13f) + lr * new Vector3(0f, 0f, 0.08f), new Vector3(0.16f, 0.12f, 0.16f), lr * Quaternion.Euler(15f, 0f, 10f));
                        }
                        for (int t = 0; t < 4; t++)
                        {
                            Vector3 fp = p + new Vector3((t % 2 - 0.5f) * 0.22f, 0.32f + t * 0.16f, ((t + 1) % 2 - 0.5f) * 0.2f);
                            k.Cylinder(Red, fp, 0.05f, 0.09f, 8, 0.45f);
                        }
                    }
                    k.Tube(Wood, c + new Vector3(-0.5f, 1.3f, 0f), c + new Vector3(0.5f, 1.3f, 0f), 0.025f, 0.025f, 4);
                }
            }

            Bed(new Vector3(0.8f, 0f, zBack), 0);
            if (level >= 3)
            {
                // Теплица: стекло на деревянном каркасе (стойки, перекладина, стропила)
                Vector3 g = new Vector3(-0.85f, 0f, -0.8f);
                const float gw = 1.6f, gd = 1.5f, gh = 1.3f, gr = 0.6f;
                k.Box(Soil, g + Vector3.up * 0.03f, new Vector3(gw - 0.1f, 0.05f, gd - 0.1f));
                foreach (float sz in new[] { -1f, 1f })
                {
                    k.Box(Glass, g + new Vector3(0f, gh / 2f, sz * gd / 2f), new Vector3(gw, gh, 0.02f));
                    for (int i = 0; i < 3; i++)
                    {
                        k.Box(Wood, g + new Vector3(-gw / 2f + gw * (i + 1) / 4f, gh / 2f, sz * (gd / 2f + 0.02f)), new Vector3(0.05f, gh, 0.04f));
                    }
                    k.Box(Wood, g + new Vector3(0f, gh * 0.55f, sz * (gd / 2f + 0.02f)), new Vector3(gw, 0.05f, 0.04f));
                }
                foreach (float sx in new[] { -1f, 1f })
                {
                    k.Box(Glass, g + new Vector3(sx * gw / 2f, gh / 2f, 0f), new Vector3(0.02f, gh, gd));
                    for (int i = 0; i < 3; i++)
                    {
                        k.Box(Wood, g + new Vector3(sx * (gw / 2f + 0.02f), gh / 2f, -gd / 2f + gd * (i + 1) / 4f), new Vector3(0.04f, gh, 0.05f));
                    }
                    k.Box(Wood, g + new Vector3(sx * (gw / 2f + 0.02f), gh * 0.55f, 0f), new Vector3(0.04f, 0.05f, gd));
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        Post(k, g + new Vector3(sx * gw / 2f, 0f, sz * gd / 2f), gh, 0.07f, Wood);
                    }
                }
                GableRoof(k, g + Vector3.up * gh, gw, gd, gr, Glass, 0.05f, 0.05f, null, false);
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 b = g + new Vector3(0f, gh, sz * gd / 2f);
                    k.Tri(Glass, b + new Vector3(-gw / 2f, 0f, 0f), b + new Vector3(gw / 2f, 0f, 0f), b + Vector3.up * gr, new Vector3(0f, 0f, sz));
                    // Стропила по скату
                    float run2 = gd / 2f, sl2 = Mathf.Sqrt(run2 * run2 + gr * gr);
                    Vector3 down = new Vector3(0f, -gr, sz * run2).normalized;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 top2 = g + new Vector3(-gw / 2f + gw * (i + 0.5f) / 3f, gh + gr + 0.04f, 0f);
                        k.Box(Wood, top2 + down * (sl2 / 2f), new Vector3(0.05f, 0.04f, sl2), Quaternion.LookRotation(down));
                    }
                }
                k.Box(Leaf, g + new Vector3(0.2f, 0.2f, 0f), new Vector3(0.35f, 0.3f, 0.35f), Yaw(20f));
                k.Box(Leaf, g + new Vector3(-0.3f, 0.25f, 0.2f), new Vector3(0.3f, 0.4f, 0.3f), Yaw(-15f));
                // Пугало
                Vector3 sc = new Vector3(-1.35f, 0f, 1.4f);
                k.Tube(Wood, sc, sc + Vector3.up * 1.75f, 0.035f, 0.03f, 5);
                k.Tube(Wood, sc + new Vector3(-0.45f, 1.3f, 0f), sc + new Vector3(0.45f, 1.3f, 0f), 0.03f, 0.03f, 5);
                k.Box(Canvas, sc + Vector3.up * 1.15f, new Vector3(0.45f, 0.5f, 0.2f));
                k.Box(Canvas, sc + Vector3.up * 1.3f, new Vector3(0.85f, 0.12f, 0.12f));
                k.Cylinder(CanvasTan, sc + Vector3.up * 1.45f, 0.13f, 0.25f, 8, 0.3f);
                k.Tube(Barn, sc + Vector3.up * 1.68f, sc + Vector3.up * 1.72f, 0.24f, 0.24f, 10);
                k.Tube(Barn, sc + Vector3.up * 1.72f, sc + Vector3.up * 1.9f, 0.12f, 0.1f, 8);
                // Шланг
                for (int i = 0; i < 3; i++)
                {
                    k.Ring(Olive, new Vector3(1.3f, 0.04f + i * 0.035f, -1.5f), Quaternion.Euler(90f, 0f, 0f), 0.2f - i * 0.015f, 0.03f, 12);
                }
            }
            else
            {
                Bed(new Vector3(-0.8f, 0f, zBack), 0);
            }
            if (level >= 2)
            {
                Bed(new Vector3(0.8f, 0f, zFront), 1);
                Bed(new Vector3(-0.8f, 0f, zFront), 0);
                // Бочка-дождевик в углу участка, водосток над ней
                Vector3 rb = new Vector3(1.35f, 0f, 1.4f);
                Barrel(k, rb, 0.28f, 0.85f);
                k.Cylinder(Water, rb + Vector3.up * 0.84f, 0.25f, 0.01f, 12, 0f);
                k.Tube(Galv, rb + new Vector3(0.12f, 0.8f, 0.1f), rb + new Vector3(0.12f, 1.75f, 0.1f), 0.05f, 0.05f, 6);
                k.Tube(Galv, rb + new Vector3(0.12f, 1.75f, 0.1f), rb + new Vector3(0.12f, 1.85f, 0.32f), 0.05f, 0.05f, 6);
                k.Box(Galv, rb + new Vector3(0.12f, 1.88f, 0.32f), new Vector3(0.3f, 0.06f, 0.14f));
            }
            // Лейка
            Vector3 can = level >= 2 ? new Vector3(-0.75f, 0f, 1.45f) : new Vector3(0.9f, 0f, 0.85f);
            k.Cylinder(Galv, can, 0.13f, 0.28f, 10, 0f);
            k.Tube(Galv, can + new Vector3(0.1f, 0.08f, 0f), can + new Vector3(0.38f, 0.32f, 0f), 0.025f, 0.02f, 5);
            k.Ring(Galv, can + new Vector3(-0.02f, 0.3f, 0f), Quaternion.identity, 0.1f, 0.015f, 8);
            return k;
        }

        // ---------- Колодец ----------

        /// <summary>1 — каменный сруб, ворот, крыша с мхом, ведро. 2 — ручная колонка, корыто, канистра.</summary>
        private static Kit Well(int level)
        {
            var k = new Kit();
            Vector3 c = level >= 2 ? new Vector3(-0.5f, 0f, -0.2f) : Vector3.zero;
            k.Cylinder(Stone, c, 0.68f, 0.75f, 16, 0.03f);
            k.Cylinder(Brick, c + Vector3.up * 0.75f, 0.74f, 0.1f, 16, 0f);
            // Глубина: тёмный круг, вода — меньше
            k.Cylinder(Dark, c + Vector3.up * 0.85f, 0.56f, 0.01f, 16, 0f);
            k.Cylinder(Water, c + Vector3.up * 0.86f, 0.4f, 0.006f, 16, 0f);
            foreach (float sx in new[] { -1f, 1f })
            {
                k.Box(Wood, c + new Vector3(sx * 0.66f, 1.35f, 0f), new Vector3(0.12f, 1.3f, 0.12f));
            }
            k.Tube(Wood, c + new Vector3(-0.62f, 1.55f, 0f), c + new Vector3(0.62f, 1.55f, 0f), 0.08f, 0.08f, 8);
            k.Box(Metal, c + new Vector3(0.78f, 1.55f, 0.12f), new Vector3(0.04f, 0.04f, 0.3f));
            k.Box(Metal, c + new Vector3(0.84f, 1.55f, 0.27f), new Vector3(0.12f, 0.04f, 0.04f));
            k.Tube(CanvasTan, c + new Vector3(0f, 1.48f, 0.07f), c + new Vector3(0f, 1.05f, 0.07f), 0.015f, 0.015f, 4);
            k.Tube(Wood, c + new Vector3(0f, 0.86f, 0.07f), c + new Vector3(0f, 1.05f, 0.07f), 0.14f, 0.16f, 10);
            k.Box(Metal, c + new Vector3(0f, 1.05f, 0.07f), new Vector3(0.3f, 0.02f, 0.02f));
            // Крыша круче и уже — колодец виден сверху; мох лежит по скату
            const float wrise = 0.75f, wdepth = 0.9f;
            GableRoof(k, c + Vector3.up * 2.0f, 1.45f, wdepth, wrise, Deck, 0.18f, 0.12f);
            {
                float run = wdepth / 2f, slope = Mathf.Sqrt(run * run + wrise * wrise);
                Vector3 ridge = c + Vector3.up * (2.0f + wrise);
                (float sz, float x, float t, float w2, float l2)[] moss =
                {
                    (1f, -0.3f, 0.45f, 0.6f, 0.4f), (1f, 0.35f, 0.7f, 0.45f, 0.3f), (-1f, 0.2f, 0.5f, 0.6f, 0.45f), (-1f, -0.45f, 0.75f, 0.35f, 0.25f)
                };
                foreach ((float sz, float x, float t, float w2, float l2) in moss)
                {
                    Vector3 down = new Vector3(0f, -wrise, sz * run).normalized, up = new Vector3(0f, run, sz * wrise).normalized;
                    k.Box(Leaf, ridge + down * (slope * t) + up * 0.1f + new Vector3(x, 0f, 0f), new Vector3(w2, 0.03f, l2),
                        Quaternion.LookRotation(down, up) * Yaw(x * 15f));
                }
            }
            // Ведро и лужицы
            Vector3 b = c + new Vector3(0.75f, 0f, 0.75f);
            k.Tube(Galv, b, b + Vector3.up * 0.3f, 0.12f, 0.15f, 10);
            k.Ring(Metal, b + Vector3.up * 0.3f, Quaternion.identity * Quaternion.Euler(0f, 90f, 0f), 0.14f, 0.02f, 8);
            k.Cylinder(Water, c + new Vector3(0.55f, 0f, 1.0f), 0.35f, 0.012f, 12, 0f);
            k.Cylinder(Water, c + new Vector3(0.95f, 0f, 1.15f), 0.25f, 0.01f, 10, 0f);
            k.Cylinder(Water, c + new Vector3(0.25f, 0f, 1.2f), 0.2f, 0.01f, 10, 0f);
            Crate(k, c + new Vector3(-0.95f, 0f, 0.8f), new Vector3(0.45f, 0.4f, 0.45f), 15f);
            if (level >= 2)
            {
                // Ручная колонка на бетонной площадке
                Vector3 p = new Vector3(0.9f, 0f, -0.3f);
                k.Box(Stone, p + Vector3.up * 0.05f, new Vector3(0.7f, 0.1f, 0.7f));
                k.Tube(GreenPaint, p + Vector3.up * 0.1f, p + Vector3.up * 1.3f, 0.09f, 0.08f, 8);
                k.Tube(GreenPaint, p + Vector3.up * 1.3f, p + Vector3.up * 1.4f, 0.11f, 0.06f, 8);
                k.Tube(GreenPaint, p + new Vector3(0f, 0.95f, 0f), p + new Vector3(0f, 0.9f, 0.32f), 0.045f, 0.04f, 6);
                k.Tube(Metal, p + new Vector3(0f, 1.35f, 0f), p + new Vector3(0f, 1.65f, -0.55f), 0.03f, 0.03f, 5);
                // Бак на ножках и труба к колонке
                Vector3 tk = new Vector3(1.05f, 0f, -1.3f);
                foreach (float sx in new[] { -0.38f, 0.38f })
                {
                    foreach (float sz in new[] { -0.22f, 0.22f })
                    {
                        Post(k, tk + new Vector3(sx, 0f, sz), 1.2f, 0.08f);
                    }
                }
                k.Box(Deck, tk + Vector3.up * 1.23f, new Vector3(1.0f, 0.06f, 0.65f));
                k.Box(Barn, tk + Vector3.up * 1.56f, new Vector3(0.9f, 0.6f, 0.6f));
                k.Box(Wood, tk + Vector3.up * 1.88f, new Vector3(0.96f, 0.05f, 0.66f));
                k.Tube(Metal, tk + new Vector3(-0.2f, 1.2f, 0.2f), p + new Vector3(0f, 1.2f, -0.08f), 0.035f, 0.035f, 5);
                // Корыто
                Vector3 t = new Vector3(0.95f, 0f, 0.7f);
                k.Box(Barn, t + Vector3.up * 0.22f, new Vector3(1.0f, 0.36f, 0.45f));
                k.Box(Water, t + Vector3.up * 0.41f, new Vector3(0.9f, 0.01f, 0.35f));
                JerryCan(k, new Vector3(1.55f, 0f, -0.1f), 75f, Olive);
            }
            return k;
        }

        // ---------- Лазарет ----------

        private static readonly Vector2[] TentProfile = { new(-1.1f, 0f), new(1.1f, 0f), new(1.1f, 0.85f), new(0f, 1.85f), new(-1.1f, 0.85f) };

        /// <summary>1 — армейская палатка с красным крестом, раскладушка, аптечный ящик. 2 — дощатая пристройка
        /// с вывеской и навесом, бак с водой на стойке.</summary>
        private static Kit Infirmary(int level)
        {
            var k = new Kit();
            Vector3 tc = level >= 2 ? new Vector3(0.55f, 0f, -0.35f) : Vector3.zero;
            float tl = level >= 2 ? 2.4f : 2.8f;
            k.Prism(Canvas, tc, Quaternion.identity, TentProfile, tl);
            k.Box(Shade, tc + new Vector3(0f, 0.75f, tl / 2f + 0.01f), new Vector3(0.9f, 1.5f, 0.02f));
            // Кресты на скатах — видны сверху
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 n = new Vector3(sx * 1.0f, 1.1f, 0f).normalized;
                RedCross(k, tc + new Vector3(sx * 0.55f, 1.35f, 0f) + n * 0.03f, n, 1.0f);
            }
            k.Box(Canvas, tc + new Vector3(-0.62f, 0.75f, tl / 2f + 0.12f), new Vector3(0.35f, 1.45f, 0.03f), Yaw(-35f));
            k.Box(Canvas, tc + new Vector3(0.62f, 0.75f, tl / 2f + 0.12f), new Vector3(0.35f, 1.45f, 0.03f), Yaw(35f));
            RedCross(k, tc + new Vector3(0f, 1.3f, tl / 2f + 0.02f), Vector3.forward, 0.45f);
            RedCross(k, tc + new Vector3(1.12f, 0.5f, 0.2f), Vector3.right, 0.6f);
            // Растяжки
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 a = tc + new Vector3(sx * 1.1f, 0.85f, sz * tl / 2f * 0.8f), b = tc + new Vector3(sx * 1.55f, 0f, sz * tl / 2f * 0.9f);
                    k.Tube(CanvasTan, a, b, 0.02f, 0.02f, 3, false);
                    k.Box(Wood, b + Vector3.up * 0.05f, new Vector3(0.04f, 0.12f, 0.04f));
                }
            }
            // Раскладушка у входа — наполовину снаружи, видна с камеры
            Vector3 cot = tc + new Vector3(0f, 0f, tl / 2f + 0.25f);
            k.Box(White, cot + Vector3.up * 0.42f, new Vector3(0.6f, 0.08f, 1.0f));
            k.Box(Wood, cot + Vector3.up * 0.36f, new Vector3(0.65f, 0.05f, 1.05f));
            foreach (float sx in new[] { -0.28f, 0.28f })
            {
                foreach (float sz in new[] { -0.45f, 0.45f })
                {
                    k.Box(Wood, cot + new Vector3(sx, 0.18f, sz), new Vector3(0.04f, 0.36f, 0.04f));
                }
            }
            // Аптечный ящик
            Vector3 box = tc + new Vector3(0.85f, 0f, tl / 2f + 0.45f);
            Crate(k, box, new Vector3(0.55f, 0.4f, 0.4f), -10f);
            RedCross(k, box + Yaw(-10f) * new Vector3(0f, 0.22f, 0.22f), Yaw(-10f) * Vector3.forward, 0.22f);
            if (level >= 2)
            {
                // Открытая веранда: три дощатые стены, пол, раскладушка и шкаф; один навес над всем
                Vector3 s = new Vector3(-1.0f, 0f, 0.6f);
                const float sw = 1.5f, sd = 1.4f, sh = 2.1f;
                k.Box(Deck, s + new Vector3(0f, 0.05f, 0.35f), new Vector3(sw, 0.1f, sd + 0.7f));
                k.Box(Barn, s + new Vector3(0f, sh / 2f, -sd / 2f + 0.04f), new Vector3(sw, sh, 0.08f));
                foreach (float sx in new[] { -1f, 1f })
                {
                    k.Box(Barn, s + new Vector3(sx * (sw / 2f - 0.04f), sh / 2f, 0f), new Vector3(0.08f, sh, sd));
                }
                Window(k, s + new Vector3(-sw / 2f, 1.3f, 0f), Vector3.left, 1, false, 0.5f, 0.5f);
                // Спина веранды: окошко, жестяная латка, крест на стене
                Window(k, s + new Vector3(0.3f, 1.45f, -sd / 2f), Vector3.back, 0, false, 0.45f, 0.4f);
                k.Box(Galv, s + new Vector3(-0.35f, 0.55f, -sd / 2f - 0.02f), new Vector3(0.6f, 0.7f, 0.025f),
                    Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(0f, 0f, 5f));
                RedCross(k, s + new Vector3(-0.35f, 1.5f, -sd / 2f - 0.02f), Vector3.back, 0.45f);
                float roofFront = s.z + sd / 2f + 0.75f, yFront = 1.85f;
                ShedRoof(k, s.x - sw / 2f - 0.12f, s.x + sw / 2f + 0.12f, s.z - sd / 2f - 0.15f, roofFront, sh + 0.12f, yFront, Galv);
                foreach (float sx in new[] { -1f, 1f })
                {
                    Post(k, s + new Vector3(sx * (sw / 2f - 0.04f), 0f, sd / 2f + 0.65f), yFront + 0.02f, 0.08f);
                }
                Vector3 cot2 = s + new Vector3(0.1f, 0.1f, 0.25f);
                k.Box(White, cot2 + Vector3.up * 0.42f, new Vector3(1.0f, 0.08f, 0.55f));
                k.Box(Wood, cot2 + Vector3.up * 0.36f, new Vector3(1.05f, 0.05f, 0.6f));
                foreach (float sx in new[] { -0.45f, 0.45f })
                {
                    foreach (float sz in new[] { -0.25f, 0.25f })
                    {
                        k.Box(Wood, cot2 + new Vector3(sx, 0.18f, sz), new Vector3(0.04f, 0.36f, 0.04f));
                    }
                }
                Vector3 cab = s + new Vector3(-0.4f, 0.1f, -sd / 2f + 0.25f);
                k.Box(White, cab + Vector3.up * 0.6f, new Vector3(0.45f, 1.2f, 0.3f));
                k.Box(Glass, cab + new Vector3(0f, 0.85f, 0.16f), new Vector3(0.34f, 0.5f, 0.02f));
                RedCross(k, cab + new Vector3(0f, 0.35f, 0.165f), Vector3.forward, 0.2f);
                // Вывеска над краем навеса
                foreach (float sx in new[] { -0.3f, 0.3f })
                {
                    Post(k, new Vector3(s.x + sx, yFront - 0.05f, roofFront - 0.15f), 0.6f, 0.05f);
                }
                RedCross(k, new Vector3(s.x, yFront + 0.45f, roofFront - 0.12f), Vector3.forward, 0.6f);
                // Бак с водой на стойке
                Vector3 tank = new Vector3(1.35f, 0f, 1.3f);
                foreach (float sx in new[] { -0.25f, 0.25f })
                {
                    foreach (float sz in new[] { -0.25f, 0.25f })
                    {
                        Post(k, tank + new Vector3(sx, 0f, sz), 1.1f, 0.07f);
                    }
                }
                k.Box(Deck, tank + Vector3.up * 1.13f, new Vector3(0.65f, 0.06f, 0.65f));
                Drum(k, tank + Vector3.up * 1.16f, Galv, 0.28f, 0.75f);
                k.Tube(Metal, tank + new Vector3(0f, 1.2f, 0.25f), tank + new Vector3(0f, 0.6f, 0.4f), 0.03f, 0.03f, 4);
            }
            return k;
        }

        // ---------- Генератор ----------

        /// <summary>Навес из профнастила, генератор на поддоне, выхлоп, канистры, бухта кабеля.</summary>
        private static Kit Generator()
        {
            var k = new Kit();
            // Навес из оцинковки, короткий спереди — генератор видно
            foreach (float x in new[] { -1.0f, 1.0f })
            {
                Post(k, new Vector3(x, 0f, -0.8f), 2.0f);
                Post(k, new Vector3(x, 0f, 0.45f), 1.8f);
            }
            ShedRoof(k, -1.25f, 1.25f, -1.0f, 0.55f, 2.05f, 1.8f, Galv);
            k.Box(Wood, new Vector3(0f, 1.95f, -0.8f), new Vector3(2.2f, 0.12f, 0.1f));
            k.Box(Wood, new Vector3(0f, 1.76f, 0.45f), new Vector3(2.2f, 0.12f, 0.1f));
            // Поддон
            for (int i = 0; i < 5; i++)
            {
                k.Box(Deck, new Vector3(0f, 0.13f, -0.45f + i * 0.225f), new Vector3(1.5f, 0.03f, 0.16f));
            }
            foreach (float x in new[] { -0.65f, 0f, 0.65f })
            {
                k.Box(Wood, new Vector3(x, 0.06f, 0f), new Vector3(0.12f, 0.1f, 1.05f));
            }
            // Генератор
            Vector3 g = new Vector3(0f, 0.15f, 0f);
            k.Box(Paint, g + new Vector3(0f, 0.38f, 0f), new Vector3(1.15f, 0.72f, 0.7f));
            k.Box(Olive, g + new Vector3(0f, 0.05f, 0f), new Vector3(1.25f, 0.1f, 0.8f));
            // Решётка радиатора на фасаде, каркас из трубок, крышка бака
            for (int i = 0; i < 6; i++)
            {
                k.Box(Dark, g + new Vector3(-0.3f, 0.18f + i * 0.08f, 0.36f), new Vector3(0.45f, 0.04f, 0.02f));
            }
            foreach (float sx in new[] { -0.6f, 0.6f })
            {
                foreach (float sz in new[] { -0.37f, 0.37f })
                {
                    k.Tube(Metal, g + new Vector3(sx, 0.05f, sz), g + new Vector3(sx, 0.8f, sz), 0.03f, 0.03f, 5);
                }
                k.Tube(Metal, g + new Vector3(sx, 0.8f, -0.37f), g + new Vector3(sx, 0.8f, 0.37f), 0.03f, 0.03f, 5);
            }
            foreach (float sz in new[] { -0.37f, 0.37f })
            {
                k.Tube(Metal, g + new Vector3(-0.6f, 0.8f, sz), g + new Vector3(0.6f, 0.8f, sz), 0.03f, 0.03f, 5);
            }
            k.Cylinder(Metal, g + new Vector3(-0.3f, 0.74f, -0.1f), 0.08f, 0.07f, 8, 0f);
            k.Box(Dark, g + new Vector3(0.2f, 0.45f, 0.36f), new Vector3(0.45f, 0.3f, 0.02f));
            k.Box(White, g + new Vector3(0.1f, 0.5f, 0.375f), new Vector3(0.1f, 0.08f, 0.01f));
            k.Box(Red, g + new Vector3(0.32f, 0.42f, 0.375f), new Vector3(0.06f, 0.06f, 0.02f));
            k.Tube(Metal, g + new Vector3(0.58f, 0.5f, -0.1f), g + new Vector3(0.95f, 0.55f, -0.1f), 0.06f, 0.06f, 8);
            k.Tube(Metal, g + new Vector3(0.95f, 0.55f, -0.1f), g + new Vector3(1.05f, 1.2f, -0.1f), 0.06f, 0.06f, 8);
            k.Tube(Metal, g + new Vector3(0.85f, 0.55f, -0.1f), g + new Vector3(1.0f, 0.55f, -0.1f), 0.1f, 0.1f, 8);
            // Канистры и кабель
            JerryCan(k, new Vector3(1.0f, 0f, 0.85f), 20f, Olive);
            JerryCan(k, new Vector3(1.35f, 0f, 0.7f), -10f, Paint);
            JerryCan(k, new Vector3(1.2f, 0f, 1.15f), 80f, Red);
            for (int i = 0; i < 4; i++)
            {
                k.Ring(Dark, new Vector3(-0.6f, 0.03f + i * 0.03f, 1.2f), Quaternion.Euler(90f, 0f, 0f), 0.3f - i * 0.02f, 0.025f, 12);
            }
            // Кабель по земле до поддона, дальше вверх к генератору
            k.Tube(Dark, new Vector3(-0.35f, 0.04f, 1.0f), new Vector3(-0.42f, 0.04f, 0.58f), 0.03f, 0.03f, 5);
            k.Tube(Dark, new Vector3(-0.42f, 0.04f, 0.58f), new Vector3(-0.42f, 0.2f, 0.58f), 0.03f, 0.03f, 5);
            k.Tube(Dark, new Vector3(-0.42f, 0.2f, 0.58f), new Vector3(-0.45f, 0.45f, 0.38f), 0.03f, 0.03f, 5);
            return k;
        }

        // ---------- Радиовышка ----------

        /// <summary>1 — деревянная решётчатая вышка с антенной и будкой. 2 — металлическая, растяжки, тарелка,
        /// красный огонь, рупоры, генератор у будки.</summary>
        private static Kit RadioTower(int level)
        {
            var k = new Kit();
            bool metal = level >= 2;
            int mat = metal ? Metal : Wood;
            const float H = 6.5f, b0 = 0.75f, b1 = 0.22f;
            Vector3 Leg(int i, float y)
            {
                float s = Mathf.Lerp(b0, b1, y / H);
                return new Vector3((i == 0 || i == 3 ? -1 : 1) * s, y, (i < 2 ? -1 : 1) * s);
            }
            for (int i = 0; i < 4; i++)
            {
                k.Tube(mat, Leg(i, 0f), Leg(i, H), metal ? 0.05f : 0.07f, metal ? 0.04f : 0.06f, 6);
            }
            float[] ys = { 0f, 1.4f, 2.7f, 3.9f, 5.0f, 6.0f, H };
            for (int l = 0; l < ys.Length - 1; l++)
            {
                for (int i = 0; i < 4; i++)
                {
                    int j = i == 0 ? 1 : i == 1 ? 2 : i == 2 ? 3 : 0;
                    float r = metal ? 0.02f : 0.03f;
                    k.Tube(mat, Leg(i, ys[l + 1]), Leg(j, ys[l + 1]), r, r, 4);
                    k.Tube(mat, Leg(i, ys[l]), Leg(j, ys[l + 1]), r, r, 4);
                    if (metal)
                    {
                        k.Tube(mat, Leg(j, ys[l]), Leg(i, ys[l + 1]), r, r, 4);
                    }
                }
            }
            k.Box(metal ? Galv : Deck, new Vector3(0f, H + 0.04f, 0f), new Vector3(0.7f, 0.08f, 0.7f));
            k.Tube(Metal, new Vector3(0f, H, 0f), new Vector3(0f, H + 1.8f, 0f), 0.04f, 0.025f, 6);
            // Антенна «ёлочка»
            k.Tube(Metal, new Vector3(0f, H + 1.4f, -0.6f), new Vector3(0f, H + 1.4f, 0.6f), 0.03f, 0.03f, 4);
            for (int i = 0; i < 6; i++)
            {
                float z = -0.5f + i * 0.2f, w = 0.45f - i * 0.05f;
                k.Tube(Metal, new Vector3(-w, H + 1.4f, z), new Vector3(w, H + 1.4f, z), 0.022f, 0.022f, 4);
            }
            // Будка у основания
            Vector3 hut = new Vector3(-1.15f, 0f, 1.0f);
            // Будка с открытым окном-прилавком, на нём рация
            k.Box(Barn, hut + new Vector3(0f, 0.75f, -0.42f), new Vector3(1.0f, 1.5f, 0.06f));
            foreach (float sx in new[] { -1f, 1f })
            {
                k.Box(Barn, hut + new Vector3(sx * 0.47f, 0.75f, 0f), new Vector3(0.06f, 1.5f, 0.9f));
            }
            k.Box(Barn, hut + new Vector3(0f, 0.5f, 0.42f), new Vector3(1.0f, 1.0f, 0.06f));
            k.Box(Shade, hut + new Vector3(0f, 0.03f, 0f), new Vector3(0.88f, 0.04f, 0.8f));
            k.Box(Wood, hut + new Vector3(0f, 1.02f, 0.38f), new Vector3(1.04f, 0.05f, 0.3f));
            k.Box(Olive, hut + new Vector3(0.1f, 1.15f, 0.36f), new Vector3(0.35f, 0.2f, 0.25f));
            k.Box(Dark, hut + new Vector3(0.05f, 1.17f, 0.49f), new Vector3(0.15f, 0.08f, 0.01f));
            k.Tube(Metal, hut + new Vector3(0.22f, 1.25f, 0.3f), hut + new Vector3(0.25f, 1.55f, 0.3f), 0.015f, 0.015f, 4);
            k.Box(metal ? Galv : Roof, hut + Vector3.up * 1.56f, new Vector3(1.25f, 0.07f, 1.15f), Quaternion.Euler(8f, 0f, 0f));
            k.Box(Shade, hut + new Vector3(0.51f, 1.0f, 0f), new Vector3(0.02f, 0.35f, 0.45f));
            // Спина будки: латка, щиток с кабелем
            k.Box(metal ? Galv : Roof, hut + new Vector3(0.15f, 0.55f, -0.47f), new Vector3(0.5f, 0.5f, 0.025f), Quaternion.Euler(0f, 0f, 6f));
            k.Box(Olive, hut + new Vector3(-0.25f, 1.05f, -0.5f), new Vector3(0.28f, 0.34f, 0.12f));
            k.Tube(Dark, hut + new Vector3(-0.25f, 0.88f, -0.5f), hut + new Vector3(-0.3f, 0.02f, -0.56f), 0.025f, 0.025f, 4);
            k.Tube(Dark, hut + new Vector3(0.4f, 1.3f, -0.3f), Leg(3, 2.5f), 0.025f, 0.025f, 4, false);
            if (metal)
            {
                // Растяжки
                foreach (Vector3 anchor in new[] { new Vector3(-1.7f, 0f, -1.7f), new Vector3(1.7f, 0f, -1.7f), new Vector3(1.7f, 0f, 1.7f) })
                {
                    k.Tube(Metal, anchor, new Vector3(anchor.x * 0.1f, 5.0f, anchor.z * 0.1f), 0.022f, 0.022f, 3, false);
                    k.Box(Stone, anchor + Vector3.up * 0.06f, new Vector3(0.2f, 0.12f, 0.2f));
                }
                // Тарелка
                // Тарелка — тёмный конус
                Vector3 dish = new Vector3(0.55f, 4.4f, 0.4f), dn = new Vector3(0.12f, 0f, 0.1f).normalized;
                k.Tube(Metal, dish, dish + dn * 0.22f, 0.3f, 0.45f, 14);
                k.Tube(Metal, dish + dn * 0.22f, dish + dn * 0.6f, 0.025f, 0.025f, 4);
                k.Box(Metal, dish + dn * 0.62f, new Vector3(0.08f, 0.08f, 0.08f));
                // Огонь на верхушке, рупоры
                k.Tube(Red, new Vector3(0f, H + 1.8f, 0f), new Vector3(0f, H + 2.02f, 0f), 0.1f, 0.1f, 8);
                k.Tube(Fire, new Vector3(0f, H + 2.02f, 0f), new Vector3(0f, H + 2.1f, 0f), 0.09f, 0.045f, 8);
                foreach (Vector3 dir in new[] { new Vector3(-1f, -0.2f, 0.4f), new Vector3(0.5f, -0.2f, 1f) })
                {
                    Vector3 a = new Vector3(0f, 5.0f, 0f) + dir.normalized * 0.25f;
                    k.Tube(Metal, a, a + dir.normalized * 0.45f, 0.05f, 0.2f, 8, false);
                }
                // Генератор у будки
                k.Box(Olive, hut + new Vector3(0.05f, 0.25f, 0.85f), new Vector3(0.7f, 0.5f, 0.45f));
                k.Tube(Metal, hut + new Vector3(0.3f, 0.5f, 0.85f), hut + new Vector3(0.3f, 0.8f, 0.85f), 0.04f, 0.04f, 6);
            }
            return k;
        }

        // ---------- Палатка ----------

        private static readonly Vector2[] SmallTentProfile = { new(-0.95f, 0f), new(0.95f, 0f), new(0.95f, 0.45f), new(0f, 1.5f), new(-0.95f, 0.45f) };

        /// <summary>Палатка из латаного брезента, костёр в кольце камней с котелком, фонарь на шесте, спальник.</summary>
        private static Kit Tent()
        {
            var k = new Kit();
            Vector3 c = new Vector3(-0.45f, 0f, -0.45f);
            const float len = 2.3f;
            k.Prism(CanvasTan, c, Quaternion.identity, SmallTentProfile, len);
            // Двухцветная: правый скат и стенка — оливковый брезент
            float ang = Mathf.Atan2(1.05f, 0.95f) * Mathf.Rad2Deg;
            Vector3 rn = new Vector3(1.05f, 0.95f, 0f).normalized;
            k.Box(Canvas, c + new Vector3(0.475f, 0.975f, 0f) + rn * 0.012f, new Vector3(1.42f, 0.02f, len + 0.02f), Quaternion.Euler(0f, 0f, -ang));
            k.Box(Canvas, c + new Vector3(0.962f, 0.225f, 0f), new Vector3(0.02f, 0.45f, len + 0.02f));
            k.Box(Shade, c + new Vector3(0f, 0.6f, len / 2f + 0.01f), new Vector3(0.75f, 1.15f, 0.02f));
            k.Box(CanvasTan, c + new Vector3(0.48f, 0.6f, len / 2f + 0.1f), new Vector3(0.3f, 1.1f, 0.03f), Yaw(40f));
            // Латки на скатах и стенах
            (Vector3 p, Quaternion r, int m)[] patches =
            {
                (c + new Vector3(0.5f, 1.0f, -0.4f), Quaternion.Euler(0f, 0f, -ang), CanvasTan),
                (c + new Vector3(0.36f, 1.14f, 0.55f), Quaternion.Euler(0f, 0f, -ang), Paint),
                (c + new Vector3(-0.5f, 0.99f, 0.2f), Quaternion.Euler(0f, 0f, ang), Canvas),
                (c + new Vector3(0.985f, 0.25f, -0.6f), Quaternion.Euler(0f, 0f, 90f), Barn),
            };
            foreach ((Vector3 p, Quaternion r, int m) in patches)
            {
                k.Box(m, p, new Vector3(0.6f, 0.025f, 0.5f), r);
            }
            foreach (float sz in new[] { -1f, 1f })
            {
                k.Tube(Wood, c + new Vector3(0f, 0f, sz * (len / 2f + 0.04f)), c + new Vector3(0f, 1.6f, sz * (len / 2f + 0.04f)), 0.03f, 0.03f, 5);
                Vector3 a = c + new Vector3(0f, 1.55f, sz * (len / 2f + 0.04f)), b = c + new Vector3(0f, 0f, sz * (len / 2f + 0.6f));
                k.Tube(CanvasTan, a, b, 0.02f, 0.02f, 3, false);
            }
            // Спальник наполовину в палатке, подушка у входа
            k.Box(Olive, c + new Vector3(-0.1f, 0.06f, len / 2f + 0.05f), new Vector3(0.6f, 0.12f, 0.9f), Yaw(8f));
            k.Box(CanvasTan, c + new Vector3(-0.05f, 0.14f, len / 2f + 0.4f), new Vector3(0.42f, 0.1f, 0.24f), Yaw(8f));
            // Костёр
            Vector3 f = new Vector3(0.95f, 0f, 1.05f);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 40f * Mathf.Deg2Rad;
                k.Box(Stone, f + new Vector3(Mathf.Cos(a), 0.07f, Mathf.Sin(a)) * 0.38f + Vector3.up * 0.0f, new Vector3(0.17f, 0.14f, 0.13f), Yaw(i * 40f + 15f));
            }
            k.Tube(Wood, f + new Vector3(-0.25f, 0.06f, -0.1f), f + new Vector3(0.25f, 0.12f, 0.1f), 0.05f, 0.05f, 6);
            k.Tube(Wood, f + new Vector3(-0.2f, 0.12f, 0.15f), f + new Vector3(0.2f, 0.06f, -0.15f), 0.05f, 0.05f, 6);
            k.Tube(Fire, f + new Vector3(0f, 0.08f, 0f), f + new Vector3(0.02f, 0.45f, 0f), 0.16f, 0f, 7);
            k.Tube(Fire, f + new Vector3(0.1f, 0.08f, 0.05f), f + new Vector3(0.12f, 0.32f, 0.06f), 0.08f, 0f, 6);
            // Тренога с котелком
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 30f) * Mathf.Deg2Rad;
                k.Tube(Wood, f + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.5f, f + Vector3.up * 1.0f, 0.025f, 0.02f, 4);
            }
            k.Tube(Metal, f + Vector3.up * 1.0f, f + Vector3.up * 0.62f, 0.02f, 0.02f, 3, false);
            k.Cylinder(Dark, f + Vector3.up * 0.45f, 0.14f, 0.17f, 10, 0.1f);
            // Фонарь на шесте
            Vector3 pole = new Vector3(-1.45f, 0f, 0.95f);
            k.Tube(Wood, pole, pole + Vector3.up * 1.7f, 0.035f, 0.03f, 5);
            k.Box(Wood, pole + new Vector3(0.12f, 1.62f, 0f), new Vector3(0.28f, 0.04f, 0.04f));
            k.Box(Fire, pole + new Vector3(0.24f, 1.4f, 0f), new Vector3(0.1f, 0.16f, 0.1f));
            k.Box(Metal, pole + new Vector3(0.24f, 1.51f, 0f), new Vector3(0.14f, 0.04f, 0.14f));
            k.Box(Metal, pole + new Vector3(0.24f, 1.31f, 0f), new Vector3(0.13f, 0.03f, 0.13f));
            Crate(k, new Vector3(1.2f, 0f, -0.6f), new Vector3(0.5f, 0.38f, 0.4f), 20f);
            return k;
        }

        // ---------- Тир ----------

        /// <summary>
        /// Тир у ограды (лицом наружу). 1 — скамья-стойка, покрышки, мишени на столбах. 2 — мешки за мишенями,
        /// навес над стойкой, фанерные силуэты. 3 — пирамида с винтовками, ящик патронов, стенки из мешков.
        /// </summary>
        private static Kit Range(int level)
        {
            var k = new Kit();
            // Стойка
            Vector3 bench = new Vector3(0.1f, 0f, -0.45f);
            k.Box(Deck, bench + Vector3.up * 0.9f, new Vector3(1.4f, 0.07f, 0.45f));
            foreach (float sx in new[] { -0.62f, 0.62f })
            {
                k.Box(Wood, bench + new Vector3(sx, 0.45f, 0f), new Vector3(0.08f, 0.9f, 0.38f));
            }
            k.Box(Wood, bench + new Vector3(0f, 0.3f, 0.1f), new Vector3(1.2f, 0.05f, 0.05f));
            // Покрышки стопкой: кольца (видна дыра), верхняя наклонена
            for (int i = 0; i < 3; i++)
            {
                Vector3 tc2 = new Vector3(-1.2f, 0.1f + i * 0.2f, -0.35f);
                Quaternion tr = Quaternion.Euler(90f + (i == 2 ? 10f : 0f), i * 20f, 0f);
                k.Ring(Dark, tc2, tr, 0.26f, 0.1f, 14);
                k.Cylinder(Stone, tc2 + Vector3.down * 0.08f, 0.17f, 0.02f, 10, 0f);
            }
            // Мишени: столбы разной высоты; круглая — с кольцами с обеих сторон, по бокам — доски с банками
            float tz = 0.55f;
            float[] ph = { 1.1f, 1.4f, 1.25f };
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = new Vector3(-0.9f + i * 0.9f, 0f, tz);
                Post(k, p, ph[i], 0.08f);
                Vector3 c = p + new Vector3(0f, ph[i] - 0.1f, 0f);
                if (i == 1)
                {
                    k.Tube(White, c + Vector3.forward * 0.02f, c - Vector3.forward * 0.02f, 0.3f, 0.3f, 14);
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        Vector3 f = Vector3.forward * sz;
                        k.Tube(Red, c + f * 0.02f, c + f * 0.03f, 0.21f, 0.21f, 14);
                        k.Tube(White, c + f * 0.03f, c + f * 0.04f, 0.12f, 0.12f, 12);
                        k.Tube(Red, c + f * 0.04f, c + f * 0.05f, 0.05f, 0.05f, 8);
                    }
                }
                else
                {
                    k.Box(Barn, c, new Vector3(0.5f, 0.35f, 0.04f), Quaternion.Euler(0f, 0f, i == 0 ? 3f : -4f));
                    for (int j = 0; j < 3; j++)
                    {
                        k.Cylinder(Galv, c + new Vector3(-0.16f + j * 0.16f, 0.18f, 0f), 0.05f, 0.12f, 8, 0f);
                    }
                }
            }
            if (level < 3)
            {
                Crate(k, new Vector3(0.95f, 0f, -0.5f), new Vector3(0.35f, 0.3f, 0.3f), 15f);
            }
            if (level >= 2)
            {
                // Мешки за мишенями
                BagRow(k, new Vector3(-1.5f, 0f, 0.8f), new Vector3(1.5f, 0f, 0.8f), level >= 3 ? 4 : 3);
                // Навес над стойкой
                foreach (float x in new[] { -0.6f, 0.8f })
                {
                    Post(k, new Vector3(x, 0f, -0.78f), 2.1f, 0.1f);
                }
                PlankRoof(k, -0.85f, 1.05f, -0.95f, -0.1f, 2.15f, 1.95f, 2);
                // Силуэты: фанера (3 ур. — сталь на раме), плечи, круглая голова, пробоины
                int sm = level >= 3 ? Metal : Barn;
                foreach (float x in new[] { -0.45f, 0.45f })
                {
                    Vector3 p = new Vector3(x, 0f, 0.55f);
                    k.Box(sm, p + Vector3.up * 0.72f, new Vector3(0.36f, 0.7f, 0.03f));
                    k.Box(sm, p + Vector3.up * 1.06f, new Vector3(0.5f, 0.15f, 0.03f));
                    k.Tube(sm, p + new Vector3(0f, 1.3f, -0.015f), p + new Vector3(0f, 1.3f, 0.015f), 0.12f, 0.12f, 10);
                    foreach (Vector2 hole in new[] { new Vector2(-0.06f, 0.95f), new Vector2(0.08f, 0.8f), new Vector2(0.02f, 1.32f) })
                    {
                        k.Box(Dark, p + new Vector3(hole.x, hole.y, 0f), new Vector3(0.05f, 0.05f, 0.045f));
                    }
                    if (level >= 3)
                    {
                        k.Box(Galv, p + new Vector3(0f, 0.38f, 0.04f), new Vector3(0.6f, 0.05f, 0.05f));
                        foreach (float fx in new[] { -0.28f, 0.28f })
                        {
                            k.Box(Galv, p + new Vector3(fx, 0.2f, 0.04f), new Vector3(0.05f, 0.4f, 0.05f));
                        }
                    }
                    else
                    {
                        Post(k, p + new Vector3(0f, 0f, 0.03f), 0.4f, 0.05f);
                    }
                }
            }
            if (level >= 3)
            {
                BagRow(k, new Vector3(-1.55f, 0f, 0.55f), new Vector3(-1.55f, 0f, -0.75f), 4);
                BagRow(k, new Vector3(1.55f, 0f, 0.55f), new Vector3(1.55f, 0f, -0.75f), 4);
                // Армейский ящик на стойке
                Crate(k, bench + new Vector3(0.25f, 0.935f, 0f), new Vector3(0.5f, 0.3f, 0.3f), 12f, true);
                // Пирамида с винтовками — в переднем углу
                Vector3 r = new Vector3(1.1f, 0f, 0.15f);
                k.Box(Wood, r + Vector3.up * 0.15f, new Vector3(0.12f, 0.05f, 0.7f));
                k.Box(Wood, r + Vector3.up * 0.95f, new Vector3(0.12f, 0.05f, 0.7f));
                Post(k, r + new Vector3(0f, 0f, -0.33f), 1.05f, 0.06f);
                Post(k, r + new Vector3(0f, 0f, 0.33f), 1.05f, 0.06f);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 g = r + new Vector3(-0.05f, 0f, -0.2f + i * 0.2f);
                    k.Box(Barn, g + new Vector3(0.02f, 0.22f, 0f), new Vector3(0.08f, 0.4f, 0.1f), Quaternion.Euler(0f, 0f, 8f));
                    k.Tube(Dark, g + new Vector3(0f, 0.4f, 0f), g + new Vector3(-0.1f, 1.2f, 0f), 0.03f, 0.03f, 5);
                }
            }
            return k;
        }

        // ---------- Грузовик ----------

        /// <summary>1 — навес, старый пикап. 2 — кенгурятник, запаска и канистры в кузове, задняя стена с верстаком.</summary>
        private static Kit Truck(int level)
        {
            var k = new Kit();
            const float hx = 2.95f, hz = 1.45f, h = 2.4f;
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    Post(k, new Vector3(sx * hx, 0f, sz > 0 ? 0.1f : -hz), h - (sz > 0 ? 0.12f : 0f), 0.16f);
                }
            }
            // Навес — над задней половиной: сверху видно машину
            k.Box(Wood, new Vector3(0f, h - 0.08f, -hz), new Vector3(hx * 2f + 0.2f, 0.14f, 0.14f));
            k.Box(Wood, new Vector3(0f, h - 0.2f, 0.1f), new Vector3(hx * 2f + 0.2f, 0.14f, 0.14f));
            ShedRoof(k, -hx - 0.3f, hx + 0.3f, -hz - 0.3f, 0.45f, h, h - 0.14f, Deck, 0.08f);
            k.Box(Roof, new Vector3(1.2f, h + 0.02f, -0.6f), new Vector3(1.3f, 0.03f, 1.2f), Quaternion.Euler(4f, 7f, 0f));
            k.Box(Dark, new Vector3(0f, 0.01f, 0f), new Vector3(hx * 2f - 0.3f, 0.02f, hz * 2f - 0.3f));

            // Пикап (нос в +X)
            Vector3 t = new Vector3(0.1f, 0f, 0.15f);
            k.Box(Dark, t + new Vector3(0f, 0.55f, 0f), new Vector3(4.1f, 0.2f, 1.3f));
            foreach (float x in new[] { -1.35f, 1.35f })
            {
                foreach (float z in new[] { -0.78f, 0.78f })
                {
                    Tire(k, t + new Vector3(x, 0.42f, z), Vector3.forward, 0.42f, 0.28f, Olive);
                    // Крыло — полувосьмиугольная арка над колесом
                    Vector3 wc = t + new Vector3(x, 0.42f, z * 1.02f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a0 = i * 45f * Mathf.Deg2Rad, a1 = (i + 1) * 45f * Mathf.Deg2Rad;
                        Vector3 p0 = wc + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * 0.52f;
                        Vector3 p1 = wc + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * 0.52f;
                        k.Box(Paint, (p0 + p1) / 2f, new Vector3(Vector3.Distance(p0, p1) + 0.02f, 0.08f, 0.34f),
                            Quaternion.Euler(0f, 0f, (i * 45f + 22.5f) + 90f));
                    }
                }
            }
            k.Box(Paint, t + new Vector3(1.55f, 0.92f, 0f), new Vector3(1.1f, 0.5f, 1.55f));
            k.Box(Paint, t + new Vector3(1.55f, 1.19f, 0f), new Vector3(1.0f, 0.05f, 1.35f), Quaternion.Euler(0f, 0f, -3f));
            k.Box(Metal, t + new Vector3(2.12f, 0.9f, 0f), new Vector3(0.06f, 0.42f, 1.1f));
            for (int i = 0; i < 4; i++)
            {
                k.Box(Dark, t + new Vector3(2.15f, 0.78f + i * 0.08f, 0f), new Vector3(0.02f, 0.03f, 0.9f));
            }
            foreach (float z in new[] { -0.62f, 0.62f })
            {
                k.Tube(White, t + new Vector3(2.1f, 0.98f, z), t + new Vector3(2.16f, 0.98f, z), 0.1f, 0.1f, 10);
            }
            k.Box(Metal, t + new Vector3(2.22f, 0.6f, 0f), new Vector3(0.12f, 0.14f, 1.75f));
            // Кабина
            k.Box(Paint, t + new Vector3(0.45f, 1.08f, 0f), new Vector3(1.0f, 0.85f, 1.6f));
            k.Box(Paint, t + new Vector3(0.38f, 1.78f, 0f), new Vector3(0.85f, 0.08f, 1.5f));
            foreach (float z in new[] { -0.72f, 0.72f })
            {
                k.Box(Paint, t + new Vector3(0.38f, 1.74f, z), new Vector3(0.85f, 0.1f, 0.1f), Quaternion.Euler(45f, 0f, 0f));
            }
            k.Box(Glass, t + new Vector3(0.92f, 1.6f, 0f), new Vector3(0.04f, 0.45f, 1.35f), Quaternion.Euler(0f, 0f, 18f));
            foreach (float z in new[] { -1f, 1f })
            {
                k.Box(Glass, t + new Vector3(0.42f, 1.58f, z * 0.74f), new Vector3(0.62f, 0.38f, 0.02f));
                k.Box(Paint, t + new Vector3(0.12f, 1.58f, z * 0.74f), new Vector3(0.06f, 0.45f, 0.04f));
                k.Box(Metal, t + new Vector3(1.0f, 1.45f, z * 0.88f), new Vector3(0.04f, 0.14f, 0.1f));
                k.Box(Metal, t + new Vector3(0.55f, 1.2f, z * 0.81f), new Vector3(0.14f, 0.03f, 0.02f));
            }
            // Кузов
            k.Box(Paint, t + new Vector3(-1.1f, 0.78f, 0f), new Vector3(2.1f, 0.12f, 1.55f));
            foreach (float z in new[] { -0.75f, 0.75f })
            {
                k.Box(Paint, t + new Vector3(-1.1f, 1.02f, z), new Vector3(2.1f, 0.4f, 0.06f));
            }
            k.Box(Paint, t + new Vector3(-2.13f, 1.02f, 0f), new Vector3(0.06f, 0.4f, 1.55f));
            k.Box(Red, t + new Vector3(-2.17f, 0.85f, 0.6f), new Vector3(0.03f, 0.08f, 0.15f));
            k.Box(Red, t + new Vector3(-2.17f, 0.85f, -0.6f), new Vector3(0.03f, 0.08f, 0.15f));
            Crate(k, t + new Vector3(-1.5f, 0.84f, -0.3f), new Vector3(0.6f, 0.4f, 0.5f), 8f);
            JerryCan(k, t + new Vector3(-0.6f, 0.84f, 0.4f), 90f, Olive);
            if (level >= 2)
            {
                // Кенгурятник с двумя фарами
                foreach (float z in new[] { -0.45f, 0.45f })
                {
                    k.Tube(Metal, t + new Vector3(2.38f, 0.5f, z), t + new Vector3(2.32f, 1.3f, z), 0.06f, 0.06f, 6);
                    k.Box(Metal, t + new Vector3(2.36f, 1.38f, z), new Vector3(0.14f, 0.16f, 0.2f));
                    k.Box(White, t + new Vector3(2.44f, 1.38f, z), new Vector3(0.02f, 0.12f, 0.16f));
                }
                k.Tube(Metal, t + new Vector3(2.32f, 1.25f, -0.62f), t + new Vector3(2.32f, 1.25f, 0.62f), 0.06f, 0.06f, 6);
                k.Tube(Metal, t + new Vector3(2.38f, 0.8f, -0.78f), t + new Vector3(2.38f, 0.8f, 0.78f), 0.06f, 0.06f, 6);
                // Броневые листы на дверях
                foreach (float z in new[] { -1f, 1f })
                {
                    k.Box(Metal, t + new Vector3(0.45f, 1.12f, z * 0.83f), new Vector3(0.6f, 0.4f, 0.03f));
                }
                // Багажник на крыше кабины: запаска и канистры
                Vector3 rk = t + new Vector3(0.38f, 1.88f, 0f);
                foreach (float z in new[] { -0.68f, 0.68f })
                {
                    k.Box(Metal, rk + new Vector3(0f, 0f, z), new Vector3(1.0f, 0.06f, 0.06f));
                }
                foreach (float x in new[] { -0.48f, 0.48f })
                {
                    k.Box(Metal, rk + new Vector3(x, 0f, 0f), new Vector3(0.06f, 0.06f, 1.4f));
                    foreach (float z in new[] { -0.68f, 0.68f })
                    {
                        k.Box(Metal, rk + new Vector3(x, -0.04f, z), new Vector3(0.05f, 0.1f, 0.05f));
                    }
                }
                Tire(k, rk + new Vector3(0f, 0.15f, -0.25f), Vector3.up, 0.36f, 0.2f, Olive);
                JerryCan(k, rk + new Vector3(0.05f, 0.03f, 0.42f), 0f, Red);
                JerryCan(k, rk + new Vector3(-0.3f, 0.03f, 0.42f), 0f, Olive);
                JerryCan(k, t + new Vector3(-1.85f, 0.84f, 0.45f), 90f, Red);
                // Задняя стена с верстаком и полкой
                k.Box(Barn, new Vector3(0f, (h - 0.15f) / 2f, -hz - 0.05f), new Vector3(hx * 2f, h - 0.15f, 0.08f));
                // Снаружи задней стены: окно над верстаком, латки, запаска на гвозде, канистра
                Window(k, new Vector3(-2.0f, 1.6f, -hz - 0.09f), Vector3.back, 1, false, 0.8f, 0.5f);
                k.Box(Galv, new Vector3(0.9f, 0.8f, -hz - 0.11f), new Vector3(1.4f, 0.9f, 0.025f),
                    Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(0f, 0f, -4f));
                k.Box(Roof, new Vector3(2.2f, 1.6f, -hz - 0.11f), new Vector3(0.9f, 0.7f, 0.025f),
                    Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(0f, 0f, 7f));
                k.Ring(Dark, new Vector3(-0.4f, 1.3f, -hz - 0.2f), Quaternion.LookRotation(Vector3.back), 0.28f, 0.1f, 14);
                k.Tube(Stone, new Vector3(-0.4f, 1.3f, -hz - 0.16f), new Vector3(-0.4f, 1.3f, -hz - 0.24f), 0.16f, 0.16f, 10);
                JerryCan(k, new Vector3(1.9f, 0f, -hz - 0.25f), 8f, Olive);
                Workbench(k, new Vector3(-2.0f, 0f, -hz + 0.45f), 0f, 1.6f);
                k.Box(Deck, new Vector3(1.6f, 1.5f, -hz + 0.2f), new Vector3(1.8f, 0.05f, 0.35f));
                JerryCan(k, new Vector3(1.0f, 1.53f, -hz + 0.2f), 0f, Red);
                JerryCan(k, new Vector3(1.4f, 1.53f, -hz + 0.2f), 0f, Olive);
                Crate(k, new Vector3(2.0f, 1.53f, -hz + 0.2f), new Vector3(0.45f, 0.3f, 0.3f));
                for (int i = 0; i < 5; i++)
                {
                    k.Box(i % 2 == 0 ? Metal : Red, new Vector3(-0.8f + i * 0.2f, 1.6f, -hz + 0.03f), new Vector3(0.04f, 0.35f, 0.03f), Quaternion.Euler(0f, 0f, (i - 2) * 10f));
                }
            }
            return k;
        }
    }
}
