using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Items;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Legacy → Build: Resources/Legacy.asset («Наследие выживших»: управляющий, старые союзники, отряд) и задания
    /// цепочки. Готовый ассет не переписывает, только добавляет недостающих союзников. id союзников — в сохранениях, не менять.
    /// </summary>
    public static class LegacyMenu
    {
        private const string Path = "Assets/_Project/Resources/" + LegacySettings.ResourcePath + ".asset";

        [MenuItem("Survival Life/Legacy/Build")]
        public static void Build()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LegacySettings>(Path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LegacySettings>();
                AssetDatabase.CreateAsset(settings, Path);
            }
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Project/Data/Items/ItemDatabase.asset");
            List<ItemStack> Stacks(params (string id, int count)[] list)
            {
                var stacks = new List<ItemStack>();
                foreach (var (id, count) in list)
                {
                    stacks.Add(new ItemStack(items.GetById(id), count));
                }
                return stacks;
            }
            void Ally(string id, float hours, float injury, List<ItemStack> gift, List<ItemStack> supply)
            {
                if (!settings.allies.Exists(a => a.id == id))
                {
                    settings.allies.Add(new AllyData { id = id, hours = hours, injuryChance = injury, gift = gift, supply = supply });
                }
            }
            Ally("forester", 2f, 0.3f, Stacks(("cloth", 10), ("fuel", 5)), Stacks(("wood", 15), ("food_can", 5)));
            Ally("nurse", 3f, 0.35f, Stacks(("food_can", 10), ("water", 10)), Stacks(("bandage", 2), ("medkit", 1)));
            Ally("mechanic", 4f, 0.4f, Stacks(("metal", 20), ("parts", 5)), Stacks(("fuel", 5), ("parts", 3)));
            EditorUtility.SetDirty(settings);
            QuestsMenu.GetOrCreateDatabase();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] «Наследие выживших»: союзников " + settings.allies.Count);
        }
    }
}
