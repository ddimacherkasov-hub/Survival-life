using SurvivalLife.Enemies;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Огонь Пиромана: FX_Pyro (дым из труб, пламя топки, искры с руки, свет — <see cref="PyroFire"/>), FX_FireWave (стена огня
    /// волны — <see cref="FireRing"/>) и PyroCoal — горящий уголь, который он выхватывает из топки и кидает.
    /// Материалы — общие с FX_Fire. Меню: Survival Life → Effects → Create Pyro Fire.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string PyroFirePath = "Assets/_Project/Resources/Effects/FX_Pyro.prefab";
        private const string FireWavePath = "Assets/_Project/Resources/Effects/FX_FireWave.prefab";
        private const string PyroCoalPath = OilFolder + "PyroCoal.prefab";

        [MenuItem("Survival Life/Effects/Create Pyro Fire")]
        public static void CreatePyroFire()
        {
            Material tongue = LoadEffectMaterial("M_FX_Tongue");
            Material fireball = LoadEffectMaterial("M_FX_Fireball");
            Material spark = LoadEffectMaterial("M_FX_Spark");
            Material puff = LoadEffectMaterial("M_FX_FireSmoke");
            if (tongue == null || fireball == null || spark == null || puff == null)
            {
                Debug.LogError("[Survival Life] Сначала — Survival Life → Effects → Create Fire (общие материалы огня)");
                return;
            }
            SavePyroFire(tongue, fireball, spark, puff);
            SaveFireWave(tongue, spark);
            SavePyroCoal(tongue, fireball, spark);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Огонь Пиромана: " + PyroFirePath + ", " + FireWavePath + ", " + PyroCoalPath);
        }

        private static Material LoadEffectMaterial(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>(EffectsArtFolder + "/" + name + ".mat");

        private static void SavePyroFire(Material tongue, Material fireball, Material spark, Material puff)
        {
            var root = new GameObject("FX_Pyro");
            ParticleSystem flames = CodeSystem(root.transform, "Flames", tongue, 60);
            Tongues(flames, new Vector2(0.2f, 0.3f), new Vector2(0.35f, 0.5f), new Vector2(0.4f, 0.7f));
            ParticleSystem core = CodeSystem(root.transform, "Core", fireball, 100);
            Fireballs(core, new Vector2(0.35f, 0.6f), new Vector2(0.4f, 0.6f), 1.7f);
            ParticleSystem embers = PyroEmbers(root.transform, "Embers", spark, 140);

            ParticleSystem smoke = CodeSystem(root.transform, "Smoke", puff, 90);
            Smoke(smoke, new Vector2(1.6f, 2.6f), new Vector2(0.7f, 1f), new Color(0.07f, 0.065f, 0.06f, 0.75f), new Color(0.16f, 0.15f, 0.14f, 0.55f));
            Wobble(smoke, 0.35f);

            root.AddComponent<PyroFire>().SetupInEditor(smoke, flames, core, embers, PyroLight(root.transform),
                new[]
                {
                    new Vector3(0.003f, 1.984f, -0.025f), new Vector3(0.172f, 1.906f, 0.199f), new Vector3(0.208f, 1.771f, -0.093f),
                    new Vector3(0.005f, 1.776f, -0.153f), new Vector3(0.083f, 1.600f, -0.166f),
                },
                new Vector3(0.001f, 1.326f, 0.24f), new Vector2(0.07f, 0.07f), new Vector3(0.569f, 0.60f, 0.16f));
            PrefabUtility.SaveAsPrefabAsset(root, PyroFirePath);
            Object.DestroyImmediate(root);
        }

        private static void SaveFireWave(Material tongue, Material spark)
        {
            var root = new GameObject("FX_FireWave");
            // Стена огня держит рост до края круга и там рвётся; хвост за ней ниже и короче
            ParticleSystem flames = CodeSystem(root.transform, "Flames", tongue, 90);
            Tongues(flames, new Vector2(1.5f, 2.1f), new Vector2(1.5f, 2.3f), new Vector2(0.8f, 0.9f));
            Strength(flames, 0.18f, 0.8f);
            ParticleSystem core = CodeSystem(root.transform, "Core", tongue, 90);
            Tongues(core, new Vector2(0.8f, 1.3f), new Vector2(0.6f, 1.1f), new Vector2(0.45f, 0.8f));
            ParticleSystem embers = PyroEmbers(root.transform, "Embers", spark, 120);
            root.AddComponent<FireRing>().SetupInEditor(flames, core, embers, PyroLight(root.transform, 1.5f));
            PrefabUtility.SaveAsPrefabAsset(root, FireWavePath);
            Object.DestroyImmediate(root);
        }

        private static void SavePyroCoal(Material tongue, Material fireball, Material spark)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(OilFolder + "PyroCoal.fbx");
            if (model == null)
            {
                Debug.LogWarning("[Survival Life] Нет " + OilFolder + "PyroCoal.fbx — Пироман кидает кубик");
                return;
            }
            string materialPath = OilFolder + "M_PyroCoal.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("SurvivalLife/Lab/Studio"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(OilFolder + "PyroCoal.png"));
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(OilFolder + "PyroCoal_glow.png"));
            material.SetColor("_EmissionColor", new Color(1.6f, 1.3f, 1f));
            material.EnableKeyword("_EMISSION");
            material.renderQueue = 2501; // после силуэтов, как остальные предметы
            EditorUtility.SetDirty(material);

            var root = new GameObject("PyroCoal");
            GameObject body = Object.Instantiate(model, root.transform);
            body.name = "Model";
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = material;
            }
            // Горит сам: в руке пламя тянется вверх, в полёте остаётся хвостом
            ParticleSystem flames = CodeSystem(root.transform, "Flames", tongue, 24);
            Trail(flames, 9f, 0f, 1f, 1f);
            Tongues(flames, new Vector2(0.55f, 0.8f), new Vector2(0.8f, 1.2f), new Vector2(0.35f, 0.55f));
            ParticleSystem core = CodeSystem(root.transform, "Core", fireball, 60);
            Fireballs(core, new Vector2(0.4f, 0.65f), new Vector2(0.6f, 0.9f), 1.3f);
            Trail(core, 2f, 2.6f, 0.6f, 0.9f);
            Trail(PyroEmbers(root.transform, "Embers", spark, 40), 8f, 1f, 0.06f, 0.11f);
            PrefabUtility.SaveAsPrefabAsset(root, PyroCoalPath);
            Object.DestroyImmediate(root);
        }

        private static void Trail(ParticleSystem ps, float perSecond, float perMetre, float minSize, float maxSize)
        {
            var emission = ps.emission;
            emission.rateOverTime = perSecond;
            emission.rateOverDistance = perMetre;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;
            var main = ps.main;
            main.startSpeed = 0.3f;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        }

        /// <summary>Частицы выпускает код: место, скорость и размер — в Emit.</summary>
        private static ParticleSystem CodeSystem(Transform parent, string name, Material material, int max)
        {
            ParticleSystem ps = BurstSystem(parent, name, material);
            var main = ps.main;
            main.maxParticles = max;
            var shape = ps.shape;
            shape.enabled = false;
            return ps;
        }

        private static ParticleSystem PyroEmbers(Transform parent, string name, Material material, int max)
        {
            ParticleSystem ps = CodeSystem(parent, name, material, max);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.25f), new Color(1f, 0.45f, 0.1f));
            main.gravityModifier = -0.1f;
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.6f, 0f));
            Wobble(ps, 0.6f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1f;
            return ps;
        }

        private static Light PyroLight(Transform parent, float height = 0f)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * height;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.5f, 0.16f);
            light.range = 6f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return light;
        }
    }
}
