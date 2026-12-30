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
    /// Рейдеры (этап 9.3): данные R_*.asset, префабы P_Raider_*, засада на каждой локации.
    /// Данные создаются, если их нет (существующие не трогаем — баланс в ассетах). Префабы пересоздаются.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private struct RaiderSpec
        {
            public string Id, DevName;
            public RaiderRole Role;
            public RaiderTrick Trick;
            public float Hp, Armor, Damage, FireRate, Spread, Range, MinRange, MaxRange, Reload, AimTime, Walk, Run,
                Sight, GrenadeChance, Scale;
            public int Pellets, Burst, Magazine, Xp;
            public Color Body, Accent;
        }

        private static RaiderSpec[] RaiderSpecs()
        {
            return new[]
            {
                new RaiderSpec
                {
                    Id = "raider_shooter", DevName = "Рейдер-стрелок", Role = RaiderRole.Shooter,
                    Hp = 70f, Armor = 0.1f, Damage = 9f, Pellets = 1, FireRate = 3f, Burst = 3, Magazine = 12,
                    Reload = 1.8f, Spread = 7f, Range = 22f, MinRange = 7f, MaxRange = 16f, AimTime = 0f,
                    Walk = 2.2f, Run = 4.2f, Sight = 20f, GrenadeChance = 0.35f, Xp = 15, Scale = 1f,
                    Body = new Color(0.26f, 0.28f, 0.32f), Accent = new Color(0.75f, 0.15f, 0.12f),
                },
                new RaiderSpec
                {
                    Id = "raider_brawler", DevName = "Рейдер-штурмовик", Role = RaiderRole.Brawler,
                    Hp = 110f, Armor = 0.2f, Damage = 6f, Pellets = 6, FireRate = 0.9f, Burst = 1, Magazine = 4,
                    Reload = 2.6f, Spread = 18f, Range = 10f, MinRange = 0f, MaxRange = 6f, AimTime = 0f,
                    Walk = 2.4f, Run = 5f, Sight = 18f, GrenadeChance = 0.2f, Xp = 18, Scale = 1.1f,
                    Body = new Color(0.35f, 0.25f, 0.18f), Accent = new Color(0.95f, 0.55f, 0.10f),
                },
                new RaiderSpec
                {
                    Id = "raider_sniper", DevName = "Рейдер-снайпер", Role = RaiderRole.Sniper,
                    Hp = 55f, Armor = 0f, Damage = 38f, Pellets = 1, FireRate = 0.4f, Burst = 1, Magazine = 5,
                    Reload = 2.5f, Spread = 0.8f, Range = 42f, MinRange = 16f, MaxRange = 34f, AimTime = 1.3f,
                    Walk = 2f, Run = 3.6f, Sight = 34f, GrenadeChance = 0f, Xp = 20, Scale = 0.95f,
                    Body = new Color(0.30f, 0.36f, 0.24f), Accent = new Color(0.20f, 0.26f, 0.16f),
                },
                // «Железная рота» — группировка Промышленного района: крепче и метче обычной банды
                new RaiderSpec
                {
                    Id = "company_shooter", DevName = "Стрелок роты", Role = RaiderRole.Shooter,
                    Hp = 110f, Armor = 0.25f, Damage = 11f, Pellets = 1, FireRate = 3.4f, Burst = 3, Magazine = 15,
                    Reload = 1.8f, Spread = 6f, Range = 23f, MinRange = 7f, MaxRange = 17f, AimTime = 0f,
                    Walk = 2.2f, Run = 4.2f, Sight = 21f, GrenadeChance = 0.4f, Xp = 26, Scale = 1f,
                    Body = new Color(0.20f, 0.21f, 0.22f), Accent = new Color(0.78f, 0.52f, 0.12f),
                },
                new RaiderSpec
                {
                    Id = "company_brawler", DevName = "Штурмовик роты", Role = RaiderRole.Brawler,
                    Hp = 170f, Armor = 0.35f, Damage = 7f, Pellets = 6, FireRate = 0.95f, Burst = 1, Magazine = 5,
                    Reload = 2.5f, Spread = 17f, Range = 10.5f, MinRange = 0f, MaxRange = 6f, AimTime = 0f,
                    Walk = 2.4f, Run = 4.8f, Sight = 18f, GrenadeChance = 0.2f, Xp = 32, Scale = 1.12f,
                    Body = new Color(0.22f, 0.22f, 0.21f), Accent = new Color(0.80f, 0.50f, 0.10f),
                },
                new RaiderSpec
                {
                    Id = "company_sniper", DevName = "Снайпер роты", Role = RaiderRole.Sniper,
                    Hp = 85f, Armor = 0.1f, Damage = 42f, Pellets = 1, FireRate = 0.42f, Burst = 1, Magazine = 5,
                    Reload = 2.4f, Spread = 0.7f, Range = 43f, MinRange = 16f, MaxRange = 34f, AimTime = 1.3f,
                    Walk = 2f, Run = 3.6f, Sight = 34f, GrenadeChance = 0f, Xp = 34, Scale = 0.95f,
                    Body = new Color(0.24f, 0.24f, 0.20f), Accent = new Color(0.62f, 0.42f, 0.12f),
                },
                // Та же рота на военной базе: умения — RaiderAI.Company.cs
                new RaiderSpec
                {
                    Id = "company_sapper", DevName = "Сапёр роты", Role = RaiderRole.Shooter, Trick = RaiderTrick.Sapper,
                    Hp = 120f, Armor = 0.25f, Damage = 5.5f, Pellets = 5, FireRate = 0.95f, Burst = 1, Magazine = 5,
                    Reload = 2.4f, Spread = 14f, Range = 13f, MinRange = 5f, MaxRange = 11f, AimTime = 0f,
                    Walk = 2.3f, Run = 4.9f, Sight = 20f, GrenadeChance = 0.75f, Xp = 34, Scale = 1.04f,
                    Body = new Color(0.45f, 0.40f, 0.20f), Accent = new Color(0.85f, 0.65f, 0.10f),
                },
                new RaiderSpec
                {
                    Id = "company_shield", DevName = "Щитоносец роты", Role = RaiderRole.Brawler, Trick = RaiderTrick.Shield,
                    Hp = 150f, Armor = 0.3f, Damage = 6f, Pellets = 5, FireRate = 0.75f, Burst = 1, Magazine = 5,
                    Reload = 2.8f, Spread = 16f, Range = 10.5f, MinRange = 0f, MaxRange = 6f, AimTime = 0f,
                    Walk = 2.3f, Run = 3.7f, Sight = 18f, GrenadeChance = 0f, Xp = 38, Scale = 1.12f,
                    Body = new Color(0.20f, 0.22f, 0.24f), Accent = new Color(0.78f, 0.52f, 0.12f),
                },
                new RaiderSpec
                {
                    Id = "company_officer", DevName = "Офицер роты", Role = RaiderRole.Shooter, Trick = RaiderTrick.Officer,
                    Hp = 160f, Armor = 0.3f, Damage = 12f, Pellets = 1, FireRate = 2.4f, Burst = 2, Magazine = 10,
                    Reload = 2f, Spread = 5f, Range = 25f, MinRange = 10f, MaxRange = 20f, AimTime = 0f,
                    Walk = 2.1f, Run = 4.3f, Sight = 24f, GrenadeChance = 0f, Xp = 50, Scale = 1.02f,
                    Body = new Color(0.22f, 0.22f, 0.20f), Accent = new Color(0.65f, 0.08f, 0.06f),
                },
            };
        }

        /// <summary>raider_shooter → Shooter, company_shooter → CompanyShooter: имена файлов данных и префабов.</summary>
        private static string RaiderFile(string id)
        {
            string role = id.Substring(id.IndexOf('_') + 1);
            role = char.ToUpperInvariant(role[0]) + role.Substring(1);
            return id.StartsWith("raider_") ? role : "Company" + role;
        }

        /// <summary>Префабы рейдеров (для засад и лагеря). Ключ — id из RaiderSpecs.</summary>
        internal static Dictionary<string, RaiderAI> CreateRaiderPrefabs(ItemDatabase items, ItemPickup pickupPrefab,
            ThrownProjectile grenadePrefab)
        {
            LootTable loot = SaveLootTable("LT_Raider", 1, 2, items,
                ("ammo_pistol", 8, 16, 1f), ("ammo_shotgun", 4, 10, 0.6f), ("ammo_rifle", 5, 12, 0.6f),
                ("ammo_pistol_ap", 6, 12, 0.25f), ("ammo_rifle_ap", 4, 10, 0.2f), ("bandage", 1, 2, 0.4f),
                ("medkit", 1, 1, 0.15f), ("grenade", 1, 1, 0.15f),
                ("rifle_fragment", 1, 1, 0.08f), ("assault_rifle_fragment", 1, 1, 0.08f));

            LootTable companyLoot = SaveLootTable("LT_Company", 1, 2, items,
                ("ammo_rifle", 8, 16, 1f), ("ammo_rifle_ap", 6, 12, 0.35f), ("ammo_shotgun", 4, 10, 0.5f), ("ammo_pistol_ap", 6, 12, 0.3f),
                ("bandage", 1, 2, 0.35f), ("medkit", 1, 1, 0.18f), ("grenade", 1, 1, 0.18f), ("parts", 1, 3, 0.4f), ("armor_plate", 1, 1, 0.08f),
                ("assault_rifle_fragment", 1, 1, 0.1f));

            Material bulletMat = GetOrCreateUnlitMaterial("RaiderBullet", new Color(1f, 0.85f, 0.35f));
            Material laserMat = GetOrCreateUnlitMaterial("SniperLaser", new Color(1f, 0.1f, 0.1f));
            MakeLine(laserMat);
            var result = new Dictionary<string, RaiderAI>();
            foreach (RaiderSpec spec in RaiderSpecs())
            {
                RaiderData data = GetOrCreateRaiderData(spec, spec.Id.StartsWith("company_") ? companyLoot : loot);
                result[spec.Id] = CreateRaiderPrefab(data, pickupPrefab, grenadePrefab, bulletMat, laserMat);
            }
            return result;
        }

        private static RaiderData GetOrCreateRaiderData(RaiderSpec spec, LootTable loot)
        {
            string path = ZombieDataFolder + "/R_" + (spec.Id.StartsWith("raider_") ? spec.Id.Substring("raider_".Length) : RaiderFile(spec.Id)) + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<RaiderData>(path);
            if (data != null)
            {
                return data;
            }
            data = ScriptableObject.CreateInstance<RaiderData>();
            data.id = spec.Id;
            data.devName = spec.DevName;
            data.nameKey = "enemy." + spec.Id + ".name";
            data.role = spec.Role;
            data.trick = spec.Trick;
            data.maxHealth = spec.Hp;
            data.aimPriority = 1.2f;
            data.armor = spec.Armor;
            data.walkSpeed = spec.Walk;
            data.runSpeed = spec.Run;
            data.sightDistance = spec.Sight;
            data.damage = spec.Damage;
            data.pellets = spec.Pellets;
            data.fireRate = spec.FireRate;
            data.burstSize = spec.Burst;
            data.magazineSize = spec.Magazine;
            data.reloadTime = spec.Reload;
            data.spreadAngle = spec.Spread;
            data.range = spec.Range;
            data.preferredMinRange = spec.MinRange;
            data.preferredMaxRange = spec.MaxRange;
            data.aimTime = spec.AimTime;
            data.grenadeChance = spec.GrenadeChance;
            data.lootTable = loot;
            data.xpReward = spec.Xp;
            data.bodyColor = spec.Body;
            data.accentColor = spec.Accent;
            data.scale = spec.Scale;
            data.ownArmy = spec.Id.StartsWith("company_");
            AssetDatabase.CreateAsset(data, path);
            AssetDatabase.SaveAssets();
            return data;
        }

        /// <summary>Прозрачный материал рисуется после контура: иначе контур обводит тонкую линию чёрным и красного издалека не видно.</summary>
        internal static void MakeLine(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
        }

        private static RaiderAI CreateRaiderPrefab(RaiderData data, ItemPickup pickupPrefab, ThrownProjectile grenadePrefab,
            Material bulletMat, Material laserMat)
        {
            float s = data.scale;
            string name = "P_Raider_" + RaiderFile(data.id);
            Material bodyMat = GetOrCreateMaterial("Raider_" + data.id, data.bodyColor);
            Material accentMat = GetOrCreateMaterial("Raider_" + data.id + "_Accent", data.accentColor);
            Material skinMat = GetOrCreateMaterial("Raider_Skin", new Color(0.80f, 0.62f, 0.50f));
            Material gunMat = GetOrCreateMaterial("Raider_Gun", new Color(0.12f, 0.12f, 0.13f));

            var raider = new GameObject(name);
            var capsule = raider.AddComponent<CapsuleCollider>();
            capsule.radius = 0.45f * s;
            capsule.height = 2f * s;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(raider.transform, false);
            body.transform.localScale = new Vector3(0.85f, 0.9f, 0.8f) * s;
            body.transform.localPosition = new Vector3(0f, -0.1f, 0f) * s;
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(raider.transform, false);
            head.transform.localPosition = new Vector3(0f, 0.8f, 0f) * s;
            head.transform.localScale = Vector3.one * 0.45f * s;
            head.GetComponent<Renderer>().sharedMaterial = skinMat;

            // Бандана/маска — отличительный цвет банды
            CreateVisualPart("Bandana", raider.transform, new Vector3(0f, 0.74f, 0.12f) * s,
                new Vector3(0.47f, 0.16f, 0.3f) * s, accentMat);
            if (data.armor > 0f)
            {
                CreateVisualPart("Vest", raider.transform, new Vector3(0f, 0.15f, 0f) * s,
                    new Vector3(0.95f, 0.6f, 0.9f) * s, accentMat);
            }

            // Руки держат оружие перед собой; руки тоже ловят пули
            GameObject armL = CreateVisualPart("Arm_L", raider.transform, new Vector3(-0.3f, 0.3f, 0.35f) * s,
                new Vector3(0.15f, 0.15f, 0.6f) * s, bodyMat, keepCollider: true);
            GameObject armR = CreateVisualPart("Arm_R", raider.transform, new Vector3(0.3f, 0.3f, 0.35f) * s,
                new Vector3(0.15f, 0.15f, 0.6f) * s, bodyMat, keepCollider: true);
            armL.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);
            armR.AddComponent<Hitbox>().Configure(HitboxZone.Body, 1f);

            float gunLength = data.role == RaiderRole.Sniper ? 1.4f : data.role == RaiderRole.Brawler ? 1f : 0.55f;
            CreateVisualPart("Gun", raider.transform, new Vector3(0.12f, 0.3f, 0.5f + gunLength * 0.5f) * s,
                new Vector3(0.12f, 0.14f, gunLength) * s, gunMat);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(raider.transform, false);
            muzzle.localPosition = new Vector3(0.12f, 0.3f, 0.55f + gunLength) * s;

            LineRenderer aimLine = null;
            if (data.role == RaiderRole.Sniper)
            {
                var lineGo = new GameObject("AimLine");
                lineGo.transform.SetParent(raider.transform, false);
                aimLine = lineGo.AddComponent<LineRenderer>();
                aimLine.useWorldSpace = true;
                aimLine.positionCount = 2;
                aimLine.startWidth = 0.05f;
                aimLine.endWidth = 0.05f;
                aimLine.sharedMaterial = laserMat;
                aimLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                aimLine.enabled = false;
            }

            var health = raider.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = data.maxHealth;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Enemy;
            healthSo.FindProperty("aimPriority").floatValue = data.aimPriority;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            raider.AddComponent<HitFlash>();

            var agent = raider.AddComponent<NavMeshAgent>();
            agent.baseOffset = s;
            agent.height = 2f * s;
            agent.radius = 0.4f * s;
            agent.speed = data.walkSpeed;
            agent.angularSpeed = 540f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 0.3f;
            agent.enabled = false; // включает RaiderAI, когда NavMesh построен

            var ai = raider.AddComponent<RaiderAI>();
            var aiSo = new SerializedObject(ai);
            aiSo.FindProperty("data").objectReferenceValue = data;
            aiSo.FindProperty("grenadePrefab").objectReferenceValue = grenadePrefab;
            aiSo.FindProperty("bulletMaterial").objectReferenceValue = bulletMat;
            aiSo.FindProperty("aimLine").objectReferenceValue = aimLine;
            aiSo.FindProperty("muzzle").objectReferenceValue = muzzle;
            aiSo.FindProperty("minePrefab").objectReferenceValue = data.trick == RaiderTrick.Sapper ? MilMinePrefab() : null;
            aiSo.ApplyModifiedPropertiesWithoutUndo();

            var drop = raider.AddComponent<LootDropOnDeath>();
            var dropSo = new SerializedObject(drop);
            dropSo.FindProperty("lootTable").objectReferenceValue = data.lootTable;
            dropSo.FindProperty("pickupPrefab").objectReferenceValue = pickupPrefab;
            dropSo.FindProperty("dropChance").floatValue = data.dropChance;
            dropSo.ApplyModifiedPropertiesWithoutUndo();

            AddBloodHit(raider, LoadBloodHit()); // кровь при попадании (Survival Life → Effects)
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(raider, "Assets/_Project/Prefabs/" + name + ".prefab");
            Object.DestroyImmediate(raider);
            return prefab.GetComponent<RaiderAI>();
        }

        /// <summary>Засада рейдеров на локации: отряд из стрелков, штурмовиков и снайперов (вес 5 : 3 : 2).</summary>
        private static void BuildRaiderAmbush(Dictionary<string, RaiderAI> raiders, Vector3[] campPoints)
        {
            var go = new GameObject("RaiderAmbush");
            var ambush = go.AddComponent<RaiderAmbush>();
            var so = new SerializedObject(ambush);
            var ids = new[] { "raider_shooter", "raider_brawler", "raider_sniper" };
            var weights = new[] { 5f, 3f, 2f };
            SerializedProperty prefabs = so.FindProperty("squadPrefabs");
            SerializedProperty weightProp = so.FindProperty("weights");
            prefabs.arraySize = ids.Length;
            weightProp.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++)
            {
                prefabs.GetArrayElementAtIndex(i).objectReferenceValue = raiders.TryGetValue(ids[i], out RaiderAI r) ? r : null;
                weightProp.GetArrayElementAtIndex(i).floatValue = weights[i];
            }
            SerializedProperty points = so.FindProperty("campPoints");
            points.arraySize = campPoints != null ? campPoints.Length : 0;
            for (int i = 0; i < points.arraySize; i++)
            {
                points.GetArrayElementAtIndex(i).vector3Value = campPoints[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
