using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SurvivalLife.Camp;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Проломанный забор базы: из BaseBreach_LOD0..2.fbx (Art/Models/Props/Base) собирает обломанный пролёт и лежащие
    /// доски (префабы fence_breach_* рядом с целым забором) и пишет Resources/FenceBreakLook.asset с позами досок
    /// для полёта (BaseBreach_pieces.txt: уровень, номер, откуда и куда — место и поворот).
    /// Меню: Survival Life → Models → Build Fence Breach. Сцену пересоздавать не нужно.
    /// </summary>
    public static class FenceBreachMenu
    {
        private const string Folder = "Assets/_Project/Art/Models/Props/Base/";
        private const string AssetPath = "Assets/_Project/Resources/" + FenceBreakLook.ResourcePath + ".asset";
        private const int Levels = 3;
        /// <summary>Как у целого забора: доля высоты экрана, на которой модель меняется на более простую.</summary>
        private static readonly float[] LodHeights = { 0.07f, 0.03f, 0.003f };

        [MenuItem("Survival Life/Models/Build Fence Breach")]
        public static void Build()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "M_Base.mat");
            var lods = new Dictionary<string, MeshFilter>[LodHeights.Length];
            for (int i = 0; i < lods.Length; i++)
            {
                lods[i] = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "BaseBreach_LOD" + i + ".fbx")
                    .GetComponentsInChildren<MeshFilter>().ToDictionary(f => f.sharedMesh.name);
            }
            var look = AssetDatabase.LoadAssetAtPath<FenceBreakLook>(AssetPath);
            if (look == null)
            {
                look = ScriptableObject.CreateInstance<FenceBreakLook>();
                AssetDatabase.CreateAsset(look, AssetPath);
            }
            string[][] rows = File.ReadAllLines(Folder + "BaseBreach_pieces.txt").Select(l => l.Split(' ')).Where(r => r.Length == 16).ToArray();
            look.material = material;
            look.levels = new FenceBreakLook.Level[Levels];
            for (int level = 1; level <= Levels; level++)
            {
                string name = "breach_" + level;
                look.levels[level - 1] = new FenceBreakLook.Level
                {
                    remains = SavePrefab(name, lods, material),
                    debris = SavePrefab(name + "_debris", lods, material),
                    pieces = rows.Where(r => r[0] == level.ToString()).Select(r => ReadPiece(r, lods[0])).ToArray(),
                };
            }
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Проломы в заборе: досок в полёте " +
                      string.Join(" / ", look.levels.Select(l => l.pieces.Length)), look);
        }

        private static FenceBreakLook.Piece ReadPiece(string[] row, Dictionary<string, MeshFilter> meshes)
        {
            float V(int i) => float.Parse(row[i], CultureInfo.InvariantCulture);
            MeshFilter source = meshes["breach_" + row[0] + "_p" + row[1] + "_L0"];
            Quaternion turn = ModelTurn * source.transform.localRotation; // оси модели → оси пролёта
            return new FenceBreakLook.Piece
            {
                mesh = source.sharedMesh,
                from = new Vector3(V(2), V(3), V(4)),
                fromRotation = new Quaternion(V(5), V(6), V(7), V(8)) * turn,
                to = new Vector3(V(9), V(10), V(11)),
                toRotation = new Quaternion(V(12), V(13), V(14), V(15)) * turn,
            };
        }

        private static GameObject SavePrefab(string name, Dictionary<string, MeshFilter>[] sources, Material material)
        {
            var root = new GameObject("fence_" + name);
            var lods = new LOD[sources.Length];
            for (int i = 0; i < sources.Length; i++)
            {
                MeshFilter source = sources[i][name + "_L" + i];
                var go = new GameObject(name + "_L" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
                go.transform.localRotation = ModelTurn * source.transform.localRotation;
                go.transform.localScale = source.transform.localScale;
                go.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                lods[i] = new LOD(LodHeights[i], new Renderer[] { renderer });
            }
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BuildingModelsMenu.Folder + "/fence_" + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Модели из Blender смотрят наружу в −Z, как и у целого забора.</summary>
        private static Quaternion ModelTurn => Quaternion.Euler(0f, 180f, 0f);
    }
}
