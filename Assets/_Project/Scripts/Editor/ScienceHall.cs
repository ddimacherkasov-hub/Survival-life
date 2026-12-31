using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Круглый зал Восьмого на этаже −5: стена из 16 граней (со стороны камеры низкая, чтобы бой был виден), чёрная толща вокруг,
    /// шесть колб R-7, четыре колонны, три створки для хора и лампы двух сетей — белые и красные (<see cref="EightHall"/>).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly Vector3 HallCentre = new Vector3(17f, 0f, 27f);
        private const float HallRadius = 18f, HallHigh = 4.4f, HallLow = 0.95f, FlaskRadius = 15.7f, FlaskFluid = 1.75f;
        private const int HallSides = 16, HallWhite = 5, HallRed = 6;
        private static readonly float[] FlaskAngles = { 22.5f, 67.5f, 135f, 202.5f, 247.5f, 315f }, GateAngles = { 0f, 45f, 90f }, ColumnAngles = { 45f, 135f, 225f, 315f };

        private static Vector3 HallWay(float degrees) => new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0f, Mathf.Sin(degrees * Mathf.Deg2Rad));
        private static Vector3 HallAt(float degrees, float radius, float y = 0f) => HallCentre + HallWay(degrees) * radius + Vector3.up * y;
        /// <summary>Дальняя от камеры половина: стена там высокая, на ней лампы и створки.</summary>
        private static bool HallFar(float degrees) => Vector3.Dot(HallWay(degrees), HallWay(45f)) > 0.1f;

        private static void BuildEightHall(LabRig r)
        {
            WorksSite s = r.Site;
            HallWalls(r);
            HallBlack(s);
            HallFloor(r);

            var flasks = new List<SerumFlask>();
            foreach (float angle in FlaskAngles)
                flasks.Add(HallFlask(r, angle));
            foreach (float angle in ColumnAngles)
            {
                Vector3 at = HallAt(angle, 9.4f);
                int before = s.Solids.childCount;
                r.Things.Put("HallColumn", at.x, at.z, 0f);
                for (int i = before; i < s.Solids.childCount; i++)
                    s.Solids.GetChild(i).gameObject.AddComponent<StunPillar>();
            }

            Transform lamps = s.Environment.Find("LabLamps");
            var white = new List<Renderer>();
            var red = new List<Renderer>();
            foreach (float angle in new[] { 337.5f, 22.5f, 67.5f, 112.5f })
            {
                white.Add(HallBulb(lamps, HallAt(angle, HallRadius - 0.25f, 3.75f), angle, new Vector3(2.2f, 0.2f, 0.16f), MilLampOn));
                s.Lit(HallAt(angle, HallRadius - 1.2f, 3.6f), 15f, new Color(0.86f, 0.94f, 1f) * 0.8f, HallWhite, false);
            }
            foreach (float angle in ColumnAngles)
            {
                Vector3 at = HallAt(angle, 9.4f);
                Renderer tube = MilBulb(lamps, at + new Vector3(-0.72f, 2.9f, -0.72f), new Vector3(0.34f, 1.1f, 0.14f), MilLampOn); // плоский светильник лицом к камере
                tube.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                white.Add(tube);
                s.Lit(at + new Vector3(-1f, 3.1f, -1f), 9f, new Color(0.86f, 0.94f, 1f) * 0.55f, HallWhite, false);
            }
            foreach (float angle in GateAngles)
            {
                red.Add(HallBulb(lamps, HallAt(angle, HallRadius - 0.3f, 3.75f), angle, new Vector3(0.6f, 0.34f, 0.24f), MilLampOff));
                s.Lit(HallAt(angle, HallRadius - 1.4f, 3.4f), 13f, new Color(1f, 0.16f, 0.10f) * 0.9f, HallRed, angle == 45f);
            }
            foreach (float angle in new[] { 135f, 225f, 270f, 315f }) // на кромке низкой стены: без них край зала чёрный, когда колбы разбиты
            {
                red.Add(HallBulb(lamps, HallAt(angle, HallRadius + 0.12f, HallLow + 0.15f), angle, new Vector3(0.6f, 0.3f, 0.24f), MilLampOff));
                s.Lit(HallAt(angle, HallRadius - 0.6f, 1.5f), 13f, new Color(1f, 0.16f, 0.10f) * 0.8f, HallRed, false);
            }

            var gates = new List<EightHall.Gate>();
            foreach (float angle in GateAngles)
                gates.Add(HallGate(r, angle));
            var hall = new GameObject("EightHall").AddComponent<EightHall>();
            hall.transform.SetParent(s.Environment, false);
            hall.transform.position = HallCentre;
            hall.name = "Notice_EightHall"; // с приставкой карта не подписывает
            hall.SetupInEditor(flasks.ToArray(), gates.ToArray(), white.ToArray(), red.ToArray(), MilLampOn, MilLampRed, MilLampOff);
        }

        private static Renderer HallBulb(Transform lamps, Vector3 at, float angle, Vector3 size, Material material)
        {
            Renderer bulb = MilBulb(lamps, at, size, material);
            bulb.transform.rotation = Quaternion.LookRotation(HallWay(angle));
            return bulb;
        }

        // ---------- Стены, пол, толща ----------

        private static void HallWalls(LabRig r)
        {
            WorksSite s = r.Site;
            const float thick = 0.8f;
            float half = Mathf.Tan(Mathf.PI / HallSides);
            var far = new SlabMesh { Tile = 6f };
            var near = new SlabMesh { Tile = 6f, Grounded = false };
            Color concrete = new Color(0.74f, 0.75f, 0.73f), panel = new Color(0.42f, 0.47f, 0.48f), dark = new Color(0.20f, 0.22f, 0.24f), yellow = new Color(0.90f, 0.68f, 0.14f), black = new Color(0.12f, 0.12f, 0.12f), rust = new Color(0.62f, 0.24f, 0.18f);
            for (int i = 0; i < HallSides; i++)
            {
                float angle = i * 360f / HallSides;
                if (Mathf.Approximately(angle, 180f))
                    continue; // вход: здесь стена коридора с проёмом
                bool tall = HallFar(angle);
                SlabMesh m = tall ? far : near;
                Vector3 outward = HallWay(angle), side = Vector3.Cross(Vector3.up, outward);
                Vector3 P(float along, float y, float deep) => outward * (HallRadius + deep) + side * along + Vector3.up * y;
                void Slab(Color c, float a0, float a1, float y0, float y1, float d0, float d1)
                {
                    m.Tint = c;
                    m.Quad(P(a0, y0, d0), P(a0, y1, d0), P(a1, y1, d0), P(a1, y0, d0), -outward);
                    m.Quad(P(a0, y0, d1), P(a0, y1, d1), P(a1, y1, d1), P(a1, y0, d1), outward);
                    m.Quad(P(a0, y1, d0), P(a0, y1, d1), P(a1, y1, d1), P(a1, y1, d0), Vector3.up);
                    m.Quad(P(a0, y0, d0), P(a0, y1, d0), P(a0, y1, d1), P(a0, y0, d1), -side);
                    m.Quad(P(a1, y0, d0), P(a1, y1, d0), P(a1, y1, d1), P(a1, y0, d1), side);
                }
                float wide = HallRadius * half, back = (HallRadius + thick) * half;
                if (tall)
                {
                    Slab(concrete, -wide - 0.1f, back, 0f, HallHigh, 0f, thick);
                    Slab(panel, -wide + 0.35f, wide - 0.35f, 0.35f, 2.9f, -0.06f, 0f);
                    foreach (float y in new[] { 1.15f, 2.0f })
                        Slab(dark, -wide + 0.35f, wide - 0.35f, y, y + 0.05f, -0.075f, 0f);
                    Slab(rust, -wide, wide, 3.15f, 3.33f, -0.16f, 0f); // трубы по кругу
                    Slab(dark, -wide, wide, 3.42f, 3.52f, -0.12f, 0f);
                    Slab(dark, -wide - 0.12f, -wide + 0.22f, 0f, HallHigh, -0.14f, 0f); // ребро на стыке
                }
                else
                {
                    Slab(concrete, -back, back, 0f, HallLow - 0.12f, 0f, thick);
                    for (int k = 0; k < 6; k++) // жёлто-чёрная кромка
                        Slab(k % 2 == 0 ? yellow : black, Mathf.Lerp(-wide, wide, k / 6f), Mathf.Lerp(-wide, wide, (k + 1) / 6f), HallLow - 0.12f, HallLow, -0.04f, thick);
                }
                // Стена твёрдая до потолка и там, где нарисована низкой
                HospSupport(s.Solids, HallCentre + outward * (HallRadius + thick * 0.5f) + Vector3.up * (HallHigh * 0.5f), new Vector3(back * 2f + 0.1f, HallHigh, thick), 90f - angle);
            }
            foreach (var (name, mesh) in new[] { ("HallWallFar", far), ("HallWallNear", near) })
            {
                GameObject wall = LabModel(s.Root, name, mesh.Save(LabFloorsFolder + name + ".asset"), LabMaterial("M_LabPaint.mat", null));
                wall.transform.position = HallCentre;
            }
        }

        /// <summary>Всё вокруг круга внутри его прямоугольника — чёрная толща, как за стенами этажа.</summary>
        private static void HallBlack(WorksSite s)
        {
            const float y = 0.7f, step = 1f, west = -2f, east = FloorHalf + 0.4f, outer = HallRadius + 0.3f;
            var m = new SlabMesh { Tint = Color.black, Grounded = false };
            float Half(float z) => Mathf.Sqrt(Mathf.Max(0f, outer * outer - (z - HallCentre.z) * (z - HallCentre.z)));
            void Strip(float a0, float a1, float b0, float b1, float z0, float z1) =>
                m.Quad(new Vector3(a0, y, z0), new Vector3(a1, y, z1), new Vector3(b1, y, z1), new Vector3(b0, y, z0), Vector3.up);
            for (float z = -0.5f; z < FloorDeep + 0.4f; z += step)
            {
                float h0 = Half(z), h1 = Half(z + step);
                if (Mathf.Abs(z + step * 0.5f - HallCentre.z) > 3.8f) // вход открыт
                    Strip(west, west, Mathf.Max(west, HallCentre.x - h0), Mathf.Max(west, HallCentre.x - h1), z, z + step);
                Strip(Mathf.Min(east, HallCentre.x + h0), Mathf.Min(east, HallCentre.x + h1), east, east, z, z + step);
            }
            LabModel(s.Root, "HallBlack", m.Save(LabFloorsFolder + "HallBlack.asset"), MilBlack()).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Середина: стальной круг со стоком, кольца краской.</summary>
        private static void HallFloor(LabRig r)
        {
            var m = new SlabMesh { Grounded = false };
            void Ring(Color c, float r0, float r1, float y, int sides = 48, float from = 0f, float to = 360f)
            {
                m.Tint = c;
                for (int i = 0; i < sides; i++)
                {
                    Vector3 a = HallWay(Mathf.Lerp(from, to, i / (float)sides)), b = HallWay(Mathf.Lerp(from, to, (i + 1) / (float)sides));
                    m.Quad(a * r0 + Vector3.up * y, a * r1 + Vector3.up * y, b * r1 + Vector3.up * y, b * r0 + Vector3.up * y, Vector3.up);
                }
            }
            Color plate = new Color(0.33f, 0.36f, 0.38f), seam = new Color(0.17f, 0.18f, 0.20f), warn = new Color(0.62f, 0.16f, 0.12f), pit = new Color(0.07f, 0.07f, 0.08f);
            Ring(plate, 1.5f, 5.6f, 0.02f);
            Ring(seam, 3.5f, 3.6f, 0.024f);
            Ring(seam, 5.6f, 5.85f, 0.024f);
            Ring(pit, 0.01f, 1.5f, 0.018f, 32);
            for (int i = 0; i < 12; i++)
                Ring(seam, 1.5f, 5.6f, 0.026f, 1, i * 30f - 0.6f, i * 30f + 0.6f);
            for (float x = -1.2f; x < 1.3f; x += 0.3f) // решётка стока
            {
                float z = Mathf.Sqrt(1.5f * 1.5f - x * x);
                m.Tint = new Color(0.45f, 0.42f, 0.38f);
                m.Box(new Vector3(x - 0.05f, 0.02f, -z), new Vector3(x + 0.05f, 0.05f, z));
            }
            for (int i = 0; i < 24; i++)
                Ring(i % 2 == 0 ? warn : seam, 6.7f, 7.0f, 0.02f, 2, i * 15f, i * 15f + 15f);
            GameObject floor = LabModel(r.Site.Root, "HallPlate", m.Save(LabFloorsFolder + "HallPlate.asset"), LabMaterial("M_LabPaint.mat", null));
            floor.transform.position = HallCentre;
            floor.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- Колба ----------

        private static Material SerumRed => GetOrCreateUnlitMaterial("R7Serum", new Color(0.74f, 0.03f, 0.05f));
        private static Material SerumLight => GetOrCreateUnlitMaterial("R7SerumLight", new Color(1f, 0.42f, 0.34f));

        /// <summary>Красная сыворотка на полу: та же едкая жижа, что кислота, другого цвета.</summary>
        private static Material SerumPool()
        {
            string path = LabFloorsFolder + "M_R7Pool.mat";
            var pool = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!pool)
            {
                AssetDatabase.CopyAsset("Assets/_Project/Resources/Effects/M_AcidGround.mat", path);
                pool = AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            pool.SetColor("_Deep", new Color(0.16f, 0.005f, 0.015f));
            pool.SetColor("_Body", new Color(0.52f, 0.02f, 0.04f));
            pool.SetColor("_Bright", new Color(0.88f, 0.10f, 0.08f));
            pool.SetColor("_Froth", new Color(1f, 0.62f, 0.52f));
            pool.SetFloat("_Glow", 0.5f);
            EditorUtility.SetDirty(pool);
            return pool;
        }

        private static SerumFlask HallFlask(LabRig r, float angle)
        {
            WorksSite s = r.Site;
            Vector3 at = HallAt(angle, FlaskRadius);
            var root = new GameObject("SerumFlask_" + angle.ToString("0"));
            root.transform.SetParent(s.Root, false);
            root.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-HallWay(angle)));
            Transform Part(string id, Material material, bool on = true)
            {
                GameObject part = LabModel(root.transform, id, r.Things.Shape(id), material, false);
                part.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // лицо моделей в −z, а колба смотрит в середину зала
                part.SetActive(on);
                return part.transform;
            }
            Material paint = LabMaterial("M_LabPaint.mat", null);
            Part(HallFar(angle) ? "FlaskBody" : "FlaskBodyLow", paint).gameObject.isStatic = true;
            Transform fluid = Part("FlaskFluid", SerumRed);
            fluid.localPosition = new Vector3(0f, 0.86f, 0f);
            Transform glass = Part("FlaskGlass", LabGlassMaterial("M_FlaskGlass.mat", 0.10f));
            Transform shards = Part("FlaskShards", paint, false);
            foreach (Transform soft in new[] { fluid, glass })
                soft.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var bubbles = new Transform[4];
            for (int i = 0; i < bubbles.Length; i++)
            {
                bubbles[i] = Part("FlaskBubble", SerumLight);
                float turn = (i * 55f - 80f) * Mathf.Deg2Rad;
                bubbles[i].localPosition = new Vector3(Mathf.Sin(turn) * 0.63f, 1f + i * 0.35f, Mathf.Cos(turn) * 0.63f);
                bubbles[i].localScale = Vector3.one * (0.7f + 0.25f * (i % 3));
                bubbles[i].GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Основание твёрдое всегда, стекло — только пока цело: в него и стреляют
            HospSupport(s.Solids, at + Vector3.up * 0.4f, new Vector3(1.9f, 0.8f, 1.9f), 90f - angle);
            s.Take("Колба", new Rect(at.x - 1f, at.z - 1f, 2f, 2f));
            var hit = root.AddComponent<CapsuleCollider>();
            hit.radius = 0.95f;
            hit.height = 2.9f;
            hit.center = new Vector3(0f, 1.5f, 0f);
            var healthSo = new SerializedObject(root.AddComponent<Health>());
            healthSo.FindProperty("maxHealth").floatValue = 60f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            s.Lit(at - HallWay(angle) * 0.9f + Vector3.up * 1.7f, 7.5f, new Color(1f, 0.16f, 0.14f) * 0.95f, 9, false);
            var flask = root.AddComponent<SerumFlask>();
            flask.SetupInEditor(fluid, glass.gameObject, shards.gameObject, bubbles, FlaskFluid, SerumPool(), s.Night.All.Count - 1);
            r.Paint.Add(r.Paint.Under, at.x - HallWay(angle).x * 1.6f, at.z - HallWay(angle).z * 1.6f, 2.6f, r.Paint.Pick(2), 0.8f);
            return flask;
        }

        // ---------- Створки хора ----------

        private static EightHall.Gate HallGate(LabRig r, float angle)
        {
            var root = new GameObject("HallGate_" + angle.ToString("0")).transform;
            root.SetParent(r.Site.Root, false);
            root.SetPositionAndRotation(HallAt(angle, HallRadius), Quaternion.LookRotation(HallWay(angle)));
            Material paint = LabMaterial("M_LabPaint.mat", null);
            LabModel(root, "GateFrame", r.Things.Shape("GateFrame"), paint);
            GameObject hole = LabModel(root, "GateHole", r.Things.Shape("GateHole"), MilBlack());
            hole.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObject panel = LabModel(root, "GatePanel", r.Things.Shape("GatePanel"), paint, false);
            return new EightHall.Gate { panel = panel.transform, inside = HallAt(angle, HallRadius - 1.5f) };
        }
    }
}
