using System.Collections.Generic;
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
    /// Босс Военного сектора — Седьмой (<see cref="BossSeven"/>): зал изолятора, данные, добыча и место.
    /// Модель — Art/Models/Characters/boss_seven.fbx, скин собирает Survival Life → Models → Setup Skins.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string SevenDataPath = ZombieDataFolder + "/Z_BossSeven.asset", SevenHardPath = "Assets/_Project/Data/Bosses/BD_Seven.asset";
        private const string WetFloorPath = "Assets/_Project/Art/Effects/M_FX_WetFloor.mat";
        private const int SevenLamps = 4;
        private const float SevenWater = 5f;
        private static readonly Vector2 SevenCenter = new Vector2(0f, 91f);
        // Щитки по углам круга; лужа — от щитка к середине зала
        private static readonly (float x, float z)[] SevenBreakers = { (-19f, 75.5f), (19f, 75.5f), (-19f, 106.5f), (19f, 106.5f) };
        // Двери камер вокруг зала: (x, z), куда смотрит
        private static readonly (float x, float z, float yaw)[] SevenDoors = { (-9f, 111.3f, 180f), (9f, 111.3f, 180f), (-35.3f, 91f, 90f), (35.3f, 91f, 270f), (-10f, 68.8f, 0f), (10f, 68.8f, 0f) };

        private static Material WetFloor()
        {
            var made = AssetDatabase.LoadAssetAtPath<Material>(WetFloorPath);
            if (made == null)
            {
                made = new Material(Shader.Find("SurvivalLife/WetFloor"));
                made.SetTexture("_Noise", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Effects/M_FX_GasGround.mat").GetTexture("_Noise"));
                AssetDatabase.CreateAsset(made, WetFloorPath);
            }
            return made;
        }

        private static void MilSevenHall(WorksSite s, Transform power, Transform lampRoot)
        {
            const float u = MilUnderZ;
            var root = new GameObject("SevenHall").transform;
            root.SetParent(power, false);
            root.position = new Vector3(SevenCenter.x, 0f, u + SevenCenter.y);

            // Заваренная дверь: уходит в пол, когда есть ток во всех трёх отсеках
            var seal = new GameObject("Seal").transform;
            seal.SetParent(root, false);
            seal.position = new Vector3(0f, 0f, u + 68f);
            MilLoose(seal, Ml + "BkSeal", seal.position);
            var plate = seal.gameObject.AddComponent<BoxCollider>();
            plate.center = new Vector3(0f, 1.6f, 0f);
            plate.size = new Vector3(4f, 3.2f, 0.8f);
            var hole = seal.gameObject.AddComponent<NavMeshObstacle>();
            hole.center = plate.center;
            hole.size = plate.size;
            hole.carving = true;
            var lever = new GameObject("SealLever");
            lever.transform.SetParent(root, false);
            lever.transform.position = new Vector3(0f, 0f, u + 66.2f);
            HoldSpot sealSpot = lever.AddComponent<HoldSpot>().SetupInEditor(3f, 2.4f, 3.4f, 20f, false, 3f);
            var warn = new GameObject("SealNotice");
            warn.transform.SetParent(root, false);
            warn.transform.position = new Vector3(0f, 0f, u + 66f);
            var sign = warn.AddComponent<NoticeSpot>();
            sign.SetupInEditor(4f, 6f, "", "", "ui.raid.seal", "ui.raid.seal_need");

            // Свет: по стенам и на колоннах, сеть своя — в ярости её гасят
            var bulbs = new List<Renderer>();
            void Glow(float x, float wall, float range)
            {
                bulbs.Add(MilBulb(lampRoot, new Vector3(x, 2.85f, u + wall - 0.5f), new Vector3(1.7f, 0.2f, 0.16f), MilLampOff));
                s.Lit(new Vector3(x, 2.7f, u + wall - 1.5f), range, new Color(0.80f, 0.94f, 1f) * 0.95f, SevenLamps, bulbs.Count % 4 == 0);
            }
            foreach (float x in new[] { -28f, -14f, 0f, 14f, 28f })
                Glow(x, 112f, 13f);
            // Колонны — вторым кругом, за ними можно спрятаться от цепи
            foreach (var (x, z) in new[] { (-12.5f, 84f), (12.5f, 84f), (-12.5f, 98f), (12.5f, 98f) })
            {
                s.Put(Wk + "Column", x, u + z);
                Glow(x, z - 0.2f, 13f);
            }
            s.Lit(new Vector3(-30f, 2.7f, u + 74f), 9f, new Color(0.80f, 0.94f, 1f) * 0.7f, SevenLamps, false);
            s.Lit(new Vector3(30f, 2.7f, u + 74f), 9f, new Color(0.80f, 0.94f, 1f) * 0.7f, SevenLamps, true);

            Material water = WetFloor();
            var breakers = new List<ShockBreaker>();
            foreach (var (x, z) in SevenBreakers)
            {
                var at = new Vector3(x, 0f, u + z);
                var go = new GameObject("ShockBreaker_" + (breakers.Count + 1));
                go.transform.SetParent(root, false);
                go.transform.position = at;
                Vector3 way = root.position - at;
                way.y = 0f;
                way.Normalize();
                // Лицом к камере, чтобы щиток читался с любой стороны зала
                MilLoose(go.transform, Ml + "Breaker", at);
                var solid = go.AddComponent<BoxCollider>();
                solid.center = new Vector3(0f, 1.2f, 0f);
                solid.size = new Vector3(1.3f, 2.4f, 0.9f);
                s.Take(Ml + "Breaker", new Rect(x - 0.8f, u + z - 0.6f, 1.6f, 1.2f));
                GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.name = "Water";
                disc.transform.SetParent(go.transform, false);
                disc.transform.position = at + way * (SevenWater - 0.6f) + Vector3.up * 0.018f;
                disc.transform.localScale = new Vector3(SevenWater * 2f, 0.005f, SevenWater * 2f);
                var skin = disc.GetComponent<MeshRenderer>();
                skin.sharedMaterial = water;
                skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Renderer bulb = MilBulb(go.transform, at + new Vector3(0f, 2.02f, -0.4f), new Vector3(0.34f, 0.2f, 0.12f), MilLampOn);
                go.AddComponent<HoldSpot>().SetupInEditor(0.9f, 2.4f, 3.4f, 0f, true, 3.1f);
                var breaker = go.AddComponent<ShockBreaker>();
                breaker.SetupInEditor(skin, SevenWater, bulb, MilLampOn, MilLampRed);
                breakers.Add(breaker);
            }

            // Двери камер: за каждой тёмная ниша
            var black = MilBlack();
            foreach (var (x, z, yaw) in SevenDoors)
            {
                var at = new Vector3(x, 1.3f, u + z);
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                GameObject niche = CreateBox("Niche", at - turn * Vector3.forward * 0.1f, new Vector3(1.96f, 2.56f, 0.1f), black, root);
                niche.transform.rotation = turn;
                Object.DestroyImmediate(niche.GetComponent<Collider>());
                GameObject door = MilLoose(root, Ml + "SevenDoor", at + turn * Vector3.forward * 0.12f, yaw);
                door.name = "SevenDoor";
                door.AddComponent<SevenDoor>();
            }
            foreach (float x in new[] { -4f, 0f, 4f })
                s.Put(Ml + "Ring", x, u + 111f);
            foreach (var (id, x, z) in new[] { ("Rubble", -31f, 72f), ("Rubble", 31.5f, 109f), ("Gurney", -31f, 108f), ("Chair", 31f, 73f), ("Rubble", -33f, 100f), ("Gurney", 33f, 82f) })
                s.Put(Ml + id, x, u + z);
            s.Air("FX_WorksVent", -30f, 0.4f, u + 82f);
            s.Air("FX_WorksVent", 30f, 0.4f, u + 100f);
            s.Crate(-33.5f, u + 110f);
            s.Crate(33.5f, u + 70.5f);
            s.Free.Add(UnderRoom("Isolator"));
            root.gameObject.AddComponent<SevenHall>().SetupInEditor(seal, sealSpot, sign, breakers.ToArray(), SevenLamps, bulbs.ToArray(), MilLampOn, MilLampOff);
        }

        /// <summary>
        /// Рубка у зала изолятора: за сдвижной дверью стоит Нора (<see cref="NoraRescue"/>). Рубильник — на стене зала рядом с дверью,
        /// включается, когда Седьмой упал.
        /// </summary>
        private static void MilNoraCell(WorksSite s, Transform power, Transform lampRoot)
        {
            const float u = MilUnderZ, doorZ = 103f;
            const int lamp = 5;
            var root = new GameObject("NoraRescue").transform;
            root.SetParent(power, false);
            root.position = new Vector3(36f, 0f, u + doorZ);
            var door = new GameObject("Door").transform;
            door.SetParent(root, false);
            MilLoose(door, Ml + "BkSeal", root.position, 270f);
            var plate = door.gameObject.AddComponent<BoxCollider>();
            plate.center = new Vector3(0f, 1.6f, 0f);
            plate.size = new Vector3(0.8f, 3.2f, 4f);
            var hole = door.gameObject.AddComponent<NavMeshObstacle>();
            hole.center = plate.center;
            hole.size = plate.size;
            hole.carving = true;

            var at = new Vector3(35.2f, 0f, u + 98.6f);
            var lever = new GameObject("NoraLever");
            lever.transform.SetParent(root, false);
            lever.transform.position = at;
            MilLoose(lever.transform, Ml + "PowerBoard", at, 270f);
            var solid = lever.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 1.1f, 0f);
            solid.size = new Vector3(0.6f, 2.2f, 1.6f);
            HoldSpot hold = lever.AddComponent<HoldSpot>().SetupInEditor(2.2f, 2.3f, 3.3f, 0f, false, 3.1f, "", "", new Vector3(-0.9f, 0f, 0f));
            var bulbs = new[]
            {
                MilBulb(root, new Vector3(35.5f, 2.95f, u + 100.4f), new Vector3(0.2f, 0.26f, 0.5f), MilLampRed),
                MilBulb(root, new Vector3(35.5f, 2.95f, u + 105.6f), new Vector3(0.2f, 0.26f, 0.5f), MilLampRed),
            };
            s.Lit(new Vector3(35.1f, 3.05f, u + 100.4f), 10f, new Color(1f, 0.74f, 0.30f), lamp, false);

            var sign = new GameObject("Sign").transform;
            sign.SetParent(root, false);
            sign.position = at + new Vector3(-0.9f, 3.0f, 0f);
            GameObject ropes = AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/rescue_ropes.fbx");
            GameObject bang = Object.Instantiate(ropes.transform.Find("Bang").gameObject, sign);
            bang.transform.localPosition = Vector3.zero;
            bang.transform.localScale *= 1.7f;
            bang.GetComponent<Renderer>().sharedMaterial = GetOrCreateUnlitMaterial("RescueMarker", new Color(1f, 0.85f, 0.1f));

            var stand = new GameObject("Stand").transform;
            stand.SetParent(root, false);
            stand.SetPositionAndRotation(new Vector3(40.4f, 0f, u + doorZ), Quaternion.Euler(0f, 270f, 0f));
            s.Free.Add(Under(Rect.MinMaxRect(36f, 96f, 48f, 112f)));
            root.gameObject.AddComponent<NoraRescue>().SetupInEditor(hold, door, bulbs, MilLampRed, GetOrCreateUnlitMaterial("MilLampAmber", new Color(1f, 0.74f, 0.20f)),
                GetOrCreateUnlitMaterial("MilLampGreen", new Color(0.35f, 1f, 0.45f)), lamp, stand,
                AssetDatabase.LoadAssetAtPath<Camp.SurvivorSettings>("Assets/_Project/Data/Survivors/SurvivorSettings.asset"), SurvivorsMenu.GetOrCreateLooks(),
                AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/I_NailRifle.asset"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Arsenal/NailRifle.prefab"),
                AssetDatabase.LoadAssetAtPath<ItemPickup>("Assets/_Project/Prefabs/P_ItemPickup.prefab"), sign);
        }

        [MenuItem("Survival Life/Models/Setup Seven Data")]
        public static void SetupSevenData()
        {
            const string folder = ModelImportRules.CharactersFolder + "/Textures/boss_seven/boss_seven_";
            foreach (var (name, size, phone) in new[] { ("baseColor.png", 4096, 2048), ("normal.png", 2048, 1024) })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(folder + name);
                if (importer == null || importer.GetPlatformTextureSettings("Android").overridden)
                    continue;
                importer.maxTextureSize = size;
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
            GetOrCreateSevenData();
        }

        private static ZombieData GetOrCreateSevenData()
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(SevenDataPath);
            if (data != null)
            {
                return data; // существующий не трогаем — баланс крутится в ассете
            }
            var hard = ScriptableObject.CreateInstance<BossDifficulty>();
            hard.health = 1.2f;
            hard.damage = 1.15f;
            hard.speed = 1.15f;
            hard.cooldown = 0.9f;
            hard.enrageAt = 0.4f;
            hard.lead = 0.9f;
            hard.comboWindup = 0.65f;
            hard.barrageCooldown = 14f;
            hard.barrageShots = 4;
            hard.barrageInterval = 0.5f;
            hard.barrageRadius = 1.9f;
            hard.barrageDamage = 15f;
            hard.frenzyAt = 0.18f;
            hard.frenzyCooldown = 0.85f;
            AssetDatabase.CreateAsset(hard, SevenHardPath);

            data = ScriptableObject.CreateInstance<ZombieData>();
            data.id = "boss_seven";
            data.devName = "Седьмой (босс)";
            data.nameKey = "enemy.boss_seven.name";
            data.maxHealth = 4200f;
            data.aimPriority = 1.5f;
            data.armor = 0.35f;           // шкура и нарост на спине: бронебойные берут лучше
            data.fireMultiplier = 1.1f;
            data.acidMultiplier = 0.7f;
            data.explosiveMultiplier = 1.2f;
            data.wanderSpeed = 1.4f;
            data.investigateSpeed = 2.4f;
            data.chaseSpeed = 3f;
            data.attackKind = ZombieAttackKind.Melee;
            data.attackRange = 3.5f;
            data.attackDamage = 30f;
            data.attackCooldown = 2f;
            data.dropChance = 1f;
            data.xpReward = 750;
            data.spawnWeight = 0f;
            data.scale = 1.9f;
            data.bodyColor = new Color(0.42f, 0.44f, 0.48f);
            data.armColor = new Color(0.38f, 0.26f, 0.28f);
            data.bloodColor = new Color(0.30f, 0.05f, 0.09f);
            data.bossDifficulty = hard;
            AssetDatabase.CreateAsset(data, SevenDataPath);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static BossBase BuildBossSeven(BossContext ctx)
        {
            SetupSevenData();
            ZombieData data = GetOrCreateSevenData();
            LootTable loot = SaveLootTable("LT_Boss_Seven", 6, 8, ctx.Items,
                ("assault_rifle_fragment", 1, 2, 0.9f), ("armor_plate", 2, 4, 0.9f), ("serum", 1, 1, 0.6f), ("medkit", 1, 2, 0.7f),
                ("parts", 10, 16, 1f), ("metal", 12, 20, 1f), ("fuel", 3, 6, 0.5f), ("ammo_rifle_ap", 24, 36, 0.9f),
                ("ammo_rifle_inc", 14, 24, 0.6f), ("grenade", 2, 3, 0.8f));

            float s = data.scale;
            Material bodyMat = GetOrCreateMaterial("Boss_Seven", data.bodyColor), humpMat = GetOrCreateMaterial("Boss_Seven_Hump", data.armColor);
            var boss = new GameObject("Boss_Seven");
            boss.transform.position = new Vector3(SevenCenter.x, s, MilUnderZ + SevenCenter.y + 6f);
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // лицом к заваренной двери
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.radius = 0.5f * s;
            capsule.height = 2f * s;
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(boss.transform, false);
            body.transform.localScale = new Vector3(1f, 1f, 0.9f) * s;
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;
            // Горб мягче тела: зайдёшь сзади — попадёшь больнее
            GameObject hump = CreateVisualPart("Hump", boss.transform, new Vector3(0f, 0.55f, -0.42f) * s, new Vector3(0.9f, 0.7f, 0.5f) * s, humpMat, keepCollider: true);
            hump.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1.35f);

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

            GameObject Part(string id) => AssetDatabase.LoadAssetAtPath<GameObject>(MilitaryFolder + id + ".prefab");
            var so = new SerializedObject(boss.AddComponent<BossSeven>());
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("nameKey").stringValue = data.nameKey;
            so.FindProperty("locationId").stringValue = MilitaryId;
            so.FindProperty("wakeRadius").floatValue = 22f;
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = ctx.PickupPrefab;
            so.FindProperty("telegraphMaterial").objectReferenceValue = GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f));
            so.FindProperty("doorModel").objectReferenceValue = Part("SevenDoor");
            so.FindProperty("chunkModel").objectReferenceValue = Part("SevenChunk");
            so.FindProperty("chainLink").objectReferenceValue = Part("SevenChain");
            so.FindProperty("chainRing").objectReferenceValue = Part("SevenRing");
            SevenDoor[] all = Object.FindObjectsByType<SevenDoor>();
            SerializedProperty doors = so.FindProperty("doors");
            doors.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                doors.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return boss.GetComponent<BossBase>();
        }
    }
}
