using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Босс Промышленного района — Вахтёр (<see cref="BossWatchman"/>): данные, добыча и место в литейном цехе.
    /// Модель — Art/Models/Characters/boss_watchman.fbx, скин собирает Survival Life → Models → Setup Skins.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string WatchmanDataPath = ZombieDataFolder + "/Z_BossWatchman.asset", WatchmanHardPath = "Assets/_Project/Data/Bosses/BD_Watchman.asset";
        private static readonly Vector3 WatchmanPlace = new Vector3(0f, 0f, 213f);
        // Колонны посреди цеха: в них и в ковш его и заманивают. У крайних рядов колонны стоят вдоль кранов
        private static readonly (float x, float z)[] WatchmanColumns = { (-10.5f, 199.5f), (10.5f, 198f), (-10.5f, 211.5f), (10.5f, 213f) };

        [MenuItem("Survival Life/Models/Setup Watchman Data")]
        public static void SetupWatchmanData()
        {
            WatchmanTextures();
            GetOrCreateWatchmanData();
        }

        /// <summary>Лицо и рука у него крупно в кадре: на ПК карты 4K, на телефоне цвет 2K, рельеф 1K.</summary>
        private static void WatchmanTextures()
        {
            const string folder = ModelImportRules.CharactersFolder + "/Textures/boss_watchman/boss_watchman_";
            foreach (var (name, phone) in new[] { ("baseColor.png", 2048), ("normal.png", 1024) })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(folder + name);
                if (importer == null || importer.maxTextureSize == 4096)
                {
                    continue;
                }
                importer.maxTextureSize = 4096;
                foreach (string platform in new[] { "Android", "iPhone" })
                {
                    TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
                    settings.overridden = true;
                    settings.maxTextureSize = phone;
                    settings.format = TextureImporterFormat.ASTC_6x6;
                    importer.SetPlatformTextureSettings(settings);
                }
                importer.SaveAndReimport();
            }
        }

        private static ZombieData GetOrCreateWatchmanData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(WatchmanDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }
            var hard = ScriptableObject.CreateInstance<BossDifficulty>();
            hard.health = 1.2f;
            hard.damage = 1.15f;
            hard.speed = 1.15f;
            hard.cooldown = 0.9f;
            hard.enrageAt = 0.6f;
            hard.lead = 0.9f;
            hard.extraShots = 1;
            hard.comboWindup = 0.65f;
            hard.barrageCooldown = 11f;
            hard.barrageShots = 5;
            hard.barrageInterval = 0.42f;
            hard.barrageRadius = 1.9f;
            hard.barrageDamage = 13f;
            hard.frenzyAt = 0.3f;
            hard.frenzyCooldown = 0.8f;
            AssetDatabase.CreateAsset(hard, WatchmanHardPath);

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_watchman";
            data.devName = "Вахтёр (босс)";
            data.nameKey = "enemy.boss_watchman.name";
            data.maxHealth = 3600f;
            data.aimPriority = 1.5f;
            data.armor = 0.3f;            // форма и нарост на руке: бронебойные берут лучше
            data.fireMultiplier = 1.6f;   // гнойники горят
            data.acidMultiplier = 0f;     // своим же ядом его не взять
            data.explosiveMultiplier = 1.2f;
            data.wanderSpeed = 1.4f;
            data.investigateSpeed = 2.4f;
            data.chaseSpeed = 2.9f;
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 3.4f;
            data.attackDamage = 32f;
            data.attackCooldown = 1.9f;
            data.dropChance = 1f;
            data.xpReward = 600;
            data.spawnWeight = 0f;
            data.scale = 1.65f;
            data.bodyColor = new Color(0.20f, 0.25f, 0.36f);
            data.armColor = new Color(0.62f, 0.60f, 0.24f);
            data.bloodColor = new Color(0.42f, 0.52f, 0.08f);
            data.bossDifficulty = hard;
            AssetDatabase.CreateAsset(data, WatchmanDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static BossBase BuildBossWatchman(BossContext ctx)
        {
            ZombieData data = GetOrCreateWatchmanData();
            LootTable loot = SaveLootTable("LT_Boss_Watchman", 6, 8, ctx.Items,
                ("assault_rifle_fragment", 1, 2, 0.9f), ("armor_plate", 2, 3, 0.9f), ("serum", 1, 1, 0.5f), ("medkit", 1, 2, 0.7f),
                ("parts", 8, 14, 1f), ("metal", 10, 18, 1f), ("fuel", 3, 6, 0.6f), ("ammo_rifle_ap", 20, 30, 0.9f),
                ("ammo_shotgun_inc", 10, 18, 0.6f), ("acid_grenade", 2, 3, 0.7f), ("grenade", 1, 2, 0.5f));

            float s = data.scale;
            Material bodyMat = GetOrCreateMaterial("Boss_Watchman", data.bodyColor), armMat = GetOrCreateMaterial("Boss_Watchman_Arm", data.armColor);
            var boss = new GameObject("Boss_Watchman");
            boss.transform.position = WatchmanPlace + Vector3.up * s;
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // смотрит на вход со стороны лагеря
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.5f * s;
            capsule.height = 2f * s;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(boss.transform, false);
            body.transform.localScale = new Vector3(1f, 1f, 0.9f) * s;
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;
            CreateVisualPart("Arm_L", boss.transform, new Vector3(-0.62f, 0.05f, 0.1f) * s, new Vector3(0.24f, 0.95f, 0.24f) * s, bodyMat);
            // Больная рука заметно больше тела — попасть можно и по ней
            GameObject arm = CreateVisualPart("Arm_R", boss.transform, new Vector3(0.7f, 0f, 0.15f) * s, new Vector3(0.4f, 1.1f, 0.4f) * s, armMat, keepCollider: true);
            arm.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1.25f);

            var stun = new GameObject("StunIndicator").transform;
            stun.SetParent(boss.transform, false);
            stun.localPosition = new Vector3(0f, 1.2f * s, 0f);
            Material stunMat = GetOrCreateUnlitMaterial("Boss_Stun", new Color(1f, 0.9f, 0.2f));
            for (int i = 0; i < 3; i++)
            {
                GameObject star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                star.name = "Star_" + (i + 1); // по имени модель их не прячет
                Object.DestroyImmediate(star.GetComponent<Collider>());
                star.transform.SetParent(stun, false);
                star.transform.localPosition = Quaternion.Euler(0f, 120f * i, 0f) * Vector3.right * (0.42f * s);
                star.transform.localScale = Vector3.one * (0.18f * s);
                star.GetComponent<Renderer>().sharedMaterial = stunMat;
            }

            var healthSo = new SerializedObject(boss.AddComponent<Health>());
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            boss.AddComponent<HitFlash>();

            var agent = boss.AddComponent<NavMeshAgent>();
            agent.baseOffset = s;
            agent.height = 2f * s;
            agent.radius = 0.5f * s;
            agent.speed = data.chaseSpeed;
            agent.angularSpeed = 260f;
            agent.acceleration = 14f;
            agent.stoppingDistance = data.attackRange * 0.7f;
            agent.enabled = false; // включает босс, когда NavMesh построен

            var so = new SerializedObject(boss.AddComponent<BossWatchman>());
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = IndustrialId;
            so.FindProperty("wakeRadius").floatValue = 19f;
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("telegraphMaterial").objectReferenceValue = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));
            so.FindProperty("blobMaterial").objectReferenceValue = GetOrCreateUnlitMaterial("Boss_Matriarch_Blob", new Color(0.55f, 1f, 0.2f));
            so.FindProperty("hazardMaterial").objectReferenceValue = GetOrCreateMaterial("Hazard", Color.white);
            so.FindProperty("stunIndicator").objectReferenceValue = stun.gameObject;
            so.FindProperty("starParts").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/boss_chain.fbx");
            so.FindProperty("minionPrefab").objectReferenceValue = ctx.FindZombie("worker");
            var doors = new[] { new Vector3(-24f, 0f, 206f), new Vector3(24f, 0f, 206f), new Vector3(0f, 0f, 178f) };
            SerializedProperty points = so.FindProperty("minionPoints");
            points.arraySize = doors.Length;
            for (int i = 0; i < doors.Length; i++)
            {
                points.GetArrayElementAtIndex(i).vector3Value = doors[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            MarkFoundryPillars();
            return boss.GetComponent<BossBase>();
        }

        /// <summary>Колонны литейного и большой ковш посередине: врежется на рывке — оглушён.</summary>
        private static void MarkFoundryPillars()
        {
            List<Vector3> hard = WatchmanColumns.Select(c => new Vector3(c.x, 0f, c.z)).ToList();
            foreach (float x in new[] { -46f, -34f, 34f, 46f })
            {
                hard.AddRange(new[] { 182f, 198f, 214f }.Select(z => new Vector3(x, 0f, z)));
            }
            hard.Add(FoundryLadle);
            int marked = 0;
            foreach (BoxCollider solid in GameObject.Find("Environment").transform.Find("WorksSolids").GetComponentsInChildren<BoxCollider>())
            {
                Vector3 at = solid.bounds.center;
                if (hard.Exists(p => Mathf.Abs(p.x - at.x) < 0.8f && Mathf.Abs(p.z - at.z) < 0.8f))
                {
                    solid.gameObject.AddComponent<StunPillar>();
                    marked++;
                }
            }
            if (marked < hard.Count)
            {
                Debug.LogWarning("[Survival Life] Колонны для Вахтёра: нашлось " + marked + " из " + hard.Count);
            }
        }
    }
}
