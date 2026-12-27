using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ферма как обучение: урок первого рейда (<see cref="FarmLesson"/>), один человек, тихо и небогато потом.
    /// Генератор рейда зовёт это сам; для готовой сцены — меню Survival Life → Raid → Setup Farm Lesson.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string FarmLessonPath = "Assets/_Project/Data/Locations/FarmLesson.asset";

        // Человек сидит южнее забора: от него к выходу — по прямой, ничего не загораживает
        private static readonly Vector3 FarmSurvivorPlace = new Vector3(-20f, 0f, -12f);
        private static readonly Vector3[] FarmStrollers = { new Vector3(-22f, 0f, 24f), new Vector3(-22f, 0f, -20f) };
        // Лишние для маленькой фермы ящики прежней сцены (номера — из BuildEnvironment до 27.12.2026)
        private static readonly Vector3[] FarmOldCrates = { new Vector3(20f, 0.5f, 18f), new Vector3(6f, 0.5f, -18f), new Vector3(-20f, 0.5f, -20f) };

        [MenuItem("Survival Life/Raid/Setup Farm Lesson")]
        public static void SetupFarmLessonInScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Transform environment = GameObject.Find("Environment").transform;
            foreach (LootContainer crate in environment.GetComponentsInChildren<LootContainer>())
            {
                if (FarmOldCrates.Any(p => FlatDistance(p, crate.transform.position) < 0.5f))
                {
                    Object.DestroyImmediate(crate.gameObject);
                }
            }
            GameObject pickups = GameObject.Find("Pickups");
            if (pickups != null)
            {
                Object.DestroyImmediate(pickups);
            }
            BuildPickups(GetItemDatabase(), AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/P_ItemPickup.prefab").GetComponent<ItemPickup>());
            // Тени под ящиками запечены сеткой — без убранных ящиков собрать заново
            BuildJunkContact(environment, SetSceneLook(environment), FarmFolder + "FarmContact.asset");
            SetupFarmLesson();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Survival Life] Ферма: урок готов, ящиков " + environment.GetComponentsInChildren<LootContainer>().Length + ".");
        }

        private static void SetupFarmLesson()
        {
            foreach (FarmLesson old in Object.FindObjectsByType<FarmLesson>())
            {
                Object.DestroyImmediate(old.gameObject);
            }
            var spawner = Object.FindAnyObjectByType<ZombieSpawner>();
            SetFarmField(spawner, "maxAlive", p => p.intValue = 3);
            SetFarmField(spawner, "respawnDelay", p => p.floatValue = 8f);
            SetFarmField(Object.FindAnyObjectByType<RaidLocation>(), "dropShare", p => p.floatValue = 0.5f);

            var rescue = Object.FindAnyObjectByType<RescueSpawner>();
            SetFarmField(rescue, "firstOnly", p => p.boolValue = true);
            SetFarmField(rescue, "minDistanceFromPlayer", p => p.floatValue = 10f);
            SetFarmField(rescue, "points", p =>
            {
                p.arraySize = 1;
                p.GetArrayElementAtIndex(0).vector3Value = FarmSurvivorPlace;
            });

            var lesson = new GameObject("FarmLesson").AddComponent<FarmLesson>();
            lesson.SetupInEditor(FarmLessonNumbers(GetItemDatabase()), spawner, Object.FindAnyObjectByType<RaiderAmbush>(), rescue,
                Object.FindAnyObjectByType<ExtractionZone>(),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/P_Zombie_Walker.prefab").GetComponent<ZombieAI>(), FarmStrollers);
            EditorUtility.SetDirty(lesson);
        }

        private static void SetFarmField(Object target, string field, System.Action<SerializedProperty> set)
        {
            var so = new SerializedObject(target);
            set(so.FindProperty(field));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Готовый ассет не трогаем: числа правят в нём. Первые три ящика — огород, частокол и колодец на базе.</summary>
        private static FarmLessonSettings FarmLessonNumbers(ItemDatabase items)
        {
            var settings = AssetDatabase.LoadAssetAtPath<FarmLessonSettings>(FarmLessonPath);
            if (settings != null)
            {
                return settings;
            }
            settings = ScriptableObject.CreateInstance<FarmLessonSettings>();
            settings.kits = new[]
            {
                FarmKit(items, ("wood", 6), ("cloth", 2), ("food_can", 1)),
                FarmKit(items, ("wood", 7), ("metal", 3), ("ammo_pistol", 12), ("bandage", 1)),
                FarmKit(items, ("wood", 6), ("metal", 3), ("water", 2)),
                FarmKit(items, ("food_can", 1), ("water", 1)),
                FarmKit(items, ("metal", 2), ("cloth", 2)),
            };
            AssetDatabase.CreateAsset(settings, FarmLessonPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static FarmLessonSettings.Kit FarmKit(ItemDatabase items, params (string id, int count)[] what)
        {
            var stacks = new List<ItemStack>();
            foreach ((string id, int count) in what)
            {
                stacks.Add(new ItemStack(items.GetById(id), count));
            }
            return new FarmLessonSettings.Kit { items = stacks.ToArray() };
        }
    }
}
