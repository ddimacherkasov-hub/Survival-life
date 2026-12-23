using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Дымовая завеса Сорванца — FX_SmokeScreen: клубы раздуваются от шашки, стелются и медленно тают (SmokeCloud).
    /// Материал дыма — общий с FX_Fire. Меню: Survival Life → Effects → Create Smoke Screen.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string SmokeScreenPath = "Assets/_Project/Resources/Effects/FX_SmokeScreen.prefab";

        [MenuItem("Survival Life/Effects/Create Smoke Screen")]
        public static void CreateSmokeScreen()
        {
            Material puff = LoadEffectMaterial("M_FX_FireSmoke");
            if (puff == null)
            {
                Debug.LogError("[Survival Life] Сначала — Survival Life → Effects → Create Fire (общий материал дыма)");
                return;
            }
            var root = new GameObject("FX_SmokeScreen");
            // Основное облако: выстреливает из шашки во все стороны и встаёт стеной выше человека
            SmokeWave(root.transform, "Cloud", puff, 38, 0.18f, new Vector2(2.6f, 4.4f), new Vector2(2f, 3f),
                new Vector2(2.5f, 9f), ParticleSystemShapeType.Hemisphere, new Color(0.62f, 0.62f, 0.60f, 0.95f), new Color(0.82f, 0.81f, 0.78f, 0.9f));
            // Низ: кольцо расползается по земле
            SmokeWave(root.transform, "Skirt", puff, 20, 0.12f, new Vector2(2f, 3.4f), new Vector2(1.4f, 2.1f),
                new Vector2(6f, 11f), ParticleSystemShapeType.Circle, new Color(0.55f, 0.54f, 0.52f, 0.85f), new Color(0.72f, 0.71f, 0.68f, 0.8f));
            PrefabUtility.SaveAsPrefabAsset(root, SmokeScreenPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Дымовая завеса: " + SmokeScreenPath);
        }

        private static void SmokeWave(Transform parent, string name, Material material, int count, float seconds, Vector2 life,
            Vector2 size, Vector2 speed, ParticleSystemShapeType form, Color dark, Color light)
        {
            ParticleSystem ps = ChildSystem(parent, name);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Smoke(ps, life, size, dark, light);
            renderer.pivot = new Vector3(0f, 0f, 0.5f); // после Smoke(), она его обнуляет: ближе к камере на полклуба, иначе земля срезает низ дыма ровной линией
            Strength(ps, 0.1f, 0.5f);
            var main = ps.main;
            main.loop = false;
            main.duration = seconds;
            main.playOnAwake = true;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            var emission = ps.emission;
            emission.rateOverTime = count / seconds;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = form;
            shape.radius = 0.35f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // полусфера вверх, круг — вдоль земли
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0.35f;
            limit.dampen = 0.12f; // вылетает рывком и повисает
        }
    }
}
