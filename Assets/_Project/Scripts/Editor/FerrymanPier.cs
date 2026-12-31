using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Бой с Паромщиком и Капитаном на пристани: они сами, три вентиля (<see cref="FerryPier"/>), волна, спасательный круг и проломы в настиле.
    /// Модель и весло — FerrymanBoss.cs, настил и груз — FloodCityPlaces.cs.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly Rect[] FerryPools = { Rect.MinMaxRect(-44f, 138f, -22f, 160f), Rect.MinMaxRect(22f, 138f, 44f, 160f) };
        /// <summary>Вентили треугольником вокруг середины пристани: от любого места до ближнего — пара секунд бегом.</summary>
        private static readonly Vector2[] FerryValves = { new Vector2(-17f, 139.5f), new Vector2(17f, 144f), new Vector2(0f, 171f) };
        private const float FerryHoleRadius = 1.5f;

        /// <summary>Вентили ставятся вместе с пристанью: до россыпи и до карты проходов.</summary>
        private static void CityFerryValves(WorksSite s, FloodWater water)
        {
            var root = new GameObject("FerryPier").transform;
            root.SetParent(s.Environment, false);
            var all = new List<FerryValve>();
            foreach (Vector2 at in FerryValves)
            {
                var place = new Vector3(at.x, 0f, at.y);
                var go = new GameObject("FerryValve_" + (all.Count + 1));
                go.transform.SetParent(root, false);
                go.transform.position = place;
                s.Put("OilDepot/PipeValve", at.x, at.y, 180f, 1.25f);
                var wheel = new GameObject("Wheel").transform;
                wheel.SetParent(go.transform, false);
                wheel.localPosition = new Vector3(0f, 2.5f, 0f);
                GameObject look = Oil(wheel, "MainWheel", wheel.position, Vector3.back); // крутится, прикрывая маленький неподвижный
                foreach (Transform part in look.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
                // Лампа на столбике: зелёная видна издалека
                GameObject post = CreateBox("LampPost", new Vector3(1.35f, 1.5f, 0.5f), new Vector3(0.12f, 3f, 0.12f), GetOrCreateMaterial("FerryPost", new Color(0.22f, 0.24f, 0.25f)), go.transform);
                Object.DestroyImmediate(post.GetComponent<Collider>());
                Renderer bulb = MilBulb(go.transform, new Vector3(1.35f, 3.2f, 0.5f), new Vector3(0.38f, 0.38f, 0.38f), MilLampGreen);
                go.AddComponent<HoldSpot>().SetupInEditor(1.3f, 2.8f, 3.8f, 0f, true, 3.7f);
                var valve = go.AddComponent<FerryValve>();
                valve.SetupInEditor(wheel, bulb, MilLampGreen, MilLampRed);
                all.Add(valve);
            }
            root.gameObject.AddComponent<FerryPier>().SetupInEditor(water, all.ToArray(), FerryHolePrefab(), GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f)));
        }

        private static Material MilLampGreen => GetOrCreateUnlitMaterial("MilLampGreen", new Color(0.35f, 1f, 0.45f));

        // ---------- Модели из кода ----------

        private static GameObject FerryAsset(string name, System.Action<GameObject> build)
        {
            var root = new GameObject(name);
            build(root);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, CityFolder + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Mesh FerryMesh(string name, List<Vector3> points, List<int>[] parts)
        {
            string path = CityFolder + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool made = mesh == null;
            if (made)
                mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.subMeshCount = parts.Length;
            for (int i = 0; i < parts.Length; i++)
                mesh.SetTriangles(parts[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (made)
                AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void FerryLook(GameObject go, Mesh mesh, params Material[] materials)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterials = materials;
            look.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Спасательный круг: бублик с четырьмя белыми поясами.</summary>
        private static GameObject FerryRingModel()
        {
            const int around = 32, tube = 10;
            const float big = 0.72f, thin = 0.19f;
            var points = new List<Vector3>();
            var parts = new[] { new List<int>(), new List<int>() };
            for (int i = 0; i <= around; i++)
                for (int j = 0; j <= tube; j++)
                {
                    float a = i * Mathf.PI * 2f / around, b = j * Mathf.PI * 2f / tube, r = big + Mathf.Cos(b) * thin;
                    points.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(b) * thin, Mathf.Sin(a) * r));
                }
            for (int i = 0; i < around; i++)
                for (int j = 0; j < tube; j++)
                {
                    int a = i * (tube + 1) + j, b = a + tube + 1;
                    parts[i % 8 < 2 ? 1 : 0].AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            Mesh mesh = FerryMesh("FerryRingMesh", points, parts);
            return FerryAsset("FerryRing", root => FerryLook(root, mesh, GetOrCreateMaterial("FerryRingRed", new Color(0.86f, 0.33f, 0.16f)), GetOrCreateMaterial("FerryRingWhite", new Color(0.90f, 0.88f, 0.80f))));
        }

        /// <summary>Гребень волны: гладкий вал с загнутым верхом, по гребню пена, у подошвы и с верха летят брызги.</summary>
        private static FerryWave FerryWavePrefab()
        {
            const float half = 2.15f;
            // x — куда бежит, y — вверх. Замкнут снизу: контур не просвечивает изнутри. Пена рваная: у каждого столбца свой край
            var profile = new[]
            {
                new Vector2(-2.9f, 0f), new Vector2(-2.1f, 0.12f), new Vector2(-1.35f, 0.34f), new Vector2(-0.7f, 0.62f), new Vector2(-0.2f, 0.86f),
                new Vector2(0.22f, 0.98f), new Vector2(0.58f, 0.94f), new Vector2(0.78f, 0.74f), new Vector2(0.66f, 0.56f), new Vector2(0.54f, 0.38f),
                new Vector2(0.62f, 0.18f), new Vector2(0.86f, 0f),
            };
            const int across = 26;
            var points = new List<Vector3>();
            var parts = new[] { new List<int>(), new List<int>() };
            int row = profile.Length;
            for (int i = 0; i <= across; i++)
            {
                float side = i / (float)across * 2f - 1f, tall = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(side), 3.2f)));
                float swell = 1f + 0.13f * Mathf.Sin(i * 0.9f) + 0.07f * Mathf.Sin(i * 2.1f);
                foreach (Vector2 p in profile)
                    points.Add(new Vector3(side * half, p.y * tall * swell, p.x * Mathf.Lerp(0.55f, 1f, tall) - (1f - tall) * 1.4f + 0.16f * Mathf.Sin(i * 0.7f)));
            }
            for (int i = 0; i < across; i++)
                for (int j = 0; j < row; j++)
                {
                    int next = (j + 1) % row, a = i * row + j, b = i * row + next, c = a + row, d = b + row;
                    parts[j >= 3 + (i * 7 % 5) / 2 && j <= 7 + i * 5 % 3 ? 1 : 0].AddRange(new[] { a, b, c, c, b, d });
                }
            Mesh mesh = FerryMesh("FerryWaveMesh", points, parts);
            GameObject prefab = FerryAsset("FerryWave", root =>
            {
                FerryLook(root, mesh, GetOrCreateMaterial("FerryWaveWater", new Color(0.20f, 0.42f, 0.44f)), GetOrCreateMaterial("FerryWaveFoam", new Color(0.86f, 0.93f, 0.92f)));
                ParticleSystem drops = ChildSystem(root.transform, "Spray");
                drops.transform.localPosition = new Vector3(0f, 0.8f, 0.3f);
                WaterParticles(drops, LoadEffectMaterial("M_FX_WaterDrop"), 60, false);
                var main = drops.main;
                main.loop = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
                main.startColor = new Color(0.82f, 0.93f, 0.93f, 0.8f);
                main.gravityModifier = 1.2f;
                var emission = drops.emission;
                emission.rateOverTime = 110f;
                var shape = drops.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(half * 1.8f, 0.2f, 0.4f);
                shape.rotation = new Vector3(-90f, 0f, 0f);
                ParticleSystem foam = ChildSystem(drops.transform, "Foam");
                foam.transform.localPosition = new Vector3(0f, -0.72f, -0.4f);
                WaterParticles(foam, WaterRingMaterial(), 30, true);
                var wash = foam.main;
                wash.loop = true;
                wash.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
                wash.startSpeed = 0f;
                wash.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2f);
                wash.startColor = new Color(0.85f, 0.95f, 0.94f, 0.55f);
                var pour = foam.emission;
                pour.rateOverTime = 26f;
                var under = foam.shape;
                under.enabled = true;
                under.shapeType = ParticleSystemShapeType.Box;
                under.scale = new Vector3(half * 1.8f, 0.01f, 0.6f);
                Grow(foam, 0.4f, 1f);
                var melt = foam.colorOverLifetime;
                melt.enabled = true;
                melt.color = Fade(1f, 0.3f, 0f);
                root.AddComponent<FerryWave>().SetupInEditor(drops);
            });
            return prefab.GetComponent<FerryWave>();
        }

        /// <summary>Пролом: тёмная вода с рваными досками по краю.</summary>
        private static FerryHole FerryHolePrefab()
        {
            var random = new System.Random(77);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var water = new List<Vector3> { new Vector3(0f, 0.03f, 0f) };
            var disc = new List<int>();
            const int edge = 14;
            for (int i = 0; i < edge; i++)
            {
                float a = i * Mathf.PI * 2f / edge, r = FerryHoleRadius * R(0.86f, 1.12f);
                water.Add(new Vector3(Mathf.Cos(a) * r, 0.03f, Mathf.Sin(a) * r));
                disc.AddRange(new[] { 0, 1 + (i + 1) % edge, 1 + i });
            }
            Mesh hole = FerryMesh("FerryHoleMesh", water, new[] { disc });
            Material wood = GetOrCreateMaterial("FerryPlank", new Color(0.40f, 0.34f, 0.27f));
            GameObject prefab = FerryAsset("FerryHole", root =>
            {
                root.layer = 2; // как глубокая вода: пули и взгляд проходят
                FerryLook(root, hole, GetOrCreateMaterial("FerryHoleWater", new Color(0.10f, 0.25f, 0.27f)));
                for (int i = 0; i < 12; i++)
                {
                    float a = (i + R(-0.25f, 0.25f)) * Mathf.PI * 2f / 12f;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    GameObject plank = CreateBox("Plank", way * (FerryHoleRadius + 0.05f) + Vector3.up * R(0.08f, 0.16f), new Vector3(R(0.3f, 0.5f), 0.06f, R(0.9f, 1.5f)), wood, root.transform);
                    Object.DestroyImmediate(plank.GetComponent<Collider>());
                    plank.isStatic = false;
                    plank.transform.localPosition = way * (FerryHoleRadius + 0.05f) + Vector3.up * R(0.08f, 0.16f);
                    plank.transform.localRotation = Quaternion.LookRotation(way) * Quaternion.Euler(R(5f, 19f), R(-22f, 22f), R(-8f, 8f));
                }
                var wall = root.AddComponent<CapsuleCollider>();
                wall.radius = FerryHoleRadius * 0.92f;
                wall.height = 6f;
                wall.center = new Vector3(0f, 1.5f, 0f);
                wall.enabled = false;
                var carve = root.AddComponent<NavMeshObstacle>();
                carve.shape = NavMeshObstacleShape.Capsule;
                carve.radius = FerryHoleRadius * 0.92f;
                carve.height = 3f;
                carve.carving = true;
                carve.enabled = false;
                root.AddComponent<FerryHole>().SetupInEditor(FerryHoleRadius, wall, carve, WaterSplash(root.transform));
            });
            return prefab.GetComponent<FerryHole>();
        }

        /// <summary>Свет фонаря из-под досок: по нему видно, где он плывёт.</summary>
        private static Transform FerryGlow(Transform parent)
        {
            Material light = EffectMaterial("M_FX_FerryGlow", AssetDatabase.LoadAssetAtPath<Texture2D>(EffectsArtFolder + "/T_FX_Mist.png"), true);
            light.SetColor("_BaseColor", new Color(0.35f, 1f, 0.62f, 0.95f));
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "Flat";
            var glow = new GameObject("LanternGlow").transform;
            glow.SetParent(parent, false);
            quad.transform.SetParent(glow, false);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = Vector3.one * 6f;
            var look = quad.GetComponent<MeshRenderer>();
            look.sharedMaterial = light;
            look.shadowCastingMode = ShadowCastingMode.Off;
            glow.gameObject.SetActive(false); // зажигает бой; иначе попадёт на снимок карты
            return glow;
        }

        /// <summary>След под настилом: брызги из щелей и круги.</summary>
        private static ParticleSystem FerryTrail(Transform parent)
        {
            ParticleSystem drops = ChildSystem(parent, "Trail");
            WaterParticles(drops, LoadEffectMaterial("M_FX_WaterDrop"), 60, false);
            var main = drops.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new Color(0.78f, 0.92f, 0.90f, 0.8f);
            main.gravityModifier = 1.3f;
            var emission = drops.emission;
            emission.rateOverTime = 45f;
            AcidUp(drops, 0.9f, 16f);
            ParticleSystem rings = ChildSystem(drops.transform, "Rings");
            WaterParticles(rings, WaterRingMaterial(), 8, true);
            var ring = rings.main;
            ring.loop = true;
            ring.startLifetime = 0.9f;
            ring.startSpeed = 0f;
            ring.startSize = 3.4f;
            ring.startColor = new Color(0.80f, 0.95f, 0.90f, 0.85f);
            var beat = rings.emission;
            beat.rateOverTime = 3.5f;
            var still = rings.shape;
            still.enabled = false;
            Grow(rings, 0.2f, 1f);
            var fade = rings.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(1f, 0.3f, 0f);
            return drops;
        }

        // ---------- Сам Паромщик ----------

        private static BossBase BuildBossFerryman(BossContext ctx)
        {
            SetupFerryman();
            ZombieData data = GetOrCreateFerrymanData();
            LootTable loot = SaveLootTable("LT_Boss_Ferryman", 6, 8, ctx.Items,
                ("assault_rifle_fragment", 1, 2, 0.9f), ("armor_plate", 2, 4, 0.9f), ("serum", 1, 1, 0.6f), ("medkit", 1, 3, 0.8f),
                ("parts", 12, 18, 1f), ("metal", 12, 20, 1f), ("fuel", 4, 7, 0.6f), ("ammo_rifle_ap", 24, 40, 0.9f),
                ("ammo_rifle_inc", 14, 24, 0.5f), ("grenade", 2, 3, 0.8f));

            GameObject boss = FerryBody<BossFerryman>("Boss_Ferryman", data, loot, ctx, new Vector3(0f, 0f, 164.5f), out SerializedObject so);
            so.FindProperty("wakeRadius").floatValue = 24f;
            so.FindProperty("wavePrefab").objectReferenceValue = FerryWavePrefab();
            so.FindProperty("trail").objectReferenceValue = FerryTrail(boss.transform);
            so.FindProperty("glow").objectReferenceValue = FerryGlow(GameObject.Find("FerryPier").transform); // не под боссом: 3D-модель прячет все простые фигуры внутри него
            so.FindProperty("splash").objectReferenceValue = WaterSplash(boss.transform);
            so.FindProperty("drownedPrefab").objectReferenceValue = ctx.FindZombie("drowned");
            SerializedProperty pools = so.FindProperty("pools");
            pools.arraySize = FerryPools.Length;
            for (int i = 0; i < FerryPools.Length; i++)
                pools.GetArrayElementAtIndex(i).rectValue = FerryPools[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            // Капитан: лежит под настилом выключенным, до его выхода игра видит одного босса
            GameObject mate = FerryBody<BossCaptain>("Boss_Captain", GetOrCreateCaptainData(), loot, ctx, new Vector3(0f, 0f, 150f), out SerializedObject mateSo);
            mateSo.FindProperty("ringModel").objectReferenceValue = FerryRingModel();
            mateSo.FindProperty("splash").objectReferenceValue = WaterSplash(mate.transform);
            mateSo.FindProperty("partner").objectReferenceValue = boss.GetComponent<BossBase>();
            mateSo.ApplyModifiedPropertiesWithoutUndo();
            so.Update();
            so.FindProperty("partner").objectReferenceValue = mate.GetComponent<BossBase>();
            so.ApplyModifiedPropertiesWithoutUndo();
            AddBloodHit(mate, LoadBloodHit());
            mate.SetActive(false);
            return boss.GetComponent<BossBase>();
        }

        /// <summary>Тело босса с общими полями; свои удары каждый заполняет сам.</summary>
        private static GameObject FerryBody<T>(string name, ZombieData data, LootTable loot, BossContext ctx, Vector3 at, out SerializedObject so) where T : BossBase
        {
            float s = data.scale;
            var boss = new GameObject(name);
            boss.transform.position = at + Vector3.up * s; // Паромщик смотрит на свой паром, спиной к герою
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.42f * s;
            capsule.height = 2f * s;
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(boss.transform, false);
            body.transform.localScale = new Vector3(0.85f, 1f, 0.8f) * s;
            body.GetComponent<Renderer>().sharedMaterial = GetOrCreateMaterial(name, data.bodyColor);

            var healthSo = new SerializedObject(boss.AddComponent<Health>());
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            boss.AddComponent<HitFlash>();

            var agent = boss.AddComponent<NavMeshAgent>();
            agent.baseOffset = s;
            agent.height = 2f * s;
            agent.radius = 0.42f * s;
            agent.speed = data.chaseSpeed;
            agent.angularSpeed = 260f;
            agent.acceleration = 18f;
            agent.stoppingDistance = data.attackRange * 0.7f;
            agent.enabled = false; // включает босс, когда NavMesh построен

            so = new SerializedObject(boss.AddComponent<T>());
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = CityId;
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("telegraphMaterial").objectReferenceValue = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));
            return boss;
        }
    }
}
