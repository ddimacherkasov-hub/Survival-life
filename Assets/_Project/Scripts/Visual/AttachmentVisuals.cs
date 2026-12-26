using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.Visual
{
    [AutoStaticsCleanup]
    internal static partial class AttachmentVisuals
    {
        // Порядок ячеек AttachmentSheet, по три варианта на семейство деталей.
        private enum Style { Laser, Range, Scout, Grip, Brace, Can, Short, Long, Shell, Heel, Box, Curve, Top, Field }

        private static Dictionary<string, Mesh> meshes;
        private static Material finish;
        private static Texture2D sheet;

        /// <summary>
        /// Набор обвесов, сделанный под один ствол сразу в его осях: детали называются Приставка + Laser, Silencer, Grip,
        /// Magazine, MagazineQuick. Приставка + Body + буквы — ствол без того, что деталь заменяет: L — своего фонаря, M — штатного магазина.
        /// </summary>
        private readonly struct Kit
        {
            public readonly string Prefix;
            /// <summary>Модели и материал в Resources.</summary>
            public readonly string Source;
            /// <summary>Строка в GunAttachmentSheet, сверху.</summary>
            public readonly int Row;
            public readonly Vector3 Lens;
            /// <summary>Высота оси глушителя.</summary>
            public readonly float Bore;
            /// <summary>Сдвиг точки левой руки к рукоятке.</summary>
            public readonly Vector3 Support;

            public Kit(string prefix, string source, int row, Vector3 lens, float bore, Vector3 support = default)
            {
                Prefix = prefix;
                Source = source;
                Row = row;
                Lens = lens;
                Bore = bore;
                Support = support;
            }
        }

        private const int SheetColumns = 5;
        private const int SheetRows = 9;

        private static Dictionary<string, Kit> kits;
        private static Dictionary<string, Mesh> kitMeshes;
        private static Dictionary<string, Material> kitFinishes;
        private static Texture2D kitSheet;

        private static bool KitOf(string family, out Kit kit)
        {
            kits ??= new Dictionary<string, Kit>
            {
                { "battle_rifle", new Kit("Scar", "ScarParts", 0, new Vector3(0.020f, 0.217f, 0.504f), 0.1235f, new Vector3(0f, 0.074f, 0.38f)) },
                { "pistol", new Kit("Pistol", "GunParts", 1, new Vector3(0f, 0.034f, 0.256f), 0.125f) },
                { "assault_rifle", new Kit("Assault", "GunParts", 2, new Vector3(0f, 0.040f, 0.656f), 0.080f, new Vector3(0f, 0.058f, 0.455f)) },
                { "shotgun", new Kit("Shotgun", "GunParts", 3, new Vector3(0f, -0.008f, 0.880f), 0f, new Vector3(0f, 0.002f, 0.545f)) },
                { "rifle", new Kit("Rifle", "GunParts", 4, new Vector3(0f, 0.066f, 0.872f), 0.1165f) },
                { "uzi_dual", new Kit("Uzi", "GunParts", 5, new Vector3(0f, 0.025f, 0.232f), 0.0972f) },
                { "compact_smg", new Kit("Osa", "OsaParts", 7, new Vector3(0.049f, 0.1535f, 0.216f), 0.072f) },
                { "grenade_launcher", new Kit("Thunder", "ThunderParts", 8, new Vector3(0.066f, 0.145f, 0.566f), 0.125f, new Vector3(0f, 0.047f, 0.462f)) },
                { "combat_shotgun", new Kit("Combat", "GunParts", 6, new Vector3(0f, 0.031f, 0.842f), 0f, new Vector3(0f, 0.048f, 0.490f)) },
            };
            return kits.TryGetValue(family, out kit);
        }

        private static bool IsQuick(ItemData part) => part.attachment.magazineKind == MagazineKind.Quick;

        private static int Cell(ItemData part)
        {
            switch (part.attachSlot)
            {
                case AttachmentSlot.Laser: return 0;
                case AttachmentSlot.Muzzle: return 1;
                case AttachmentSlot.Grip: return 2;
                default: return IsQuick(part) ? 4 : 3;
            }
        }

        private static string PartName(int cell) => cell switch
        {
            0 => "Laser",
            1 => "Silencer",
            2 => "Grip",
            3 => "Magazine",
            _ => "MagazineQuick",
        };

        private static Mesh KitMesh(Kit kit, string name)
        {
            kitMeshes ??= new Dictionary<string, Mesh>();
            if (!kitMeshes.TryGetValue(kit.Prefix + "Laser", out Mesh known) || !known)
            {
                foreach (Mesh mesh in Resources.LoadAll<Mesh>(kit.Source))
                {
                    kitMeshes[mesh.name] = mesh;
                }
            }
            return kitMeshes.TryGetValue(kit.Prefix + name, out Mesh found) ? found : null;
        }

        private static void ApplyKit(Kit kit, Transform gun, Transform model, ItemData part)
        {
            kitFinishes ??= new Dictionary<string, Material>();
            if (!kitFinishes.TryGetValue(kit.Source, out Material material) || !material)
            {
                kitFinishes[kit.Source] = material = Resources.Load<Material>(kit.Source);
            }
            Mesh shape = KitMesh(kit, PartName(Cell(part)));
            if (!material || !shape || !model.TryGetComponent(out MeshFilter filter) || !model.TryGetComponent(out MeshRenderer renderer))
            {
                return; // Оставить исходную модель при неполном импорте.
            }
            model.SetParent(gun, false);
            model.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.localScale = Vector3.one;
            filter.sharedMesh = shape;
            renderer.sharedMaterial = material;
            switch (part.attachSlot)
            {
                case AttachmentSlot.Muzzle when model.Find("Muzzle") is Transform muzzle:
                    muzzle.localPosition = new Vector3(0f, kit.Bore, shape.bounds.max.z);
                    break;
                case AttachmentSlot.Grip when model.Find("Support") is Transform support:
                    support.localPosition += kit.Support;
                    break;
                case AttachmentSlot.Laser:
                    if (model.TryGetComponent(out LaserBeam beam)) beam.SetLens(kit.Lens);
                    Strip(kit, gun, 'L');
                    break;
                case AttachmentSlot.Magazine:
                    Strip(kit, gun, 'M');
                    break;
            }
        }

        /// <summary>Убрать со ствола то, что заменяет деталь. Снятое раньше остаётся снятым.</summary>
        private static void Strip(Kit kit, Transform gun, char what)
        {
            if (!gun.TryGetComponent(out MeshFilter frame) || !frame.sharedMesh)
            {
                return;
            }
            string start = kit.Prefix + "Body";
            string gone = frame.sharedMesh.name.StartsWith(start, System.StringComparison.Ordinal) ? frame.sharedMesh.name.Substring(start.Length) : string.Empty;
            bool laser = what == 'L' || gone.IndexOf('L') >= 0;
            bool magazine = what == 'M' || gone.IndexOf('M') >= 0;
            // Не у каждого ствола есть, что снимать под лазер
            Mesh body = KitMesh(kit, "Body" + (laser ? "L" : string.Empty) + (magazine ? "M" : string.Empty));
            if (!body && magazine)
            {
                body = KitMesh(kit, "BodyM");
                if (!body) body = KitMesh(kit, "Body"); // у «Шрама» снимать можно только магазин
            }
            if (body)
            {
                frame.sharedMesh = body;
            }
        }

        // У остальных стволов пока прежние детали: крайний, самый заметный вид — быстросъёмному магазину
        private static int Look(ItemData part) => IsQuick(part) ? 3 : 1;

        private static Style Select(string family, AttachmentSlot slot)
        {
            bool compact = family == "pistol" || family == "compact_smg" || family == "uzi_dual";
            bool rifle = family == "rifle" || family == "battle_rifle";
            bool shotgun = family == "shotgun" || family == "combat_shotgun";
            switch (slot)
            {
                case AttachmentSlot.Laser:
                    return compact ? Style.Scout : rifle || family == "grenade_launcher" ? Style.Range : Style.Laser;
                case AttachmentSlot.Muzzle:
                    return compact ? Style.Short : rifle ? Style.Long : Style.Can;
                case AttachmentSlot.Grip:
                    return shotgun || family == "grenade_launcher" ? Style.Brace : Style.Grip;
                default:
                    if (family == "compact_smg") return Style.Top;
                    if (family == "battle_rifle") return Style.Field;
                    if (family == "assault_rifle") return Style.Curve;
                    return shotgun ? Style.Shell : compact ? Style.Heel : Style.Box;
            }
        }

        public static void Preview(RawImage image, WeaponData gun, ItemData part)
        {
            image.raycastTarget = false;
            if (KitOf(gun.Family, out Kit kit))
            {
                if (!kitSheet) kitSheet = Resources.Load<Texture2D>("GunAttachmentSheet");
                image.texture = kitSheet;
                image.enabled = kitSheet != null;
                image.uvRect = new Rect(Cell(part) / (float)SheetColumns, 1f - (kit.Row + 1f) / SheetRows, 1f / SheetColumns, 1f / SheetRows);
                return;
            }
            if (!sheet) sheet = Resources.Load<Texture2D>("AttachmentSheet");
            if (!sheet)
            {
                // Своих картинок у ствола ещё нет — обычная иконка обвеса
                image.enabled = part.icon != null;
                image.texture = part.icon != null ? part.icon.texture : null;
                image.uvRect = new Rect(0f, 0f, 1f, 1f);
                return;
            }
            int cell = (int)Select(gun.Family, part.attachSlot) * 3 + Look(part) - 1;
            image.texture = sheet;
            image.enabled = true;
            image.uvRect = new Rect(cell % 6 / 6f, 1f - (1 + cell / 6) / 7f, 1f / 6, 1f / 7);
        }

        public static void Apply(Transform gun, Transform model, WeaponData weapon, ItemData part)
        {
            AttachmentSlot slot = part.attachSlot;
            if (KitOf(weapon.Family, out Kit kit))
            {
                ApplyKit(kit, gun, model, part);
                return;
            }
            if (meshes == null)
            {
                meshes = new Dictionary<string, Mesh>();
                foreach (Mesh loaded in Resources.LoadAll<Mesh>("AttachmentModels"))
                {
                    meshes[loaded.name] = loaded;
                }
            }
            if (!finish) finish = Resources.Load<Material>("AttachmentFinish");
            Style style = Select(weapon.Family, slot);
            if (!finish || !meshes.TryGetValue(style.ToString() + Look(part), out Mesh mesh) || !mesh ||
                !model.TryGetComponent(out MeshFilter filter) || !model.TryGetComponent(out MeshRenderer renderer))
            {
                return; // Оставить исходную модель при неполном импорте.
            }

            if (style == Style.Top || style == Style.Field)
            {
                // У этих двух моделей штатный магазин влит в корпус. Обе сменные части в координатах ствола.
                if (!meshes.TryGetValue(style + "Body", out Mesh body) || !body ||
                    !gun.TryGetComponent(out MeshFilter frame)) return;
                frame.sharedMesh = body;
                model.SetParent(gun, false);
                model.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                model.localScale = Vector3.one;
            }
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = finish;
            if (slot == AttachmentSlot.Muzzle && model.Find("Muzzle") is Transform muzzle)
            {
                muzzle.localPosition = Vector3.forward * mesh.bounds.max.z;
            }
        }
    }
}
