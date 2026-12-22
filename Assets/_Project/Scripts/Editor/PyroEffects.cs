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
            Material flame = LoadEffectMaterial("M_FX_Flame");
            Material flameGlow = LoadEffectMaterial("M_FX_FlameGlow");
            Material spark = LoadEffectMaterial("M_FX_Spark");
            Material puff = LoadEffectMaterial("M_FX_Smoke");
            if (flame == null || flameGlow == null || spark == null || puff == null)
            {
                Debug.LogError("[Survival Life] Сначала — Survival Life → Effects → Create Fire (общие материалы огня)");
                return;
            }
            SavePyroFire(flame, flameGlow, spark, puff);
            SaveFireWave(flame, flameGlow, spark);
            SavePyroCoal(flame, flameGlow, spark);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Огонь Пиромана: " + PyroFirePath + ", " + FireWavePath + ", " + PyroCoalPath);
        }

        private static Material LoadEffectMaterial(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>(EffectsArtFolder + "/" + name + ".mat");

        private static void SavePyroFire(Material flame, Material flameGlow, Material spark, Material puff)
        {
            var root = new GameObject("FX_Pyro");
            ParticleSystem flames = PyroFlames(root.transform, "Flames", flame, 160);
            ParticleSystem core = PyroCore(root.transform, "Core", flameGlow, 90);
            ParticleSystem embers = PyroEmbers(root.transform, "Embers", spark, 140);

            ParticleSystem smoke = CodeSystem(root.transform, "Smoke", puff, 120);
            {
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.09f, 0.08f, 0.08f, 0.6f), new Color(0.22f, 0.20f, 0.19f, 0.45f));
                main.gravityModifier = -0.04f;
                var size = smoke.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
                var color = smoke.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.25f, 0f));
                var rotation = smoke.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
                Wobble(smoke, 0.35f);
            }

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

        private static void SaveFireWave(Material flame, Material flameGlow, Material spark)
        {
            var root = new GameObject("FX_FireWave");
            ParticleSystem flames = PyroFlames(root.transform, "Flames", flame, 320);
            ParticleSystem core = PyroCore(root.transform, "Core", flameGlow, 60);
            ParticleSystem embers = PyroEmbers(root.transform, "Embers", spark, 120);
            foreach (ParticleSystem ps in new[] { flames, core })
            {
                // Стена огня держит рост до края круга, а не тает по дороге
                var size = ps.sizeOverLifetime;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.35f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0.35f)));
                var main = ps.main;
                main.gravityModifier = 0f;
            }
            root.AddComponent<FireRing>().SetupInEditor(flames, core, embers, PyroLight(root.transform, 1.5f));
            PrefabUtility.SaveAsPrefabAsset(root, FireWavePath);
            Object.DestroyImmediate(root);
        }

        private static void SavePyroCoal(Material flame, Material flameGlow, Material spark)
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
            Trail(PyroFlames(root.transform, "Flames", flame, 50), 14f, 1.6f, 0.55f, 0.9f);
            Trail(PyroCore(root.transform, "Core", flameGlow, 30), 8f, 0.8f, 0.45f, 0.7f);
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

        private static ParticleSystem PyroFlames(Transform parent, string name, Material material, int max)
        {
            ParticleSystem ps = CodeSystem(parent, name, material, max);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            main.gravityModifier = -0.25f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.2f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(FlameGradient(1f));
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
            return ps;
        }

        private static ParticleSystem PyroCore(Transform parent, string name, Material material, int max)
        {
            ParticleSystem ps = CodeSystem(parent, name, material, max);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            main.startColor = new Color(1f, 0.78f, 0.36f, 0.8f);
            main.gravityModifier = -0.2f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.3f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.4f, 0f));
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
