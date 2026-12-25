using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Raid;
using SurvivalLife.UI;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Выживший в рейде (этап 4): RescueSpawner с точками у ящиков, ссылки на него у всех выходов, строка на экране.
    /// Точки берутся автоматически у ящиков локации (Environment): туда герой и так ходит, и там есть NavMesh.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float RescueMinFromStart = 20f;
        private const float RescueMinFromBoss = 18f;

        private static void BuildRescue(RaidLayout layout, BossBase boss, List<ExtractionZone> exits)
        {
            var points = new List<Vector3>();
            GameObject environment = GameObject.Find("Environment");
            if (environment != null)
            {
                foreach (LootContainer crate in environment.GetComponentsInChildren<LootContainer>(true))
                {
                    if (crate.GetComponent<StolenStash>() != null || crate.name.StartsWith("StashCrate"))
                    {
                        continue; // склад рейдеров и тайник за воротами — отдельная история
                    }
                    if (crate.name.StartsWith(WorkbenchPrefix))
                    {
                        continue; // верстаки Свалки: выжившие по-прежнему только у ящиков
                    }
                    Vector3 p = crate.transform.position;
                    if (FlatDistance(p, layout.PlayerStart) < RescueMinFromStart)
                    {
                        continue;
                    }
                    if (boss != null && FlatDistance(p, boss.transform.position) < RescueMinFromBoss)
                    {
                        continue;
                    }
                    points.Add(new Vector3(p.x, 0f, p.z));
                }
            }
            if (points.Count == 0)
            {
                Debug.LogWarning("[Survival Life] " + layout.Title + ": нет точек для выжившего (ящики слишком близко к старту/боссу)");
                return;
            }

            var go = new GameObject("RescueSpawner");
            var spawner = go.AddComponent<RescueSpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("chance").floatValue = layout.RescueChance;
            SerializedProperty arr = so.FindProperty("points");
            arr.arraySize = points.Count;
            for (int i = 0; i < points.Count; i++)
            {
                arr.GetArrayElementAtIndex(i).vector3Value = points[i];
            }
            // Те же люди, что и на базе: имена, статы, модели и одежда
            so.FindProperty("settings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SurvivorSettings>("Assets/_Project/Data/Survivors/SurvivorSettings.asset");
            so.FindProperty("looks").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SurvivorLooks>("Assets/_Project/Data/Survivors/SurvivorLooks.asset");
            so.FindProperty("ropes").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ModelImportRules.PropsFolder + "/rescue_ropes.fbx");
            Material rope = GetOrCreateMaterial("Survivor_Rope", new Color(0.62f, 0.53f, 0.38f));
            rope.renderQueue = 2501; // после экранного контура: тонкую верёвку он закрашивает чёрным
            so.FindProperty("ropeMaterial").objectReferenceValue = rope;
            so.FindProperty("markerMaterial").objectReferenceValue = GetOrCreateUnlitMaterial("RescueMarker", new Color(1f, 0.85f, 0.1f));
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (ExtractionZone exit in exits)
            {
                var exitSo = new SerializedObject(exit);
                exitSo.FindProperty("rescue").objectReferenceValue = spawner;
                exitSo.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject canvas = CreateCanvas("RescueHUD", 25);
            var hud = canvas.AddComponent<RescueHud>();
            var hudSo = new SerializedObject(hud);
            hudSo.FindProperty("spawner").objectReferenceValue = spawner;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            Debug.Log("[Survival Life] " + layout.Title + ": выживший с шансом " + Mathf.RoundToInt(layout.RescueChance * 100f)
                      + "%, точек " + points.Count);
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
