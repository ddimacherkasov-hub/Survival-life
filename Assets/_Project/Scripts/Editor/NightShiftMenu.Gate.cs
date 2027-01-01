using SurvivalLife.Enemies;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>«Ночная смена», финал: волны и заслон на дороге к воротам. И подарок за него, «Рейс домой»: картинка кнопки и тюк.</summary>
    public static partial class NightShiftMenu
    {
        private const string HaulIcon = "Assets/_Project/Art/UI/Icons/Items/home_run.png", HaulBundle = "Assets/_Project/Prefabs/HomeRunBundle.prefab",
            HaulSettings = "Assets/_Project/Resources/" + HomeRunSettings.ResourcePath + ".asset";

        private static void BuildGateRoad(NightShift shift)
        {
            RaiderAI Guard(string id) => AssetDatabase.LoadAssetAtPath<RaiderAI>("Assets/_Project/Prefabs/P_Raider_" + id + ".prefab");
            var road = new Vector3(40f, 0f, -200.4f); // смотрят, откуда едет грузовик
            NightShift.Sentry Post(string id, float x, float z) => new NightShift.Sentry { prefab = Guard(id), post = new Vector3(x, 0f, z), idle = road };
            // Дорога 191 м: гараж 0…20, вдоль забора до заслона (71 м), поворот, ворота
            shift.SetupGateInEditor(new[]
                {
                    new NightShift.RoadWave { at = 3f, walkers = 5, runners = 0, every = 0.9f },
                    new NightShift.RoadWave { at = 34f, walkers = 5, runners = 2, every = 0.8f },
                    new NightShift.RoadWave { at = 92f, walkers = 5, runners = 3, every = 0.7f },
                }, new NightShift.RoadWave { walkers = 9, runners = 3, every = 0.45f },
                AssetDatabase.LoadAssetAtPath<ZombieAI>("Assets/_Project/Prefabs/P_Zombie_Runner.prefab"),
                new[] { Post("CompanyShooter", 8.6f, -198.4f), Post("CompanyShooter", 8.6f, -202.4f), Post("CompanyShooter", 2f, -200.4f), Post("CompanyBrawler", 10.6f, -200.4f) });
        }

        /// <summary>Готовый ассет настроек не переписывает, только картинку и тюк.</summary>
        private static void BuildHomeRun()
        {
            PrototypeSceneBuilder.EventIcon(HaulIcon);
            var root = new GameObject("HomeRunBundle");
            Prop(root.transform, "MeatPlant/Pallets_A", Vector3.zero, 0f, 0.62f);
            foreach (Collider solid in root.GetComponentsInChildren<Collider>())
            {
                Object.DestroyImmediate(solid); // сквозь тюк ходят: он встаёт вплотную к герою
            }
            GameObject bundle = PrefabUtility.SaveAsPrefabAsset(root, HaulBundle);
            Object.DestroyImmediate(root);
            var settings = AssetDatabase.LoadAssetAtPath<HomeRunSettings>(HaulSettings);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<HomeRunSettings>();
                AssetDatabase.CreateAsset(settings, HaulSettings);
            }
            settings.icon = AssetDatabase.LoadAssetAtPath<Sprite>(HaulIcon);
            settings.bundle = bundle;
            EditorUtility.SetDirty(settings);
        }
    }
}
