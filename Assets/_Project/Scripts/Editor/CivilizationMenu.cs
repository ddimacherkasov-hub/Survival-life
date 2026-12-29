using SurvivalLife.Camp;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Civilization → Build: «Новая цивилизация» — Resources/Civilization.asset (условия и курсы), 4 уровень Штаба,
    /// модели (Штаб 4, знак поселения с флагом) и задание. Числа готовых ассетов не переписывает. id курсов — в сохранениях.
    /// </summary>
    public static partial class CivilizationMenu
    {
        private const string Path = "Assets/_Project/Resources/" + CivilizationSettings.ResourcePath + ".asset";

        [MenuItem("Survival Life/Civilization/Build")]
        public static void Build()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CivilizationSettings>(Path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<CivilizationSettings>();
                AssetDatabase.CreateAsset(settings, Path);
            }
            void Course(string id, SettlementCourse course, float bonus, int outpostPower = 0)
            {
                if (settings.Course(id) == null)
                {
                    settings.courses.Add(new CourseData { id = id, course = course, bonus = bonus, outpostPower = outpostPower });
                }
            }
            Course("build", SettlementCourse.Build, 0.25f);
            Course("harvest", SettlementCourse.Harvest, 0.3f);
            Course("guard", SettlementCourse.Guard, 0.25f, 6);
            Course("roads", SettlementCourse.Roads, 0.35f);
            EditorUtility.SetDirty(settings);
            BuildingsMenu.CreateDefaultBuildings();
            BuildModels();
            BuildingModelsMenu.Assign(false);
            QuestsMenu.GetOrCreateDatabase();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] «Новая цивилизация»: курсов " + settings.courses.Count);
        }
    }
}
