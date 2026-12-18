using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Тайник за запертыми воротами — общий для больших локаций (Свалка, Мясокомбинат…): двор со стенами,
    /// ворота на западной стене (створка — NavMeshObstacle), замок снаружи (берёт только взрыв),
    /// золотые ящики с редким лутом, ключи по местам карты (в рейде включается максимум один).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        internal class StashSpec
        {
            public float X0, X1, Z0, Z1, GateZ;
            public float Height = 3f;
            public Material Wall, Door, Gold, Barrel, Explosion, Hazard;
            public string LootName;
            public Vector3[] Crates;
            /// <summary>Взрывные бочки (внутри и у ворот снаружи — подорвать замок).</summary>
            public Vector3[] Barrels;
            public float KeyChance = 0.75f;
            /// <summary>Электрозамок (Больница): без ключей и замка, открывает генератор. Лампа замка — в LockLamp.</summary>
            public bool Electric;
            public Material LampOff;
            /// <summary>Лампа электрозамка (заполняет генератор тайника) — загорается от генератора.</summary>
            public Renderer LockLamp;
            /// <summary>Ворота за огнём (Нефтебаза): створка невидимая, огонь ставит локация, открывает задвижка.</summary>
            public bool FireGate;
            /// <summary>Открывается снаружи (тир Луна-парка): дверь видна, ключей и замка нет, своя подсказка.</summary>
            public string RemoteNotice;
            /// <summary>Свой лут тайника (id, мин, макс, вес); null — общий «оружейный».</summary>
            public (string id, int min, int max, float weight)[] Loot;
        }

        private static StashGate BuildStashCompound(Transform parent, EnvContext ctx, List<Vector3> keySpots, StashSpec spec)
        {
            float x0 = spec.X0, x1 = spec.X1, z0 = spec.Z0, z1 = spec.Z1, h = spec.Height;
            const float gateHalf = 2.2f;
            CreateBox("StashWall_S", new Vector3((x0 + x1) * 0.5f, h * 0.5f, z0), new Vector3(x1 - x0, h, 0.6f), spec.Wall, parent);
            CreateBox("StashWall_N", new Vector3((x0 + x1) * 0.5f, h * 0.5f, z1), new Vector3(x1 - x0, h, 0.6f), spec.Wall, parent);
            CreateBox("StashWall_E", new Vector3(x1, h * 0.5f, (z0 + z1) * 0.5f), new Vector3(0.6f, h, z1 - z0), spec.Wall, parent);
            float southLen = spec.GateZ - gateHalf - z0;
            float northLen = z1 - (spec.GateZ + gateHalf);
            CreateBox("StashWall_W_S", new Vector3(x0, h * 0.5f, z0 + southLen * 0.5f), new Vector3(0.6f, h, southLen), spec.Wall, parent);
            CreateBox("StashWall_W_N", new Vector3(x0, h * 0.5f, z1 - northLen * 0.5f), new Vector3(0.6f, h, northLen), spec.Wall, parent);

            // Створка (уезжает вдоль стены на север): своя преграда для NavMesh, в запечённую карту не входит
            var gate = new GameObject("StashGate").transform;
            gate.SetParent(parent, false);
            gate.localPosition = new Vector3(x0, 0f, spec.GateZ);
            GameObject door = CreateBox("Door", new Vector3(0f, h * 0.5f, 0f), Vector3.one, spec.Door, gate);
            door.isStatic = false;
            door.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); // «право» створки — на север
            door.transform.localScale = new Vector3(gateHalf * 2f, h, 0.5f);
            var obstacle = door.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = Vector3.one;
            obstacle.carving = true;

            if (spec.FireGate)
            {
                // Проход перегорожен огнём: створка — невидимая преграда, гаснет огонь — открывается
                Object.DestroyImmediate(door.GetComponent<MeshRenderer>());
                FillStash(parent, ctx, spec);
                var fireGate = gate.gameObject.AddComponent<StashGate>();
                fireGate.SetRemoteInEditor(door.transform, "ui.raid.stash_fire");
                return fireGate;
            }

            if (!string.IsNullOrEmpty(spec.RemoteNotice))
            {
                FillStash(parent, ctx, spec);
                var remoteGate = gate.gameObject.AddComponent<StashGate>();
                remoteGate.SetRemoteInEditor(door.transform, spec.RemoteNotice);
                return remoteGate;
            }

            if (spec.Electric)
            {
                // Электрозамок: щиток с лампой снаружи, без ключей — открывает генератор
                CreateBox("ElectricLock", new Vector3(-0.45f, 1.4f, -2.8f), new Vector3(0.3f, 0.8f, 0.6f), spec.Door, gate);
                GameObject lamp = CreateBox("LockLamp", new Vector3(-0.62f, 1.65f, -2.8f), new Vector3(0.08f, 0.2f, 0.2f),
                    spec.LampOff, gate);
                Object.DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.isStatic = false;
                spec.LockLamp = lamp.GetComponent<Renderer>();
                FillStash(parent, ctx, spec);
                var electricGate = gate.gameObject.AddComponent<StashGate>();
                electricGate.SetElectricInEditor(door.transform);
                return electricGate;
            }

            // Замок снаружи (с запада): берёт только взрыв
            GameObject lockGo = CreateBox("Lock", new Vector3(-0.55f, 1.2f, 0f), new Vector3(0.5f, 0.6f, 0.6f), spec.Gold, gate);
            lockGo.isStatic = false;
            var lockHealth = lockGo.AddComponent<Health>();
            var healthSo = new SerializedObject(lockHealth);
            healthSo.FindProperty("maxHealth").floatValue = 40f;
            healthSo.FindProperty("team").enumValueIndex = (int)Team.Neutral;
            healthSo.FindProperty("aimPriority").floatValue = 0.1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            lockGo.AddComponent<ExplosiveOnlyTarget>();

            FillStash(parent, ctx, spec);

            // Ключи по карте (включается максимум один, с шансом KeyChance)
            var stashGate = gate.gameObject.AddComponent<StashGate>();
            var keys = new RaidKey[keySpots.Count];
            for (int i = 0; i < keySpots.Count; i++)
            {
                var keyGo = new GameObject("StashKey_" + (i + 1));
                keyGo.transform.SetParent(parent, false);
                keyGo.transform.position = keySpots[i];
                GameObject body = CreateBox("Key", Vector3.up * 0.25f, new Vector3(0.15f, 0.06f, 0.45f), spec.Gold, keyGo.transform);
                body.isStatic = false;
                Object.DestroyImmediate(body.GetComponent<Collider>());
                keys[i] = keyGo.AddComponent<RaidKey>();
                keys[i].SetupInEditor(stashGate, body.transform);
                keyGo.SetActive(false);
            }
            stashGate.SetupInEditor(door.transform, lockHealth, keys, spec.KeyChance);
            return stashGate;
        }

        /// <summary>Золотые ящики с редким лутом и бочки внутри тайника.</summary>
        private static void FillStash(Transform parent, EnvContext ctx, StashSpec spec)
        {
            LootTable stashLoot = spec.Loot != null
                ? SaveLootTable(spec.LootName, 3, 4, ctx.Items, spec.Loot)
                : SaveLootTable(spec.LootName, 3, 4, ctx.Items,
                    ("shotgun", 1, 1, 0.35f), ("rifle", 1, 1, 0.25f), ("assault_rifle", 1, 1, 0.2f), ("uzi_dual", 1, 1, 0.3f),
                    ("rifle_fragment", 1, 2, 0.5f), ("assault_rifle_fragment", 1, 2, 0.5f),
                    ("ammo_rifle_ap", 10, 20, 0.6f), ("ammo_pistol_ap", 12, 24, 0.6f), ("ammo_rifle_inc", 8, 16, 0.4f),
                    ("medkit", 1, 2, 0.6f), ("grenade", 1, 2, 0.5f), ("molotov", 1, 2, 0.4f),
                    ("metal", 6, 12, 0.7f), ("parts", 4, 8, 0.7f));
            for (int i = 0; i < spec.Crates.Length; i++)
            {
                CreateLootCrate("StashCrate_" + (i + 1), spec.Crates[i] + Vector3.up * 0.5f, spec.Gold, stashLoot, ctx.PickupPrefab, parent);
            }
            if (spec.Barrels != null)
            {
                for (int i = 0; i < spec.Barrels.Length; i++)
                {
                    CreateFuelBarrel(parent, "StashBarrel_" + (i + 1), spec.Barrels[i], spec.Barrel, spec.Explosion, spec.Hazard);
                }
            }
        }
    }
}
