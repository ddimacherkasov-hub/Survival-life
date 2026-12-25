using System.IO;
using UnityEditor;
using UnityEngine;
using SurvivalLife.Raid;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Лужи и газ вместо ровных дисков: масло Свалки и кровь Мясокомбината (OilSurface.shader, как на Нефтебазе, но радиус берут у своей зоны)
    /// и аммиак у земли (GasGround.shader), вода в фонтане Больницы, брызги крови. Вызывают DressJunkGround и DressMeatGround; материалы отдельно — меню Create Puddles And Gas.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        [MenuItem("Survival Life/Effects/Create Puddles And Gas")]
        public static void CreatePuddlesAndGas()
        {
            JunkOilMaterial();
            BloodPoolMaterial();
            GasGroundMaterial();
            FountainWater();
            BloodSplats();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Лужи масла и крови, газ у земли, вода в фонтане, брызги крови: готово. Сцены пересоздавать не нужно.");
        }

        private static Material JunkOilMaterial() => PuddleMaterial("M_OilSwamp.mat");

        private static Material BloodPoolMaterial()
        {
            Material blood = PuddleMaterial("M_BloodPool.mat");
            blood.SetColor("_Deep", new Color(0.20f, 0.012f, 0.012f));
            blood.SetVector("_Soak", new Vector4(0.040f, 0.008f, 0.007f, 1f));
            blood.SetColor("_Sky", new Color(0.30f, 0.25f, 0.25f));
            blood.SetFloat("_Film", 0f);
            blood.SetFloat("_Clot", 1f);
            return blood;
        }

        /// <summary>Вода в чаше фонтана Больницы: стоячая, мутная. Ребёнок префаба, поэтому сцену пересоздавать не нужно.</summary>
        private static void FountainWater()
        {
            const string path = "Assets/_Project/Art/Models/Props/Hospital/Fountain.prefab", child = "FountainWater";
            Material water = AcidSurface("Assets/_Project/Art/Models/Props/Hospital/M_FountainWater.mat", 0f, 0.22f);
            water.SetColor("_Deep", new Color(0.030f, 0.075f, 0.066f));
            water.SetColor("_Body", new Color(0.062f, 0.140f, 0.118f));
            water.SetColor("_Bright", new Color(0.135f, 0.235f, 0.175f));
            water.SetColor("_Froth", new Color(0.250f, 0.300f, 0.110f));
            water.SetFloat("_Glow", 0.02f);
            water.renderQueue = 2502; // после модели чаши (2501): вода не пишет глубину, иначе её закроет дно

            const string meshPath = "Assets/_Project/Art/Models/Props/Hospital/FountainWater.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (!mesh)
                AssetDatabase.CreateAsset(mesh = new Mesh { name = child }, meshPath);
            const int sides = 12; // чаша — двенадцатиугольник, углы на 3.02 м
            var rim = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = -2f * Mathf.PI * (i + 0.5f) / sides;
                rim[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 3.02f;
            }
            mesh.Clear();
            mesh.vertices = System.Array.ConvertAll(rim, p => new Vector3(p.x, 0f, p.y));
            mesh.uv = rim;
            mesh.uv2 = System.Array.ConvertAll(rim, _ => new Vector2(-2.98f, 0f)); // меньше нуля — круглый бассейн
            var triangles = new int[(sides - 2) * 3];
            for (int i = 0; i < sides - 2; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            Transform t = root.transform.Find(child);
            if (t == null)
            {
                t = new GameObject(child, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                t.SetParent(root.transform, false);
            }
            t.localPosition = new Vector3(0f, 0.66f, 0f); // дно 0.30, борт 0.90
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = t.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = water;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Брызги крови: четыре разные кляксы вместо одной звезды — и в попадании, и под убитым.</summary>
        private static void BloodSplats()
        {
            SplatSheet();
            EffectMaterial("M_FX_Scorch", EffectTexture("T_FX_Scorch", 256, ScorchAlpha)); // гарь после взрыва и огня была той же кляксой
            foreach (string path in new[] { BloodHitPath, DeathResourcePath })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                foreach (ParticleSystem system in root.GetComponentsInChildren<ParticleSystem>(true))
                    if (system.name == "Splat" || system.name == "Puddle")
                        AnySplat(system);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void AnySplat(ParticleSystem system)
        {
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f); // у каждой частицы своя клякса
            sheet.cycleCount = 1;
        }

        /// <summary>2×2 кляксы: неровная лужица, языки и капли в одну сторону, тёмный край и блик. Цвет даёт частица.</summary>
        private static Texture2D SplatSheet()
        {
            const int cell = 128;
            Texture2D asset = EffectTexture("T_FX_Splat", cell * 2, (x, y) => 0f);
            string path = AssetDatabase.GetAssetPath(asset);
            var texture = new Texture2D(cell * 2, cell * 2, TextureFormat.RGBA32, false);
            var height = new float[cell, cell];
            for (int k = 0; k < 4; k++)
            {
                var rng = new System.Random(71 + k * 13);
                float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
                float seed = R(3f, 60f), way = R(0f, 6.28f);
                var blobs = new Vector4[26]; // x, y, радиус, вытянутость вдоль броска
                for (int i = 0; i < blobs.Length; i++)
                {
                    bool near = i < 7;
                    float a = way + (near ? R(-3.1f, 3.1f) : R(-1f, 1f) * R(0.2f, 1.6f)), d = near ? R(0.05f, 0.40f) : R(0.46f, 0.86f);
                    blobs[i] = new Vector4(Mathf.Cos(a) * d, Mathf.Sin(a) * d, near ? R(0.12f, 0.30f) : R(0.02f, 0.075f) * (1.25f - d), near ? 1f : R(1f, 2.4f));
                }
                for (int py = 0; py < cell; py++)
                    for (int px = 0; px < cell; px++)
                    {
                        float x = (px + 0.5f) / cell * 2f - 1f, y = (py + 0.5f) / cell * 2f - 1f, best = -1f;
                        float wave = (Mathf.PerlinNoise(x * 3.1f + seed, y * 3.1f + seed) - 0.5f) * 0.30f + (Mathf.PerlinNoise(x * 8f + seed, y * 8f - seed) - 0.5f) * 0.12f;
                        float sum = 0f;
                        for (int i = 0; i < blobs.Length; i++)
                        {
                            Vector4 b = blobs[i];
                            Vector2 off = new Vector2(x - b.x, y - b.y), axis = new Vector2(b.x, b.y).normalized;
                            float along = Vector2.Dot(off, axis) / b.w, across = off.x * axis.y - off.y * axis.x, r = Mathf.Sqrt(along * along + across * across);
                            if (i < 7) sum += b.z * b.z / Mathf.Max(r * r, 0.0001f); // большие сливаются в одну лужицу
                            else best = Mathf.Max(best, b.z - r);
                        }
                        height[px, py] = Mathf.Max(best, (1f - 1f / Mathf.Sqrt(Mathf.Max(sum * 0.42f, 0.0001f))) * 0.4f + wave);
                    }
                for (int py = 0; py < cell; py++)
                    for (int px = 0; px < cell; px++)
                    {
                        float h = height[px, py], x = (px + 0.5f) / cell * 2f - 1f, y = (py + 0.5f) / cell * 2f - 1f;
                        float up = height[Mathf.Min(px + 2, cell - 1), Mathf.Min(py + 2, cell - 1)] - height[Mathf.Max(px - 2, 0), Mathf.Max(py - 2, 0)];
                        float tone = Mathf.Lerp(0.50f, 0.86f, Mathf.SmoothStep(0f, 1f, h / 0.07f));                    // тёмный подсохший край
                        tone = Mathf.Lerp(tone, 0.66f, Mathf.SmoothStep(0f, 1f, (h - 0.14f) / 0.05f));                     // густая середина
                        if (h > 0.035f && h < 0.085f && up < -0.03f) tone = 1f;                                             // блик на кромке
                        float fade = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))) / 0.06f);
                        byte c = (byte)(tone * 255f), alpha = (byte)(Mathf.Clamp01(h / 0.022f + 0.5f) * fade * 255f);
                        texture.SetPixel(px + k % 2 * cell, py + k / 2 * cell, new Color32(c, c, c, alpha));
                    }
            }
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material PuddleMaterial(string file)
        {
            Material material = ShaderMaterial(OilFolder + file, OilFolder + "OilSurface.shader");
            var pool = AssetDatabase.LoadAssetAtPath<Material>(OilFolder + "M_OilPool.mat");
            material.CopyPropertiesFromMaterial(pool);
            material.SetFloat("_Radius", -1f); // радиус даёт HazardZone
            material.SetFloat("_Fill", 0.17f); // берег ближе к краю зоны
            return material;
        }

        private static Material GasGroundMaterial()
        {
            Material gas = ShaderMaterial(EffectsArtFolder + "/M_FX_GasGround.mat", EffectsArtFolder + "/GasGround.shader");
            gas.SetTexture("_Noise", GroundTexture(OilFolder + "OilNoise.png", false, TextureWrapMode.Repeat, 256));
            return gas;
        }

        private static Material ShaderMaterial(string path, string shaderPath)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(shaderPath));
                AssetDatabase.CreateAsset(material, path);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void DressPuddles(Transform environment, string prefix, Material material)
        {
            foreach (OilPuddle puddle in environment.GetComponentsInChildren<OilPuddle>(true))
                if (puddle.name.StartsWith(prefix))
                    SetHazardMaterial(puddle, material);
        }

        private static void SetHazardMaterial(MonoBehaviour zone, Material material)
        {
            var so = new SerializedObject(zone);
            so.FindProperty("hazardMaterial").objectReferenceValue = material;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
