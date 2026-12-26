using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// События рейда: собирает префабы ящика с парашютом и Дорожника. Ассеты с числами (Data/RaidEvents, Resources/RaidEvents.asset,
    /// Z_Roadman, таблицы добычи) создаёт, только если их нет, — дальше числа правятся в них. Сцены пересоздавать не нужно.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string RaidEventsArt = ModelImportRules.PropsFolder + "/RaidEvents/";
        private const string RaidEventsData = "Assets/_Project/Data/RaidEvents";
        private const string SupplyDropPath = "Assets/_Project/Prefabs/P_SupplyDrop.prefab";
        private const string RoadmanSkinPath = "Assets/_Project/Data/Skins/Skin_roadman.asset";

        [MenuItem("Survival Life/Raid Events/Build")]
        public static void BuildRaidEvents()
        {
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Project/Data/Items/ItemDatabase.asset");
            var pickup = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/P_ItemPickup.prefab").GetComponent<ItemPickup>();
            if (!AssetDatabase.IsValidFolder(RaidEventsData))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "RaidEvents");
            }
            foreach (string icon in new[] { "supply", "rare" })
            {
                EventIcon("Assets/_Project/Resources/UI/MapIcons/" + icon + ".png");
            }
            Material paint = RaidEventPaint("M_RaidEvents", CullMode.Back);
            Material cloth = RaidEventPaint("M_RaidEventsCloth", CullMode.Off);

            LootTable crateLoot = SaveLootTable("LT_SupplyDrop", 5, 6, items,
                ("ammo_pistol_ap", 15, 30, 0.5f), ("ammo_rifle", 20, 40, 1f), ("ammo_rifle_ap", 10, 20, 0.5f), ("ammo_shotgun", 8, 16, 0.8f),
                ("grenade", 1, 2, 0.7f), ("molotov", 1, 2, 0.4f), ("medkit", 1, 2, 0.9f), ("bandage", 2, 3, 0.6f), ("serum", 1, 1, 0.3f),
                ("armor_plate", 1, 2, 0.35f), ("rifle_fragment", 1, 2, 0.25f), ("parts", 4, 8, 0.6f), ("food_can", 2, 4, 0.6f), ("water", 2, 4, 0.5f));
            LootTable roadmanLoot = SaveLootTable("LT_Roadman", 5, 6, items,
                ("rifle_fragment", 1, 3, 0.6f), ("assault_rifle_fragment", 1, 2, 0.4f), ("armor_plate", 1, 2, 0.6f), ("serum", 1, 1, 0.5f),
                ("medkit", 1, 2, 0.7f), ("parts", 6, 12, 0.8f), ("metal", 8, 15, 0.8f), ("fuel", 3, 6, 0.5f), ("ammo_rifle_ap", 15, 25, 0.6f),
                ("ammo_shotgun_inc", 5, 10, 0.5f), ("ammo_grenade", 1, 2, 0.3f), ("grenade", 1, 2, 0.5f));

            SupplyDrop drop = BuildSupplyDrop(paint, cloth, crateLoot, pickup);
            RoamingElite roadman = BuildRoadman(paint, roadmanLoot, pickup);

            var supply = EventAsset<SupplyDropEvent>("RV_SupplyDrop", e =>
            {
                e.id = "supply_drop";
                e.devName = "Ящик с припасами";
                e.mapIcon = "supply";
                e.legendKey = "ui.map.legend.supply";
                e.weight = 1.2f;
                e.fogWeight = 0.6f; // в туман самолёты летают реже
            });
            supply.prefab = drop;
            var roaming = EventAsset<RoamingEnemyEvent>("RV_Roadman", e =>
            {
                e.id = "roadman";
                e.devName = "Дорожник";
                e.mapIcon = "rare";
                e.legendKey = "ui.map.legend.rare";
                e.nightWeight = 1.4f; // ночью сильные зомби выходят чаще
                e.notAt = new[] { "farm_outskirts", "raider_camp" }; // первая локация — для новичка, в лагере рейдеров хватает стрелков
            });
            roaming.prefab = roadman;
            EditorUtility.SetDirty(supply);
            EditorUtility.SetDirty(roaming);

            const string settingsPath = "Assets/_Project/Resources/" + RaidEventSettings.ResourcePath + ".asset";
            var settings = AssetDatabase.LoadAssetAtPath<RaidEventSettings>(settingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<RaidEventSettings>();
                AssetDatabase.CreateAsset(settings, settingsPath);
            }
            foreach (RaidEventData data in new RaidEventData[] { supply, roaming })
            {
                if (!settings.events.Contains(data))
                {
                    settings.events.Add(data);
                }
            }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] События рейда собраны: " + settings.events.Count + ". Сцены пересоздавать не нужно.");
        }

        private static T EventAsset<T>(string name, System.Action<T> fill) where T : RaidEventData
        {
            string path = RaidEventsData + "/" + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                fill(asset);
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static void EventIcon(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == TextureImporterType.Sprite && importer.maxTextureSize == 256)
            {
                return;
            }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
        }

        private static Material RaidEventPaint(string name, CullMode cull)
        {
            Material material = ShaderMaterial(RaidEventsArt + name + ".mat", ModelImportRules.PropsFolder + "/ChainFence/ChainFence.shader");
            material.SetTexture("_BaseMap", GroundTexture(RaidEventsArt + "RaidEvents.png", true, TextureWrapMode.Clamp, 1024));
            material.SetFloat("_Exposure", 1.05f);
            material.SetFloat("_Rim", 0.04f);
            material.SetFloat("_Wrap", 0.4f);
            material.SetFloat("_Snow", 0f);
            material.SetFloat("_Cull", (float)cull);
            material.renderQueue = 2501; // после силуэтов и без чёрной обводки, как остальные предметы
            return material;
        }

        private static GameObject EventModel(string name, Transform parent, Material material, ShadowCastingMode shadows = ShadowCastingMode.On)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RaidEventsArt + name + ".fbx"), parent);
            model.name = name;
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                part.sharedMaterial = material;
                part.shadowCastingMode = shadows;
            }
            return model;
        }

        // ---------- Ящик с припасами ----------

        private static SupplyDrop BuildSupplyDrop(Material paint, Material cloth, LootTable loot, ItemPickup pickup)
        {
            var root = new GameObject("P_SupplyDrop");
            var crate = new GameObject("Crate");
            crate.transform.SetParent(root.transform, false);
            GameObject closed = EventModel("SupplyCrate", crate.transform, paint);
            GameObject open = EventModel("SupplyCrateOpen", crate.transform, paint);
            open.SetActive(false);
            var body = crate.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.58f, 0f);
            body.size = new Vector3(1.74f, 1.16f, 1.16f);
            var container = crate.AddComponent<LootContainer>();
            var so = new SerializedObject(container);
            so.FindProperty("lootTable").objectReferenceValue = loot;
            so.FindProperty("pickupPrefab").objectReferenceValue = pickup;
            so.FindProperty("searchTime").floatValue = 5f;
            so.FindProperty("openNoiseRadius").floatValue = 9f;
            so.FindProperty("separateVisual").objectReferenceValue = closed;
            so.FindProperty("searchedVisual").objectReferenceValue = open;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject canopy = EventModel("Parachute", root.transform, cloth);
            GameObject fallen = EventModel("ParachuteFallen", root.transform, cloth);
            fallen.SetActive(false);
            GameObject plane = EventModel("PlaneShadow", root.transform, paint, ShadowCastingMode.ShadowsOnly);

            var block = new GameObject("Block");
            block.transform.SetParent(root.transform, false);
            var obstacle = block.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = body.center;
            obstacle.size = body.size;
            obstacle.carving = true;
            block.SetActive(false);

            Material puff = LoadEffectMaterial("M_FX_Smoke");
            var mouth = new Vector3(0.62f, 1.12f, 0.36f);
            ParticleSystem smoke = ChildSystem(crate.transform, "Smoke");
            smoke.transform.localPosition = mouth;
            {
                var main = smoke.main;
                main.playOnAwake = false;
                main.loop = true;
                main.duration = 5f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 5.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 2.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.36f, 0.12f, 0.6f), new Color(0.96f, 0.53f, 0.22f, 0.6f));
                main.maxParticles = 90;
                var emission = smoke.emission;
                emission.rateOverTime = 13f;
                var shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 7f;
                shape.radius = 0.05f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var wind = smoke.velocityOverLifetime;
                wind.enabled = true;
                wind.space = ParticleSystemSimulationSpace.World;
                wind.x = new ParticleSystem.MinMaxCurve(0.4f);
                wind.y = new ParticleSystem.MinMaxCurve(0f);
                wind.z = new ParticleSystem.MinMaxCurve(0.22f);
                var spin = smoke.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                var size = smoke.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.25f, 1.3f), new Keyframe(1f, 3.4f)));
                var color = smoke.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(0.9f, 0.35f, 0f));
                EventParticles(smoke, puff);
            }

            ParticleSystem dust = ChildSystem(root.transform, "Dust");
            dust.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            {
                var main = dust.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 1f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.47f, 0.37f, 0.55f), new Color(0.70f, 0.62f, 0.50f, 0.55f));
                main.maxParticles = 40;
                var emission = dust.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 34) });
                var shape = dust.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.9f;
                shape.rotation = new Vector3(90f, 0f, 0f);
                var drag = dust.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.limit = new ParticleSystem.MinMaxCurve(0.3f);
                drag.dampen = 0.12f;
                var size = dust.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.8f)));
                var color = dust.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(Fade(1f, 0.2f, 0f));
                EventParticles(dust, puff);
            }

            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(crate.transform, false);
            glowGo.transform.localPosition = mouth + new Vector3(0.2f, 0.7f, 0.2f);
            var glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.52f, 0.2f);
            glow.range = 6f;
            glow.intensity = 1.6f;
            glow.shadows = LightShadows.None;

            root.AddComponent<SupplyDrop>().SetupInEditor(container, body, block, canopy.transform, fallen.transform, plane.transform, smoke, dust, glow);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, SupplyDropPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<SupplyDrop>();
        }

        private static void EventParticles(ParticleSystem system, Material material)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ---------- Дорожник ----------

        private static RoamingElite BuildRoadman(Material paint, LootTable loot, ItemPickup pickup)
        {
            const string dataPath = ZombieDataFolder + "/Z_Roadman.asset";
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(dataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ZombieData>();
                data.id = "roadman";
                data.devName = "Дорожник";
                data.nameKey = "enemy.roadman.name";
                data.maxHealth = 550f;
                data.aimPriority = 1.5f;
                data.armor = 0.2f;
                data.explosiveMultiplier = 0.8f;
                data.wanderSpeed = 1.3f;
                data.investigateSpeed = 2f;
                data.chaseSpeed = 3.1f;
                data.sightDistance = 15f;
                data.sightAngle = 130f;
                data.hearingMultiplier = 1.2f;
                data.attackRange = 2.5f;
                data.attackDamage = 32f;
                data.attackCooldown = 1.8f;
                data.lootTable = loot;
                data.dropChance = 1f;
                data.xpReward = 120;
                data.spawnWeight = 0f; // только событием
                data.scale = 1.6f;
                data.bodyColor = new Color(0.75f, 0.42f, 0.12f);
                data.armColor = new Color(0.36f, 0.4f, 0.3f);
                AssetDatabase.CreateAsset(data, dataPath);
            }
            data.skin = RoadmanSkin(paint);
            EditorUtility.SetDirty(data);

            string path = AssetDatabase.GetAssetPath(CreateZombiePrefab(data, pickup, null));
            GameObject prefab = PrefabUtility.LoadPrefabContents(path);
            prefab.AddComponent<RoamingElite>();
            PrefabUtility.SaveAsPrefabAsset(prefab, path);
            PrefabUtility.UnloadPrefabContents(prefab);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<RoamingElite>();
        }

        /// <summary>
        /// Модель — толстяк в жилете дорожника, на костях: вырванный знак в руке, барьер с мигалками на спине, шипастая шина на плече.
        /// Места считаем по исходной позе модели (руки в стороны), поэтому поворот костей знать не нужно.
        /// </summary>
        private static CharacterSkin RoadmanSkin(Material paint)
        {
            var source = AssetDatabase.LoadAssetAtPath<CharacterSkin>("Assets/_Project/Data/Skins/Skin_brute_2.asset");
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(RoadmanSkinPath);
            if (skin == null)
            {
                skin = ScriptableObject.CreateInstance<CharacterSkin>();
                AssetDatabase.CreateAsset(skin, RoadmanSkinPath);
            }
            skin.model = source.model;
            skin.kind = source.kind;
            skin.runSpeed = source.runSpeed;
            skin.controller = source.controller;
            skin.materials = source.materials;

            GameObject club = GearPrefab("RoadClub", paint);
            GameObject board = GearPrefab("RoadBoard", paint);
            GameObject tyre = GearPrefab("RoadTyre", paint);
            GameObject lamps = LampPrefab();

            var pose = (GameObject)Object.Instantiate(source.model);
            pose.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = pose.GetComponentInChildren<Animator>();
            // Рост модели в игре: height × scale, детали сделаны под рост 3.7 м
            var mesh = pose.GetComponentInChildren<SkinnedMeshRenderer>();
            float unit = mesh.bounds.size.y / (source.height * 1.6f); // метр игры в единицах исходной модели
            // Ставим по самой сетке, а не по её рамке с запасом: великан иначе висит над землёй. Размер — как у толстяка
            var body = new Mesh();
            mesh.BakeMesh(body, true);
            float low = float.MaxValue, high = float.MinValue;
            foreach (Vector3 vertex in body.vertices)
            {
                float y = mesh.transform.TransformPoint(vertex).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            Object.DestroyImmediate(body);
            skin.fitStandingMesh = true;
            skin.silhouetteBias = 2.6f; // знак впереди и щит сзади далеко от тела
            skin.height = Mathf.Round(source.height * (high - low) / mesh.bounds.size.y * 100f) / 100f;
            Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
            Transform hand = Bone(HumanBodyBones.RightHand);
            Transform chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
            HumanBodyBones chestBone = Bone(HumanBodyBones.UpperChest) ? HumanBodyBones.UpperChest : Bone(HumanBodyBones.Chest) ? HumanBodyBones.Chest : HumanBodyBones.Spine;
            Transform arm = Bone(HumanBodyBones.LeftUpperArm);
            Vector3 fingers = (hand.position - Bone(HumanBodyBones.RightLowerArm).position).normalized;
            Vector3 sleeve = (Bone(HumanBodyBones.LeftLowerArm).position - arm.position).normalized;
            Vector3 thumb = Vector3.ProjectOnPlane(Vector3.forward, fingers).normalized;

            CharacterSkin.Attachment Gear(GameObject prefab, HumanBodyBones bone, Vector3 at, Quaternion turn)
            {
                Transform to = Bone(bone);
                return new CharacterSkin.Attachment
                {
                    prefab = prefab, bone = bone, scale = 1f,
                    position = Quaternion.Inverse(to.rotation) * (at - to.position) / unit,
                    rotation = (Quaternion.Inverse(to.rotation) * turn).eulerAngles,
                };
            }

            // Рука опущена — знак смотрит вперёд и чуть вверх, занёс для удара — торчит над головой
            Vector3 pole = (Vector3.up * 0.75f - thumb * 0.15f - fingers * 0.45f).normalized;
            Vector3 back = new Vector3(0f, chest.position.y, chest.position.z) - Vector3.forward * (0.6f * unit) + Vector3.up * (0.2f * unit);
            skin.attachments = new[]
            {
                Gear(club, HumanBodyBones.RightHand, hand.position + (fingers * 0.2f + Vector3.down * 0.06f) * unit, Quaternion.LookRotation(Vector3.ProjectOnPlane(-fingers, pole), pole)),
                Gear(board, chestBone, back, Quaternion.identity),
                Gear(lamps, chestBone, back, Quaternion.identity),
                Gear(tyre, HumanBodyBones.LeftUpperArm, arm.position + sleeve * (0.12f * unit), Quaternion.LookRotation(Vector3.forward, -sleeve)),
            };
            Object.DestroyImmediate(pose);
            EditorUtility.SetDirty(skin);
            return skin;
        }

        private static GameObject GearPrefab(string name, Material material)
        {
            GameObject model = EventModel(name, null, material);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(model, RaidEventsArt + name + ".prefab");
            Object.DestroyImmediate(model);
            return prefab;
        }

        private static GameObject LampPrefab()
        {
            Material Lamp(string name, Color color)
            {
                string path = RaidEventsArt + name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetColor("_BaseColor", color);
                material.renderQueue = 2501;
                EditorUtility.SetDirty(material);
                return material;
            }

            Material lit = Lamp("M_RoadLampOn", new Color(1.7f, 0.62f, 0.06f));
            Material dark = Lamp("M_RoadLampOff", new Color(0.36f, 0.16f, 0.03f));
            GameObject model = EventModel("RoadLamps", null, lit);
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(model.transform, false);
            Bounds bounds = model.GetComponentInChildren<Renderer>().bounds;
            glowGo.transform.position = bounds.center + Vector3.up * 0.5f;
            var glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.74f, 0.36f); // желтее самой лампы: от рыжего света волосы и знак казались красными
            glow.range = 5f;
            glow.intensity = 1.1f;
            glow.shadows = LightShadows.None;
            model.AddComponent<BlinkingLamp>().SetupInEditor(model.GetComponentInChildren<Renderer>(), lit, dark, glow);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(model, RaidEventsArt + "RoadLamps.prefab");
            Object.DestroyImmediate(model);
            return prefab;
        }
    }
}
