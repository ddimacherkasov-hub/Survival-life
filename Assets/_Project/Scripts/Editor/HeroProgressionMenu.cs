using System.IO;
using SurvivalLife.Player;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ассет прокачки героя Data/Hero/HeroProgression.asset: 100 уровней, 3 очка за уровень, 15 навыков.
    /// Существующий ассет не перезаписывается — только дописываются недостающие навыки.
    /// </summary>
    public static class HeroProgressionMenu
    {
        private const string Folder = "Assets/_Project/Data/Hero";
        private const string AssetPath = Folder + "/HeroProgression.asset";

        [MenuItem("Survival Life/Create Hero Progression")]
        public static void CreateMenu()
        {
            HeroProgressionSettings settings = GetOrCreate();
            Selection.activeObject = settings;
            Debug.Log("[Survival Life] Прокачка героя: " + AssetPath + " (навыков: " + settings.skills.Count + ")");
        }

        public static HeroProgressionSettings GetOrCreate()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                Directory.CreateDirectory(Folder);
                AssetDatabase.Refresh();
            }

            var settings = AssetDatabase.LoadAssetAtPath<HeroProgressionSettings>(AssetPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<HeroProgressionSettings>();
                AssetDatabase.CreateAsset(settings, AssetPath);
            }

            // id, за очко, предел очков, формат
            var defaults = new (string id, float perPoint, int max, SkillValueFormat format)[]
            {
                (HeroSkills.Health, 10f, 20, SkillValueFormat.Health),             // +200 HP
                (HeroSkills.Dodge, 0.005f, 40, SkillValueFormat.Percent),          // 20%
                (HeroSkills.Crit, 0.005f, 50, SkillValueFormat.Percent),           // 25%
                (HeroSkills.Reload, 0.04f, 10, SkillValueFormat.Percent),          // 40%
                (HeroSkills.Accuracy, 0.025f, 16, SkillValueFormat.Percent),       // 40%
                (HeroSkills.Stamina, 0.02f, 20, SkillValueFormat.Percent),         // 40%
                (HeroSkills.Regen, 0.05f, 40, SkillValueFormat.HealthPerSecond),   // 2 HP/с
                (HeroSkills.Looting, 0.05f, 10, SkillValueFormat.Percent),         // 50%
                (HeroSkills.Luck, 0.005f, 50, SkillValueFormat.Percent),           // 25%
                (HeroSkills.BossHunter, 0.01f, 30, SkillValueFormat.Percent),      // 30%
                (HeroSkills.Carry, 0.2f, 20, SkillValueFormat.Slots),              // +4 ячейки
                (HeroSkills.Stealth, 0.02f, 15, SkillValueFormat.Percent),         // 30%
                (HeroSkills.Throwing, 0.03f, 10, SkillValueFormat.Percent),        // 30%
                (HeroSkills.Toughness, 0.005f, 20, SkillValueFormat.Percent),      // 10%
                (HeroSkills.Stacks, 0.05f, 10, SkillValueFormat.Percent),          // 50%
            };

            foreach (var d in defaults)
            {
                if (settings.Find(d.id) != null)
                {
                    continue;
                }
                settings.skills.Add(new HeroSkillDefinition
                {
                    id = d.id,
                    nameKey = "skill." + d.id + ".name",
                    descriptionKey = "skill." + d.id + ".desc",
                    perPoint = d.perPoint,
                    maxPoints = d.max,
                    format = d.format,
                });
            }

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }
}
