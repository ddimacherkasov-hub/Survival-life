using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Эффекты завода: пар из труб и решёток, дым, дымка и капли над ядовитыми лужами, искры оборванных проводов, капель с крыши,
    /// искры и отсвет литейных печей, лампы. Префабы — Art/Models/Props/Works/Effects, на карте ими управляет <see cref="PlaceEffects"/>.
    /// Меню: Survival Life → Effects → Create Works Effects.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string WorksEffects = PropsFolder + "Works/Effects/";

        [MenuItem("Survival Life/Effects/Create Works Effects")]
        public static void CreateWorksEffects()
        {
            EnsureFolder(PropsFolder + "Works", "Effects");
            Material puff = LoadEffectMaterial("M_FX_FireSmoke"), spark = LoadEffectMaterial("M_FX_Spark"), drop = LoadEffectMaterial("M_FX_AcidDrop");
            Material water = EffectMaterial("M_FX_WaterDrop", EffectTexture("T_FX_Drop", 64, DropAlpha));
            Material ring = LoadEffectMaterial("M_FX_Ring");

            // Струя пара: вылетает из дыры в трубе и рассеивается
            GameObject steam = WorksEffect("FX_WorksSteam", root =>
            {
                ParticleSystem jet = WorksCloud(root, "Jet", puff, 11f, new Vector2(0.9f, 1.5f), new Vector2(0.28f, 0.5f), new Color(0.80f, 0.83f, 0.82f, 0.88f), new Color(0.95f, 0.96f, 0.95f, 0.74f), 0.07f, 9f, new Vector2(2.2f, 3.4f));
                Grow(jet, 0.5f, 3.4f);
                Brake(jet, 0.7f);
            });
            // Пар из решётки: медленно поднимается широким облаком
            WorksEffect("FX_WorksVent", root =>
                Grow(WorksCloud(root, "Wisp", puff, 3.2f, new Vector2(2f, 3.2f), new Vector2(0.55f, 0.9f), new Color(0.72f, 0.76f, 0.74f, 0.62f), new Color(0.88f, 0.90f, 0.88f, 0.5f), 0.4f, 6f, new Vector2(0.5f, 0.9f)), 0.7f, 2.3f));
            // Чёрный дым над котельной и бочками с огнём
            WorksEffect("FX_WorksSmoke", root =>
                Grow(WorksCloud(root, "Smoke", puff, 4.5f, new Vector2(3f, 4.6f), new Vector2(0.8f, 1.2f), new Color(0.17f, 0.16f, 0.16f, 0.92f), new Color(0.32f, 0.30f, 0.29f, 0.82f), 0.25f, 7f, new Vector2(0.9f, 1.5f)), 0.8f, 3f));
            // Дым костра и бочки с огнём: серый, у огня рыжеватый, ветер сносит его в сторону
            WorksEffect("FX_WorksFireSmoke", root =>
            {
                ParticleSystem smoke = WorksCloud(root, "Smoke", puff, 7f, new Vector2(3.4f, 5f), new Vector2(0.75f, 1.15f), new Color(0.34f, 0.32f, 0.30f, 0.92f), new Color(0.52f, 0.49f, 0.46f, 0.80f), 0.18f, 6f, new Vector2(1f, 1.5f));
                Grow(smoke, 0.7f, 3f);
                var color = smoke.colorOverLifetime;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.62f, 0.34f), 0f), new GradientColorKey(Color.white, 0.3f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.2f, 0f), new GradientAlphaKey(1f, 0.16f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
                color.color = new ParticleSystem.MinMaxGradient(g);
                var wind = smoke.forceOverLifetime;
                wind.enabled = true;
                wind.space = ParticleSystemSimulationSpace.World;
                wind.x = 0.22f;
                wind.z = 0.08f;
            });
            // Дымка над лужей: низкая, жёлто-зелёная; ширину и густоту задаёт карта под размер пятна
            WorksEffect("FX_WorksHaze", root =>
            {
                ParticleSystem haze = WorksCloud(root, "Haze", puff, 3f, new Vector2(3.4f, 5f), new Vector2(1.3f, 2.1f), new Color(0.46f, 0.54f, 0.12f, 0.46f), new Color(0.70f, 0.74f, 0.26f, 0.36f), 1f, 0f, new Vector2(0.12f, 0.3f));
                Wobble(haze, 0.22f);
                ParticleSystem pops = ChildSystem(root, "Pops");
                WorksBase(pops, drop, 24);
                AcidDrops(pops, new Vector2(0.3f, 0.5f), new Vector2(1.2f, 2.3f), new Vector2(0.06f, 0.12f), 1.5f);
                AcidUp(pops, 1f, 22f);
                var emission = pops.emission;
                emission.rateOverTime = 2.4f;
            });
            // Искры: пучок сыплется раз в несколько секунд, вместе с ним вспыхивает свет
            WorksEffect("FX_WorksSparks", root =>
            {
                ParticleSystem ps = ChildSystem(root, "Sparks");
                WorksBase(ps, spark, 60);
                FlameStreams(ps, Vector3.zero);
                var main = ps.main;
                main.duration = 3.1f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.62f), new Color(0.72f, 0.88f, 1f));
                main.gravityModifier = 1.3f;
                var emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10, 18), new ParticleSystem.Burst(0.13f, 5, 10), new ParticleSystem.Burst(0.30f, 4, 8) });
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 48f;
                shape.radius = 0.05f;
                shape.rotation = new Vector3(90f, 0f, 0f); // вниз
                Strength(ps, 0.02f, 0.5f);
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.05f;
                renderer.lengthScale = 1.2f;
                WorksGlow(root, new Color(0.70f, 0.85f, 1f), 6f, 5f, FlickerLight.Kind.Sparks, ps);
            });
            // Капель: капля падает с четырёх метров, на полу расходится кружок
            WorksEffect("FX_WorksDrip", root =>
            {
                ParticleSystem fall = ChildSystem(root, "Drop");
                WorksBase(fall, water, 4);
                var main = fall.main;
                main.duration = 1.7f;
                main.startLifetime = 0.9f;
                main.startSpeed = 0f;
                main.startSize = 0.09f;
                main.startColor = new Color(0.78f, 0.86f, 0.88f, 0.85f);
                main.gravityModifier = 1f; // 4 м за 0.9 с
                var emission = fall.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
                var shape = fall.shape;
                shape.enabled = false;
                var renderer = fall.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.05f;
                renderer.lengthScale = 1f;

                ParticleSystem splash = ChildSystem(root, "Ring");
                splash.transform.localPosition = Vector3.down * 3.94f;
                WorksBase(splash, ring, 4);
                main = splash.main;
                main.duration = 1.7f;
                main.startDelay = 0.9f;
                main.startLifetime = 0.55f;
                main.startSpeed = 0f;
                main.startSize = 0.75f;
                main.startColor = new Color(0.80f, 0.88f, 0.90f, 0.55f);
                emission = splash.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
                shape = splash.shape;
                shape.enabled = false;
                Grow(splash, 0.1f, 1f);
                Strength(splash, 0.05f, 0.2f);
                splash.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            });
            // Литейная печь: угольки летят вверх, рыжий отсвет дрожит
            WorksEffect("FX_WorksEmbers", root =>
            {
                ParticleSystem ps = ChildSystem(root, "Embers");
                WorksBase(ps, spark, 40);
                FlameStreams(ps, Vector3.zero);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.10f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.48f, 0.12f), new Color(1f, 0.80f, 0.36f));
                main.gravityModifier = -0.06f;
                var emission = ps.emission;
                emission.rateOverTime = 11f;
                AcidUp(ps, 0.55f, 16f);
                Wobble(ps, 0.35f);
                Strength(ps, 0.1f, 0.4f);
                WorksGlow(root, new Color(1f, 0.52f, 0.20f), 8.5f, 4.2f, FlickerLight.Kind.Fire, null);
            });
            // Огонь в бочке: отсвет без угольков
            WorksEffect("FX_WorksFireLight", root => WorksGlow(root, new Color(1f, 0.58f, 0.24f), 7f, 3.2f, FlickerLight.Kind.Fire, null));
            WorksEffect("FX_WorksLamp", root => WorksGlow(root, new Color(1f, 0.84f, 0.56f), 9f, 3.4f, FlickerLight.Kind.Lamp, null));
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Эффекты завода: " + WorksEffects + " (" + steam.name + " и другие)");
        }

        private static GameObject WorksEffect(string name, System.Action<Transform> build)
        {
            var root = new GameObject(name);
            build(root.transform);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, WorksEffects + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void WorksBase(ParticleSystem ps, Material material, int max)
        {
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.Pause; // за кадром не считается
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static ParticleSystem WorksCloud(Transform root, string name, Material material, float rate, Vector2 life, Vector2 size, Color dark, Color light, float radius, float angle, Vector2 speed)
        {
            ParticleSystem ps = ChildSystem(root, name);
            WorksBase(ps, material, 40);
            Smoke(ps, life, size, dark, light);
            var main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.duration = 5f;
            main.prewarm = true; // герой подошёл — столб уже стоит, а не начинает расти
            var emission = ps.emission;
            emission.rateOverTime = rate;
            AcidUp(ps, radius, angle);
            ps.GetComponent<ParticleSystemRenderer>().pivot = new Vector3(0f, 0f, 0.4f); // ближе к камере: иначе стена срезает клуб
            return ps;
        }

        private static void Grow(ParticleSystem ps, float from, float to)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(to, new AnimationCurve(new Keyframe(0f, from / to), new Keyframe(1f, 1f)));
        }

        private static void Brake(ParticleSystem ps, float limit)
        {
            var speed = ps.limitVelocityOverLifetime;
            speed.enabled = true;
            speed.limit = limit;
            speed.dampen = 0.06f;
        }

        private static void WorksGlow(Transform root, Color color, float range, float strength, FlickerLight.Kind kind, ParticleSystem with)
        {
            var go = new GameObject("Glow");
            go.transform.SetParent(root, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = strength;
            light.shadows = LightShadows.None;
            go.AddComponent<FlickerLight>().SetupInEditor(kind, strength, with);
        }
    }
}
