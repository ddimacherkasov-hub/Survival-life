using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>Большие постройки и оборона: Дом, Склад, Мастерская, Частокол, Турель.</summary>
    public static partial class ProceduralBuildings
    {
        // ---------- Дом ----------

        /// <summary>
        /// Дом деда. 1 — облезлая обшивка, заколоченные окна. 2 — мешки с песком у цоколя, жестяные латки на стенах,
        /// решётки на окнах, солнечная панель. 3 — смотровая площадка на крыше, прожектор, антенна, флаг с ростком.
        /// </summary>
        private static Kit House(int level)
        {
            var k = new Kit();
            var rnd = new System.Random(7);
            const float w = 6f, d = 4.4f, plinth = 0.35f, wallH = 2.5f;
            float hx = w / 2f, hz = d / 2f, top = plinth + wallH, rise = 1.6f, ridgeY = top + rise;

            k.Box(Stone, new Vector3(0f, plinth / 2f, 0f), new Vector3(w + 0.2f, plinth, d + 0.2f));
            k.Box(Siding, new Vector3(0f, plinth + wallH / 2f, 0f), new Vector3(w, wallH, d));
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    k.Box(Wood, new Vector3(sx * (hx + 0.02f), plinth + wallH / 2f, sz * (hz + 0.02f)), new Vector3(0.16f, wallH, 0.16f));
                }
            }
            Gables(k, new Vector3(0f, top, 0f), w, d, rise, Siding);
            k.Box(Wood, new Vector3(0f, top - 0.06f, hz + 0.03f), new Vector3(w + 0.1f, 0.14f, 0.08f));
            k.Box(Wood, new Vector3(0f, top - 0.06f, -hz - 0.03f), new Vector3(w + 0.1f, 0.14f, 0.08f));

            // Крыша + водостоки + заплатки
            GableRoof(k, new Vector3(0f, top, 0f), w, d, rise, Roof, 0.45f, 0.35f);
            float run = hz, slope = Mathf.Sqrt(run * run + rise * rise);
            foreach (float sz in new[] { 1f, -1f })
            {
                Vector3 down = new Vector3(0f, -rise, sz * run).normalized, up = new Vector3(0f, run, sz * rise).normalized;
                Quaternion rot = Quaternion.LookRotation(down, up);
                Vector3 ridge = new Vector3(0f, ridgeY, 0f);
                k.Box(Metal, ridge + down * (slope + 0.45f) + new Vector3(0f, -0.05f, 0f), new Vector3(w + 0.7f, 0.09f, 0.12f));
                Vector2[] patches = sz > 0
                    ? new[] { new Vector2(-1.6f, 0.9f), new Vector2(0.9f, 1.7f), new Vector2(2.1f, 0.6f) }
                    : new[] { new Vector2(-0.8f, 1.4f) };
                foreach (Vector2 p in patches)
                {
                    k.Box(Metal, ridge + down * p.y + up * 0.1f + new Vector3(p.x, 0f, 0f), new Vector3(0.85f, 0.02f, 0.65f),
                        rot * Yaw(p.x * 7f));
                }
                if (level >= 2 && sz > 0)
                {
                    // Солнечная панель
                    Vector3 c = ridge + down * 1.1f + up * 0.16f + new Vector3(-0.3f, 0f, 0f);
                    k.Box(Metal, c - up * 0.05f, new Vector3(1.3f, 0.05f, 0.9f), rot);
                    k.Box(Solar, c, new Vector3(1.2f, 0.04f, 0.8f), rot);
                }
            }

            // Труба
            k.Box(Brick, new Vector3(1.6f, (top + ridgeY + 0.9f) / 2f, -0.9f), new Vector3(0.6f, ridgeY + 0.9f - top, 0.6f));
            k.Box(Stone, new Vector3(1.6f, ridgeY + 0.95f, -0.9f), new Vector3(0.74f, 0.12f, 0.74f));
            k.Box(Dark, new Vector3(1.6f, ridgeY + 1.015f, -0.9f), new Vector3(0.38f, 0.02f, 0.38f));

            // Дверь (приоткрыта)
            float doorX = -0.6f;
            k.Box(Dark, new Vector3(doorX, plinth + 1f, hz + 0.01f), new Vector3(0.9f, 2f, 0.04f));
            k.Box(Wood, new Vector3(doorX - 0.5f, plinth + 1.05f, hz + 0.04f), new Vector3(0.1f, 2.1f, 0.08f));
            k.Box(Wood, new Vector3(doorX + 0.5f, plinth + 1.05f, hz + 0.04f), new Vector3(0.1f, 2.1f, 0.08f));
            k.Box(Wood, new Vector3(doorX, plinth + 2.1f, hz + 0.04f), new Vector3(1.1f, 0.12f, 0.08f));
            Quaternion open = Yaw(-65f);
            Vector3 hinge = new Vector3(doorX - 0.45f, plinth + 1f, hz + 0.05f);
            k.Box(level >= 2 ? Metal : Wood, hinge + open * new Vector3(0.43f, 0f, 0f), new Vector3(0.86f, 1.95f, 0.06f), open);

            // Окна: 1 — доски, 2+ — решётки (кое-где ещё доска)
            bool bars = level >= 2;
            float wy = plinth + 1.35f;
            Window(k, new Vector3(-2.05f, wy, hz), Vector3.forward, bars ? 1 : 2, bars);
            Window(k, new Vector3(2.0f, wy, hz), Vector3.forward, bars ? 0 : 3, bars);
            Window(k, new Vector3(hx, wy, -1.05f), Vector3.right, bars ? 1 : 3, bars);
            Window(k, new Vector3(hx, wy, 1.05f), Vector3.right, bars ? 0 : 2, bars);
            Window(k, new Vector3(-hx, wy, 0f), Vector3.left, 0, bars);
            Window(k, new Vector3(1.2f, wy, -hz), Vector3.back, 0, bars);
            Window(k, new Vector3(-1.8f, wy, -hz), Vector3.back, 2, bars);
            Vent(k, new Vector3(hx, top + 0.6f, 0f), Vector3.right);
            Vent(k, new Vector3(-hx, top + 0.6f, 0f), Vector3.left);

            if (level >= 2)
            {
                // Жестяные латки на стенах
                (Vector3 c, Vector3 n, Vector2 s)[] plates =
                {
                    (new Vector3(hx + 0.02f, plinth + 0.6f, 0f), Vector3.right, new Vector2(1.2f, 0.7f)),
                    (new Vector3(hx + 0.02f, plinth + 2.1f, -1.7f), Vector3.right, new Vector2(0.8f, 0.6f)),
                    (new Vector3(2.4f, plinth + 0.5f, hz + 0.02f), Vector3.forward, new Vector2(1.1f, 0.6f)),
                    (new Vector3(-hx - 0.02f, plinth + 1.9f, 1.4f), Vector3.left, new Vector2(1.0f, 0.8f)),
                    (new Vector3(0f, plinth + 0.8f, -hz - 0.02f), Vector3.back, new Vector2(1.4f, 0.9f)),
                };
                foreach ((Vector3 c, Vector3 n, Vector2 s) in plates)
                {
                    k.Box(Galv, c, new Vector3(s.x, s.y, 0.025f), Quaternion.LookRotation(n) * Quaternion.Euler(0f, 0f, s.x * 3f));
                }
            }

            // Крыльцо
            float px0 = -hx - 0.2f, px1 = 1.2f, pz0 = hz, pz1 = hz + 1.6f, deckY = 0.5f;
            float pcx = (px0 + px1) / 2f, pw = px1 - px0;
            k.Box(Deck, new Vector3(pcx, deckY - 0.07f, (pz0 + pz1) / 2f), new Vector3(pw, 0.14f, pz1 - pz0));
            k.Box(Wood, new Vector3(pcx, deckY - 0.2f, pz1 - 0.05f), new Vector3(pw, 0.14f, 0.1f));
            float[] postsX = { px0 + 0.08f, doorX - 0.62f, doorX + 0.62f, px1 - 0.08f };
            float postZ = pz1 - 0.1f, postTop = top - 0.05f;
            foreach (float x in postsX)
            {
                k.Box(Wood, new Vector3(x, deckY / 2f, postZ), new Vector3(0.18f, deckY, 0.18f));
                k.Box(Wood, new Vector3(x, (deckY + postTop) / 2f, postZ), new Vector3(0.14f, postTop - deckY, 0.14f));
            }
            k.Box(Wood, new Vector3(pcx, postTop - 0.08f, postZ), new Vector3(pw, 0.16f, 0.14f));
            ShedRoof(k, px0 - 0.3f, px1 + 0.1f, hz, pz1 + 0.35f, top + 0.05f, postTop + 0.08f, Roof);
            k.Box(Metal, new Vector3(pcx - 0.7f, (top + postTop) / 2f + 0.12f, (hz + pz1) / 2f + 0.1f), new Vector3(0.8f, 0.02f, 0.6f),
                Quaternion.Euler(-8f, 9f, 0f));
            Rail(k, new Vector3(postsX[0], 0f, postZ), new Vector3(postsX[1], 0f, postZ), deckY, rnd);
            Rail(k, new Vector3(postsX[2], 0f, postZ), new Vector3(postsX[3], 0f, postZ), deckY, rnd);
            Rail(k, new Vector3(px0 + 0.08f, 0f, pz0 + 0.05f), new Vector3(px0 + 0.08f, 0f, postZ), deckY, rnd);
            Rail(k, new Vector3(px1 - 0.08f, 0f, pz0 + 0.05f), new Vector3(px1 - 0.08f, 0f, postZ), deckY, rnd);
            k.Box(Deck, new Vector3(doorX, 0.33f / 2f, pz1 + 0.15f), new Vector3(1.1f, 0.33f, 0.3f));
            k.Box(Deck, new Vector3(doorX, 0.17f / 2f, pz1 + 0.42f), new Vector3(1.1f, 0.17f, 0.26f));
            Vector3 chair = new Vector3(-2.3f, deckY, hz + 0.7f);
            Quaternion cr = Yaw(25f);
            k.Box(Wood, chair + cr * new Vector3(0f, 0.45f, 0f), new Vector3(0.46f, 0.05f, 0.46f), cr);
            k.Box(Wood, chair + cr * new Vector3(0f, 0.72f, -0.21f), new Vector3(0.46f, 0.5f, 0.05f), cr);
            foreach (Vector2 leg in new[] { new Vector2(-0.2f, -0.2f), new Vector2(0.2f, -0.2f), new Vector2(-0.2f, 0.2f), new Vector2(0.2f, 0.2f) })
            {
                k.Box(Wood, chair + cr * new Vector3(leg.x, 0.22f, leg.y), new Vector3(0.05f, 0.45f, 0.05f), cr);
            }

            Barrel(k, new Vector3(hx + 0.5f, 0f, 1.4f), 0.36f, 0.95f);
            k.Box(Metal, new Vector3(hx + 0.2f, top / 2f + 0.25f, hz + 0.3f), new Vector3(0.09f, top + 0.3f, 0.09f));

            if (level >= 2)
            {
                // Мешки с песком у цоколя (кроме прохода к ступеням)
                BagRow(k, new Vector3(-hx - 0.45f, 0f, -hz - 0.2f), new Vector3(-hx - 0.45f, 0f, pz1), 2);
                BagRow(k, new Vector3(-hx - 0.3f, 0f, -hz - 0.4f), new Vector3(hx + 0.3f, 0f, -hz - 0.4f), 2);
                BagRow(k, new Vector3(hx + 0.4f, 0f, -hz - 0.2f), new Vector3(hx + 0.4f, 0f, 0.9f), 2);
                BagRow(k, new Vector3(px0, 0f, pz1 + 0.25f), new Vector3(doorX - 0.65f, 0f, pz1 + 0.25f), 2);
                BagRow(k, new Vector3(doorX + 0.65f, 0f, pz1 + 0.25f), new Vector3(px1 + 0.1f, 0f, pz1 + 0.25f), 2);
            }
            if (level >= 3)
            {
                // Смотровая площадка над коньком вокруг трубы
                float py = ridgeY + 0.35f;
                Vector3 pc = new Vector3(1.0f, py, -0.3f);
                foreach (Vector2 o in new[] { new Vector2(-1.1f, -0.9f), new Vector2(1.1f, -0.9f), new Vector2(-1.1f, 0.9f), new Vector2(1.1f, 0.9f) })
                {
                    float postBase = ridgeY - Mathf.Abs(o.y + pc.z) * rise / run;
                    k.Box(Wood, new Vector3(pc.x + o.x, (postBase + py) / 2f, pc.z + o.y), new Vector3(0.12f, py - postBase, 0.12f));
                }
                k.Box(Deck, pc, new Vector3(2.4f, 0.12f, 2.0f));
                var rr = new System.Random(3);
                Rail(k, pc + new Vector3(-1.15f, -py, -0.95f), pc + new Vector3(1.15f, -py, -0.95f), py, rr, 0.8f);
                Rail(k, pc + new Vector3(-1.15f, -py, 0.95f), pc + new Vector3(1.15f, -py, 0.95f), py, rr, 0.8f);
                Rail(k, pc + new Vector3(1.15f, -py, -0.95f), pc + new Vector3(1.15f, -py, 0.95f), py, rr, 0.8f);
                // Люк-лестница сбоку, прожектор, антенна, флаг
                k.Box(Wood, new Vector3(pc.x - 1.25f, py - 0.6f, pc.z), new Vector3(0.06f, 1.4f, 0.5f), Quaternion.Euler(0f, 0f, 15f));
                Post(k, pc + new Vector3(-1.05f, 0f, 0.85f), 1.0f, 0.08f, Metal);
                Floodlight(k, pc + new Vector3(-1.05f, 1.05f, 0.85f), new Vector3(-0.3f, -0.2f, 1f));
                k.Tube(Metal, pc + new Vector3(0.9f, 0f, -0.8f), pc + new Vector3(0.9f, 2.8f, -0.8f), 0.03f, 0.015f, 5);
                k.Tube(Metal, pc + new Vector3(0.6f, 2.4f, -0.8f), pc + new Vector3(1.2f, 2.4f, -0.8f), 0.012f, 0.012f, 4);
                k.Tube(Metal, pc + new Vector3(0.7f, 2.0f, -0.8f), pc + new Vector3(1.1f, 2.0f, -0.8f), 0.012f, 0.012f, 4);
                Vector3 pole = pc + new Vector3(1.05f, 0f, 0.85f);
                k.Tube(Wood, pole, pole + Vector3.up * 2.3f, 0.04f, 0.03f, 6);
                k.Box(CanvasTan, pole + new Vector3(0.48f, 1.95f, 0f), new Vector3(0.9f, 0.6f, 0.02f), Quaternion.Euler(0f, 0f, -4f));
                k.Box(Leaf, pole + new Vector3(0.48f, 1.88f, 0.015f), new Vector3(0.05f, 0.26f, 0.02f));
                k.Box(Leaf, pole + new Vector3(0.40f, 2.0f, 0.015f), new Vector3(0.16f, 0.08f, 0.02f), Quaternion.Euler(0f, 0f, 30f));
                k.Box(Leaf, pole + new Vector3(0.56f, 2.02f, 0.015f), new Vector3(0.16f, 0.08f, 0.02f), Quaternion.Euler(0f, 0f, -30f));
            }
            return k;
        }

        // ---------- Склад ----------

        /// <summary>
        /// Склад-амбар: фронтон с воротами к двору. 1 — ящики и бочки. 2 — навес со стеллажами сбоку, канистры.
        /// 3 — таль на балке, поддоны с мешками, сейф. 4 — железные ворота, прожектор, армейские ящики, бочки, сетка.
        /// </summary>
        private static Kit Storage(int level)
        {
            var k = new Kit();
            const float w = 4.6f, d = 5.0f, wallH = 2.7f, rise = 1.9f;
            float hx = w / 2f, hz = d / 2f;
            // Амбар: конёк вдоль Z — строим «повёрнутым»: ширина по X — фронтон спереди (+Z)
            k.Box(Stone, new Vector3(0f, 0.12f, 0f), new Vector3(w + 0.15f, 0.24f, d + 0.15f));
            k.Box(Barn, new Vector3(0f, 0.24f + wallH / 2f, 0f), new Vector3(w, wallH, d));
            float top = 0.24f + wallH;
            foreach (float sz in new[] { -1f, 1f })
            {
                Vector3 b = new Vector3(0f, top, sz * hz);
                k.Tri(Barn, b + new Vector3(-hx, 0f, 0f), b + new Vector3(hx, 0f, 0f), b + Vector3.up * rise, new Vector3(0f, 0f, sz));
            }
            // Крыша вдоль Z: двускатная, повернутая на 90°
            float run = hx, slope = Mathf.Sqrt(run * run + rise * rise), len = d + 0.7f;
            foreach (float sx in new[] { 1f, -1f })
            {
                Vector3 down = new Vector3(sx * run, -rise, 0f).normalized, up = new Vector3(sx * rise, run, 0f).normalized;
                Vector3 ridge = new Vector3(0f, top + rise, 0f);
                float sl = slope + 0.4f;
                Vector3 mid = ridge + down * (sl / 2f - 0.05f) + up * 0.05f;
                Quaternion rot = Quaternion.LookRotation(Vector3.forward, up);
                // Лист по склону: локальная X = вниз по скату
                Quaternion slab = Quaternion.LookRotation(Vector3.forward, up);
                k.Box(Roof, mid, new Vector3(sl, 0.08f, len), slab);
                if (level >= 2)
                {
                    k.Box(Deck, mid + up * 0.05f + new Vector3(0f, 0f, sx * 1.1f), new Vector3(1.0f, 0.03f, 1.2f), rot);
                }
                k.Box(Wood, mid + new Vector3(0f, 0f, len / 2f - 0.04f) - up * 0.08f, new Vector3(sl, 0.22f, 0.08f), slab);
                k.Box(Wood, mid - new Vector3(0f, 0f, len / 2f - 0.04f) - up * 0.08f, new Vector3(sl, 0.22f, 0.08f), slab);
            }
            k.Box(Roof, new Vector3(0f, top + rise + 0.08f, 0f), new Vector3(0.3f, 0.1f, len));

            // Ворота
            float gw = 2.2f, gh = 2.3f;
            k.Box(Dark, new Vector3(0f, 0.24f + gh / 2f, hz + 0.01f), new Vector3(gw, gh, 0.04f));
            if (level >= 4)
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    k.Box(Metal, new Vector3(sx * gw / 4f, 0.24f + gh / 2f, hz + 0.05f), new Vector3(gw / 2f - 0.04f, gh, 0.06f));
                    for (int i = 0; i < 3; i++)
                    {
                        k.Box(Metal, new Vector3(sx * gw / 4f, 0.5f + i * 0.85f, hz + 0.09f), new Vector3(gw / 2f - 0.1f, 0.08f, 0.03f));
                    }
                }
                k.Box(Metal, new Vector3(0.15f, 1.3f, hz + 0.1f), new Vector3(0.1f, 0.3f, 0.06f));
                k.Box(Deck, new Vector3(0f, 0.06f, hz + 0.5f), new Vector3(gw, 0.08f, 0.9f), Quaternion.Euler(-6f, 0f, 0f));
                Floodlight(k, new Vector3(1.6f, top + 0.4f, hz + 0.25f), new Vector3(0f, -0.4f, 1f));
            }
            else
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 leaf = new Vector3(sx * gw / 4f, 0.24f + gh / 2f, hz + 0.05f);
                    k.Box(Barn, leaf, new Vector3(gw / 2f - 0.04f, gh, 0.06f));
                    k.Box(Wood, leaf + new Vector3(0f, 0.8f, 0.04f), new Vector3(gw / 2f - 0.1f, 0.12f, 0.04f));
                    k.Box(Wood, leaf + new Vector3(0f, -0.8f, 0.04f), new Vector3(gw / 2f - 0.1f, 0.12f, 0.04f));
                    k.Box(Wood, leaf + new Vector3(0f, 0f, 0.04f), new Vector3(0.12f, 1.9f, 0.04f), Quaternion.Euler(0f, 0f, sx * 28f));
                }
                k.Box(Metal, new Vector3(0f, 1.3f, hz + 0.1f), new Vector3(0.5f, 0.08f, 0.04f));
            }
            k.Box(Wood, new Vector3(0f, 0.24f + gh + 0.08f, hz + 0.05f), new Vector3(gw + 0.3f, 0.14f, 0.1f));
            k.Box(Wood, new Vector3(-gw / 2f - 0.08f, 0.24f + gh / 2f, hz + 0.05f), new Vector3(0.12f, gh, 0.1f));
            k.Box(Wood, new Vector3(gw / 2f + 0.08f, 0.24f + gh / 2f, hz + 0.05f), new Vector3(0.12f, gh, 0.1f));
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    k.Box(Wood, new Vector3(sx * (hx + 0.02f), 0.24f + wallH / 2f, sz * (hz + 0.02f)), new Vector3(0.16f, wallH, 0.16f));
                }
            }
            Window(k, new Vector3(-hx, 1.5f, -0.8f), Vector3.left, 2, false, 0.8f, 0.8f);

            // Ящики и бочки у входа
            Crate(k, new Vector3(-hx - 0.1f, 0f, hz + 0.6f), new Vector3(0.7f, 0.6f, 0.7f), 8f);
            Crate(k, new Vector3(-hx - 0.1f, 0.6f, hz + 0.6f), new Vector3(0.55f, 0.5f, 0.55f), -10f);
            Barrel(k, new Vector3(-hx + 0.6f, 0f, hz + 0.8f));
            Crate(k, new Vector3(hx + 0.3f, 0f, hz - 0.2f), new Vector3(0.75f, 0.65f, 0.75f), -5f);
            Barrel(k, new Vector3(hx + 0.35f, 0f, hz + 0.75f), 0.3f, 0.85f);

            if (level >= 2)
            {
                // Навес справа со стеллажами
                float x0 = hx, x1 = hx + 1.9f;
                foreach (float z in new[] { -hz + 0.2f, 0f, hz - 0.6f })
                {
                    Post(k, new Vector3(x1 - 0.1f, 0f, z), 2.2f);
                }
                k.Box(Roof, new Vector3((x0 + x1) / 2f + 0.1f, 2.45f, -0.2f), new Vector3(x1 - x0 + 0.4f, 0.07f, d - 0.4f), Quaternion.Euler(0f, 0f, -14f));
                for (int s = 0; s < 3; s++)
                {
                    k.Box(Deck, new Vector3(x0 + 0.45f, 0.35f + s * 0.65f, -0.5f), new Vector3(0.7f, 0.05f, 3.2f));
                }
                Post(k, new Vector3(x0 + 0.78f, 0f, -2.0f), 1.7f, 0.06f);
                Post(k, new Vector3(x0 + 0.78f, 0f, 1.0f), 1.7f, 0.06f);
                Crate(k, new Vector3(x0 + 0.45f, 0.38f, -1.4f), new Vector3(0.5f, 0.4f, 0.5f));
                Crate(k, new Vector3(x0 + 0.45f, 1.03f, -0.4f), new Vector3(0.5f, 0.45f, 0.6f), 5f);
                JerryCan(k, new Vector3(x0 + 0.45f, 0.38f, 0.2f), 90f, Olive);
                JerryCan(k, new Vector3(x0 + 0.45f, 0.38f, 0.5f), 90f, Olive);
                JerryCan(k, new Vector3(x0 + 0.45f, 1.68f, -1.0f), 90f);
                Crate(k, new Vector3(x0 + 0.45f, 1.68f, 0.3f), new Vector3(0.45f, 0.35f, 0.5f));
            }
            if (level >= 3)
            {
                // Таль на балке под коньком
                Vector3 beamEnd = new Vector3(0f, top + rise - 0.35f, hz + 0.9f);
                k.Box(Wood, new Vector3(0f, beamEnd.y, hz + 0.35f), new Vector3(0.16f, 0.16f, 1.2f));
                k.Tube(Metal, beamEnd + new Vector3(-0.06f, -0.15f, 0f), beamEnd + new Vector3(0.06f, -0.15f, 0f), 0.12f, 0.12f, 10);
                k.Box(Metal, beamEnd + new Vector3(0f, -0.9f, 0f), new Vector3(0.03f, 1.4f, 0.03f));
                k.Box(Metal, beamEnd + new Vector3(0f, -1.65f, 0f), new Vector3(0.12f, 0.12f, 0.05f));
                // Поддон с мешками и сейф
                Vector3 pal = new Vector3(1.3f, 0f, hz + 1.1f);
                k.Box(Deck, pal + Vector3.up * 0.07f, new Vector3(1.1f, 0.14f, 0.9f), Yaw(10f));
                Bag(k, pal + new Vector3(-0.2f, 0.23f, 0f), Yaw(10f) * Vector3.forward);
                Bag(k, pal + new Vector3(0.2f, 0.23f, 0f), Yaw(10f) * Vector3.forward);
                Bag(k, pal + new Vector3(0f, 0.39f, 0f), Yaw(100f) * Vector3.forward);
                k.Box(Canvas, pal + new Vector3(0.25f, 0.48f, 0.1f), new Vector3(0.5f, 0.05f, 0.5f), Yaw(30f));
                k.Box(Metal, new Vector3(hx + 0.4f, 0.38f + 0.3f, -0.3f), new Vector3(0.5f, 0.55f, 0.5f));
                k.Box(Dark, new Vector3(hx + 0.4f, 0.38f + 0.3f, -0.04f), new Vector3(0.08f, 0.08f, 0.02f));
            }
            if (level >= 4)
            {
                Crate(k, new Vector3(-hx + 0.2f, 0f, hz + 1.5f), new Vector3(0.9f, 0.45f, 0.5f), 5f, true);
                Crate(k, new Vector3(0.6f, 0f, hz + 1.7f), new Vector3(0.9f, 0.4f, 0.5f), -8f, true);
                Drum(k, new Vector3(-hx - 0.45f, 0f, hz - 0.5f), Olive);
                Drum(k, new Vector3(-hx - 0.45f, 0f, hz - 1.15f), Metal);
                Drum(k, new Vector3(-hx - 0.4f, 0f, hz - 1.8f), Olive);
                // Сетка вокруг навеса
                float fx = hx + 2.15f;
                var fence = new[] { new Vector3(hx, 0f, hz + 0.3f), new Vector3(fx, 0f, hz + 0.3f), new Vector3(fx, 0f, -hz) };
                for (int s = 0; s < fence.Length - 1; s++)
                {
                    Vector3 a = fence[s], b = fence[s + 1];
                    Vector3 dir = (b - a).normalized;
                    float l = Vector3.Distance(a, b);
                    for (float t = 0f; t <= l + 0.01f; t += l / Mathf.Max(1, Mathf.RoundToInt(l / 1.2f)))
                    {
                        Post(k, a + dir * t, 1.9f, 0.06f, Metal);
                    }
                    for (float t = 0.1f; t < l; t += 0.12f)
                    {
                        k.Box(Metal, a + dir * t + Vector3.up * 0.95f, new Vector3(0.012f, 1.8f, 0.012f), Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, 0f));
                    }
                    foreach (float y in new[] { 0.1f, 1.0f, 1.85f })
                    {
                        k.Box(Metal, (a + b) / 2f + Vector3.up * y, new Vector3(0.02f, 0.02f, l), Quaternion.LookRotation(dir));
                    }
                    Barbed(k, a + Vector3.up * 2.05f, b + Vector3.up * 2.05f, 0.14f);
                }
            }
            return k;
        }

        // ---------- Мастерская ----------

        /// <summary>
        /// Мастерская-навес. 1 — столбы, лоскутная крыша, верстак с тисками, хлам. 2 — дощатая задняя стена,
        /// инструменты на щите, сварочный аппарат, баллоны. 3 — стены из оцинковки, труба, двигатель.
        /// 4 — стальной каркас, кран-балка с цепью, горн, сверлильный станок, лампа.
        /// </summary>
        private static Kit Workshop(int level)
        {
            var k = new Kit();
            const float w = 5.6f, d = 4.0f, h = 2.6f, rise = 1.5f;
            float hx = w / 2f, hz = d / 2f;
            int postMat = level >= 4 ? Metal : Wood;
            float postS = level >= 4 ? 0.2f : 0.16f;
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    Post(k, new Vector3(sx * (hx - 0.1f), 0f, sz * (hz - 0.1f)), h, postS, postMat);
                }
                // Подкос
                k.Box(Wood, new Vector3(sx * (hx - 0.1f), h - 0.35f, hz - 0.45f), new Vector3(0.08f, 0.8f, 0.08f), Quaternion.Euler(45f, 0f, 0f));
                k.Box(postMat, new Vector3(sx * (hx - 0.1f), h - 0.08f, 0f), new Vector3(0.14f, 0.16f, d));
            }
            k.Box(Dark, new Vector3(0f, 0.02f, 0f), new Vector3(w - 0.2f, 0.04f, d - 0.2f));
            // Конёк от двора вглубь: фронтон открыт во двор, внутрь видно сверху
            k.Frame = Matrix4x4.Rotate(Yaw(90f));
            GableRoof(k, new Vector3(0f, h, 0f), d, w, rise, Roof, 0.35f, 0.3f, new[] { Roof, Galv, Olive, Roof, Deck, Galv });
            k.Frame = Matrix4x4.identity;
            // Стропила на торцах
            foreach (float sz in new[] { -1f, 1f })
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 a = new Vector3(sx * (hx - 0.1f), h, sz * (hz - 0.1f)), b = new Vector3(0f, h + rise - 0.05f, sz * (hz - 0.1f));
                    k.Box(postMat, (a + b) / 2f, new Vector3(0.12f, 0.14f, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a));
                }
                k.Box(postMat, new Vector3(0f, h + 0.05f, sz * (hz - 0.1f)), new Vector3(w - 0.2f, 0.12f, 0.12f));
            }

            Workbench(k, new Vector3(-1.1f, 0f, -hz + 0.6f), 0f, 2.2f);
            // Хлам: шестерни, труба, покрышка
            Gear(k, new Vector3(1.4f, 0.08f, 0.4f), 0.28f, Quaternion.Euler(8f, 0f, 5f));
            Gear(k, new Vector3(1.7f, 0.2f, 0.1f), 0.2f, Quaternion.Euler(-25f, 30f, 10f));
            k.Tube(Metal, new Vector3(0.9f, 0.08f, 0.9f), new Vector3(2.1f, 0.12f, 0.6f), 0.07f, 0.07f, 8);
            k.Box(Metal, new Vector3(1.6f, 0.15f, 0.8f), new Vector3(0.5f, 0.3f, 0.35f), Yaw(25f));
            Tire(k, new Vector3(hx + 0.2f, 0.4f, hz - 0.3f), new Vector3(1f, 0f, 0.25f), 0.4f, 0.24f, Dark);

            if (level >= 2)
            {
                // Задняя стена из досок, щит с инструментами
                k.Box(Barn, new Vector3(0f, h / 2f, -hz + 0.05f), new Vector3(w - 0.2f, h, 0.08f));
                k.Tri(Barn, new Vector3(-hx + 0.1f, h, -hz + 0.05f), new Vector3(hx - 0.1f, h, -hz + 0.05f),
                    new Vector3(0f, h + rise - 0.05f, -hz + 0.05f), Vector3.back);
                k.Box(Wood, new Vector3(1.2f, 1.6f, -hz + 0.12f), new Vector3(1.6f, 0.9f, 0.04f));
                for (int i = 0; i < 6; i++)
                {
                    k.Box(i % 2 == 0 ? Metal : Red, new Vector3(0.6f + i * 0.24f, 1.6f + (i % 3 - 1) * 0.15f, -hz + 0.16f),
                        new Vector3(0.05f, 0.4f, 0.03f), Quaternion.Euler(0f, 0f, (i % 3 - 1) * 15f));
                }
                // Сварочный аппарат и баллоны
                k.Box(Olive, new Vector3(1.0f, 0.35f, -hz + 0.6f), new Vector3(0.6f, 0.7f, 0.45f));
                k.Box(Dark, new Vector3(1.0f, 0.5f, -hz + 0.83f), new Vector3(0.4f, 0.2f, 0.02f));
                GasBottle(k, new Vector3(1.6f, 0f, -hz + 0.45f), Leaf, 1.2f);
                GasBottle(k, new Vector3(1.9f, 0f, -hz + 0.5f), Metal, 1.15f);
                k.Tube(Dark, new Vector3(1.0f, 0.4f, -hz + 0.85f), new Vector3(0.4f, 0.05f, -hz + 1.3f), 0.025f, 0.025f, 5);
                Crate(k, new Vector3(1.2f, 0f, 1.2f), new Vector3(0.7f, 0.4f, 0.5f), 10f);
                for (int i = 0; i < 4; i++)
                {
                    k.Box(Metal, new Vector3(1.0f + i * 0.13f, 0.45f, 1.25f), new Vector3(0.1f, 0.12f, 0.2f), Yaw(i * 25f));
                }
            }
            if (level >= 3)
            {
                // Боковые стены из оцинковки
                foreach (float sx in new[] { -1f, 1f })
                {
                    k.Box(Galv, new Vector3(sx * (hx - 0.05f), h / 2f, 0f), new Vector3(0.06f, h, d - 0.2f));
                }
                // Рамка ворот спереди
                k.Box(Metal, new Vector3(0f, h - 0.25f, hz), new Vector3(w - 0.2f, 0.4f, 0.12f));
                // Труба
                k.Tube(Metal, new Vector3(1.5f, h - 0.3f, -0.6f), new Vector3(1.5f, h + rise + 0.8f, -0.6f), 0.1f, 0.1f, 8);
                k.Tube(Metal, new Vector3(1.5f, h + rise + 0.8f, -0.6f), new Vector3(1.5f, h + rise + 1.0f, -0.6f), 0.18f, 0.02f, 8);
                // Двигатель на поддоне
                Vector3 e = new Vector3(-0.3f, 0f, 1.0f);
                k.Box(Deck, e + Vector3.up * 0.06f, new Vector3(0.9f, 0.12f, 0.7f));
                k.Box(Metal, e + Vector3.up * 0.42f, new Vector3(0.6f, 0.55f, 0.45f), Yaw(10f));
                k.Box(Dark, e + new Vector3(0f, 0.75f, 0f), new Vector3(0.5f, 0.12f, 0.3f), Yaw(10f));
                k.Tube(Metal, e + new Vector3(0.35f, 0.4f, 0f), e + new Vector3(0.45f, 0.4f, 0f), 0.17f, 0.17f, 10);
            }
            if (level >= 4)
            {
                // Кран-балка с цепью и крюком
                k.Box(Metal, new Vector3(0f, h + 0.2f, 0.4f), new Vector3(w - 0.2f, 0.18f, 0.12f));
                k.Box(Metal, new Vector3(-0.4f, h + 0.05f, 0.4f), new Vector3(0.3f, 0.15f, 0.25f));
                k.Box(Metal, new Vector3(-0.4f, h - 0.6f, 0.4f), new Vector3(0.03f, 1.2f, 0.03f));
                k.Box(Metal, new Vector3(-0.4f, h - 1.25f, 0.4f), new Vector3(0.12f, 0.14f, 0.04f));
                // Заклёпочные пластины на углах
                foreach (float sx in new[] { -1f, 1f })
                {
                    k.Box(Metal, new Vector3(sx * (hx - 0.1f), h - 0.3f, hz - 0.1f), new Vector3(0.3f, 0.3f, 0.24f));
                }
                // Горн
                Vector3 f = new Vector3(-2.0f, 0f, 0.9f);
                k.Box(Brick, f + Vector3.up * 0.4f, new Vector3(0.9f, 0.8f, 0.8f));
                k.Box(Dark, f + Vector3.up * 0.81f, new Vector3(0.6f, 0.02f, 0.5f));
                k.Box(Fire, f + Vector3.up * 0.84f, new Vector3(0.45f, 0.06f, 0.35f));
                k.Box(Metal, f + new Vector3(0f, 1.6f, -0.1f), new Vector3(0.6f, 0.08f, 0.5f));
                k.Tube(Metal, f + new Vector3(0f, 1.6f, -0.1f), f + new Vector3(0f, 2.2f, -0.1f), 0.12f, 0.12f, 8);
                // Сверлильный станок
                Vector3 dp = new Vector3(2.0f, 0f, -0.3f);
                k.Box(Metal, dp + Vector3.up * 0.05f, new Vector3(0.45f, 0.1f, 0.4f));
                k.Tube(Metal, dp + Vector3.up * 0.1f, dp + Vector3.up * 1.6f, 0.05f, 0.05f, 8);
                k.Box(Leaf, dp + new Vector3(0f, 1.55f, 0.12f), new Vector3(0.25f, 0.3f, 0.4f));
                k.Box(Metal, dp + new Vector3(0f, 0.85f, 0.12f), new Vector3(0.3f, 0.04f, 0.3f));
                // Лампа под коньком
                k.Box(Metal, new Vector3(-1.2f, h + 0.8f, 0f), new Vector3(0.3f, 0.06f, 0.2f));
                k.Box(White, new Vector3(-1.2f, h + 0.76f, 0f), new Vector3(0.22f, 0.03f, 0.14f));
            }
            return k;
        }

        // ---------- Частокол ----------

        /// <summary>
        /// Секция ограды: вдоль X, лицом (+Z) наружу. 1 — заострённые брёвна на верёвках. 2 — латки из жести,
        /// дверь машины, подпорки. 3 — колючая проволока, мостки с перилами сзади. 4 — стальные листы, мешки сверху,
        /// колья перед стеной.
        /// </summary>
        private static Kit Wall(int level)
        {
            var k = new Kit();
            var rnd = new System.Random(11);
            const float len = 3.0f;
            if (level < 4)
            {
                int n = 12;
                for (int i = 0; i < n; i++)
                {
                    float x = -len / 2f + (i + 0.5f) * len / n;
                    float h = 1.9f + (float)rnd.NextDouble() * 0.45f;
                    float r = 0.11f + (float)rnd.NextDouble() * 0.03f;
                    Stake(k, new Vector3(x, 0f, (float)rnd.NextDouble() * 0.06f), h, r,
                        Quaternion.Euler((float)rnd.NextDouble() * 4f - 2f, 0f, (float)rnd.NextDouble() * 4f - 2f), i % 3 == 1 ? Deck : Wood);
                }
                foreach (float y in new[] { 0.45f, 1.45f })
                {
                    k.Box(CanvasTan, new Vector3(0f, y, 0.15f), new Vector3(len, 0.06f, 0.03f));
                    k.Box(CanvasTan, new Vector3(0f, y + 0.08f, 0.15f), new Vector3(len, 0.04f, 0.03f), Quaternion.Euler(0f, 0f, 1.5f));
                    k.Box(CanvasTan, new Vector3(0f, y, -0.12f), new Vector3(len, 0.06f, 0.03f));
                }
                // Поперечина сзади
                k.Box(Wood, new Vector3(0f, 1.0f, -0.2f), new Vector3(len, 0.14f, 0.1f));
            }
            else
            {
                // Стальные листы на раме
                for (int r = 0; r < 2; r++)
                {
                    for (int c = 0; c < 3; c++)
                    {
                        k.Box(c % 2 == r % 2 ? Metal : Galv, new Vector3(-1f + c, 0.6f + r * 1.1f, 0.06f + (c + r) % 2 * 0.02f),
                            new Vector3(1.04f, 1.14f, 0.06f), Quaternion.Euler(0f, 0f, (c - 1) * 0.8f));
                        for (int i = 0; i < 4; i++)
                        {
                            k.Box(Dark, new Vector3(-1.42f + c + (i % 2) * 0.84f, 0.12f + r * 1.1f + (i / 2) * 0.96f, 0.11f),
                                new Vector3(0.04f, 0.04f, 0.02f));
                        }
                    }
                }
                k.Box(Wood, new Vector3(0f, 1.1f, -0.06f), new Vector3(len, 2.2f, 0.1f));
                // Колья перед стеной
                for (int i = 0; i < 9; i++)
                {
                    float x = -1.35f + i * 0.34f;
                    Stake(k, new Vector3(x, 0f, 0.5f + (i % 2) * 0.15f), 0.45f, 0.03f, Quaternion.Euler(35f, (i % 3 - 1) * 8f, 0f), Metal);
                }
                BagRow(k, new Vector3(-len / 2f, 0f, -0.4f), new Vector3(len / 2f, 0f, -0.4f), 2, 2.15f);
            }
            if (level >= 2 && level < 4)
            {
                // Латки, дверь машины, подпорки
                k.Box(Galv, new Vector3(-0.85f, 1.0f, 0.2f), new Vector3(0.9f, 0.75f, 0.03f), Quaternion.Euler(0f, 0f, 4f));
                k.Box(Metal, new Vector3(0.95f, 0.7f, 0.2f), new Vector3(0.8f, 0.9f, 0.03f), Quaternion.Euler(0f, 0f, -3f));
                Vector3 door = new Vector3(0.1f, 0.9f, 0.22f);
                k.Box(Red, door, new Vector3(0.85f, 1.0f, 0.05f));
                k.Box(Dark, door + new Vector3(0f, 0.25f, 0.03f), new Vector3(0.6f, 0.35f, 0.02f));
                k.Box(Metal, door + new Vector3(0.25f, -0.05f, 0.04f), new Vector3(0.15f, 0.04f, 0.03f));
                k.Box(Wood, new Vector3(1.2f, 1.3f, 0.25f), new Vector3(0.12f, 2.4f, 0.05f), Quaternion.Euler(0f, 0f, -18f));
                k.Box(Wood, new Vector3(-0.3f, 1.5f, 0.24f), new Vector3(0.1f, 1.8f, 0.05f), Quaternion.Euler(0f, 0f, 22f));
            }
            if (level >= 2)
            {
                // Подпорки сзади
                foreach (float x in new[] { -1.2f, 1.2f })
                {
                    Vector3 a = new Vector3(x, 0f, -1.0f), b = new Vector3(x, 1.7f, -0.15f);
                    k.Box(Wood, (a + b) / 2f, new Vector3(0.12f, 0.12f, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a));
                }
            }
            if (level >= 3)
            {
                Barbed(k, new Vector3(-len / 2f, 2.35f, 0.05f), new Vector3(len / 2f, 2.35f, 0.05f), 0.2f);
                // Мостки
                float my = 1.05f;
                k.Box(Deck, new Vector3(0f, my, -0.55f), new Vector3(len, 0.08f, 0.6f));
                foreach (float x in new[] { -1.4f, 0f, 1.4f })
                {
                    Post(k, new Vector3(x, 0f, -0.82f), level >= 4 ? my : my + 0.95f, 0.1f);
                }
                if (level < 4)
                {
                    k.Box(Wood, new Vector3(0f, my + 0.9f, -0.82f), new Vector3(len, 0.07f, 0.07f));
                }
            }
            return k;
        }

        // ---------- Турель ----------

        /// <summary>
        /// Пулемётное гнездо (лицом наружу): спереди мешки, сзади листы профнастила, на покрышке — пулемёт.
        /// 2 — щит с полосами и спаренные стволы. Ветки: огнемёт (красные баллоны, сопло с огнём), миниган.
        /// </summary>
        private static Kit Turret(string branch, int level)
        {
            var k = new Kit();
            const float rx = 1.4f, rz = 0.8f;
            BagArc(k, Vector3.zero, rx, rz, -10f, 190f, 3);
            // Профнастил сзади
            int n = 12;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(195f, 345f, (i + 0.5f) / n) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a) * rx, 0.6f, Mathf.Sin(a) * rz);
                Vector3 t = new Vector3(-Mathf.Sin(a) * rx, 0f, Mathf.Cos(a) * rz).normalized;
                k.Box(Galv, p, new Vector3(0.36f, 1.2f + (i % 3) * 0.06f, 0.03f), Quaternion.LookRotation(Vector3.Cross(t, Vector3.up), Vector3.up));
            }
            // Покрышка-основание и стойка
            Tire(k, new Vector3(0f, 0.12f, 0f), Vector3.up, 0.42f, 0.24f);
            k.Tube(Metal, new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.85f, 0f), 0.07f, 0.06f, 8);
            k.Box(Metal, new Vector3(0f, 0.88f, 0f), new Vector3(0.22f, 0.08f, 0.22f));
            Vector3 g = new Vector3(0f, 1.02f, 0f);
            if (branch == "flamethrower")
            {
                k.Tube(Red, g + new Vector3(-0.28f, 0.05f, -0.35f), g + new Vector3(-0.28f, 0.05f, 0.15f), 0.15f, 0.15f, 10);
                k.Tube(Red, g + new Vector3(0.0f, 0.05f, -0.35f), g + new Vector3(0.0f, 0.05f, 0.15f), 0.15f, 0.15f, 10);
                k.Tube(Metal, g + new Vector3(0.12f, -0.05f, 0f), g + new Vector3(0.12f, -0.05f, 0.95f), 0.05f, 0.04f, 8);
                k.Tube(Metal, g + new Vector3(0.12f, -0.05f, 0.95f), g + new Vector3(0.12f, -0.05f, 1.05f), 0.07f, 0.06f, 8);
                k.Tube(Fire, g + new Vector3(0.12f, -0.05f, 1.06f), g + new Vector3(0.12f, -0.02f, 1.22f), 0.05f, 0f, 6);
                k.Box(Metal, g + new Vector3(0.12f, 0.02f, -0.15f), new Vector3(0.14f, 0.2f, 0.4f));
            }
            else if (branch == "minigun")
            {
                k.Box(Olive, g + new Vector3(0f, 0f, -0.1f), new Vector3(0.3f, 0.28f, 0.5f));
                Vector3 bc = g + new Vector3(0f, 0f, 0.15f);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad;
                    Vector3 o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.08f;
                    k.Tube(Metal, bc + o, bc + o + Vector3.forward * 0.95f, 0.025f, 0.025f, 5);
                }
                k.Tube(Metal, bc + Vector3.forward * 0.3f, bc + Vector3.forward * 0.36f, 0.12f, 0.12f, 10);
                k.Tube(Metal, bc + Vector3.forward * 0.85f, bc + Vector3.forward * 0.9f, 0.12f, 0.12f, 10);
                k.Tube(Olive, g + new Vector3(0.3f, -0.05f, -0.2f), g + new Vector3(0.62f, -0.05f, -0.2f), 0.22f, 0.22f, 12);
                for (int i = 0; i < 4; i++)
                {
                    k.Box(Paint, g + new Vector3(0.25f - i * 0.05f, -0.12f + i * 0.03f, -0.05f + i * 0.05f), new Vector3(0.05f, 0.04f, 0.08f));
                }
            }
            else
            {
                k.Box(Olive, g + new Vector3(0f, 0f, -0.1f), new Vector3(0.18f, 0.2f, 0.6f));
                k.Box(Metal, g + new Vector3(0f, -0.1f, -0.42f), new Vector3(0.06f, 0.18f, 0.1f), Quaternion.Euler(20f, 0f, 0f));
                foreach (float x in level >= 2 ? new[] { -0.06f, 0.06f } : new[] { 0f })
                {
                    k.Tube(Metal, g + new Vector3(x, 0.02f, 0.2f), g + new Vector3(x, 0.02f, 0.95f), 0.03f, 0.03f, 6);
                    k.Tube(Metal, g + new Vector3(x, 0.02f, 0.2f), g + new Vector3(x, 0.02f, 0.55f), 0.05f, 0.05f, 8);
                }
                Crate(k, g + new Vector3(0.28f, -0.2f, -0.05f), new Vector3(0.3f, 0.22f, 0.22f), 0f, true);
                k.Box(Metal, g + new Vector3(0f, 0.12f, -0.4f), new Vector3(0.2f, 0.05f, 0.05f));
            }
            if (level >= 2)
            {
                // Броне-щит с полосами
                Vector3 s = g + new Vector3(0f, 0.15f, 0.45f);
                k.Box(Metal, s, new Vector3(1.0f, 0.75f, 0.05f), Quaternion.Euler(-8f, 0f, 0f));
                k.Box(Hazard, s + new Vector3(0f, 0.3f, 0.04f), new Vector3(0.98f, 0.12f, 0.02f), Quaternion.Euler(-8f, 0f, 0f));
                k.Box(Hazard, s + new Vector3(0f, -0.3f, 0.02f), new Vector3(0.98f, 0.12f, 0.02f), Quaternion.Euler(-8f, 0f, 0f));
                if (branch == "flamethrower")
                {
                    k.Box(Dark, s + new Vector3(-0.15f, 0.05f, 0.05f), new Vector3(0.45f, 0.35f, 0.01f), Quaternion.Euler(-8f, 0f, 12f));
                }
            }
            return k;
        }
    }
}
