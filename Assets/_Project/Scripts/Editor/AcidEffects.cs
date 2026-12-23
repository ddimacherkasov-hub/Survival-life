using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Живая кислота: лужи и бассейны (AcidSurface.shader), капли, сгустки и столб гейзера (AcidLiquid.shader), летящий плевок (AcidBlob.shader).
    /// Лужи одинаковы везде: граната, цистерны, гейзеры, Матка, Конферансье. Текстуры рисует скрипт RaidProps/Acid/tex.py.
    /// Урон и радиусы здесь не задаются — только вид.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string AcidResources = "Assets/_Project/Resources/Effects/";
        private const string AcidSurfaceShader = EffectsArtFolder + "/AcidSurface.shader";

        [MenuItem("Survival Life/Effects/Create Acid")]
        public static void CreateAcid()
        {
            EnsureFolder("Assets/_Project", "Resources");
            EnsureFolder("Assets/_Project/Resources", "Effects");
            EnsureFolder("Assets/_Project/Art", "Effects");
            Material drop = AcidLiquid("M_FX_AcidLiquid", 0f), jet = AcidLiquid("M_FX_AcidJet", 1f), steam = FlameMaterial("M_FX_FireSmoke", 2f);
            Material blots = EffectMaterial("M_FX_AcidBlots", AcidTexture("T_FX_AcidBlots.png", true));
            AcidSurface(AcidResources + "M_AcidGround.mat", 1f, 0.42f);

            CreateAcidArea(drop, steam, blots);
            CreateAcidSplash(drop, steam, blots);
            CreateAcidDrip(drop);
            CreateAcidGeyser(drop, jet, steam);
            CreateAcidGlob();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Кислота: лужи, брызги, след плевка, гейзер и сгусток в " + AcidResources + ". Сцены пересоздавать не нужно.");
        }

        private static Texture2D AcidTexture(string file, bool color)
        {
            Texture2D texture = GroundTexture(EffectsArtFolder + "/" + file, color, color ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, 512);
            return texture;
        }

        /// <summary>Поверхность кислоты: shape 0 — бассейн, 1 — лужа из HazardZone.</summary>
        private static Material AcidSurface(string path, float shape, float foam)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(AcidSurfaceShader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_Noise", AcidTexture("T_FX_AcidNoise.png", false));
            material.SetTexture("_Shapes", OilShapeTexture());
            material.SetFloat("_Shape", shape);
            material.SetFloat("_Foam", foam);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material AcidLiquid(string name, float kind)
        {
            string path = EffectsArtFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(EffectsArtFolder + "/AcidLiquid.shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_Noise", GroundTexture(FlameNoisePath, false, TextureWrapMode.Repeat, 256));
            material.SetFloat("_Kind", kind);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------- Общие заготовки ----------

        /// <summary>Капли жидкости: летят дугой, вытягиваются по полёту, к концу жизни съедаются.</summary>
        private static void AcidDrops(ParticleSystem ps, Vector2 life, Vector2 speed, Vector2 startSize, float gravity, float stretch = 0.035f)
        {
            FlameStreams(ps, Vector3.zero);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(startSize.x, startSize.y);
            main.startColor = Color.white;
            main.gravityModifier = gravity;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.55f));
            Strength(ps, 0.02f, 0.7f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = stretch;
            renderer.lengthScale = 1.1f;
        }

        private static void AcidUp(ParticleSystem ps, float radius, float angle)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }

        /// <summary>Едкий пар: рваные желто-зелёные клубы поднимаются и тают.</summary>
        private static void AcidSteam(ParticleSystem ps, Vector2 life, Vector2 startSize, float alpha)
        {
            Smoke(ps, life, startSize, new Color(0.42f, 0.55f, 0.18f, alpha), new Color(0.66f, 0.76f, 0.34f, alpha * 0.8f));
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.gravityModifier = -0.03f;
        }

        /// <summary>Клякса на земле: клетки листа T_FX_AcidBlots — 0–1 мокрые, 2–3 разъеденная земля.</summary>
        private static void AcidBlot(ParticleSystem ps, bool wet, float life, float holdUntil, float fudge)
        {
            var main = ps.main;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            var shape = ps.shape;
            shape.enabled = false;
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            // Нулевая строка у Unity — верхняя: в файле мокрые кляксы лежат внизу
            sheet.startFrame = wet ? new ParticleSystem.MinMaxCurve(0.50f, 0.99f) : new ParticleSystem.MinMaxCurve(0f, 0.49f);
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(Fade(1f, holdUntil, 0f));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sortingFudge = fudge;
        }

        // ---------- Эффекты ----------

        /// <summary>Лужа и бассейн: пузыри рисует сама поверхность, здесь — капли от лопнувших пузырей, пар, отсвет и пятно после.</summary>
        private static void CreateAcidArea(Material drop, Material steam, Material blots)
        {
            var root = new GameObject("FX_Acid");
            ParticleSystem pops = FireSystem(root.transform, "Pops", drop, 1.8f, 60);
            AcidDrops(pops, new Vector2(0.35f, 0.55f), new Vector2(1.4f, 2.6f), new Vector2(0.07f, 0.14f), 1.5f);
            Wobble(pops, 0.5f);

            ParticleSystem vapor = FireSystem(root.transform, "Vapor", steam, 0.55f, 40);
            vapor.transform.localPosition = Vector3.up * 0.35f;
            AcidSteam(vapor, new Vector2(2.2f, 3.4f), new Vector2(0.9f, 1.5f), 0.20f);

            ParticleSystem stain = BurstSystem(root.transform, "Stain", blots);
            AcidBlot(stain, false, 12f, 0.7f, 10f);
            {
                var main = stain.main;
                main.maxParticles = 5;
            }

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 0.5f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.55f, 1f, 0.25f);
            light.range = 5f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            root.AddComponent<FireArea>().SetupInEditor(null, null, pops, vapor, stain, light, 0.9f);
            PrefabUtility.SaveAsPrefabAsset(root, AcidResources + "FX_Acid.prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>Шлепок: корона сгустков, мелкие брызги, мокрая клякса на земле и облачко пара.</summary>
        private static void CreateAcidSplash(Material drop, Material steam, Material blots)
        {
            var root = new GameObject("FX_AcidSplash");
            ParticleSystem crown = BurstSystem(root.transform, "Crown", drop, true);
            AcidDrops(crown, new Vector2(0.45f, 0.75f), new Vector2(2.6f, 5.2f), new Vector2(0.17f, 0.36f), 1.8f);
            AcidUp(crown, 0.18f, 46f);
            ParticleSystem spray = BurstSystem(root.transform, "Spray", drop);
            AcidDrops(spray, new Vector2(0.3f, 0.6f), new Vector2(3f, 7f), new Vector2(0.06f, 0.13f), 1.8f, 0.05f);
            AcidUp(spray, 0.12f, 62f);
            {
                var main = crown.main;
                main.maxParticles = 200;
                main = spray.main;
                main.maxParticles = 300;
            }

            ParticleSystem blot = BurstSystem(root.transform, "Blot", blots);
            AcidBlot(blot, true, 3f, 0.6f, 5f);
            {
                var main = blot.main;
                main.startSize = new ParticleSystem.MinMaxCurve(1.9f, 2.5f);
                main.maxParticles = 30;
                var size = blot.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f, 0f, 14f), new Keyframe(0.07f, 1f), new Keyframe(1f, 1f)));
            }

            ParticleSystem mist = BurstSystem(root.transform, "Mist", steam);
            AcidSteam(mist, new Vector2(0.9f, 1.4f), new Vector2(0.55f, 0.9f), 0.26f);
            AcidUp(mist, 0.25f, 30f);

            root.AddComponent<EffectBurst>().SetupInEditor(new[]
            {
                new EffectBurst.Part { system = crown, min = 9, max = 13 },
                new EffectBurst.Part { system = spray, min = 12, max = 18 },
                new EffectBurst.Part { system = blot, min = 1, max = 1, onGround = true },
                new EffectBurst.Part { system = mist, min = 2, max = 3, skipOnLow = true },
            }, null);
            PrefabUtility.SaveAsPrefabAsset(root, AcidResources + "FX_AcidSplash.prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>След плевка: тянущиеся сгустки и падающие капли.</summary>
        private static void CreateAcidDrip(Material drop)
        {
            var root = new GameObject("FX_AcidDrip");
            ParticleSystem trail = BurstSystem(root.transform, "Trail", drop, true);
            AcidDrops(trail, new Vector2(0.16f, 0.26f), new Vector2(0f, 0.5f), new Vector2(0.22f, 0.34f), 0.4f, 0f);
            ParticleSystem drips = BurstSystem(root.transform, "Drips", drop);
            AcidDrops(drips, new Vector2(0.35f, 0.55f), new Vector2(0f, 0.6f), new Vector2(0.07f, 0.13f), 1.5f);
            foreach (ParticleSystem ps in new[] { trail, drips })
            {
                var main = ps.main;
                main.maxParticles = 200;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.09f;
            }
            root.AddComponent<EffectBurst>().SetupInEditor(new[]
            {
                new EffectBurst.Part { system = trail, min = 1, max = 2 },
                new EffectBurst.Part { system = drips, min = 0, max = 1 },
            }, null);
            PrefabUtility.SaveAsPrefabAsset(root, AcidResources + "FX_AcidDrip.prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>Гейзер: столб бьёт из решётки меньше секунды, рвётся на пряди и опадает дождём сгустков. Удаляется сам.</summary>
        private static void CreateAcidGeyser(Material drop, Material jet, Material steam)
        {
            var root = new GameObject("FX_AcidGeyser");
            ParticleSystem Part(string name, Material material, bool top, float seconds, float rate)
            {
                ParticleSystem ps = BurstSystem(root.transform, name, material, top);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = false;
                main.duration = seconds;
                main.maxParticles = 200;
                var emission = ps.emission;
                emission.rateOverTime = rate;
                return ps;
            }

            ParticleSystem column = Part("Column", jet, true, 0.55f, 13f);
            {
                FlameStreams(column, new Vector3(0f, 0.5f, 0f));
                var main = column.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
                main.startSpeed = 0f;
                main.startSize3D = true;
                main.startSizeX = new ParticleSystem.MinMaxCurve(1.3f, 1.9f);
                main.startSizeY = new ParticleSystem.MinMaxCurve(3f, 4.4f);
                main.startSizeZ = 1f;
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.07f, 0.07f);
                main.startColor = Color.white;
                var shape = column.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.18f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var size = column.sizeOverLifetime;
                size.enabled = true;
                size.separateAxes = true;
                size.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.15f));
                size.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.12f, 0f, 5f), new Keyframe(0.35f, 1f, 0f, 0f), new Keyframe(1f, 0.62f)));
                size.z = new ParticleSystem.MinMaxCurve(1f);
                Strength(column, 0.12f, 0.45f);
            }
            ParticleSystem lumps = Part("Lumps", drop, false, 0.55f, 62f);
            AcidDrops(lumps, new Vector2(0.8f, 1.15f), new Vector2(6f, 10.5f), new Vector2(0.16f, 0.42f), 1.75f);
            AcidUp(lumps, 0.25f, 13f);
            ParticleSystem spray = Part("Spray", drop, false, 0.6f, 85f);
            AcidDrops(spray, new Vector2(0.55f, 1f), new Vector2(5f, 10f), new Vector2(0.06f, 0.14f), 1.75f, 0.045f);
            AcidUp(spray, 0.3f, 22f);
            ParticleSystem fog = Part("Fog", steam, false, 0.9f, 9f);
            AcidSteam(fog, new Vector2(1.4f, 2.3f), new Vector2(0.9f, 1.5f), 0.30f);
            AcidUp(fog, 0.4f, 16f);
            {
                var main = fog.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
                main = column.main;
                main.stopAction = ParticleSystemStopAction.None;
            }
            PrefabUtility.SaveAsPrefabAsset(root, AcidResources + "FX_AcidGeyser.prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>Сгусток: плевок (P_Spit) и снаряд Матки. Дрожит сам — вершинами в шейдере.</summary>
        private static void CreateAcidGlob()
        {
            Material blob = AcidBlobMaterial();
            GameObject glob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glob.name = "AcidGlob";
            Object.DestroyImmediate(glob.GetComponent<Collider>());
            glob.transform.localScale = Vector3.one * 0.8f;
            var renderer = glob.GetComponent<Renderer>();
            renderer.sharedMaterial = blob;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PrefabUtility.SaveAsPrefabAsset(glob, AcidResources + "AcidGlob.prefab");
            Object.DestroyImmediate(glob);

            GameObject spit = PrefabUtility.LoadPrefabContents(SpitPrefabPath); // готовый плевок: меняется только материал
            spit.GetComponent<Renderer>().sharedMaterial = blob;
            PrefabUtility.SaveAsPrefabAsset(spit, SpitPrefabPath);
            PrefabUtility.UnloadPrefabContents(spit);
        }

        private static Material AcidBlobMaterial()
        {
            const string path = EffectsArtFolder + "/M_FX_AcidBlob.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(EffectsArtFolder + "/AcidBlob.shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }
    }
}
