using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>Вид выхода из рейда (ExitLook): труба с флажком, дымовая шашка, метка на земле и стрелка-указатель. Модель — Props/exit_mark.fbx, текстуры — Props/ExitMark.</summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string ExitResourcePath = "Assets/_Project/Resources/Effects/FX_Exit.prefab";
        private const string ExitArrowPath = "Assets/_Project/Resources/UI/ExitArrow.png";

        [MenuItem("Survival Life/Effects/Create Exit")]
        public static void CreateExit()
        {
            Material ground = ShaderMaterial(EffectsArtFolder + "/M_FX_ExitMark.mat", EffectsArtFolder + "/ExitMark.shader");
            ground.SetColor("_BaseColor", new Color(0.43f, 0.64f, 0.39f));
            ground.SetTexture("_Noise", GroundTexture(OilFolder + "OilNoise.png", false, TextureWrapMode.Repeat, 256));
            Material puff = EffectMaterial("M_FX_Smoke", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material spark = EffectMaterial("M_FX_Spark", EffectTexture("T_FX_Drop", 64, DropAlpha), true);

            var root = new GameObject("FX_Exit");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/exit_mark.fbx"), root.transform);
            model.name = "Model";
            Material post = ExitMaterial("ExitPost", false);
            Material cloth = ExitMaterial("ExitFlag", true);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                part.sharedMaterial = part.name == "Cloth" ? cloth : post;
            }

            var mouth = new Vector3(-0.403f, 0.42f, 0.127f); // горлышко шашки
            ParticleSystem smoke = ChildSystem(root.transform, "Smoke");
            smoke.transform.localPosition = mouth;
            {
                var main = smoke.main;
                main.loop = true;
                main.prewarm = true;
                main.duration = 5f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 5.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 2.1f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.34f, 0.56f, 0.36f, 0.50f), new Color(0.54f, 0.72f, 0.52f, 0.50f));
                main.maxParticles = 90;
                var emission = smoke.emission;
                emission.rateOverTime = 10f;
                var shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 7f;
                shape.radius = 0.04f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var wind = smoke.velocityOverLifetime;
                wind.enabled = true;
                wind.space = ParticleSystemSimulationSpace.World;
                wind.x = new ParticleSystem.MinMaxCurve(0.35f);
                wind.y = new ParticleSystem.MinMaxCurve(0f);
                wind.z = new ParticleSystem.MinMaxCurve(0.2f);
                var spin = smoke.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                var size = smoke.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.25f, 1.3f), new Keyframe(1f, 3.2f)));
                var color = smoke.colorOverLifetime;
                color.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.86f, 0.94f, 0.86f), 1f) },
                    new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.75f, 0.35f), new GradientAlphaKey(0f, 1f) });
                color.color = new ParticleSystem.MinMaxGradient(g);
                Paint(smoke, puff);
            }

            ParticleSystem sparks = ChildSystem(root.transform, "Sparks");
            sparks.transform.localPosition = mouth;
            {
                var main = sparks.main;
                main.loop = true;
                main.duration = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
                main.startColor = new Color(0.75f, 1f, 0.55f);
                main.gravityModifier = 0.7f;
                main.maxParticles = 20;
                var emission = sparks.emission;
                emission.rateOverTime = 16f;
                var shape = sparks.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 30f;
                shape.radius = 0.02f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                Paint(sparks, spark);
            }

            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(-0.7f, 1.1f, -0.5f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.62f, 0.95f, 0.60f);
            light.range = 4.5f;
            light.intensity = 0.6f;
            light.shadows = LightShadows.None;

            root.AddComponent<ExitLook>().SetupInEditor(ground, smoke, light);
            PrefabUtility.SaveAsPrefabAsset(root, ExitResourcePath);
            Object.DestroyImmediate(root);

            var importer = (TextureImporter)AssetImporter.GetAtPath(ExitArrowPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Выход из рейда: " + ExitResourcePath + ". Сцены пересоздавать не нужно.");

            void Paint(ParticleSystem system, Material material)
            {
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        /// <summary>Материал флажка: ткань двусторонняя, с дырами и ветром (как снос дыма), древко с камнями и шашкой неподвижны.</summary>
        private static Material ExitMaterial(string name, bool cloth)
        {
            const string folder = ModelImportRules.PropsFolder + "/ExitMark/";
            Material material = ShaderMaterial(folder + "M_" + name + ".mat", folder + "ExitFlag.shader");
            Texture2D paint = GroundTexture(folder + name + ".png", true, TextureWrapMode.Clamp, 1024);
            var importer = (TextureImporter)AssetImporter.GetAtPath(folder + name + ".png");
            if (cloth && !importer.mipMapsPreserveCoverage)
            {
                importer.mipMapsPreserveCoverage = true; // нитки и рваный край не пропадают вдали
                importer.alphaTestReferenceValue = 0.4f;
                importer.SaveAndReimport();
            }
            material.SetTexture("_BaseMap", paint);
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + name + "_N.png"));
            material.SetFloat("_AlphaClip", cloth ? 1f : 0f);
            CoreUtils.SetKeyword(material, "_ALPHATEST_ON", cloth);
            material.SetFloat("_Cull", (float)(cloth ? CullMode.Off : CullMode.Back));
            material.SetFloat("_Exposure", cloth ? 0.92f : 1f);
            material.SetFloat("_Through", cloth ? 0.45f : 0f);
            material.SetFloat("_Sway", cloth ? 0.26f : 0f);
            material.renderQueue = 2501; // после силуэтов и без чёрной обводки, как остальные предметы
            return material;
        }
    }
}
