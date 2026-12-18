using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ограда базы (дедов забор) по уровню Дома: пролёт вдоль X длиной <see cref="FenceSpan"/>, наружу +Z,
    /// без столбов (столбы — отдельная модель, ставятся на стыках). 1 — ветхий: доски разной высоты, щели, дыры.
    /// 2 — подлатан: новые доски, жесть снизу, раскосы. 3 — колючая проволока на кронштейнах, мешки у подножия.
    /// </summary>
    public static partial class ProceduralBuildings
    {
        /// <summary>Длина пролёта забора (м); сцена растягивает пролёт под длину стороны.</summary>
        public const float FenceSpan = 2.5f;

        /// <summary>Сколько вариантов пролёта на уровень (fence_&lt;уровень&gt;_&lt;вариант&gt;).</summary>
        public const int FenceVariants = 3;

        /// <summary>Высоты проволоки на кронштейне (наклон наружу 30°): по ним натянуты нити пролёта.</summary>
        private static readonly float[] FenceWireY = { 1.62f, 1.76f, 1.9f };
        private const float FenceArmBase = 1.5f;
        private static float FenceWireZ(float y) => (y - FenceArmBase) * 0.58f;

        private static Kit FenceSpanKit(int level, int variant)
        {
            var k = new Kit();
            var rnd = new System.Random(level * 31 + variant * 7);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            const float hl = FenceSpan / 2f;

            // Поперечины с внутренней стороны (−Z)
            foreach (float y in new[] { 0.32f, 1.08f })
            {
                k.Box(Wood, new Vector3(0f, y + R(-0.02f, 0.02f), -0.065f), new Vector3(FenceSpan, 0.1f, 0.08f),
                    Quaternion.Euler(0f, 0f, R(-1.2f, 1.2f)));
            }
            if (level >= 2 && variant != 2)
            {
                // Раскос между поперечинами
                Vector3 a = new Vector3(-hl + 0.15f, 0.32f, -0.12f), b = new Vector3(hl - 0.15f, 1.08f, -0.12f);
                if (variant == 3)
                {
                    (a.x, b.x) = (b.x, a.x);
                }
                k.Box(Wood, (a + b) / 2f, new Vector3(0.08f, 0.08f, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a));
            }

            // Доски снаружи: ширина и высота вразнобой, щели; на 1-м уровне часть выбита или покосилась
            int[] tones = { Barn, Barn, Wood, Deck, Barn, Wood };
            float x = -hl + 0.02f;
            int index = 0;
            while (x < hl - 0.06f)
            {
                float bw = Mathf.Min(R(0.13f, 0.2f), hl - 0.02f - x);
                float gap = level >= 2 ? R(0.01f, 0.03f) : R(0.02f, 0.07f);
                float cx = x + bw / 2f;
                x += bw + gap;
                index++;
                double roll = rnd.NextDouble();
                if (level == 1 && roll < 0.09)
                {
                    continue; // дыра
                }
                int mat = tones[rnd.Next(tones.Length)];
                if (level >= 2 && roll < 0.14)
                {
                    mat = Deck; // свежая доска на месте выбитой
                }
                float bh = R(1.2f, 1.42f);
                if (level == 1 && roll > 0.93)
                {
                    bh *= 0.6f; // обломана
                }
                float tilt = level == 1 && roll > 0.85 && roll <= 0.93 ? R(-7f, 7f) : R(-1.2f, 1.2f);
                Quaternion rot = Quaternion.Euler(R(-1.5f, 1.5f), 0f, tilt);
                Vector3 bottom = new Vector3(cx, 0.04f, 0f);
                k.Box(mat, bottom + rot * new Vector3(0f, bh / 2f, 0f), new Vector3(bw, bh, 0.03f), rot);
                // Острый верх у каждой третьей доски
                if (index % 3 == 0 && bh > 1f)
                {
                    Vector3 top = bottom + rot * new Vector3(0f, bh, 0f);
                    k.Box(mat, top, new Vector3(bw * 0.7f, bw * 0.7f, 0.03f), rot * Quaternion.Euler(0f, 0f, 45f));
                }
            }

            if (level == 1 && variant == 2)
            {
                // Упавшая доска у подножия внутри
                k.Box(Barn, new Vector3(0.3f, 0.03f, -0.45f), new Vector3(0.17f, 0.03f, 1.25f), Quaternion.Euler(0f, 70f, 0f));
            }
            if (level >= 2)
            {
                // Жестяные латки снаружи внизу, на одном варианте — изнутри
                float side = variant == 3 ? -0.12f : 0.025f;
                Quaternion face = Quaternion.LookRotation(side > 0f ? Vector3.forward : Vector3.back);
                k.Box(variant == 2 ? Roof : Galv, new Vector3(R(-0.6f, -0.2f), 0.42f, side),
                    new Vector3(R(0.9f, 1.2f), 0.72f, 0.025f), face * Quaternion.Euler(0f, 0f, R(-3f, 3f)));
                if (variant == 1)
                {
                    k.Box(Roof, new Vector3(0.75f, 0.55f, 0.03f), new Vector3(0.7f, 0.8f, 0.025f),
                        Quaternion.Euler(0f, 0f, R(-4f, 4f)));
                }
            }
            if (level >= 3)
            {
                // Колючая проволока: три нити по кронштейнам столбов, колючки на верхней и нижней через 0,4 м
                foreach (float y in FenceWireY)
                {
                    float z = FenceWireZ(y);
                    k.Box(Metal, new Vector3(0f, y, z), new Vector3(FenceSpan, 0.022f, 0.022f));
                    if (y == FenceWireY[1])
                    {
                        continue;
                    }
                    for (float bx = -hl + 0.2f + (y > 1.8f ? 0.2f : 0f); bx < hl - 0.1f; bx += 0.4f)
                    {
                        k.Box(Metal, new Vector3(bx, y, z), new Vector3(0.025f, 0.08f, 0.025f), Quaternion.Euler(45f, 0f, 45f));
                    }
                }
                if (variant == 3)
                {
                    // Мешки у подножия изнутри
                    for (int i = 0; i < 3; i++)
                    {
                        Bag(k, new Vector3(-0.6f + i * 0.55f, 0.11f, -0.32f), Vector3.right, R(-4f, 4f));
                    }
                    Bag(k, new Vector3(-0.3f, 0.31f, -0.32f), Vector3.right, 3f);
                }
            }
            return k;
        }

        /// <summary>Полуширина проёма ворот (м): петля створки — на ±GateHalf, створка тянется к центру.</summary>
        public const float GateHalf = 1.5f;

        /// <summary>
        /// Створка ворот: петля в x = 0, створка тянется в +X до центра проёма; наружу — −Z (ворота в южной стене).
        /// Правая створка — та же модель, отражённая по X. 1 — доски с Z-раскосом, верёвочная петля. 2 — жесть снизу,
        /// железные петли, засов. 3 — обшита сталью с заклёпками, «зебра» сверху, колючая проволока.
        /// </summary>
        private static Kit GateLeafKit(int level)
        {
            var k = new Kit();
            var rnd = new System.Random(50 + level);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            const float x0 = 0.14f, x1 = GateHalf - 0.03f, h = 1.55f;
            float w = x1 - x0, cx = (x0 + x1) / 2f;
            // Доски снаружи (−Z), обвязка и раскос изнутри (+Z)
            int[] tones = { Barn, Wood, Barn, Deck };
            for (float x = x0; x < x1 - 0.05f;)
            {
                float bw = Mathf.Min(R(0.15f, 0.2f), x1 - x);
                int mat = level >= 2 && rnd.NextDouble() < 0.2 ? Deck : tones[rnd.Next(tones.Length)];
                float bh = h + R(-0.05f, 0.06f);
                k.Box(mat, new Vector3(x + bw / 2f, 0.06f + bh / 2f, -0.03f), new Vector3(bw - 0.012f, bh, 0.035f),
                    Quaternion.Euler(0f, 0f, R(-0.8f, 0.8f)));
                x += bw;
            }
            foreach (float y in new[] { 0.3f, 1.35f })
            {
                k.Box(Wood, new Vector3(cx, y, 0.04f), new Vector3(w, 0.12f, 0.07f));
            }
            Vector3 a = new Vector3(x0 + 0.08f, 0.32f, 0.07f), b = new Vector3(x1 - 0.08f, 1.33f, 0.07f);
            k.Box(Wood, (a + b) / 2f, new Vector3(0.1f, 0.07f, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a));
            // Петли у столба
            foreach (float y in new[] { 0.3f, 1.35f })
            {
                k.Box(level >= 2 ? Metal : Dark, new Vector3(x0 + 0.22f, y, -0.06f), new Vector3(0.45f, 0.07f, 0.02f));
                k.Tube(Metal, new Vector3(0.02f, y - 0.06f, 0f), new Vector3(0.02f, y + 0.06f, 0f), 0.03f, 0.03f, 6);
            }
            if (level == 1)
            {
                // Верёвочная петля-запор на краю
                k.Ring(Rope, new Vector3(x1 - 0.06f, 1.0f, 0.02f), Quaternion.Euler(0f, 90f, 0f), 0.09f, 0.022f, 10);
            }
            if (level >= 2)
            {
                k.Box(Galv, new Vector3(cx - 0.05f, 0.42f, -0.06f), new Vector3(w - 0.25f, 0.62f, 0.025f), Quaternion.Euler(0f, 0f, 1.5f));
                // Скоба засова на краю (брус засова — у рамы ворот)
                k.Box(Metal, new Vector3(x1 - 0.1f, 0.95f, 0.1f), new Vector3(0.08f, 0.2f, 0.08f));
            }
            if (level >= 3)
            {
                // Сталь с заклёпками поверх досок, сверху «зебра»
                k.Box(Metal, new Vector3(cx, 0.85f, -0.065f), new Vector3(w, 1.2f, 0.025f));
                for (int i = 0; i < 4; i++)
                {
                    foreach (float y in new[] { 0.3f, 1.4f })
                    {
                        k.Box(Dark, new Vector3(x0 + 0.12f + i * (w - 0.24f) / 3f, y, -0.08f), new Vector3(0.05f, 0.05f, 0.02f));
                    }
                }
                k.Box(Hazard, new Vector3(cx, 1.55f, -0.065f), new Vector3(w, 0.16f, 0.03f));
                // Колючая проволока по верху на коротких стойках
                foreach (float x in new[] { x0 + 0.1f, x1 - 0.1f })
                {
                    k.Box(Metal, new Vector3(x, 1.78f, 0f), new Vector3(0.04f, 0.4f, 0.04f));
                }
                foreach (float y in new[] { 1.78f, 1.92f })
                {
                    k.Box(Metal, new Vector3(cx, y, 0f), new Vector3(w - 0.1f, 0.022f, 0.022f));
                    for (float x = x0 + 0.25f; x < x1 - 0.15f; x += 0.35f)
                    {
                        k.Box(Metal, new Vector3(x, y, 0f), new Vector3(0.025f, 0.08f, 0.025f), Quaternion.Euler(45f, 0f, 45f));
                    }
                }
            }
            return k;
        }

        /// <summary>
        /// Рама ворот: два толстых столба на ±(GateHalf + 0,05) и перекладина сверху с подкосами. Наружу — −Z.
        /// 2 — фонарь над проёмом, засов-брус на крюках. 3 — прожектор, колючая проволока на перекладине, мешки у столбов.
        /// </summary>
        private static Kit GateFrameKit(int level)
        {
            var k = new Kit();
            const float ph = 2.55f, beamY = 2.35f;
            float px = GateHalf + 0.05f;
            foreach (float sx in new[] { -1f, 1f })
            {
                k.Box(Wood, new Vector3(sx * px, ph / 2f, 0f), new Vector3(0.26f, ph, 0.26f), Quaternion.Euler(0f, sx * 3f, 0f));
                k.Box(Wood, new Vector3(sx * px, ph + 0.03f, 0f), new Vector3(0.32f, 0.06f, 0.32f));
                // Подкос под перекладину
                Vector3 a = new Vector3(sx * px, beamY - 0.55f, 0f), b = new Vector3(sx * (px - 0.5f), beamY - 0.08f, 0f);
                k.Box(Wood, (a + b) / 2f, new Vector3(0.1f, 0.1f, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a));
                if (level >= 2)
                {
                    k.Box(Metal, new Vector3(sx * px, 0.95f, 0f), new Vector3(0.29f, 0.07f, 0.29f));
                    // Крюки под засов изнутри
                    k.Box(Metal, new Vector3(sx * (px - 0.05f), 0.95f, 0.18f), new Vector3(0.06f, 0.12f, 0.12f));
                }
                if (level >= 3)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Bag(k, new Vector3(sx * (px + 0.5f), 0.11f + (i == 2 ? 0.2f : 0f), 0.4f + (i == 1 ? -0.42f : 0f) + (i == 2 ? -0.2f : 0f)),
                            Vector3.forward, i * 3f);
                    }
                }
            }
            k.Box(Wood, new Vector3(0f, beamY, 0f), new Vector3(px * 2f + 0.5f, 0.2f, 0.22f), Quaternion.Euler(0f, 0f, 0.8f));
            if (level >= 2)
            {
                // Засов-брус стоит у правого столба; фонарь на кронштейне над проёмом
                k.Box(Wood, new Vector3(px + 0.3f, 1.05f, 0.25f), new Vector3(0.1f, 2.1f, 0.1f), Quaternion.Euler(0f, 0f, -6f));
                k.Box(Metal, new Vector3(0f, beamY - 0.2f, -0.12f), new Vector3(0.04f, 0.25f, 0.04f));
                k.Box(Metal, new Vector3(0f, beamY - 0.42f, -0.12f), new Vector3(0.18f, 0.04f, 0.18f));
                k.Box(Fire, new Vector3(0f, beamY - 0.55f, -0.12f), new Vector3(0.12f, 0.2f, 0.12f));
                k.Box(Metal, new Vector3(0f, beamY - 0.68f, -0.12f), new Vector3(0.16f, 0.04f, 0.16f));
            }
            if (level >= 3)
            {
                Floodlight(k, new Vector3(px - 0.2f, beamY + 0.32f, -0.05f), new Vector3(0f, -0.5f, -1f), 1.3f);
                foreach (float y in new[] { beamY + 0.2f, beamY + 0.34f })
                {
                    k.Box(Metal, new Vector3(-0.3f, y, 0f), new Vector3(px * 2f - 0.8f, 0.022f, 0.022f));
                    for (float x = -px + 0.3f; x < px - 0.9f; x += 0.35f)
                    {
                        k.Box(Metal, new Vector3(x, y, 0f), new Vector3(0.025f, 0.08f, 0.025f), Quaternion.Euler(45f, 0f, 45f));
                    }
                }
            }
            return k;
        }

        /// <summary>Столб забора (на стыке пролётов). 3 — с кронштейном для колючей проволоки наружу.</summary>
        private static Kit FencePostKit(int level)
        {
            var k = new Kit();
            float h = level >= 3 ? FenceArmBase + 0.05f : 1.55f;
            k.Box(Wood, new Vector3(0f, h / 2f, -0.04f), new Vector3(0.15f, h, 0.15f), Quaternion.Euler(0f, 4f, 0f));
            k.Box(Wood, new Vector3(0f, h + 0.02f, -0.04f), new Vector3(0.2f, 0.05f, 0.2f));
            if (level >= 2)
            {
                k.Box(Metal, new Vector3(0f, 0.75f, -0.04f), new Vector3(0.17f, 0.06f, 0.17f));
            }
            if (level >= 3)
            {
                Vector3 a = new Vector3(0f, FenceArmBase - 0.1f, FenceWireZ(FenceArmBase - 0.1f));
                Vector3 b = new Vector3(0f, FenceWireY[2] + 0.06f, FenceWireZ(FenceWireY[2] + 0.06f));
                k.Box(Metal, (a + b) / 2f, new Vector3(0.05f, 0.05f, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a));
            }
            return k;
        }
    }
}
