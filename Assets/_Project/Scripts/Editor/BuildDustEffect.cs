using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>Пыль конца стройки (BuildDust) и табличка «готово» (ReadyBadge) на базе.</summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string BuildDustPath = "Assets/_Project/Resources/Effects/FX_BuildDust.prefab";
        private const string ReadyBadgePath = "Assets/_Project/Resources/UI/ReadyBadge.png";

        [MenuItem("Survival Life/Effects/Create Build Dust")]
        public static void CreateBuildDust()
        {
            Material puff = EffectMaterial("M_FX_Smoke", EffectTexture("T_FX_Mist", 64, MistAlpha));
            Material chip = EffectMaterial("M_FX_Chip", EffectTexture("T_FX_Chip", 32, ChipAlpha));
            var root = new GameObject("FX_BuildDust");

            ParticleSystem Cloud(string name, Material material, int count)
            {
                ParticleSystem ps = ChildSystem(root.transform, name);
                ps.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                var main = ps.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = 0.5f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = count * 3;
                var emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.BoxEdge;
                shape.rotation = new Vector3(-90f, 0f, 0f); // вылет вверх, рамка лежит
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return ps;
            }

            ParticleSystem dust = Cloud("Dust", puff, 70);
            {
                var main = dust.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.1f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.60f, 0.50f, 0.37f, 0.60f), new Color(0.82f, 0.74f, 0.60f, 0.60f));
                main.gravityModifier = -0.02f;
                var velocity = dust.velocityOverLifetime;
                velocity.enabled = true;
                velocity.radial = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 2.2f), new Keyframe(0.5f, 0.5f), new Keyframe(1f, 0.1f)));
                var size = dust.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.5f));
                var color = dust.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.25f, 0f));
            }
            ParticleSystem chips = Cloud("Chips", chip, 16);
            {
                var main = chips.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.32f, 0.18f), new Color(0.72f, 0.56f, 0.34f));
                main.gravityModifier = 1.6f;
                var velocity = chips.velocityOverLifetime;
                velocity.enabled = true;
                velocity.radial = new ParticleSystem.MinMaxCurve(1.2f);
                var color = chips.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.8f, 0f));
            }
            PrefabUtility.SaveAsPrefabAsset(root, BuildDustPath);
            Object.DestroyImmediate(root);

            var importer = (TextureImporter)AssetImporter.GetAtPath(ReadyBadgePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] База: " + BuildDustPath + " и табличка «готово». Сцены пересоздавать не нужно.");
        }
    }
}
