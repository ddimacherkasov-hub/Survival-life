using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Эффекты (этап 11). Стиль — «реалистично с мультяшными отголосками»: тёмная, не кислотная кровь,
    /// но капли крупнее и сочнее, чем в жизни, с короткими хвостиками; пятна на земле с ровным краем.
    /// Всё — обычные префабы частиц (Prefabs/Effects) и текстуры (Art/Effects): их можно открыть и подкрутить
    /// руками, текстуры — заменить на пак (Kenney и т. п.), код при этом не меняется.
    /// Меню: Survival Life → Effects → Create Blood Hit (sample).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string EffectsPrefabFolder = "Assets/_Project/Prefabs/Effects";
        private const string EffectsArtFolder = "Assets/_Project/Art/Effects";
        private const string BloodHitPath = EffectsPrefabFolder + "/FX_BloodHit.prefab";

        [MenuItem("Survival Life/Effects/Create Blood Hit (sample)")]
        public static void CreateBloodHitSample()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            GameObject prefab = CreateBloodHitPrefab();
            int patched = 0;
            foreach (string filter in new[] { "P_Zombie_ t:Prefab", "P_Raider_ t:Prefab" })
            {
                foreach (string guid in AssetDatabase.FindAssets(filter, new[] { "Assets/_Project/Prefabs" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    GameObject contents = PrefabUtility.LoadPrefabContents(path);
                    AddBloodHit(contents, prefab);
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    PrefabUtility.UnloadPrefabContents(contents);
                    patched++;
                }
            }
            int bosses = PatchBossesInRaidScenes(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Кровь при попадании: " + BloodHitPath + " — зомби и рейдерам: " + patched +
                      ", боссам в сценах рейдов: " + bosses + ". Пересоздавать сцены не нужно — открой рейд и постреляй.");
        }

        /// <summary>Боссы — объекты в сценах локаций: открыть каждую сцену рейда, добавить кровь боссу, сохранить.</summary>
        private static int PatchBossesInRaidScenes(GameObject effect)
        {
            string current = SceneManager.GetActiveScene().path;
            int count = 0;
            foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
            {
                if (!entry.path.Contains("/Raid_"))
                {
                    continue;
                }
                Scene scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                BossBase boss = Object.FindAnyObjectByType<BossBase>();
                if (boss != null)
                {
                    AddBloodHit(boss.gameObject, effect);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    count++;
                }
            }
            if (!string.IsNullOrEmpty(current))
            {
                EditorSceneManager.OpenScene(current, OpenSceneMode.Single);
            }
            return count;
        }

        /// <summary>Повесить кровь на цель (зовёт и генератор зомби, если эффект уже создан).</summary>
        internal static void AddBloodHit(GameObject target, GameObject effect)
        {
            if (effect == null)
            {
                return;
            }
            if (!target.TryGetComponent(out HitEffect hit))
            {
                hit = target.AddComponent<HitEffect>();
            }
            var so = new SerializedObject(hit);
            so.FindProperty("effectPrefab").objectReferenceValue = effect;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static GameObject LoadBloodHit() => AssetDatabase.LoadAssetAtPath<GameObject>(BloodHitPath);

        private static GameObject CreateBloodHitPrefab()
        {
            EnsureFolder("Assets/_Project/Prefabs", "Effects");
            EnsureFolder("Assets/_Project/Art", "Effects");

            Material drop = EffectMaterial("M_FX_BloodDrop", EffectTexture("T_FX_Drop", 64, DropAlpha));
            Material mist = EffectMaterial("M_FX_BloodMist", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material splat = EffectMaterial("M_FX_BloodSplat", EffectTexture("T_FX_Splat", 128, SplatAlpha));

            var dark = new Color(0.36f, 0.02f, 0.03f);
            var fresh = new Color(0.58f, 0.04f, 0.04f);

            var root = new GameObject("FX_BloodHit");

            // Капли: веер по ходу пули, падают, вытягиваются от скорости (короткие хвостики)
            ParticleSystem droplets = root.AddComponent<ParticleSystem>();
            {
                var main = droplets.main;
                main.duration = 0.6f;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f);
                main.startColor = new ParticleSystem.MinMaxGradient(dark, fresh);
                main.gravityModifier = 2.2f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.maxParticles = 40;
                var emission = droplets.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10, 16) });
                var shape = droplets.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 30f;
                shape.radius = 0.05f;
                var size = droplets.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.45f));
                var renderer = root.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = drop;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.035f;
                renderer.lengthScale = 1.2f;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            // Облачко на месте попадания
            ParticleSystem mistPs = ChildSystem(root.transform, "Mist");
            {
                var main = mistPs.main;
                main.duration = 0.4f;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.35f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
                main.startColor = new Color(fresh.r, fresh.g, fresh.b, 0.55f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                var emission = mistPs.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 2, 3) });
                var shape = mistPs.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.08f;
                var size = mistPs.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));
                var color = mistPs.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 1f, 0f));
                var renderer = mistPs.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = mist;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Пятна на земле: появляются чуть позже (капли долетели), лежат плашмя, медленно тают
            ParticleSystem splatPs = ChildSystem(root.transform, "Splat");
            {
                var main = splatPs.main;
                main.duration = 0.5f;
                main.loop = false;
                main.playOnAwake = false;
                main.startDelay = 0.18f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 7.5f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.65f);
                main.startColor = new ParticleSystem.MinMaxGradient(dark, fresh * 0.85f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                var emission = splatPs.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1, 2) });
                var shape = splatPs.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.35f;
                shape.rotation = new Vector3(90f, 0f, 0f); // круг — по земле
                var color = splatPs.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.8f, 0f));
                var size = splatPs.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.6f), new Keyframe(0.04f, 1f), new Keyframe(1f, 1f))); // «шлёп» — быстро растекается
                var renderer = splatPs.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = splat;
                renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BloodHitPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static ParticleSystem ChildSystem(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<ParticleSystem>();
        }

        /// <summary>Прозрачность: 1 до <paramref name="holdUntil"/>, потом до <paramref name="end"/>.</summary>
        private static Gradient Fade(float start, float holdUntil, float end)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(start, 0f), new GradientAlphaKey(start, holdUntil), new GradientAlphaKey(end, 1f) });
            return g;
        }

        // ---------- Текстуры (белые, цвет задают частицы) ----------

        private delegate float AlphaFunc(float x, float y);

        /// <summary>Капля: круг с чуть мягким, но чётким краем («мультяшность»).</summary>
        private static float DropAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01((1f - r) / 0.2f);
        }

        /// <summary>Облачко: мягкий шар.</summary>
        private static float MistAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float a = Mathf.Clamp01(1f - r);
            return a * a * (3f - 2f * a);
        }

        /// <summary>Пятно: клякса с неровным краем и брызгами вокруг.</summary>
        private static float SplatAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x);
            float edge = 0.5f + 0.12f * Mathf.Sin(angle * 5f + 0.7f) + 0.07f * Mathf.Sin(angle * 11f + 2.1f)
                         + 0.05f * (Mathf.PerlinNoise(Mathf.Cos(angle) * 2f + 3f, Mathf.Sin(angle) * 2f + 3f) - 0.5f);
            float body = Mathf.Clamp01((edge - r) / 0.03f);
            // Мелкие брызги вокруг
            float dots = 0f;
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.39f + 0.4f;
                float d = 0.7f + 0.17f * Mathf.Sin(i * 3.1f);
                float size = 0.045f + 0.03f * Mathf.Abs(Mathf.Sin(i * 1.7f));
                float dx = x - Mathf.Cos(a) * d;
                float dy = y - Mathf.Sin(a) * d;
                dots = Mathf.Max(dots, Mathf.Clamp01((size - Mathf.Sqrt(dx * dx + dy * dy)) / 0.015f));
            }
            return Mathf.Max(body, dots);
        }

        private static Texture2D EffectTexture(string name, int size, AlphaFunc alpha)
        {
            string path = EffectsArtFolder + "/" + name + ".png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) / size * 2f - 1f;
                    float y = (py + 0.5f) / size * 2f - 1f;
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x, y)) * 255f);
                    pixels[py * size + px] = new Color32(255, 255, 255, a);
                }
            }
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Материал частиц URP: без освещения, прозрачный (альфа-смешивание).</summary>
        private static Material EffectMaterial(string name, Texture2D texture)
        {
            string path = EffectsArtFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
