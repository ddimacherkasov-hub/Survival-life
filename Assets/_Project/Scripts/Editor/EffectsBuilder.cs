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

        // ---------- Вспышки выстрела и гильзы ----------

        private struct MuzzleSpec
        {
            public string Name;
            public float FlashSize;
            public int Flames;
            public float FlameAngle;
            public float FlameLength;
            public int SparksMin, SparksMax;
            public float SparkAngle;
            public int SmokeMin, SmokeMax;
            public float SmokeSize;
            public float Light;
        }

        private struct ShellSpec
        {
            public string Name;
            public float Size;
            public Color Color;
        }

        [MenuItem("Survival Life/Effects/Create Muzzle Flashes and Shells")]
        public static void CreateMuzzleAndShells()
        {
            EnsureFolder("Assets/_Project/Prefabs", "Effects");
            EnsureFolder("Assets/_Project/Art", "Effects");
            Material flash = EffectMaterial("M_FX_Flash", EffectTexture("T_FX_Flash", 64, FlashAlpha), true);
            Material spark = EffectMaterial("M_FX_Spark", EffectTexture("T_FX_Drop", 64, DropAlpha), true);
            Material smoke = EffectMaterial("M_FX_Smoke", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material shell = EffectMaterial("M_FX_Shell", EffectTexture("T_FX_Shell", 32, ShellAlpha));

            GameObject pistol = CreateMuzzle(new MuzzleSpec
            {
                Name = "FX_Muzzle_Pistol", FlashSize = 0.35f, Flames = 3, FlameAngle = 12f, FlameLength = 1f,
                SparksMin = 2, SparksMax = 3, SparkAngle = 15f, SmokeMin = 1, SmokeMax = 1, SmokeSize = 0.4f, Light = 2.5f,
            }, flash, spark, smoke);
            GameObject shotgun = CreateMuzzle(new MuzzleSpec
            {
                Name = "FX_Muzzle_Shotgun", FlashSize = 0.6f, Flames = 6, FlameAngle = 26f, FlameLength = 1.1f,
                SparksMin = 6, SparksMax = 9, SparkAngle = 28f, SmokeMin = 2, SmokeMax = 3, SmokeSize = 0.65f, Light = 3.5f,
            }, flash, spark, smoke);
            GameObject rifle = CreateMuzzle(new MuzzleSpec
            {
                Name = "FX_Muzzle_Rifle", FlashSize = 0.45f, Flames = 3, FlameAngle = 5f, FlameLength = 2.2f,
                SparksMin = 3, SparksMax = 4, SparkAngle = 8f, SmokeMin = 2, SmokeMax = 2, SmokeSize = 0.5f, Light = 3f,
            }, flash, spark, smoke);
            GameObject auto = CreateMuzzle(new MuzzleSpec
            {
                Name = "FX_Muzzle_Auto", FlashSize = 0.3f, Flames = 2, FlameAngle = 10f, FlameLength = 1.2f,
                SparksMin = 1, SparksMax = 2, SparkAngle = 12f, SmokeMin = 0, SmokeMax = 1, SmokeSize = 0.35f, Light = 2f,
            }, flash, spark, smoke);

            var brass = new Color(0.86f, 0.66f, 0.26f);
            GameObject shellPistol = CreateShell(new ShellSpec { Name = "FX_Shell_Pistol", Size = 0.07f, Color = brass }, shell);
            GameObject shellRifle = CreateShell(new ShellSpec { Name = "FX_Shell_Rifle", Size = 0.09f, Color = brass }, shell);
            GameObject shellShotgun = CreateShell(new ShellSpec
            {
                Name = "FX_Shell_Shotgun", Size = 0.11f, Color = new Color(0.72f, 0.16f, 0.12f),
            }, shell);

            AssignWeaponEffects("W_Pistol", pistol, shellPistol);
            AssignWeaponEffects("W_UziDual", auto, shellPistol);
            AssignWeaponEffects("W_Shotgun", shotgun, shellShotgun);
            AssignWeaponEffects("W_Rifle", rifle, shellRifle);
            AssignWeaponEffects("W_AssaultRifle", auto, shellRifle);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Вспышки выстрела и гильзы созданы и назначены оружию (W_*). Сцены пересоздавать не нужно.");
        }

        private static void AssignWeaponEffects(string weapon, GameObject muzzle, GameObject shells)
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/_Project/Data/Items/" + weapon + ".asset");
            if (data == null)
            {
                Debug.LogWarning("[Survival Life] Нет оружия " + weapon);
                return;
            }
            data.muzzleEffect = muzzle;
            data.shellEffect = shells;
            EditorUtility.SetDirty(data);
        }

        /// <summary>Многоразовая система: крутится всегда, сама не излучает — частицы выпускает EffectBurst.Emit.</summary>
        private static ParticleSystem BurstSystem(Transform parent, string name, Material material, bool root = false)
        {
            ParticleSystem ps = root ? parent.gameObject.AddComponent<ParticleSystem>() : ChildSystem(parent, name);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private static GameObject CreateMuzzle(MuzzleSpec spec, Material flash, Material spark, Material smoke)
        {
            var root = new GameObject(spec.Name);

            // Ядро — звёздочка-вспышка
            ParticleSystem core = BurstSystem(root.transform, "Core", flash, true);
            {
                var main = core.main;
                main.startLifetime = 0.05f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(spec.FlashSize * 0.8f, spec.FlashSize * 1.1f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 0.95f, 0.72f);
                main.maxParticles = 20;
                var shape = core.shape;
                shape.enabled = false;
            }

            // Языки пламени — вытянуты вперёд по стволу
            ParticleSystem flames = BurstSystem(root.transform, "Flames", flash);
            {
                var main = flames.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.04f, 0.06f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
                main.startSize = spec.FlashSize * 0.55f;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.12f), new Color(1f, 0.78f, 0.3f));
                main.maxParticles = 60;
                var shape = flames.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = spec.FlameAngle;
                shape.radius = 0.02f;
                var size = flames.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
                var renderer = flames.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.05f * spec.FlameLength;
                renderer.lengthScale = 1.5f;
            }

            // Искры
            ParticleSystem sparks = BurstSystem(root.transform, "Sparks", spark);
            {
                var main = sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 12f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
                main.startColor = new Color(1f, 0.82f, 0.45f);
                main.gravityModifier = 0.5f;
                main.maxParticles = 80;
                var shape = sparks.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = spec.SparkAngle;
                shape.radius = 0.02f;
                var renderer = sparks.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.02f;
                renderer.lengthScale = 1f;
            }

            // Дымок — медленно расходится и тает
            ParticleSystem smokePs = BurstSystem(root.transform, "Smoke", smoke);
            {
                var main = smokePs.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1f);
                main.startSize = spec.SmokeSize;
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.62f, 0.6f, 0.58f, 0.35f);
                main.maxParticles = 60;
                var shape = smokePs.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 15f;
                shape.radius = 0.05f;
                var size = smokePs.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
                var color = smokePs.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.3f, 0f));
            }

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.15f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.38f);
            light.range = 4f;
            light.intensity = spec.Light;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var burst = root.AddComponent<EffectBurst>();
            burst.SetupInEditor(new[]
            {
                new EffectBurst.Part { system = core, min = 1, max = 1 },
                new EffectBurst.Part { system = flames, min = spec.Flames, max = spec.Flames },
                new EffectBurst.Part { system = sparks, min = spec.SparksMin, max = spec.SparksMax },
                new EffectBurst.Part { system = smokePs, min = spec.SmokeMin, max = spec.SmokeMax, skipOnLow = true },
            }, light);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, EffectsPrefabFolder + "/" + spec.Name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Гильза: вылетает вбок, кувыркается, падает, звякает о землю (отскок) и через пару секунд тает.</summary>
        private static GameObject CreateShell(ShellSpec spec, Material material)
        {
            var root = new GameObject(spec.Name);
            ParticleSystem ps = BurstSystem(root.transform, "Shells", material, true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 3.2f);
            main.startSize = spec.Size;
            main.startColor = spec.Color;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1.6f;
            main.maxParticles = 40;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 15f;
            shape.radius = 0.01f;
            // Кувыркается в полёте, на земле успокаивается
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(Mathf.PI * 6f, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.25f, 1f), new Keyframe(0.35f, 0f), new Keyframe(1f, 0f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.75f, 0f));
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.bounce = 0.35f;
            collision.dampen = 0.6f;
            collision.radiusScale = 0.5f;

            var burst = root.AddComponent<EffectBurst>();
            burst.SetupInEditor(new[] { new EffectBurst.Part { system = ps, min = 1, max = 1 } }, null);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, EffectsPrefabFolder + "/" + spec.Name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ---------- Попадание в стену / ящик ----------

        private const string ImpactResourcePath = "Assets/_Project/Resources/Effects/FX_Impact.prefab";

        [MenuItem("Survival Life/Effects/Create Bullet Impacts")]
        public static void CreateBulletImpacts()
        {
            EnsureFolder("Assets/_Project", "Resources");
            EnsureFolder("Assets/_Project/Resources", "Effects");
            EnsureFolder("Assets/_Project/Art", "Effects");
            Material flash = EffectMaterial("M_FX_Flash", EffectTexture("T_FX_Flash", 64, FlashAlpha), true);
            Material spark = EffectMaterial("M_FX_Spark", EffectTexture("T_FX_Drop", 64, DropAlpha), true);
            Material dust = EffectMaterial("M_FX_Smoke", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material chip = EffectMaterial("M_FX_Chip", EffectTexture("T_FX_Chip", 32, ChipAlpha));

            var root = new GameObject("FX_Impact");

            // Короткая вспышка в точке удара
            ParticleSystem core = BurstSystem(root.transform, "Flash", flash, true);
            {
                var main = core.main;
                main.startLifetime = 0.04f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 0.9f, 0.65f);
                main.maxParticles = 30;
                var shape = core.shape;
                shape.enabled = false;
            }

            // Искры — от стены, по дуге вниз
            ParticleSystem sparks = BurstSystem(root.transform, "Sparks", spark);
            {
                var main = sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.045f);
                main.startColor = new Color(1f, 0.8f, 0.4f);
                main.gravityModifier = 1f;
                main.maxParticles = 150;
                var shape = sparks.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 55f;
                shape.radius = 0.02f;
                var renderer = sparks.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.02f;
                renderer.lengthScale = 1f;
            }

            // Пыль цвета поверхности
            ParticleSystem dustPs = BurstSystem(root.transform, "Dust", dust);
            {
                var main = dustPs.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.7f, 0.68f, 0.64f, 0.5f);
                main.maxParticles = 80;
                var shape = dustPs.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 35f;
                shape.radius = 0.04f;
                var size = dustPs.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
                var color = dustPs.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.2f, 0f));
            }

            // Крошки — кусочки поверхности, падают и кувыркаются
            ParticleSystem chips = BurstSystem(root.transform, "Chips", chip);
            {
                var main = chips.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.55f, 0.5f, 0.45f, 1f);
                main.gravityModifier = 2.5f;
                main.maxParticles = 120;
                var shape = chips.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 45f;
                shape.radius = 0.03f;
                var rotation = chips.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-Mathf.PI * 4f, Mathf.PI * 4f);
                var color = chips.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.7f, 0f));
            }

            var burst = root.AddComponent<EffectBurst>();
            burst.SetupInEditor(new[]
            {
                new EffectBurst.Part { system = core, min = 1, max = 1 },
                new EffectBurst.Part { system = sparks, min = 4, max = 7 },
                new EffectBurst.Part { system = dustPs, min = 2, max = 3, skipOnLow = true, tintable = true },
                new EffectBurst.Part { system = chips, min = 3, max = 5, tintable = true },
            }, null);
            PrefabUtility.SaveAsPrefabAsset(root, ImpactResourcePath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Попадания в стены и ящики: " + ImpactResourcePath + ". Сцены пересоздавать не нужно.");
        }

        // ---------- Взрыв ----------

        private const string ExplosionResourcePath = "Assets/_Project/Resources/Effects/FX_Explosion.prefab";

        [MenuItem("Survival Life/Effects/Create Explosions")]
        public static void CreateExplosions()
        {
            EnsureFolder("Assets/_Project", "Resources");
            EnsureFolder("Assets/_Project/Resources", "Effects");
            EnsureFolder("Assets/_Project/Art", "Effects");
            Material flash = EffectMaterial("M_FX_Flash", EffectTexture("T_FX_Flash", 64, FlashAlpha), true);
            Material spark = EffectMaterial("M_FX_Spark", EffectTexture("T_FX_Drop", 64, DropAlpha), true);
            Material puff = EffectMaterial("M_FX_Smoke", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material chip = EffectMaterial("M_FX_Chip", EffectTexture("T_FX_Chip", 32, ChipAlpha));
            Material ring = EffectMaterial("M_FX_Ring", EffectTexture("T_FX_Ring", 128, RingAlpha), true);
            Material scorch = EffectMaterial("M_FX_Scorch", EffectTexture("T_FX_Splat", 128, SplatAlpha));

            var root = new GameObject("FX_Explosion");

            // Вспышка — на долю секунды белое ядро
            ParticleSystem core = BurstSystem(root.transform, "Flash", flash, true);
            {
                var main = core.main;
                main.startLifetime = 0.09f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(4.5f, 5.5f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 0.95f, 0.8f);
                main.maxParticles = 10;
                var shape = core.shape;
                shape.enabled = false;
                var size = core.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.1f));
            }

            // Огненный шар: плотные клубы, жёлто-белые → оранжевые → тёмно-красные → гаснут (мультяшно-сочно)
            ParticleSystem fire = BurstSystem(root.transform, "Fireball", puff);
            {
                var main = fire.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = Color.white;
                main.maxParticles = 60;
                var shape = fire.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.5f;
                var size = fire.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.6f));
                var color = fire.colorOverLifetime;
                color.enabled = true;
                var g = new Gradient();
                g.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.1f), 0.25f),
                        new GradientColorKey(new Color(0.75f, 0.15f, 0.05f), 0.6f), new GradientColorKey(new Color(0.2f, 0.12f, 0.1f), 1f),
                    },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.95f, 0.6f), new GradientAlphaKey(0f, 1f) });
                color.color = new ParticleSystem.MinMaxGradient(g);
                var velocity = fire.limitVelocityOverLifetime;
                velocity.enabled = true;
                velocity.limit = 1.5f;
                velocity.dampen = 0.25f;
            }

            // Ударная волна — светлое кольцо по земле
            ParticleSystem wave = BurstSystem(root.transform, "Shockwave", ring);
            {
                var main = wave.main;
                main.startLifetime = 0.3f;
                main.startSpeed = 0f;
                main.startSize = 9f;
                main.startColor = new Color(1f, 0.85f, 0.6f, 0.7f);
                main.maxParticles = 10;
                var shape = wave.shape;
                shape.enabled = false;
                var size = wave.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.1f, 0f, 3f), new Keyframe(1f, 1f)));
                var color = wave.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.3f, 0f));
                wave.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            }

            // Дым — тёмные клубы медленно поднимаются и тают
            ParticleSystem smoke = BurstSystem(root.transform, "Smoke", puff);
            {
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.18f, 0.16f, 0.15f, 0.7f), new Color(0.32f, 0.3f, 0.28f, 0.6f));
                main.gravityModifier = -0.12f;
                main.maxParticles = 80;
                var shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.8f;
                shape.rotation = new Vector3(-90f, 0f, 0f); // полусфера — вверх
                var size = smoke.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2f));
                var color = smoke.colorOverLifetime;
                color.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
                color.color = new ParticleSystem.MinMaxGradient(g);
                var velocity = smoke.limitVelocityOverLifetime;
                velocity.enabled = true;
                velocity.limit = 0.6f;
                velocity.dampen = 0.15f;
            }

            // Искры и угольки
            ParticleSystem embers = BurstSystem(root.transform, "Embers", spark);
            {
                var main = embers.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 14f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.45f, 0.1f));
                main.gravityModifier = 1.2f;
                main.maxParticles = 200;
                var shape = embers.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.3f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var renderer = embers.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.025f;
                renderer.lengthScale = 1f;
            }

            // Обломки — тёмные куски, падают и кувыркаются
            ParticleSystem debris = BurstSystem(root.transform, "Debris", chip);
            {
                var main = debris.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 10f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.15f, 0.13f, 0.12f), new Color(0.35f, 0.28f, 0.2f));
                main.gravityModifier = 2.5f;
                main.maxParticles = 120;
                var shape = debris.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.3f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var rotation = debris.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-Mathf.PI * 5f, Mathf.PI * 5f);
                var color = debris.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.75f, 0f));
            }

            // Пятно гари — лежит на земле и медленно тает
            ParticleSystem burn = BurstSystem(root.transform, "Scorch", scorch);
            {
                var main = burn.main;
                main.startLifetime = 15f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(3.5f, 4.5f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.08f, 0.07f, 0.06f, 0.8f);
                main.maxParticles = 30;
                var shape = burn.shape;
                shape.enabled = false;
                var color = burn.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.7f, 0f));
                var renderer = burn.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                renderer.sortingFudge = 10f; // под остальными частицами
            }

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 1f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.65f, 0.3f);
            light.range = 14f;
            light.intensity = 8f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var burst = root.AddComponent<EffectBurst>();
            burst.SetupInEditor(new[]
            {
                new EffectBurst.Part { system = core, min = 1, max = 1 },
                new EffectBurst.Part { system = fire, min = 10, max = 14 },
                new EffectBurst.Part { system = wave, min = 1, max = 1, onGround = true },
                new EffectBurst.Part { system = smoke, min = 8, max = 12, skipOnLow = true },
                new EffectBurst.Part { system = embers, min = 20, max = 30 },
                new EffectBurst.Part { system = debris, min = 8, max = 12 },
                new EffectBurst.Part { system = burn, min = 1, max = 1, onGround = true },
            }, light, 0.15f);
            PrefabUtility.SaveAsPrefabAsset(root, ExplosionResourcePath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Взрывы: " + ExplosionResourcePath +
                      " — гранаты, бочки, сюрпризы Конферансье, гранаты рейдеров и Шибеника. Сцены пересоздавать не нужно.");
        }

        // ---------- Огонь ----------

        private const string FireResourcePath = "Assets/_Project/Resources/Effects/FX_Fire.prefab";
        private const string FlameShotResourcePath = "Assets/_Project/Resources/Effects/FX_FlameShot.prefab";

        [MenuItem("Survival Life/Effects/Create Fire")]
        public static void CreateFire()
        {
            EnsureFolder("Assets/_Project", "Resources");
            EnsureFolder("Assets/_Project/Resources", "Effects");
            EnsureFolder("Assets/_Project/Art", "Effects");
            Texture2D flameTex = EffectTexture("T_FX_Flame", 64, FlameAlpha);
            Material flame = EffectMaterial("M_FX_Flame", flameTex);
            Material flameGlow = EffectMaterial("M_FX_FlameGlow", flameTex, true);
            Material spark = EffectMaterial("M_FX_Spark", EffectTexture("T_FX_Drop", 64, DropAlpha), true);
            Material puff = EffectMaterial("M_FX_Smoke", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material flash = EffectMaterial("M_FX_Flash", EffectTexture("T_FX_Flash", 64, FlashAlpha), true);
            Material scorch = EffectMaterial("M_FX_Scorch", EffectTexture("T_FX_Splat", 128, SplatAlpha));

            CreateFireArea(flame, flameGlow, spark, puff, scorch);
            CreateFlameShot(flash, flameGlow, spark, puff);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Огонь: " + FireResourcePath + " (Молотов, след Пиромана, горящие бочки, " +
                      "вечный огонь Нефтебазы, горящие зомби) и " + FlameShotResourcePath +
                      " (струя огнемёта: EffectPool.FlameShot). Сцены пересоздавать не нужно.");
        }

        /// <summary>Цвета пламени: жёлто-белое у основания → оранжевое → красное → гаснет.</summary>
        private static Gradient FlameGradient(float peakAlpha)
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.12f), 0.3f),
                    new GradientColorKey(new Color(0.85f, 0.2f, 0.05f), 0.7f), new GradientColorKey(new Color(0.35f, 0.08f, 0.04f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, 0.1f),
                    new GradientAlphaKey(peakAlpha * 0.9f, 0.65f), new GradientAlphaKey(0f, 1f),
                });
            return g;
        }

        /// <summary>Постоянное горение: систему включает FireArea, частота — на 1 м² площади огня.</summary>
        private static ParticleSystem FireSystem(Transform parent, string name, Material material, float ratePerArea, int maxParticles)
        {
            ParticleSystem ps = BurstSystem(parent, name, material);
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Local; // на теле не зависит от масштаба зомби
            main.maxParticles = maxParticles;
            var emission = ps.emission;
            emission.rateOverTime = ratePerArea;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1f;
            shape.radiusThickness = 1f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // круг лёжа, вылет — вверх
            return ps;
        }

        private static void Wobble(ParticleSystem ps, float amount)
        {
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-amount, amount);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(-amount, amount);
        }

        private static void CreateFireArea(Material flame, Material flameGlow, Material spark, Material puff, Material scorch)
        {
            var root = new GameObject("FX_Fire");

            // Языки пламени — сочные, непрозрачные (мультяшно), тянутся вверх и сужаются
            ParticleSystem flames = FireSystem(root.transform, "Flames", flame, 14f, 300);
            {
                var main = flames.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                main.startColor = Color.white;
                main.gravityModifier = -0.25f;
                var size = flames.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.2f)));
                var color = flames.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(FlameGradient(1f));
                var rotation = flames.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
                Wobble(flames, 0.3f);
            }

            // Яркая сердцевина — светится
            ParticleSystem core = FireSystem(root.transform, "Core", flameGlow, 8f, 150);
            {
                var main = core.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                main.startColor = new Color(1f, 0.8f, 0.4f, 0.8f);
                main.gravityModifier = -0.2f;
                var size = core.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.3f)));
                var color = core.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.4f, 0f));
            }

            // Угольки — улетают вверх и гаснут
            ParticleSystem embers = FireSystem(root.transform, "Embers", spark, 3f, 100);
            {
                var main = embers.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.25f), new Color(1f, 0.45f, 0.1f));
                main.gravityModifier = -0.1f;
                var color = embers.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.6f, 0f));
                Wobble(embers, 0.6f);
                var renderer = embers.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.04f;
                renderer.lengthScale = 1f;
            }

            // Дым над огнём (на низком качестве выключается)
            ParticleSystem smoke = FireSystem(root.transform, "Smoke", puff, 1.6f, 80);
            {
                smoke.transform.localPosition = Vector3.up * 0.6f;
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.2f, 0.18f, 0.17f, 0.45f), new Color(0.32f, 0.3f, 0.28f, 0.35f));
                main.gravityModifier = -0.05f;
                var size = smoke.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2f));
                var color = smoke.colorOverLifetime;
                color.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
                color.color = new ParticleSystem.MinMaxGradient(g);
                var rotation = smoke.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            }

            // Пятно гари — выпускается одно, когда огонь погас
            ParticleSystem burn = BurstSystem(root.transform, "Scorch", scorch);
            {
                var main = burn.main;
                main.startLifetime = 12f;
                main.startSpeed = 0f;
                main.startSize = 2f;
                main.startColor = new Color(0.08f, 0.07f, 0.06f, 0.75f);
                main.maxParticles = 5;
                var shape = burn.shape;
                shape.enabled = false;
                var color = burn.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.7f, 0f));
                var renderer = burn.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                renderer.sortingFudge = 10f;
            }

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 0.8f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.2f);
            light.range = 6f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            root.AddComponent<FireArea>().SetupInEditor(flames, core, embers, smoke, burn, light, 2.5f);
            PrefabUtility.SaveAsPrefabAsset(root, FireResourcePath);
            Object.DestroyImmediate(root);
        }

        private static void CreateFlameShot(Material flash, Material flameGlow, Material spark, Material puff)
        {
            var root = new GameObject("FX_FlameShot");

            // Вспышка у сопла
            ParticleSystem nozzle = BurstSystem(root.transform, "Nozzle", flash, true);
            {
                var main = nozzle.main;
                main.startLifetime = 0.08f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 0.8f, 0.4f);
                main.maxParticles = 20;
                var shape = nozzle.shape;
                shape.enabled = false;
            }

            // Клубы огня: летят к цели и раздуваются
            ParticleSystem jet = BurstSystem(root.transform, "Jet", puff);
            {
                var main = jet.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = Color.white;
                main.gravityModifier = -0.3f;
                main.maxParticles = 400;
                var size = jet.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 2.2f));
                var color = jet.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(FlameGradient(1f));
                var rotation = jet.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
            }

            // Яркая сердцевина струи
            ParticleSystem core = BurstSystem(root.transform, "Core", flameGlow);
            {
                var main = core.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 0.85f, 0.5f, 0.9f);
                main.maxParticles = 200;
                var size = core.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.2f));
                var color = core.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.5f, 0f));
            }

            // Искры — чуть падают, не долетая
            ParticleSystem embers = BurstSystem(root.transform, "Embers", spark);
            {
                var main = embers.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.07f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.45f, 0.1f));
                main.gravityModifier = 0.6f;
                main.maxParticles = 150;
                var renderer = embers.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.03f;
                renderer.lengthScale = 1f;
            }

            // Дымный хвост (на низком качестве нет)
            ParticleSystem smoke = BurstSystem(root.transform, "Smoke", puff);
            {
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.22f, 0.2f, 0.19f, 0.5f);
                main.gravityModifier = -0.2f;
                main.maxParticles = 100;
                var size = smoke.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 3f));
                var color = smoke.colorOverLifetime;
                color.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
                color.color = new ParticleSystem.MinMaxGradient(g);
            }

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.2f);
            light.range = 7f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var burst = root.AddComponent<EffectBurst>();
            burst.SetupInEditor(new[]
            {
                new EffectBurst.Part { system = nozzle, min = 1, max = 1 },
                new EffectBurst.Part { system = jet, min = 5, max = 7, aimed = true },
                new EffectBurst.Part { system = core, min = 3, max = 4, aimed = true },
                new EffectBurst.Part { system = embers, min = 2, max = 4, aimed = true },
                new EffectBurst.Part { system = smoke, min = 1, max = 2, aimed = true, skipOnLow = true },
            }, light, 0.22f);
            PrefabUtility.SaveAsPrefabAsset(root, FlameShotResourcePath);
            Object.DestroyImmediate(root);
        }

        /// <summary>Язык пламени: круглый низ, острый кончик вверху.</summary>
        private static float FlameAlpha(float x, float y)
        {
            const float baseY = -0.35f;
            const float baseR = 0.55f;
            float halfWidth;
            if (y < baseY)
            {
                float dy = y - baseY;
                halfWidth = Mathf.Sqrt(Mathf.Max(0f, baseR * baseR - dy * dy));
            }
            else
            {
                float t = Mathf.Clamp01((y - baseY) / (0.95f - baseY));
                halfWidth = baseR * Mathf.Pow(1f - t, 1.3f);
            }
            return Mathf.Clamp01((halfWidth - Mathf.Abs(x)) / 0.12f);
        }

        // ---------- Кислота ----------

        private const string AcidResourcePath = "Assets/_Project/Resources/Effects/FX_Acid.prefab";
        private const string AcidSplashResourcePath = "Assets/_Project/Resources/Effects/FX_AcidSplash.prefab";
        private const string AcidDripResourcePath = "Assets/_Project/Resources/Effects/FX_AcidDrip.prefab";

        private static Color AcidGreen => new Color(0.55f, 1f, 0.2f);

        [MenuItem("Survival Life/Effects/Create Acid")]
        public static void CreateAcid()
        {
            EnsureFolder("Assets/_Project", "Resources");
            EnsureFolder("Assets/_Project/Resources", "Effects");
            EnsureFolder("Assets/_Project/Art", "Effects");
            Material bubble = EffectMaterial("M_FX_Bubble", EffectTexture("T_FX_Bubble", 64, BubbleAlpha));
            Texture2D dropTex = EffectTexture("T_FX_Drop", 64, DropAlpha);
            Material drop = EffectMaterial("M_FX_AcidDrop", dropTex);
            Material glow = EffectMaterial("M_FX_Spark", dropTex, true);
            Material puff = EffectMaterial("M_FX_Smoke", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material splat = EffectMaterial("M_FX_Scorch", EffectTexture("T_FX_Splat", 128, SplatAlpha));

            CreateAcidArea(bubble, drop, puff, splat);
            CreateAcidSplash(drop, puff, splat);
            CreateAcidDrip(drop, glow);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Кислота: " + AcidResourcePath + " (лужи: граната, цистерны, Матка, Конферансье, " +
                      "отстойники Очистных), " + AcidSplashResourcePath + " и " + AcidDripResourcePath +
                      " (плевки: след и брызги). Сцены пересоздавать не нужно.");
        }

        private static void CreateAcidArea(Material bubble, Material drop, Material puff, Material splat)
        {
            var root = new GameObject("FX_Acid");

            // Пузыри: вспухают и лопаются
            ParticleSystem bubbles = FireSystem(root.transform, "Bubbles", bubble, 10f, 200);
            {
                var main = bubbles.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                main.startColor = new ParticleSystem.MinMaxGradient(AcidGreen, new Color(0.8f, 1f, 0.4f));
                var size = bubbles.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.2f), new Keyframe(0.85f, 1f), new Keyframe(0.92f, 1.25f), new Keyframe(1f, 0f)));
                var color = bubbles.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.9f, 0.6f));
            }

            // Брызги-капельки: пузырь лопнул
            ParticleSystem pops = FireSystem(root.transform, "Pops", drop, 4f, 120);
            {
                var main = pops.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                main.startColor = new ParticleSystem.MinMaxGradient(AcidGreen, new Color(0.75f, 1f, 0.35f));
                main.gravityModifier = 1.5f;
                Wobble(pops, 0.5f);
            }

            // Ядовитый пар (на низком качестве нет)
            ParticleSystem vapor = FireSystem(root.transform, "Vapor", puff, 1.2f, 60);
            {
                vapor.transform.localPosition = Vector3.up * 0.2f;
                var main = vapor.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.55f, 0.8f, 0.25f, 0.25f);
                main.gravityModifier = -0.03f;
                var size = vapor.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
                var color = vapor.colorOverLifetime;
                color.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
                color.color = new ParticleSystem.MinMaxGradient(g);
                var rotation = vapor.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            }

            // Разъеденное пятно — остаётся, когда лужа высохла
            ParticleSystem stain = BurstSystem(root.transform, "Stain", splat);
            {
                var main = stain.main;
                main.startLifetime = 12f;
                main.startSpeed = 0f;
                main.startSize = 2f;
                main.startColor = new Color(0.18f, 0.24f, 0.07f, 0.7f);
                main.maxParticles = 5;
                var shape = stain.shape;
                shape.enabled = false;
                var color = stain.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.7f, 0f));
                var renderer = stain.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                renderer.sortingFudge = 10f;
            }

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 0.5f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.5f, 1f, 0.3f);
            light.range = 5f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            root.AddComponent<FireArea>().SetupInEditor(bubbles, pops, null, vapor, stain, light, 1.2f);
            PrefabUtility.SaveAsPrefabAsset(root, AcidResourcePath);
            Object.DestroyImmediate(root);
        }

        private static void CreateAcidSplash(Material drop, Material puff, Material splat)
        {
            var root = new GameObject("FX_AcidSplash");

            ParticleSystem droplets = BurstSystem(root.transform, "Droplets", drop, true);
            {
                var main = droplets.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
                main.startColor = new ParticleSystem.MinMaxGradient(AcidGreen, new Color(0.75f, 1f, 0.35f));
                main.gravityModifier = 2f;
                main.maxParticles = 300;
                var shape = droplets.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.2f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var size = droplets.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));
            }

            ParticleSystem blot = BurstSystem(root.transform, "Blot", splat);
            {
                var main = blot.main;
                main.startLifetime = 2.5f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 1.6f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.45f, 0.85f, 0.15f, 0.85f);
                main.maxParticles = 30;
                var shape = blot.shape;
                shape.enabled = false;
                var color = blot.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.5f, 0f));
                var renderer = blot.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                renderer.sortingFudge = 5f;
            }

            ParticleSystem mist = BurstSystem(root.transform, "Mist", puff);
            {
                var main = mist.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.6f, 0.9f, 0.3f, 0.35f);
                main.gravityModifier = -0.05f;
                main.maxParticles = 60;
                var shape = mist.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.2f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var size = mist.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
                var color = mist.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.3f, 0f));
            }

            var burst = root.AddComponent<EffectBurst>();
            burst.SetupInEditor(new[]
            {
                new EffectBurst.Part { system = droplets, min = 12, max = 18 },
                new EffectBurst.Part { system = blot, min = 1, max = 1, onGround = true },
                new EffectBurst.Part { system = mist, min = 2, max = 4, skipOnLow = true },
            }, null);
            PrefabUtility.SaveAsPrefabAsset(root, AcidSplashResourcePath);
            Object.DestroyImmediate(root);
        }

        private static void CreateAcidDrip(Material drop, Material glow)
        {
            var root = new GameObject("FX_AcidDrip");

            // Светящийся след за плевком
            ParticleSystem trail = BurstSystem(root.transform, "Trail", glow, true);
            {
                var main = trail.main;
                main.startLifetime = 0.18f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.4f);
                main.startColor = new Color(0.55f, 1f, 0.25f, 0.6f);
                main.maxParticles = 200;
                var shape = trail.shape;
                shape.enabled = false;
                var size = trail.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
                var color = trail.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0f, 0f));
            }

            // Падающие капли
            ParticleSystem drips = BurstSystem(root.transform, "Drips", drop);
            {
                var main = drips.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
                main.startColor = new ParticleSystem.MinMaxGradient(AcidGreen, new Color(0.75f, 1f, 0.35f));
                main.gravityModifier = 1.5f;
                main.maxParticles = 200;
                var shape = drips.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.1f;
            }

            var burst = root.AddComponent<EffectBurst>();
            burst.SetupInEditor(new[]
            {
                new EffectBurst.Part { system = trail, min = 1, max = 1 },
                new EffectBurst.Part { system = drips, min = 0, max = 1 },
            }, null);
            PrefabUtility.SaveAsPrefabAsset(root, AcidDripResourcePath);
            Object.DestroyImmediate(root);
        }

        /// <summary>Пузырь: полупрозрачный шарик с ободком и бликом.</summary>
        private static float BubbleAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r > 1f)
            {
                return 0f;
            }
            float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.85f) / 0.13f);
            float fill = r < 0.85f ? 0.35f : 0f;
            float hx = x + 0.35f;
            float hy = y - 0.35f;
            float highlight = Mathf.Clamp01(1f - Mathf.Sqrt(hx * hx + hy * hy) / 0.18f);
            return Mathf.Max(Mathf.Max(rim, fill), highlight);
        }

        // ---------- Смерть ----------

        private const string DeathResourcePath = "Assets/_Project/Resources/Effects/FX_Death.prefab";

        [MenuItem("Survival Life/Effects/Create Death Blood")]
        public static void CreateDeathBlood()
        {
            EnsureFolder("Assets/_Project", "Resources");
            EnsureFolder("Assets/_Project/Resources", "Effects");
            EnsureFolder("Assets/_Project/Art", "Effects");
            Material drop = EffectMaterial("M_FX_BloodDrop", EffectTexture("T_FX_Drop", 64, DropAlpha));
            Material mist = EffectMaterial("M_FX_BloodMist", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material splat = EffectMaterial("M_FX_BloodSplat", EffectTexture("T_FX_Splat", 128, SplatAlpha));
            Material chip = EffectMaterial("M_FX_Chip", EffectTexture("T_FX_Chip", 32, ChipAlpha));
            var dark = new Color(0.36f, 0.02f, 0.03f);
            var fresh = new Color(0.58f, 0.04f, 0.04f);

            var root = new GameObject("FX_Death");

            // Фонтан: струя капель вверх, падает дугами
            ParticleSystem fountain = BurstSystem(root.transform, "Fountain", drop, true);
            {
                var main = fountain.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
                main.startColor = new ParticleSystem.MinMaxGradient(dark, fresh);
                main.gravityModifier = 2f;
                main.maxParticles = 600;
                var shape = fountain.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 25f;
                shape.radius = 0.15f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var size = fountain.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.5f));
                var renderer = fountain.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.03f;
                renderer.lengthScale = 1f;
            }

            // Облачко брызг (на низком качестве нет)
            ParticleSystem spray = BurstSystem(root.transform, "Spray", mist);
            {
                var main = spray.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(fresh.r, fresh.g, fresh.b, 0.5f);
                main.maxParticles = 100;
                var shape = spray.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.3f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var size = spray.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));
                var color = spray.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.2f, 0f));
            }

            // Ошмётки
            ParticleSystem gore = BurstSystem(root.transform, "Gore", chip);
            {
                var main = gore.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(dark * 0.8f, dark);
                main.gravityModifier = 2.5f;
                main.maxParticles = 150;
                var shape = gore.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.25f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var rotation = gore.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-Mathf.PI * 4f, Mathf.PI * 4f);
                var color = gore.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.8f, 0f));
            }

            // Лужа: растекается за ~1.5 с, лежит и тает к 10-й секунде
            ParticleSystem puddle = BurstSystem(root.transform, "Puddle", splat);
            {
                var main = puddle.main;
                main.startLifetime = 10f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 1.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(dark.r, dark.g, dark.b, 0.9f);
                main.maxParticles = 80;
                var shape = puddle.shape;
                shape.enabled = false;
                var size = puddle.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.25f), new Keyframe(0.12f, 0.9f), new Keyframe(0.2f, 1f), new Keyframe(1f, 1f)));
                var color = puddle.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.75f, 0f));
                var renderer = puddle.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                renderer.sortingFudge = 8f;
            }

            var burst = root.AddComponent<EffectBurst>();
            burst.SetupInEditor(new[]
            {
                new EffectBurst.Part { system = fountain, min = 20, max = 30, tintable = true },
                new EffectBurst.Part { system = spray, min = 3, max = 5, skipOnLow = true, tintable = true },
                new EffectBurst.Part { system = gore, min = 4, max = 7, tintable = true },
                new EffectBurst.Part { system = puddle, min = 1, max = 1, onGround = true, tintable = true },
            }, null);
            PrefabUtility.SaveAsPrefabAsset(root, DeathResourcePath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Смерть: " + DeathResourcePath +
                      " — фонтан крови и лужа у зомби, рейдеров и боссов. Сцены пересоздавать не нужно.");
        }

        // ---------- Зоны атак на земле ----------

        private const string StompResourcePath = "Assets/_Project/Resources/Effects/FX_Stomp.prefab";

        private static Color AimMarkerColor => new Color(1f, 0.86f, 0.36f);

        [MenuItem("Survival Life/Effects/Create Attack Zones")]
        public static void CreateAttackZones()
        {
            EnsureFolder("Assets/_Project", "Resources");
            EnsureFolder("Assets/_Project/Resources", "Effects");
            const string mapPath = EffectsArtFolder + "/T_AttackZone.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(mapPath);
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();

            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(mapPath);
            Shader shader = Shader.Find("SurvivalLife/AttackZone");
            // Материалы те же, что уже стоят в сценах, — сцены пересоздавать не нужно
            foreach (Material material in new[]
                     {
                         GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f)),
                         GetOrCreateMaterial("AimMarker", AimMarkerColor),
                     })
            {
                Color color = material.GetColor("_BaseColor");
                material.shader = shader;
                material.shaderKeywords = new string[0];
                material.SetOverrideTag("RenderType", "");
                material.renderQueue = -1;
                material.SetColor("_BaseColor", color);
                material.SetTexture("_ZoneMap", map);
                EditorUtility.SetDirty(material);
            }

            CreateStompDust();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Зоны атак: материалы Telegraph и AimMarker, пыль " + StompResourcePath +
                      ". Сцены пересоздавать не нужно.");
        }

        private static void CreateStompDust()
        {
            Material puff = EffectMaterial("M_FX_Smoke", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material chip = EffectMaterial("M_FX_Chip", EffectTexture("T_FX_Chip", 32, ChipAlpha));
            var root = new GameObject("FX_Stomp");
            var dustLight = new Color(0.82f, 0.70f, 0.50f, 0.62f);
            var dustDark = new Color(0.60f, 0.48f, 0.33f, 0.62f);

            // Кольцо пыли: стелется по земле и тает у края зоны (радиус 5 м при размере 1)
            ParticleSystem dust = BurstSystem(root.transform, "Dust", puff);
            {
                var main = dust.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 9f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(dustDark, dustLight);
                main.gravityModifier = -0.03f;
                main.maxParticles = 120;
                var shape = dust.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.9f;
                shape.radiusThickness = 0.2f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var limit = dust.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 0.6f;
                limit.dampen = 0.075f;
                var size = dust.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.35f));
                var color = dust.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.25f, 0f));
            }

            // Комья земли подпрыгивают
            ParticleSystem clods = BurstSystem(root.transform, "Clods", chip);
            {
                var main = clods.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 7.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.24f, 0.17f, 0.10f), new Color(0.45f, 0.34f, 0.22f));
                main.gravityModifier = 2.2f;
                main.maxParticles = 50;
                var shape = clods.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 48f;
                shape.radius = 1.3f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var color = clods.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.8f, 0f));
            }

            root.AddComponent<EffectBurst>().SetupInEditor(new[]
            {
                new EffectBurst.Part { system = dust, min = 44, max = 52 },
                new EffectBurst.Part { system = clods, min = 20, max = 28, skipOnLow = true },
            }, null);
            PrefabUtility.SaveAsPrefabAsset(root, StompResourcePath);
            Object.DestroyImmediate(root);
        }

        /// <summary>Кольцо ударной волны: светлая полоса у края.</summary>
        private static float RingAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float d = Mathf.Abs(r - 0.82f);
            return Mathf.Clamp01(1f - d / 0.12f) * Mathf.Clamp01((1f - r) / 0.05f);
        }

        /// <summary>Крошка: неровный квадратик.</summary>
        private static float ChipAlpha(float x, float y)
        {
            float d = Mathf.Max(Mathf.Abs(x + 0.1f * y), Mathf.Abs(y - 0.15f * x));
            return Mathf.Clamp01((0.75f - d) / 0.08f);
        }

        /// <summary>Вспышка: яркое ядро и 6 лучей.</summary>
        private static float FlashAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x);
            float core = Mathf.Clamp01(1f - r / 0.45f);
            float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 3f)), 12f) * Mathf.Clamp01(1f - r);
            return Mathf.Clamp01(core * core * 1.4f + rays);
        }

        /// <summary>Гильза: вытянутый прямоугольник со скруглёнными концами.</summary>
        private static float ShellAlpha(float x, float y)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x) - 0.12f);
            float dy = Mathf.Max(0f, Mathf.Abs(y) - 0.62f);
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01((0.2f - d) / 0.06f);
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
        private static Material EffectMaterial(string name, Texture2D texture, bool additive = false)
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
            material.SetFloat("_Blend", additive ? 2f : 0f); // 2 — Additive (свечение), 0 — Alpha
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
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
