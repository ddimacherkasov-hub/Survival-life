using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Обвесы: предметы и места под них на моделях стволов (точки Att_…). Собирается вместе со стволами
    /// (Survival Life → Weapons → Build Weapons). Числа — Docs/02_Design/Balance.md, раздел «Обвесы».
    /// </summary>
    public static partial class AttachmentsMenu
    {
        private const string BeamPath = "Assets/_Project/Art/Models/Arsenal/M_LaserBeam.mat";

        internal class Spec
        {
            public string Id;
            public string DevName;
            public ItemRarity Rarity;
            public AttachmentSlot Slot;
            public AttachmentMods Mods;
        }

        [NoAutoStaticsCleanup]
        internal static readonly Spec[] Specs =
        {
            new Spec
            {
                Id = "att_laser", DevName = "Лазерный целеуказатель", Rarity = ItemRarity.Rare, Slot = AttachmentSlot.Laser,
                Mods = new AttachmentMods { spread = 0.75f, rangeScale = 1.15f },
            },
            new Spec
            {
                Id = "att_silencer", DevName = "Глушитель", Rarity = ItemRarity.Uncommon, Slot = AttachmentSlot.Muzzle,
                Mods = new AttachmentMods { noise = 0.4f, damage = 0.92f },
            },
            new Spec
            {
                Id = "att_grip", DevName = "Передняя рукоятка", Rarity = ItemRarity.Uncommon, Slot = AttachmentSlot.Grip,
                Mods = new AttachmentMods { spread = 0.8f },
            },
            new Spec
            {
                Id = "att_magazine", DevName = "Увеличенный магазин", Rarity = ItemRarity.Rare, Slot = AttachmentSlot.Magazine,
                Mods = new AttachmentMods { magazineKind = MagazineKind.Extended, reload = 1.1f },
            },
            new Spec
            {
                Id = "att_magazine_quick", DevName = "Быстросъёмный магазин", Rarity = ItemRarity.Epic, Slot = AttachmentSlot.Magazine,
                Mods = new AttachmentMods { magazineKind = MagazineKind.Quick, reload = 0.85f },
            },
        };

        /// <summary>Место обвеса. Y берётся с самой модели: снизу (или сверху) ствола в точке Z, плюс сдвиг.</summary>
        private readonly struct Place
        {
            public readonly AttachmentSlot Slot;
            public readonly float Z;
            public readonly float Shift;
            public readonly float Scale;
            public readonly bool Top;
            /// <summary>Наклон вперёд, градусы: у изогнутых магазинов.</summary>
            public readonly float Tilt;

            public Place(AttachmentSlot slot, float z, float shift = 0f, float scale = 1f, bool top = false, float tilt = 0f)
            {
                Tilt = tilt;
                Slot = slot;
                Z = z;
                Shift = shift;
                Scale = scale;
                Top = top;
            }
        }

        private const string Weapons = "Assets/_Project/Art/Models/Weapons/";
        private const string Arsenal = "Assets/_Project/Art/Models/Arsenal/";

        // Глушитель встаёт в точку Muzzle, у него Z и сдвиг не нужны
        [NoAutoStaticsCleanup]
        private static readonly Dictionary<string, Place[]> Places = new Dictionary<string, Place[]>
        {
            { "Assets/_Project/Art/Sidearm/Pistol.prefab", new[]
            {
                new Place(AttachmentSlot.Laser, 0.12f, 0f, 0.8f), new Place(AttachmentSlot.Muzzle, 0f, 0f, 0.75f), new Place(AttachmentSlot.Magazine, -0.03f, 0.07f, 0.7f),
            } },
            { Weapons + "UziDual.prefab", new[]
            {
                new Place(AttachmentSlot.Laser, 0.16f, 0f, 0.8f), new Place(AttachmentSlot.Muzzle, 0f, 0f, 0.8f), new Place(AttachmentSlot.Magazine, 0f, 0.08f, 0.8f),
            } },
            { Weapons + "Shotgun.prefab", new[]
            {
                new Place(AttachmentSlot.Laser, 0.72f), new Place(AttachmentSlot.Grip, 0.46f),
            } },
            { Weapons + "Rifle.prefab", new[]
            {
                new Place(AttachmentSlot.Laser, 0.52f), new Place(AttachmentSlot.Muzzle, 0f), new Place(AttachmentSlot.Magazine, 0.14f, 0.02f),
            } },
            { Weapons + "AssaultRifle.prefab", new[]
            {
                new Place(AttachmentSlot.Laser, 0.52f), new Place(AttachmentSlot.Muzzle, 0f), new Place(AttachmentSlot.Grip, 0.38f), new Place(AttachmentSlot.Magazine, 0.24f, 0.09f, 1f, false, 24f),
            } },
            { Arsenal + "BattleRifle.prefab", new[]
            {
                new Place(AttachmentSlot.Laser, 0.44f), new Place(AttachmentSlot.Muzzle, 0f), new Place(AttachmentSlot.Grip, 0.38f), new Place(AttachmentSlot.Magazine, 0.17f),
            } },
            { Arsenal + "CompactSmg.prefab", new[]
            {
                new Place(AttachmentSlot.Laser, 0.24f, 0f, 0.8f), new Place(AttachmentSlot.Muzzle, 0f, 0f, 0.9f), new Place(AttachmentSlot.Magazine, -0.03f, 0.015f, 1f, true),
            } },
            { Arsenal + "CombatShotgun.prefab", new[]
            {
                new Place(AttachmentSlot.Laser, 0.80f), new Place(AttachmentSlot.Grip, 0.45f),
            } },
            { Arsenal + "GrenadeLauncher.prefab", new[] { new Place(AttachmentSlot.Laser, 0.55f), new Place(AttachmentSlot.Grip, 0.42f) } },
        };

        internal static void AddPoints()
        {
            foreach (var gun in Places)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(gun.Key);
                foreach (Place place in gun.Value)
                {
                    string name = "Att_" + place.Slot;
                    Transform point = root.transform.Find(name);
                    if (point == null)
                    {
                        point = new GameObject(name).transform;
                        point.SetParent(root.transform, false);
                    }
                    point.localPosition = place.Slot == AttachmentSlot.Muzzle
                        ? root.transform.Find("Muzzle").localPosition
                        : new Vector3(0f, Edge(root, place.Top ? place.Z - 0.1f : place.Z, place.Top) + place.Shift, place.Z);
                    // Магазин сверху (как у «Осы») лежит вдоль ствола
                    point.localRotation = place.Top ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.Euler(-place.Tilt, 0f, 0f);
                    point.localScale = Vector3.one * place.Scale;
                }
                PrefabUtility.SaveAsPrefabAsset(root, gun.Key);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Нижний или верхний край модели по середине в точке z.</summary>
        private static float Edge(GameObject root, float z, bool top)
        {
            float edge = top ? float.NegativeInfinity : float.PositiveInfinity;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Matrix4x4 toRoot = root.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Vector3[] vertices = Array.ConvertAll(filter.sharedMesh.vertices, v => toRoot.MultiplyPoint3x4(v));
                int[] triangles = filter.sharedMesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                    // Высота треугольника над точкой (x = 0.002, z)
                    float area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
                    if (Mathf.Abs(area) < 1e-10f)
                    {
                        continue;
                    }
                    float x = 0.002f;
                    float u = ((x - a.x) * (c.z - a.z) - (c.x - a.x) * (z - a.z)) / area;
                    float v = ((b.x - a.x) * (z - a.z) - (x - a.x) * (b.z - a.z)) / area;
                    if (u < 0f || v < 0f || u + v > 1f)
                    {
                        continue;
                    }
                    float y = a.y + u * (b.y - a.y) + v * (c.y - a.y);
                    edge = top ? Mathf.Max(edge, y) : Mathf.Min(edge, y);
                }
            }
            return float.IsInfinity(edge) ? 0f : edge;
        }

        /// <summary>Красный луч прибора.</summary>
        internal static void AddBeam(GameObject laser)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(BeamPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, BeamPath);
            }
            // Прозрачный, светится поверх сцены
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetColor("_BaseColor", new Color(1f, 0.12f, 0.08f, 0.6f));
            EditorUtility.SetDirty(material);

            var line = laser.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = line.endWidth = 0.022f;
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            laser.AddComponent<LaserBeam>();
        }

        internal static void Build(Dictionary<string, ItemData> items)
        {
            foreach (Spec spec in Specs)
            {
                ItemData item = items[spec.Id];
                item.attachSlot = spec.Slot;
                item.attachment = spec.Mods;
                item.attachmentModel = ArsenalMenu.Prefab(spec.Id);
                item.rarity = spec.Rarity;
                EditorUtility.SetDirty(item);
            }
        }
    }
}
