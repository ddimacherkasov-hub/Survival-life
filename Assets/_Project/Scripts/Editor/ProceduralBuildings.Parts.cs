using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>Детали для моделей построек: ящики, бочки, мешки с песком, колёса, проволока, крыши, окна.</summary>
    public static partial class ProceduralBuildings
    {
        private static Quaternion Yaw(float degrees) => Quaternion.Euler(0f, degrees, 0f);

        /// <summary>Деревянный ящик (низ в bottom). military — зелёный армейский с защёлками.</summary>
        private static void Crate(Kit k, Vector3 bottom, Vector3 size, float yaw = 0f, bool military = false)
        {
            Quaternion r = Yaw(yaw);
            Vector3 c = bottom + Vector3.up * (size.y / 2f);
            if (military)
            {
                k.Box(Olive, c, size, r);
                k.Box(Olive, c + Vector3.up * (size.y / 2f - 0.04f), new Vector3(size.x + 0.04f, 0.07f, size.z + 0.04f), r);
                foreach (float s in new[] { -0.3f, 0.3f })
                {
                    k.Box(Metal, bottom + r * new Vector3(size.x * s, size.y * 0.72f, size.z / 2f + 0.015f),
                        new Vector3(0.08f, 0.1f, 0.03f), r);
                }
                return;
            }
            k.Box(Barn, c, size, r);
            foreach (float y in new[] { 0.05f, size.y - 0.05f })
            {
                k.Box(Wood, bottom + Vector3.up * y, new Vector3(size.x + 0.03f, 0.08f, size.z + 0.03f), r);
            }
            float diag = Mathf.Sqrt(size.x * size.x + size.y * size.y) - 0.1f;
            float angle = Mathf.Atan2(size.y, size.x) * Mathf.Rad2Deg;
            k.Box(Wood, c + r * new Vector3(0f, 0f, size.z / 2f + 0.015f), new Vector3(diag, 0.07f, 0.03f),
                r * Quaternion.Euler(0f, 0f, angle));
        }

        /// <summary>Деревянная бочка с обручами.</summary>
        private static void Barrel(Kit k, Vector3 bottom, float r = 0.33f, float h = 0.9f)
        {
            k.Cylinder(Wood, bottom, r, h, 14, 0.12f);
            k.Cylinder(Metal, bottom + Vector3.up * (h * 0.16f), r * 1.1f, 0.06f, 14, 0f);
            k.Cylinder(Metal, bottom + Vector3.up * (h * 0.76f), r * 1.1f, 0.06f, 14, 0f);
            k.Cylinder(Dark, bottom + Vector3.up * h, r * 0.92f, 0.01f, 14, 0f);
        }

        /// <summary>Железная бочка (200 л) с рёбрами.</summary>
        private static void Drum(Kit k, Vector3 bottom, int mat, float r = 0.3f, float h = 0.88f)
        {
            k.Cylinder(mat, bottom, r, h, 14, 0f);
            k.Cylinder(mat, bottom + Vector3.up * (h * 0.33f), r + 0.015f, 0.03f, 14, 0f);
            k.Cylinder(mat, bottom + Vector3.up * (h * 0.66f), r + 0.015f, 0.03f, 14, 0f);
            k.Cylinder(Metal, bottom + Vector3.up * h, r * 0.95f, 0.02f, 14, 0f);
            k.Cylinder(Metal, bottom + new Vector3(r * 0.5f, h + 0.02f, 0f), 0.04f, 0.03f, 6, 0f);
        }

        /// <summary>Канистра.</summary>
        private static void JerryCan(Kit k, Vector3 bottom, float yaw, int mat = Red)
        {
            Quaternion r = Yaw(yaw);
            k.Box(mat, bottom + Vector3.up * 0.23f, new Vector3(0.34f, 0.46f, 0.16f), r);
            k.Box(mat, bottom + Vector3.up * 0.23f, new Vector3(0.28f, 0.4f, 0.18f), r);
            k.Box(Metal, bottom + r * new Vector3(-0.04f, 0.48f, 0f), new Vector3(0.16f, 0.04f, 0.05f), r);
            k.Tube(Metal, bottom + r * new Vector3(0.12f, 0.46f, 0f), bottom + r * new Vector3(0.14f, 0.54f, 0f), 0.03f, 0.03f, 6);
        }

        /// <summary>Покрышка: ось — направление axis.</summary>
        private static void Tire(Kit k, Vector3 center, Vector3 axis, float r = 0.36f, float width = 0.22f, int hub = Metal)
        {
            axis = axis.normalized;
            k.Tube(Dark, center - axis * width / 2f, center + axis * width / 2f, r, r, 14);
            k.Tube(hub, center - axis * width * 0.55f, center + axis * width * 0.55f, r * 0.5f, r * 0.5f, 10);
        }

        private static readonly Vector2[] BagProfile =
        {
            new(-0.17f, 0f), new(-0.12f, -0.085f), new(0f, -0.11f), new(0.12f, -0.085f),
            new(0.17f, 0f), new(0.12f, 0.085f), new(0f, 0.11f), new(-0.12f, 0.085f)
        };

        /// <summary>Мешок с песком: центр, направление длинной стороны.</summary>
        private static void Bag(Kit k, Vector3 center, Vector3 along, float roll = 0f)
        {
            Quaternion r = Quaternion.LookRotation(along.normalized) * Quaternion.Euler(0f, 0f, roll);
            k.Prism(Sandbag, center, r, BagProfile, 0.52f);
            // Завязки на торцах — тёмные «хвостики», мешок не читается как кирпич
            k.Box(Shade, center + r * new Vector3(0f, 0.01f, 0.28f), new Vector3(0.12f, 0.12f, 0.06f), r);
            k.Box(Shade, center + r * new Vector3(0f, 0.01f, -0.28f), new Vector3(0.12f, 0.12f, 0.06f), r);
        }

        /// <summary>Ряд мешков от a до b в несколько слоёв (кладка вразбежку).</summary>
        private static void BagRow(Kit k, Vector3 a, Vector3 b, int layers, float y0 = 0f)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            d /= len;
            int n = 0;
            for (int l = 0; l < layers; l++)
            {
                float shift = l % 2 == 0 ? 0.28f : 0.56f;
                for (float t = shift; t <= len - 0.2f; t += 0.57f)
                {
                    // Мешки чуть вразнобой — иначе ряд сливается в одно «бревно»
                    float yaw = (n * 37 % 9 - 4) * 1.5f;
                    Vector3 side = Vector3.Cross(Vector3.up, d) * ((n * 53 % 5 - 2) * 0.012f);
                    float dy = (n * 29 % 5 - 2) * 0.01f, roll = (n * 41 % 5 - 2) * 2.5f;
                    Bag(k, a + d * t + side + Vector3.up * (y0 + 0.11f + l * 0.2f + dy), Yaw(yaw) * d, roll);
                    n++;
                }
            }
        }

        /// <summary>Мешки дугой по эллипсу (углы в градусах, 0 — +X, 90 — +Z).</summary>
        private static void BagArc(Kit k, Vector3 center, float rx, float rz, float from, float to, int layers)
        {
            for (int l = 0; l < layers; l++)
            {
                float arc = (to - from) * Mathf.Deg2Rad * (rx + rz) / 2f;
                int n = Mathf.Max(1, Mathf.RoundToInt(arc / 0.5f));
                float shift = l % 2 == 0 ? 0f : 0.5f;
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(from, to, (i + 0.5f + shift * (i < n - 1 ? 1 : 0)) / n) * Mathf.Deg2Rad;
                    int h = l * 31 + i * 17;
                    Vector3 p = center + new Vector3(Mathf.Cos(a) * rx, 0.11f + l * 0.2f + (h % 5 - 2) * 0.01f, Mathf.Sin(a) * rz);
                    Vector3 tangent = new Vector3(-Mathf.Sin(a) * rx, 0f, Mathf.Cos(a) * rz);
                    Bag(k, p, tangent, (h % 5 - 2) * 2.5f);
                }
            }
        }

        /// <summary>Заострённый кол / бревно частокола.</summary>
        private static void Stake(Kit k, Vector3 bottom, float h, float r, Quaternion lean, int mat = Wood)
        {
            Vector3 up = lean * Vector3.up;
            Vector3 top = bottom + up * h;
            k.Tube(mat, bottom, top, r, r, 7);
            k.Tube(mat, top, top + up * (r * 2.6f), r, 0f, 7, false);
        }

        /// <summary>Спираль колючей проволоки от a до b.</summary>
        private static void Barbed(Kit k, Vector3 a, Vector3 b, float radius = 0.2f)
        {
            Vector3 d = b - a;
            int n = Mathf.Max(2, Mathf.RoundToInt(d.magnitude / 0.16f));
            Quaternion rot = Quaternion.LookRotation(d.normalized);
            for (int i = 0; i <= n; i++)
            {
                k.Ring(Metal, a + d * (i / (float)n), rot * Yaw(i % 2 == 0 ? 18f : -18f), radius, 0.022f, 8);
            }
        }

        /// <summary>Прожектор на кронштейне, светит по направлению facing.</summary>
        private static void Floodlight(Kit k, Vector3 pos, Vector3 facing, float s = 1f)
        {
            Quaternion r = Quaternion.LookRotation(facing.normalized) * Quaternion.Euler(20f, 0f, 0f);
            k.Box(Metal, pos, new Vector3(0.42f, 0.32f, 0.2f) * s, r);
            k.Box(White, pos + r * new Vector3(0f, 0f, 0.105f * s), new Vector3(0.34f, 0.24f, 0.02f) * s, r);
            k.Box(Metal, pos - r * new Vector3(0f, 0f, 0.16f * s), new Vector3(0.06f, 0.06f, 0.2f) * s, r);
        }

        /// <summary>Двускатная крыша, конёк вдоль X. center — середина по низу свеса (уровень стен).</summary>
        private static void GableRoof(Kit k, Vector3 center, float width, float depth, float rise, int mat,
            float overhang = 0.4f, float side = 0.3f, int[] patchMats = null, bool barge = true)
        {
            float run = depth / 2f, slope = Mathf.Sqrt(run * run + rise * rise);
            Vector3 ridge = center + Vector3.up * rise;
            foreach (float sz in new[] { 1f, -1f })
            {
                Vector3 down = new Vector3(0f, -rise, sz * run).normalized;
                Vector3 up = new Vector3(0f, run, sz * rise).normalized;
                Quaternion rot = Quaternion.LookRotation(down, up);
                float len = slope + overhang + 0.05f;
                Vector3 mid = ridge + down * (len / 2f - 0.05f) + up * 0.05f;
                if (patchMats == null)
                {
                    k.Box(mat, mid, new Vector3(width + side * 2f, 0.08f, len), rot);
                }
                else
                {
                    // Лоскутная крыша: листы разного металла
                    int cols = 4, rows = 2, i = sz > 0 ? 0 : 3;
                    float cw = (width + side * 2f) / cols, rh = len / rows;
                    for (int cx = 0; cx < cols; cx++)
                    {
                        for (int ry = 0; ry < rows; ry++)
                        {
                            int m = patchMats[(i++ * 7 + cx * 3 + ry) % patchMats.Length];
                            Vector3 p = mid + rot * new Vector3(-((width + side * 2f) / 2f) + cw * (cx + 0.5f),
                                (cx + ry) % 2 * 0.015f, -len / 2f + rh * (ry + 0.5f));
                            k.Box(m, p, new Vector3(cw + 0.06f, 0.07f, rh + 0.08f), rot);
                        }
                    }
                }
                if (barge)
                {
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        k.Box(Wood, mid + new Vector3(sx * (width / 2f + side - 0.04f), 0f, 0f) - up * 0.08f,
                            new Vector3(0.08f, 0.22f, len), rot);
                    }
                }
            }
            k.Box(mat == Galv || patchMats != null ? Metal : mat == Barn || mat == Deck ? Wood : mat, ridge + Vector3.up * 0.08f, new Vector3(width + side * 2f, 0.1f, 0.3f));
        }

        /// <summary>Фронтоны (треугольники) под двускатной крышей на торцах ±X.</summary>
        private static void Gables(Kit k, Vector3 center, float width, float depth, float rise, int mat)
        {
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 b = center + new Vector3(sx * width / 2f, 0f, 0f);
                k.Tri(mat, b + new Vector3(0f, 0f, -depth / 2f), b + new Vector3(0f, 0f, depth / 2f), b + Vector3.up * rise,
                    new Vector3(sx, 0f, 0f));
            }
        }

        /// <summary>Односкатный навес: высокий край у zBack, низкий у zFront (по X от x0 до x1).</summary>
        private static void ShedRoof(Kit k, float x0, float x1, float zBack, float zFront, float yBack, float yFront,
            int mat, float thick = 0.07f)
        {
            Vector3 hi = new Vector3(0f, yBack, zBack), lo = new Vector3(0f, yFront, zFront);
            Vector3 down = (lo - hi).normalized;
            Vector3 up = Vector3.Cross(down, Vector3.right).normalized;
            if (up.y < 0f)
            {
                up = -up;
            }
            k.Box(mat, new Vector3((x0 + x1) / 2f, 0f, 0f) + (hi + lo) / 2f + up * (thick / 2f),
                new Vector3(Mathf.Abs(x1 - x0), thick, Vector3.Distance(hi, lo)), Quaternion.LookRotation(down, up));
        }

        /// <summary>Окно: тёмное стекло, рама, крестовина; доски наискось или решётка.</summary>
        private static void Window(Kit k, Vector3 center, Vector3 normal, int boards, bool bars = false,
            float ww = 1.0f, float wh = 1.1f)
        {
            Quaternion rot = Quaternion.LookRotation(normal);
            Vector3 P(float x, float y, float z) => center + rot * new Vector3(x, y, z);
            k.Box(Shade, P(0f, 0f, 0.01f), new Vector3(ww, wh, 0.04f), rot);
            k.Box(Wood, P(0f, wh / 2f + 0.05f, 0.05f), new Vector3(ww + 0.24f, 0.1f, 0.1f), rot);
            k.Box(Wood, P(0f, -wh / 2f - 0.06f, 0.07f), new Vector3(ww + 0.34f, 0.1f, 0.16f), rot);
            k.Box(Wood, P(-ww / 2f - 0.06f, 0f, 0.05f), new Vector3(0.1f, wh, 0.1f), rot);
            k.Box(Wood, P(ww / 2f + 0.06f, 0f, 0.05f), new Vector3(0.1f, wh, 0.1f), rot);
            k.Box(Wood, P(0f, 0f, 0.03f), new Vector3(0.05f, wh, 0.05f), rot);
            k.Box(Wood, P(0f, 0.05f, 0.03f), new Vector3(ww, 0.05f, 0.05f), rot);
            if (bars)
            {
                for (float x = -ww / 2f + 0.12f; x < ww / 2f; x += 0.17f)
                {
                    k.Box(Metal, P(x, 0f, 0.1f), new Vector3(0.035f, wh + 0.1f, 0.035f), rot);
                }
                k.Box(Metal, P(0f, wh / 2f - 0.05f, 0.1f), new Vector3(ww + 0.1f, 0.05f, 0.04f), rot);
                k.Box(Metal, P(0f, -wh / 2f + 0.05f, 0.1f), new Vector3(ww + 0.1f, 0.05f, 0.04f), rot);
            }
            float[] ys = { 0.3f, -0.05f, -0.35f };
            float[] tilt = { -11f, 7f, -4f };
            for (int i = 0; i < boards && i < 3; i++)
            {
                Quaternion b = rot * Quaternion.Euler(0f, 0f, tilt[i]);
                k.Box(Wood, P(0.03f * i, ys[i], bars ? 0.15f : 0.12f), new Vector3(ww + 0.45f, 0.17f, 0.05f), b);
            }
        }

        /// <summary>Жалюзи в фронтоне.</summary>
        private static void Vent(Kit k, Vector3 center, Vector3 normal)
        {
            Quaternion rot = Quaternion.LookRotation(normal);
            k.Box(Wood, center + rot * new Vector3(0f, 0f, 0.005f), new Vector3(0.66f, 0.76f, 0.01f), rot);
            k.Box(Dark, center + rot * new Vector3(0f, 0f, 0.02f), new Vector3(0.5f, 0.6f, 0.02f), rot);
            for (int i = 0; i < 4; i++)
            {
                k.Box(Wood, center + rot * new Vector3(0f, -0.21f + i * 0.14f, 0.08f), new Vector3(0.5f, 0.05f, 0.04f),
                    rot * Quaternion.Euler(30f, 0f, 0f));
            }
        }

        /// <summary>Перила между двумя точками на высоте baseY: брусья и балясины, часть выбита или покосилась.</summary>
        private static void Rail(Kit k, Vector3 a, Vector3 b, float baseY, System.Random rnd, float h = 0.85f)
        {
            Vector3 along = b - a;
            float len = along.magnitude;
            Quaternion rot = Quaternion.LookRotation(along.normalized);
            Vector3 mid = (a + b) / 2f;
            k.Box(Wood, mid + new Vector3(0f, baseY + h, 0f), new Vector3(0.08f, 0.07f, len), rot);
            k.Box(Wood, mid + new Vector3(0f, baseY + 0.15f, 0f), new Vector3(0.06f, 0.06f, len), rot);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.28f));
            for (int i = 1; i < n; i++)
            {
                double roll = rnd.NextDouble();
                if (roll < 0.12)
                {
                    continue;
                }
                Vector3 p = a + along * (i / (float)n) + new Vector3(0f, baseY + h * 0.56f, 0f);
                k.Box(Wood, p, new Vector3(0.05f, h - 0.15f, 0.05f), rot * Quaternion.Euler(roll > 0.9 ? 14f : 0f, 0f, 0f));
            }
        }

        /// <summary>Стопка покрышек (кольца с серой ступицей) — для задворков.</summary>
        private static void TireStack(Kit k, Vector3 bottom, int count, float r = 0.28f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 c = bottom + new Vector3(0.03f * (i % 2), 0.1f + i * 0.2f, 0f);
                k.Ring(Dark, c, Quaternion.Euler(90f + (i == count - 1 ? 8f : 0f), i * 25f, 0f), r - 0.04f, 0.1f, 14);
                k.Cylinder(Stone, c + Vector3.down * 0.08f, r * 0.6f, 0.02f, 10, 0f);
            }
        }

        /// <summary>Лист (жесть, доска), прислонённый к стене: низ на земле в bottom, стена в сторону wall.</summary>
        private static void LeanSheet(Kit k, int mat, Vector3 bottom, Vector3 wall, float width, float height, float lean = 11f)
        {
            Quaternion rot = Quaternion.LookRotation(-wall.normalized) * Quaternion.Euler(-lean, 0f, 0f);
            k.Box(mat, bottom + rot * new Vector3(0f, height / 2f, 0f), new Vector3(width, height, 0.03f), rot);
        }

        /// <summary>Приставная лестница от низа до верха.</summary>
        private static void Ladder(Kit k, Vector3 bottom, Vector3 top, float width = 0.45f)
        {
            Vector3 along = top - bottom;
            Vector3 side = Vector3.Cross(along, Vector3.up).normalized * (width / 2f);
            k.Tube(Wood, bottom - side, top - side, 0.035f, 0.035f, 5);
            k.Tube(Wood, bottom + side, top + side, 0.035f, 0.035f, 5);
            int n = Mathf.Max(2, Mathf.RoundToInt(along.magnitude / 0.32f));
            for (int i = 1; i < n; i++)
            {
                Vector3 p = bottom + along * (i / (float)n);
                k.Tube(Wood, p - side, p + side, 0.025f, 0.025f, 4, false);
            }
        }

        /// <summary>Столб (низ в bottom).</summary>
        private static void Post(Kit k, Vector3 bottom, float h, float s = 0.14f, int mat = Wood) =>
            k.Box(mat, bottom + Vector3.up * (h / 2f), new Vector3(s, h, s));

        /// <summary>Верстак: столешница, ножки, полка; тиски на краю.</summary>
        private static void Workbench(Kit k, Vector3 bottom, float yaw, float w = 1.8f, bool vise = true)
        {
            Quaternion r = Yaw(yaw);
            Vector3 P(float x, float y, float z) => bottom + r * new Vector3(x, y, z);
            k.Box(Deck, P(0f, 0.86f, 0f), new Vector3(w, 0.08f, 0.7f), r);
            k.Box(Deck, P(0f, 0.3f, 0f), new Vector3(w - 0.1f, 0.05f, 0.6f), r);
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    k.Box(Wood, P(sx * (w / 2f - 0.08f), 0.41f, sz * 0.27f), new Vector3(0.08f, 0.82f, 0.08f), r);
                }
            }
            if (vise)
            {
                k.Box(Red, P(-w / 2f + 0.25f, 0.98f, 0.18f), new Vector3(0.2f, 0.16f, 0.26f), r);
                k.Box(Red, P(-w / 2f + 0.25f, 1.02f, 0.36f), new Vector3(0.18f, 0.12f, 0.06f), r);
                k.Tube(Metal, P(-w / 2f + 0.15f, 1.0f, 0.42f), P(-w / 2f + 0.35f, 1.0f, 0.42f), 0.015f, 0.015f, 5);
            }
            // Инструменты на столе
            k.Box(Metal, P(0.1f, 0.91f, 0.05f), new Vector3(0.35f, 0.03f, 0.06f), r * Yaw(20f));
            k.Box(Red, P(0.45f, 0.93f, -0.1f), new Vector3(0.12f, 0.06f, 0.2f), r);
            k.Box(White, P(-0.2f, 0.905f, -0.15f), new Vector3(0.4f, 0.01f, 0.3f), r * Yaw(-12f));
        }

        /// <summary>Шестерня/обод лёжа (хлам).</summary>
        private static void Gear(Kit k, Vector3 center, float r, Quaternion rot)
        {
            Vector3 n = rot * Vector3.up;
            k.Tube(Metal, center - n * 0.03f, center + n * 0.03f, r, r, 10);
            for (int i = 0; i < 8; i++)
            {
                Vector3 d = rot * Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                k.Box(Metal, center + d * (r + 0.04f), new Vector3(0.06f, 0.06f, 0.08f), Quaternion.LookRotation(d, n));
            }
        }

        /// <summary>Газовый баллон.</summary>
        private static void GasBottle(Kit k, Vector3 bottom, int mat, float h = 1.1f)
        {
            k.Tube(mat, bottom, bottom + Vector3.up * (h - 0.12f), 0.13f, 0.13f, 10);
            k.Tube(mat, bottom + Vector3.up * (h - 0.12f), bottom + Vector3.up * h, 0.13f, 0.05f, 10);
            k.Tube(Metal, bottom + Vector3.up * h, bottom + Vector3.up * (h + 0.08f), 0.03f, 0.03f, 6);
        }

        /// <summary>Красный крест на белом (вывеска).</summary>
        private static void RedCross(Kit k, Vector3 center, Vector3 normal, float size)
        {
            Quaternion r = Quaternion.LookRotation(normal);
            k.Box(White, center, new Vector3(size, size, 0.03f), r);
            k.Box(Red, center + r * new Vector3(0f, 0f, 0.02f), new Vector3(size * 0.65f, size * 0.2f, 0.02f), r);
            k.Box(Red, center + r * new Vector3(0f, 0f, 0.02f), new Vector3(size * 0.2f, size * 0.65f, 0.02f), r);
        }
    }
}
