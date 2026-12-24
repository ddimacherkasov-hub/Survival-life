using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Camp;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Модели построек из meshy (18.12): FBX в Art/Models/Buildings/ по имени ставятся в BuildingData сами —
    /// при импорте и из меню Survival Life → Models → Assign Building Models. Сцену пересоздавать не нужно.
    /// Имена: <c>house_1.fbx</c> — Дом 1 ур.; <c>house.fbx</c> — то же, что _1; <c>turret_flamethrower.fbx</c> —
    /// первый уровень ветки «огнемёт» (<c>turret_flamethrower_2.fbx</c> — второй уровень ветки). Нет модели уровня —
    /// берётся младший уровень, нет ни одной — коробка-заглушка.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class BuildingModelsMenu : AssetPostprocessor
    {
        public const string Folder = "Assets/_Project/Art/Models/Buildings";
        private const string BuildingsFolder = "Assets/_Project/Data/Buildings";
        private static bool queued;

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (queued || !imported.Concat(deleted).Concat(moved).Any(IsModelPath))
            {
                return;
            }
            queued = true;
            EditorApplication.delayCall += () =>
            {
                queued = false;
                Assign(false);
            };
        }

        private static bool IsModelPath(string path) =>
            path.StartsWith(Folder + "/") && (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) ||
                                              path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase) ||
                                              path.EndsWith(".obj", System.StringComparison.OrdinalIgnoreCase));

        [MenuItem("Survival Life/Models/Assign Building Models")]
        public static void AssignFromMenu() => Assign(true);

        /// <summary>Разложить модели из папки по уровням построек. Возвращает, сколько уровней получили модель.</summary>
        public static int Assign(bool report)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Art/Models", "Buildings");
            }
            var models = new Dictionary<string, GameObject>();
            foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (IsModelPath(path))
                {
                    models[Path.GetFileNameWithoutExtension(path).ToLowerInvariant()] =
                        AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }

            int assigned = 0;
            var log = new List<string>();
            var used = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:BuildingData", new[] { BuildingsFolder }))
            {
                var data = AssetDatabase.LoadAssetAtPath<BuildingData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null)
                {
                    continue;
                }
                bool dirty = false;
                for (int i = 0; i < data.levels.Count; i++)
                {
                    GameObject found = Find(models, data.id + "_" + (i + 1)) ?? (i == 0 ? Find(models, data.id) : null);
                    dirty |= Set(data.levels[i], found, data.id + " " + (i + 1), log, used, ref assigned);
                }
                foreach (BuildingBranch branch in data.branches)
                {
                    if (branch == null)
                    {
                        continue;
                    }
                    for (int i = 0; i < branch.levels.Count; i++)
                    {
                        string name = data.id + "_" + branch.id;
                        GameObject found = Find(models, name + "_" + (i + 1)) ?? (i == 0 ? Find(models, name) : null);
                        dirty |= Set(branch.levels[i], found, name + " " + (i + 1), log, used, ref assigned);
                    }
                }
                if (dirty)
                {
                    EditorUtility.SetDirty(data);
                }
            }
            AssetDatabase.SaveAssets();

            // Забор и ворота базы (fence_*, gate_*) — не постройки: их ставит генератор сцены (BaseSceneBuilder.BuildFence)
            string unused = string.Join(", ", models.Keys.Where(k => !used.Contains(k) && !IsBaseFencePart(k)));
            string text = $"[Survival Life] Модели построек: уровней с моделью — {assigned}" +
                          (log.Count > 0 ? "\nНовые: " + string.Join("; ", log) : string.Empty) +
                          (unused.Length > 0 ? "\nНе подошли по имени (нужно <id>_<уровень>): " + unused : string.Empty);
            if (report || log.Count > 0 || unused.Length > 0)
            {
                Debug.Log(text);
            }
            return assigned;
        }

        private static bool IsBaseFencePart(string name) => name.StartsWith("fence_") || name.StartsWith("gate_");

        private static GameObject Find(Dictionary<string, GameObject> models, string name) =>
            models.TryGetValue(name.ToLowerInvariant(), out GameObject model) ? model : null;

        /// <summary>Ставит модель уровню. Файла с таким именем нет — уровень не трогаем (модель могли поставить руками).</summary>
        private static bool Set(BuildingLevel level, GameObject found, string what, List<string> log, HashSet<string> used,
            ref int assigned)
        {
            if (level == null)
            {
                return false;
            }
            if (found == null)
            {
                if (level.model != null)
                {
                    assigned++;
                }
                return false;
            }
            assigned++;
            used.Add(found.name.ToLowerInvariant());
            if (level.model == found)
            {
                return false;
            }
            level.model = found;
            log.Add(what + " ← " + found.name);
            return true;
        }

        /// <summary>Как ставить модель по умолчанию: у ограды — наружу и на весь участок, остальное — дверью во двор.</summary>
        public static void DefaultModelPlacement(BuildingData data)
        {
            if (data.lotSize == LotSize.Perimeter)
            {
                data.modelFacing = ModelFacing.Outward;
                data.modelFill = 1f;
            }
            else
            {
                // Подробные модели (hikit): тонко сделаны только видимые камере стороны
                data.modelFacing = data.id is "house" or "storage" or "workshop" or "woodpile" or "garden" or "well"
                    or "infirmary" or "generator" or "tent" or "radio_tower" or "truck"
                    or "watchtower" or "minefield" or "trading_post" or "hq" ? ModelFacing.Camera : ModelFacing.Yard;
                data.modelFill = 0.9f;
            }
        }
    }
}
