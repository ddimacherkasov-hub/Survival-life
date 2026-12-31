using System.Linq;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Кто живёт на периметре «Карьера-4»: десяток ходячих по одному и по двое, волна на шум генератора (<see cref="LabWave"/>) и
    /// Начальник охраны (<see cref="SecurityChief"/>) в шлюзе с картой от лифта. Вид лаборантов и рабочих карьера — модели lab_tech и
    /// quarry_worker (ModelsMenu.LocationVariant), сами враги обычные. Зовёт <c>CreateScienceScene</c>.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string ChiefData = ZombieDataFolder + "/Z_SecurityChief.asset";

        /// <summary>Тишина страшнее толпы: дюжина на 170 × 170 м. Перед самой дверью и у дыры в заборе никого.</summary>
        private static ZombieZoneSpawner.Zone[] LabZones() => new[]
        {
            CityZone("LabGuardPost", -22f, -64f, 8f, -50f, 1, 1, 1, "walker"), CityZone("LabTrafoRoad", 30f, -56f, 70f, -45f, 1, 1, 1, "walker"),
            CityZone("LabWestRoad", -44f, -32f, -35f, 24f, 2, 1, 1, "walker"), CityZone("LabBarracks", -74f, -55f, -46f, -46f, 1, 1, 1, "walker"),
            CityZone("LabEastRoad", 31f, -18f, 46f, 40f, 2, 1, 2, "walker"), CityZone("LabSamplesYard", -46f, 38f, -22f, 50f, 2, 2, 2, "walker"),
            CityZone("LabPumpYard", -8f, 40f, 22f, 54f, 1, 1, 1, "walker"), CityZone("LabDieselYard", 48f, 26f, 76f, 54f, 2, 1, 1, "walker"),
        };

        [MenuItem("Survival Life/Science/Build Security Chief (начальник охраны)")]
        public static void BuildSecurityChief()
        {
            var pickup = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/P_ItemPickup.prefab").GetComponent<ItemPickup>();
            BuildChief(pickup, true);
        }

        /// <param name="keep">Готовый префаб не пересоздавать: у нового другой номер компонента, и площадка в сцене теряет начальника.</param>
        private static SecurityChief BuildChief(ItemPickup pickup, bool keep = false)
        {
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(ChiefData);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ZombieData>();
                data.id = "security_chief";
                data.devName = "Начальник охраны";
                data.nameKey = "enemy.security_chief.name";
                data.maxHealth = 900f;
                data.aimPriority = 1.5f;
                data.armor = 0.4f;
                data.wanderSpeed = 1.3f;
                data.investigateSpeed = 2.6f;
                data.chaseSpeed = 3.3f;
                data.sightDistance = 22f;
                data.sightAngle = 200f;
                data.hearingMultiplier = 1.3f;
                data.attackRange = 2.3f;
                data.attackDamage = 24f;
                data.attackCooldown = 1.7f;
                data.attackWindup = 0.5f;
                data.turnSpeed = 105f; // поворачивается медленно: можно забежать сбоку
                data.lootTable = SaveLootTable("LT_SecurityChief", 3, 4, GetItemDatabase(),
                    ("ammo_rifle_ap", 16, 26, 0.9f), ("ammo_rifle", 24, 36, 0.8f), ("armor_plate", 1, 2, 0.8f), ("parts", 5, 9, 0.8f), ("medkit", 1, 1, 0.6f), ("grenade", 1, 2, 0.5f), ("serum", 1, 1, 0.25f));
                data.dropChance = 1f;
                data.xpReward = 90;
                data.spawnWeight = 0f; // только в шлюзе «Карьера-4»
                data.scale = 1.22f;
                data.bodyColor = new Color(0.16f, 0.17f, 0.18f);
                data.armColor = new Color(0.30f, 0.12f, 0.11f);
                AssetDatabase.CreateAsset(data, ChiefData);
            }
            if (data.skin != null)
            {
                GiveBaton(data.skin);
            }
            else
            {
                Debug.LogWarning("[Survival Life] У Начальника охраны ещё нет модели: Survival Life → Models → Setup Skins, потом ещё раз Build Security Chief.");
            }
            var ready = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/P_Zombie_Security_chief.prefab");
            if (keep && ready != null && ready.TryGetComponent(out SecurityChief same))
            {
                AssetDatabase.SaveAssets();
                return same;
            }
            string path = AssetDatabase.GetAssetPath(CreateZombiePrefab(data, pickup, null));
            GameObject prefab = PrefabUtility.LoadPrefabContents(path);
            prefab.AddComponent<SecurityChief>();
            PrefabUtility.SaveAsPrefabAsset(prefab, path);
            PrefabUtility.UnloadPrefabContents(prefab);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<SecurityChief>();
        }

        /// <summary>Дубинка в правом кулаке: рукоять с кольцом-упором и палка. Мерки — в осях кисти, кулак под них сжимает <see cref="ChiefFists"/>.</summary>
        private static void GiveBaton(CharacterSkin skin)
        {
            const string path = LabFolder + "Baton.prefab";
            const float hand = 1.4f; // во столько раз кисть в игре больше, чем в файле (рост 2.3 × 1.22)
            const int sides = 10;
            var b = new SlabMesh { Grounded = false, Tint = new Color(0.17f, 0.17f, 0.18f) };
            void Stick(float from, float to, float radius)
            {
                b.Tube(new[] { Vector3.up * from, Vector3.up * to }, radius, sides, 0f, Color.white);
                b.Disc(Vector3.up * from, Vector3.down, radius, sides);
                b.Disc(Vector3.up * to, Vector3.up, radius, sides);
            }
            Stick(-0.12f, 0.125f, ChiefFists.Handle);
            Stick(0.15f, 0.66f, 0.031f);
            b.Tint = new Color(0.10f, 0.10f, 0.11f);
            Stick(-0.15f, -0.12f, 0.045f);
            Stick(0.62f, 0.68f, 0.037f);
            b.Tint = new Color(0.60f, 0.10f, 0.08f);
            Stick(0.125f, 0.15f, 0.052f);
            var root = new GameObject("Baton");
            LabModel(root.transform, "Stick", b.Save(LabFolder + "Baton.asset"), LabMaterial("M_LabPaint.mat", null), false);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            skin.attachments = new[]
            {
                new CharacterSkin.Attachment
                {
                    prefab = prefab, bone = HumanBodyBones.RightHand, scale = hand, position = ChiefFists.Centre * hand,
                    rotation = Quaternion.LookRotation(Vector3.up, ChiefFists.Along).eulerAngles, // палка (ось Y) — в сторону большого пальца
                },
            };
            skin.silhouetteBias = 2.4f; // щит и дубинка далеко от тела: без запаса силуэт «за стеной» красит собственный щит красным
            EditorUtility.SetDirty(skin);
        }

        /// <summary>Волна у генератора, Начальник охраны в шлюзе и его карта. Босса здесь нет, поэтому возвращает null.</summary>
        private static BossBase BuildScienceEnemies(BossContext ctx)
        {
            var root = new GameObject("LabEnemies").transform;
            Transform Spot(string name, float x, float z, float facing)
            {
                Transform spot = new GameObject(name).transform;
                spot.SetParent(root, false);
                spot.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, facing, 0f));
                return spot;
            }
            ZombieAI walker = ctx.FindZombie("walker"), runner = ctx.FindZombie("runner"), police = ctx.FindZombie("police");

            // Дизельная: ворота на юг (x 63) и на запад (z 66). Одни бегут с дороги на западе, другие — от диспетчерской на юге
            LowerPower power = Object.FindAnyObjectByType<LowerPower>();
            var wave = new GameObject("LabWave").AddComponent<LabWave>();
            wave.transform.SetParent(root, false);
            wave.SetupInEditor(power.GetComponent<HoldSpot>(), walker, runner, new[] { Spot("WaveWest", 27f, 65f, 90f), Spot("WaveSouth", 57f, 30f, 10f) });

            SecurityChief prefab = BuildChief(ctx.PickupPrefab, true);
            var chief = (SecurityChief)PrefabUtility.InstantiatePrefab(prefab);
            chief.transform.SetParent(root, false);
            chief.transform.SetPositionAndRotation(new Vector3(0f, prefab.GetComponent<ZombieAI>().Data.scale, -4.6f), Quaternion.Euler(0f, 180f, 0f));
            chief.SetupInEditor(GetOrCreateUnlitMaterial("Telegraph", new Color(0.9f, 0.1f, 0.1f)), police, new[] { Spot("Guard_1", -5.4f, -2f, 180f), Spot("Guard_2", 5.4f, -2f, 180f) });
            chief.gameObject.SetActive(false); // включает LabSite, когда открывается дверь
            Object.FindAnyObjectByType<LabSite>().SetChiefInEditor(chief);

            var card = new GameObject("LiftCard");
            card.transform.SetParent(root, false);
            Transform look = new GameObject("Look").transform;
            look.SetParent(card.transform, false);
            MilLoose(look, Ml + "PassCard", new Vector3(0f, 0.12f, 0f), 200f, 1.5f);
            GroundItemsMenu.AddHalo(look);
            look.gameObject.SetActive(false);
            card.AddComponent<LiftCard>().SetupInEditor(chief.GetComponent<Health>(), look.gameObject);
            return null;
        }
    }
}
