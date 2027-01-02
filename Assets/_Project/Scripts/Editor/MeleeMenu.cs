using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ближний бой в слот экипировки: бита с гвоздями, топор, бензопила, острога, катана. Собирается вместе со стволами
    /// (Survival Life → Weapons → Build Weapons). Числа есть и в таблице Docs/02_Design/Balance.md, раздел «Оружие».
    /// </summary>
    public static partial class MeleeMenu
    {
        private const string Folder = "Assets/_Project/Data/Items/";

        internal class Tool
        {
            public string Id;
            public string DevName;
            public ItemRarity Rarity;
            public Action<MeleeWeaponData> Setup;
        }

        [NoAutoStaticsCleanup]
        internal static readonly Tool[] Tools =
        {
            new Tool
            {
                Id = "bat_nails", DevName = "Бита с гвоздями", Rarity = ItemRarity.Uncommon,
                Setup = m =>
                {
                    Hit(m, 44f, 1.95f, 130f, 3, 0.9f, 3f);
                    Time(m, 0.24f, 0.55f, 0.8f);
                    m.hitSound = "nails_hit";
                    m.backPosition = new Vector3(0.154f, 0.35f, -0.191f);
                    m.backRotation = new Vector3(12.82f, 31.24f, 171.32f);
                },
            },
            new Tool
            {
                Id = "fire_axe", DevName = "Пожарный топор", Rarity = ItemRarity.Rare,
                Setup = m =>
                {
                    Hit(m, 90f, 2.2f, 170f, 6, 1.2f, 5f);
                    Time(m, 0.42f, 0.86f, 1.35f);
                    m.swing = MeleeSwing.Chop;
                    m.handGap = 0.13f;
                    m.swingSound = "axe_swing";
                    m.swingPeak = 0.2f;
                    m.hitSound = "axe_hit";
                    // Лезвием вбок, головой над плечом
                    m.backPosition = new Vector3(0.031f, -0.166f, -0.217f);
                    m.backRotation = new Vector3(11.16f, 270f, 0f);
                },
            },
            new Tool
            {
                Id = "chainsaw", DevName = "Бензопила", Rarity = ItemRarity.Epic,
                Setup = m =>
                {
                    m.kind = MeleeKind.Saw;
                    Hit(m, 36f, 2.2f, 80f, 3, 0.15f, 24f);
                    Time(m, 0f, 0.2f, 0.2f);
                    m.fuelSeconds = 6f;
                    m.bossDamage = 0.5f;
                    m.moveSpeed = 0.8f;
                    m.hitSound = "saw_hit"; // мотор — SawSound
                    // Плашмя на спине, шиной вверх и влево
                    m.backPosition = new Vector3(-0.02f, -0.225f, -0.308f);
                    m.backRotation = new Vector3(286.97f, 297.42f, 331.52f);
                },
            },
            // Награда за боссов Затопленного города: рецепта и лута нет, второй уровень делает Нора
            new Tool
            {
                Id = "harpoon", DevName = "Острога", Rarity = ItemRarity.Epic,
                Setup = m => Harpoon(m, 75f, 0f),
            },
            new Tool
            {
                Id = "harpoon_2", DevName = "Острога, ур. 2", Rarity = ItemRarity.Legendary,
                Setup = m => Harpoon(m, 85f, 0.5f),
            },
            // Подарок по коду (Survival Life → Promo Codes): рецепта, лута и торговца для неё нет нарочно
            new Tool
            {
                Id = "katana", DevName = "Катана", Rarity = ItemRarity.Legendary,
                Setup = m =>
                {
                    Hit(m, 46f, 2.15f, 140f, 3, 0.3f, 2f);
                    Time(m, 0.17f, 0.42f, 0.5f);
                    m.swing = MeleeSwing.Slash;
                    m.bleedDps = 12f;
                    m.bleedTime = 4f;
                    m.bossDamage = 0.6f;
                    m.swingSound = "slash_swing";
                    m.swingPeak = 0.075f;
                    m.hitSound = "slash_hit";
                    m.sheath = ArsenalMenu.Prefab("katana_sheath");
                    m.lowHand = -0.145f;
                    m.maxHandGap = 0.17f;
                    // Рукоять над правым плечом, изгиб от спины
                    m.backPosition = new Vector3(0.175f, 0.614f, -0.172f);
                    m.backRotation = new Vector3(4.79f, 90.34f, 184.01f);
                },
            },
        };

        private static void Harpoon(MeleeWeaponData m, float damage, float stun)
        {
            Hit(m, damage, 3.2f, 40f, 4, 0.6f, 4f);
            Time(m, 0.27f, 0.68f, 1f);
            m.swing = MeleeSwing.Thrust;
            m.lineWidth = 0.7f;
            m.pierce = 0.5f;
            m.stunTime = stun;
            m.bossDamage = 0.8f; // достаёт издалека, иначе босс не успевает ответить
            m.swingSound = "slash_swing";
            m.swingPeak = 0.075f;
            m.hitSound = "slash_hit";
            // Наискось за спиной, остриём над правым плечом
            m.backPosition = new Vector3(0.02f, -0.2f, -0.266f);
            m.backRotation = new Vector3(12f, 90.73f, 6.04f);
        }

        private static void Hit(MeleeWeaponData m, float damage, float reach, float arc, int targets, float push, float noise)
        {
            m.damage = damage;
            m.reach = reach;
            m.arc = arc;
            m.maxTargets = targets;
            m.push = push;
            m.noiseRadius = noise;
        }

        private static void Time(MeleeWeaponData m, float hit, float swing, float cooldown)
        {
            m.hitTime = hit;
            m.swingTime = swing;
            m.cooldown = cooldown;
        }

        internal static void Build(Dictionary<string, ItemData> items)
        {
            foreach (Tool tool in Tools)
            {
                string path = Folder + "ME_" + ItemsMenu.ToPascal(tool.Id) + ".asset";
                var data = AssetDatabase.LoadAssetAtPath<MeleeWeaponData>(path);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<MeleeWeaponData>();
                    tool.Setup(data);
                    data.model = ArsenalMenu.Prefab(tool.Id);
                    AssetDatabase.CreateAsset(data, path);
                }
                ItemData item = items[tool.Id];
                item.melee = data;
                item.equipSlot = EquipmentSlot.Melee;
                item.rarity = tool.Rarity;
                EditorUtility.SetDirty(item);
            }
            BuildBackPoints();
        }

        /// <summary>
        /// Какой стороной каждое оружие лежит на спине: по точке на клетку 1,5 см, ближайшей к телу. Поменял модель, место или
        /// поворот за спиной — собери заново.
        /// </summary>
        internal static void BuildBackPoints()
        {
            const float cell = .015f;
            foreach (string guid in AssetDatabase.FindAssets("t:MeleeWeaponData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<MeleeWeaponData>(AssetDatabase.GUIDToAssetPath(guid));
                Quaternion turn = Quaternion.Euler(data.backRotation);
                var near = new SortedDictionary<(int, int), Vector3>();
                foreach (GameObject model in new[] { data.model, data.sheath })
                {
                    if (model == null) continue;
                    foreach (MeshFilter part in model.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!part.TryGetComponent(out MeshRenderer shown) || !shown.enabled || part.sharedMesh == null) continue;
                        Matrix4x4 to = Matrix4x4.Rotate(turn) * Matrix4x4.Scale(model.transform.localScale) *
                            model.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                        Vector3[] v = part.sharedMesh.vertices;
                        int[] t = part.sharedMesh.triangles;
                        for (int i = 0; i < t.Length; i += 3)
                        {
                            Vector3 a = to.MultiplyPoint3x4(v[t[i]]), b = to.MultiplyPoint3x4(v[t[i + 1]]), c = to.MultiplyPoint3x4(v[t[i + 2]]);
                            int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude) / (cell * .6f)), 1, 80);
                            for (int x = 0; x <= steps; x++)
                            {
                                for (int y = 0; y <= steps - x; y++)
                                {
                                    Vector3 p = a + (b - a) * ((float)x / steps) + (c - a) * ((float)y / steps);
                                    (int, int) key = (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell));
                                    if (!near.TryGetValue(key, out Vector3 known) || p.z > known.z) near[key] = p;
                                }
                            }
                        }
                    }
                }
                var points = new List<Vector3>();
                foreach (Vector3 p in near.Values)
                {
                    Vector3 own = Quaternion.Inverse(turn) * p;
                    points.Add(new Vector3((float)Math.Round(own.x, 4), (float)Math.Round(own.y, 4), (float)Math.Round(own.z, 4)));
                }
                data.backPoints = points.ToArray();
                EditorUtility.SetDirty(data);
            }
        }
    }
}
