using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Assign Item Icons: для каждого предмета (ItemData) ищет картинку
    /// Assets/_Project/Art/UI/Icons/Items/&lt;id&gt;.png, ставит ей импорт «Sprite (2D and UI)», 256 px,
    /// и кладёт спрайт в поле icon. Можно запускать сколько угодно раз: уже назначенное не трогает.
    /// В конце пишет в Console, у каких предметов нет картинки и какие картинки не подошли ни к одному id.
    /// </summary>
    public static class IconsMenu
    {
        private const string IconsFolder = "Assets/_Project/Art/UI/Icons/Items";
        private const int IconSize = 256;

        [MenuItem("Survival Life/Assign Item Icons")]
        public static void AssignItemIcons()
        {
            if (!AssetDatabase.IsValidFolder(IconsFolder))
            {
                Debug.LogWarning($"[Icons] Нет папки {IconsFolder}. Положи туда картинки <id>.png и запусти ещё раз.");
                return;
            }

            var items = new List<ItemData>();
            foreach (string guid in AssetDatabase.FindAssets("t:ItemData"))
            {
                ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item != null && !string.IsNullOrEmpty(item.id))
                {
                    items.Add(item);
                }
            }

            int assigned = 0;
            int already = 0;
            var missing = new List<string>();
            var usedFiles = new HashSet<string>();

            foreach (ItemData item in items.OrderBy(i => i.id))
            {
                string file = ItemsMenu.BaseId(item.id); // у уровней брони картинка общая
                string path = IconsFolder + "/" + file + ".png";
                if (!File.Exists(path))
                {
                    missing.Add(item.id);
                    continue;
                }
                usedFiles.Add(file);

                PrepareImporter(path);
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null)
                {
                    Debug.LogWarning($"[Icons] {path}: не получилось загрузить как спрайт.");
                    continue;
                }

                if (item.icon == sprite)
                {
                    already++;
                    continue;
                }
                Undo.RecordObject(item, "Assign Item Icon");
                item.icon = sprite;
                EditorUtility.SetDirty(item);
                assigned++;
            }

            AssetDatabase.SaveAssets();

            var extra = new List<string>();
            foreach (string file in Directory.GetFiles(IconsFolder, "*.png"))
            {
                string id = Path.GetFileNameWithoutExtension(file);
                if (!usedFiles.Contains(id))
                {
                    extra.Add(Path.GetFileName(file));
                }
            }

            Debug.Log($"[Icons] Назначено: {assigned}, уже стояли: {already}, предметов всего: {items.Count}.");
            if (missing.Count > 0)
            {
                Debug.LogWarning("[Icons] Нет картинки для: " + string.Join(", ", missing));
            }
            if (extra.Count > 0)
            {
                Debug.LogWarning("[Icons] Картинки без предмета с таким id: " + string.Join(", ", extra));
            }
        }

        /// <summary>Импорт как одиночный спрайт UI без мипмапов, до 256 px. Переимпортирует только если что-то поменялось.</summary>
        private static void PrepareImporter(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                return;
            }
            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }
            if (importer.maxTextureSize != IconSize)
            {
                importer.maxTextureSize = IconSize;
                changed = true;
            }
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }
    }
}
