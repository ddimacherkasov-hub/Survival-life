using System.IO;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Восьмой (<see cref="BossEight"/>): картинки, материал, скин, числа и пробная комната с колоннами
    /// (Docs/05_Roadmap/Science_Complex_Plan.md, шаг 1). Модель — Art/Models/Characters/boss_eight.slrig, её читает RigImporter.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string EightDataPath = ZombieDataFolder + "/Z_BossEight.asset", EightHardPath = "Assets/_Project/Data/Bosses/BD_Eight.asset",
            EightModel = ModelImportRules.CharactersFolder + "/boss_eight.slrig", EightMaterial = "Assets/_Project/Data/Skins/Materials/M_boss_eight.mat",
            EightSkin = "Assets/_Project/Data/Skins/Skin_boss_eight.asset", EightProbePath = "Assets/_Project/Scenes/Raid_EightProbe.unity";
        private static readonly Rect EightRoom = Rect.MinMaxRect(-22f, -18f, 22f, 18f);

        [MenuItem("Survival Life/Models/Setup Eight")]
        public static void SetupEight()
        {
            const string folder = ModelImportRules.CharactersFolder + "/Textures/boss_eight/boss_eight_";
            foreach (string name in new[] { "BaseColor.png", "Normal.png" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(folder + name);
                if (importer.GetPlatformTextureSettings("Android").maxTextureSize == 1024)
                    continue;
                importer.textureType = name.StartsWith("Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.maxTextureSize = 2048;
                foreach (string platform in new[] { "Android", "iPhone" })
                {
                    TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
                    settings.overridden = true;
                    settings.maxTextureSize = 1024;
                    settings.format = TextureImporterFormat.ASTC_6x6;
                    importer.SetPlatformTextureSettings(settings);
                }
                importer.SaveAndReimport();
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(EightMaterial);
            if (material == null)
            {
                AssetDatabase.CopyAsset("Assets/_Project/Data/Skins/Materials/M_boss_seven.mat", EightMaterial);
                material = AssetDatabase.LoadAssetAtPath<Material>(EightMaterial);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "BaseColor.png"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "Normal.png"));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(EightModel, ImportAssetOptions.ForceUpdate);

            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(EightSkin);
            if (skin == null)
            {
                skin = ScriptableObject.CreateInstance<CharacterSkin>();
                AssetDatabase.CreateAsset(skin, EightSkin);
            }
            skin.model = AssetDatabase.LoadAssetAtPath<GameObject>(EightModel);
            skin.kind = SkinKind.Zombie;
            skin.height = 1.7f;
            skin.fitStandingMesh = true; // у границ модели запас на размах рук, рост мерить по самой туше
            EditorUtility.SetDirty(skin);
            GetOrCreateEightData().skin = skin;
            EditorUtility.SetDirty(GetOrCreateEightData());
            AssetDatabase.SaveAssets();
        }

        private static ZombieData GetOrCreateEightData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(EightDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }
            var hard = ScriptableObject.CreateInstance<BossDifficulty>();
            hard.health = 5f;
            hard.damage = 1.2f;
            hard.speed = 1.15f;
            hard.cooldown = 0.78f;
            hard.enrageAt = 0.72f;
            hard.lead = 0.9f;
            hard.comboRepeats = 1;
            hard.barrageCooldown = 15f;
            hard.barrageShots = 7;
            hard.barrageInterval = 0.45f;
            hard.barrageDamage = 15f;
            hard.frenzyAt = 0.35f;
            hard.frenzyCooldown = 0.8f;
            hard.ammoLow = 400f;
            AssetDatabase.CreateAsset(hard, EightHardPath);

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_eight";
            data.devName = "Восьмой (босс)";
            data.nameKey = "enemy.boss_eight.name";
            data.maxHealth = 5000f;
            data.aimPriority = 1.5f;
            data.armor = 0.2f;
            data.fireMultiplier = 1.15f;
            data.acidMultiplier = 0.6f;
            data.chaseSpeed = 2.7f;
            data.wanderSpeed = 1.2f;
            data.investigateSpeed = 2f;
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 5f;
            data.attackDamage = 28f;
            data.attackCooldown = 2.2f;
            data.dropChance = 1f;
            data.xpReward = 1000;
            data.spawnWeight = 0f;
            data.scale = 1.95f;
            data.bodyColor = new Color(0.72f, 0.60f, 0.56f);
            data.armColor = new Color(0.45f, 0.14f, 0.13f);
            data.bloodColor = new Color(0.55f, 0.03f, 0.05f);
            data.bossDifficulty = hard;
            AssetDatabase.CreateAsset(data, EightDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static BossBase BuildBossEight(BossContext ctx, Vector3 at)
        {
            ZombieData data = GetOrCreateEightData();
            float s = data.scale;
            Material bodyMat = GetOrCreateMaterial("Boss_Eight", data.bodyColor);
            var boss = new GameObject("Boss_Eight");
            boss.transform.position = new Vector3(at.x, s, at.z);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            // Туша длинная и низкая: лежачая капсула от горба до передней головы
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.direction = 2;
            capsule.radius = 1.15f;
            capsule.height = 4f;
            capsule.center = new Vector3(0f, 1.2f - s, -0.15f);
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            block.name = "Body";
            Object.DestroyImmediate(block.GetComponent<Collider>());
            block.transform.SetParent(boss.transform, false);
            block.transform.localPosition = capsule.center;
            block.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            block.transform.localScale = new Vector3(2.3f, 2f, 2.3f);
            block.GetComponent<Renderer>().sharedMaterial = bodyMat;
            GameObject top = CreateVisualPart("Hump", boss.transform, new Vector3(0f, 2.3f - s, -1.1f), new Vector3(1.9f, 1.7f, 1.3f), bodyMat, keepCollider: true);
            top.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);

            var healthSo = new SerializedObject(boss.AddComponent<Health>());
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            boss.AddComponent<HitFlash>();

            var agent = boss.AddComponent<NavMeshAgent>();
            agent.baseOffset = s;
            agent.height = 2f * s;
            agent.radius = 1.2f;
            agent.speed = data.chaseSpeed;
            agent.angularSpeed = 95f;
            agent.acceleration = 9f;
            agent.stoppingDistance = 2.5f;
            agent.enabled = false; // включает босс, когда NavMesh построен

            var so = new SerializedObject(boss.AddComponent<BossEight>());
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("wakeRadius").floatValue = 17f;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("telegraphMaterial").objectReferenceValue = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));
            so.FindProperty("hazardMaterial").objectReferenceValue = GetOrCreateMaterial("Hazard", Color.white);
            so.FindProperty("minionPrefab").objectReferenceValue = ctx.FindZombie("walker");
            so.ApplyModifiedPropertiesWithoutUndo();
            return boss.GetComponent<BossBase>();
        }

        // ---------- Пробная комната ----------

        [MenuItem("Survival Life/Science/Create Eight Probe Scene (проба Восьмого)")]
        public static void CreateEightProbeScene()
        {
            SetupEight();
            BuildRaidScene(new RaidLayout
            {
                ScenePath = EightProbePath, Title = "Raid_EightProbe", OutOfGame = true, RaiderAmbush = false, RescueChance = 0f, MaxAlive = 0,
                BuildEnvironment = BuildEightRoom,
                BuildBoss = ctx => BuildBossEight(ctx, new Vector3(0f, 0f, 9f)),
                PlayerStart = new Vector3(0f, 0f, -14f), ExtractionPosition = new Vector3(-19f, 0f, -15f),
                ZombieIds = new[] { "walker" }, SpawnPoints = new Vector3[0],
                NavMeshSize = new Vector3(EightRoom.width + 4f, 10f, EightRoom.height + 4f),
            });
        }

        private static void BuildEightRoom(EnvContext ctx)
        {
            var environment = new GameObject("Environment").transform;
            Material concrete = GetOrCreateMaterial("Plant_Concrete", new Color(0.58f, 0.58f, 0.55f)), floor = GetOrCreateMaterial("Lab_Floor", new Color(0.36f, 0.38f, 0.39f)),
                line = GetOrCreateMaterial("Lab_Line", new Color(0.62f, 0.20f, 0.16f));
            Rect a = EightRoom;
            GroundPiece(environment, "Ground", a.xMin, a.xMax, a.yMin, a.yMax, floor);
            void Block(string name, Vector3 at, Vector3 size, Material material, bool pillar = false)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = name;
                cube.transform.SetParent(environment, false);
                cube.transform.localPosition = at;
                cube.transform.localScale = size;
                cube.isStatic = true;
                cube.GetComponent<Renderer>().sharedMaterial = material;
                if (pillar)
                {
                    cube.AddComponent<StunPillar>();
                }
            }
            Block("WallN", new Vector3(0f, 1.5f, a.yMax + 0.5f), new Vector3(a.width + 2f, 3f, 1f), concrete);
            Block("WallS", new Vector3(0f, 0.6f, a.yMin - 0.5f), new Vector3(a.width + 2f, 1.2f, 1f), concrete);
            Block("WallE", new Vector3(a.xMax + 0.5f, 1.5f, 0f), new Vector3(1f, 3f, a.height), concrete);
            Block("WallW", new Vector3(a.xMin - 0.5f, 1.5f, 0f), new Vector3(1f, 3f, a.height), concrete);
            foreach (var (x, z) in new[] { (-11f, 7f), (11f, 7f), (-11f, -6f), (11f, -6f) })
            {
                Block("Pillar", new Vector3(x, 1.6f, z), new Vector3(1.6f, 3.2f, 1.6f), concrete, true);
            }
            // Полосы каждые 4 метра: по ним видно, что ладони не скользят
            for (float x = a.xMin + 2f; x < a.xMax; x += 4f)
            {
                GameObject strip = CreateVisualPart("Strip", environment, new Vector3(x, 0.006f, 0f), new Vector3(0.08f, 0.01f, a.height), line, keepCollider: false);
                strip.isStatic = true;
            }
            SetSceneLook(environment);
        }
    }
}
