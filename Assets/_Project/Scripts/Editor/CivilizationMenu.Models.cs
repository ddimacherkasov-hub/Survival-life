using System.Collections.Generic;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Модели «Новой цивилизации» из Art/Models/Props/Settlement: Штаб 4 — это Штаб 3 с радиорубкой на крыше и указателем у входа
    /// (hq_4.prefab), знак поселения с флагштоком и флагом — Resources/Settlement.prefab (на базу ставит SettlementSign).
    /// </summary>
    public static partial class CivilizationMenu
    {
        private const string Models = "Assets/_Project/Art/Models/Props/Settlement/";
        private const string BaseMaterial = "Assets/_Project/Art/Models/Props/Base/M_Base.mat";
        private const string FlagSample = "Assets/_Project/Art/Models/Props/ExitMark/M_ExitFlag.mat";
        private const int Lods = 3;
        private static readonly float[] LodHeights = { 0.12f, 0.04f, 0.003f };

        /// <summary>Модели из Blender смотрят наружу в −Z, как у забора.</summary>
        private static Quaternion ModelTurn => Quaternion.Euler(0f, 180f, 0f);

        private static void BuildModels()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(BaseMaterial);
            BuildHq(material);
            BuildSign(material);
        }

        // ---------- Штаб 4 ----------

        private static void BuildHq(Material material)
        {
            string folder = BuildingModelsMenu.Folder + "/";
            GameObject hq = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder + "hq_3.prefab"));
            hq.name = "hq_4";
            Dictionary<string, MeshFilter>[] radio = Load("HqRadio");
            var group = hq.GetComponent<LODGroup>();
            LOD[] lods = group.GetLODs();
            for (int i = 0; i < lods.Length; i++)
            {
                MeshRenderer extra = Part(hq.transform, radio[Mathf.Min(i, Lods - 1)], "radio", Mathf.Min(i, Lods - 1), material);
                lods[i].renderers = lods[i].renderers.Append(extra).ToArray();
            }
            group.SetLODs(lods);
            group.RecalculateBounds();
            Solid(hq.transform, "Signpost", new Vector3(-3.15f, 1.2f, -1.75f), new Vector3(0.3f, 2.4f, 0.3f));
            PrefabUtility.SaveAsPrefabAsset(hq, folder + "hq_4.prefab");
            Object.DestroyImmediate(hq);
        }

        // ---------- Знак ----------

        private static void BuildSign(Material material)
        {
            Dictionary<string, MeshFilter>[] parts = Load("Settlement");
            var root = new GameObject("Settlement");
            Group(root.transform, "Sign", parts, material, "sign").transform.localPosition = Vector3.zero;
            Group(root.transform, "Pole", parts, material, "pole").transform.localPosition = SettlementSign.PolePlace;
            Group(root.transform, SettlementSign.FlagName, parts, FlagMaterial(), "flag").transform.localPosition =
                SettlementSign.PolePlace + Vector3.up * SettlementSign.FlagTop;
            Solid(root.transform, "SignBody", new Vector3(0f, 1.5f, 0f), new Vector3(3.7f, 3f, 0.74f));
            Solid(root.transform, "PoleBody", SettlementSign.PolePlace + Vector3.up * 1.5f, new Vector3(0.7f, 3f, 0.7f));

            // Надписи краской по доскам: щит и табличка (места — из модели)
            RectTransform board = Canvas(root.transform, "Board", new Vector3(0f, 2f, -0.205f), new Vector2(1380f, 540f));
            Paint(board, "Caption", new Vector2(0f, 190f), new Vector2(1240f, 110f), 92, new Color(0.93f, 0.72f, 0.30f), UiSkin.Heavy);
            Paint(board, "Name", new Vector2(0f, -48f), new Vector2(1330f, 330f), 300, new Color(0.96f, 0.93f, 0.84f), UiSkin.Heavy);
            RectTransform plate = Canvas(root.transform, "Plate", new Vector3(0f, 1.02f, -0.165f), new Vector2(840f, 160f));
            Paint(plate, "People", new Vector2(0f, 6f), new Vector2(800f, 130f), 96, new Color(0.96f, 0.93f, 0.84f), UiSkin.Heavy);

            // Фонари над щитом горят ночью
            var lamp = new GameObject("Lamp", typeof(Light), typeof(NightLamp));
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 2.75f, -1.3f);
            var light = lamp.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.45f);
            light.range = 5.5f;
            light.intensity = 3.2f;
            light.shadows = LightShadows.None;

            PrefabUtility.SaveAsPrefabAsset(root, "Assets/_Project/Resources/" + SettlementSign.ResourcePath + ".prefab");
            Object.DestroyImmediate(root);
        }

        private static Material FlagMaterial()
        {
            string picture = Models + "SettlementFlag.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(picture);
            if (!importer.alphaIsTransparency || importer.maxTextureSize != 512)
            {
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true; // рваный край вдали не тает
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }
            string path = Models + "M_SettlementFlag.mat";
            var flag = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (flag == null)
            {
                flag = new Material(AssetDatabase.LoadAssetAtPath<Material>(FlagSample));
                AssetDatabase.CreateAsset(flag, path);
            }
            flag.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picture));
            flag.SetTexture("_BumpMap", null); // складки — в самой модели
            flag.SetFloat("_Sway", 0.2f);
            flag.SetFloat("_Exposure", 1.05f);
            EditorUtility.SetDirty(flag);
            return flag;
        }

        // ---------- Мелочи ----------

        private static Dictionary<string, MeshFilter>[] Load(string name)
        {
            var result = new Dictionary<string, MeshFilter>[Lods];
            for (int i = 0; i < Lods; i++)
            {
                string path = Models + name + "_LOD" + i + ".fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    importer.SaveAndReimport();
                }
                result[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshFilter>().ToDictionary(f => f.sharedMesh.name);
            }
            return result;
        }

        private static GameObject Group(Transform root, string name, Dictionary<string, MeshFilter>[] sources, Material material, string part)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var lods = new LOD[Lods];
            for (int i = 0; i < Lods; i++)
            {
                lods[i] = new LOD(LodHeights[i], new Renderer[] { Part(go.transform, sources[i], part, i, material) });
            }
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();
            return go;
        }

        private static MeshRenderer Part(Transform root, Dictionary<string, MeshFilter> sources, string part, int lod, Material material)
        {
            MeshFilter source = sources[part + "_L" + lod];
            var go = new GameObject(part + "_L" + lod, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.localRotation = ModelTurn * source.transform.localRotation;
            go.transform.localScale = source.transform.localScale;
            go.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static void Solid(Transform root, string name, Vector3 center, Vector3 size)
        {
            var solid = new GameObject(name, typeof(BoxCollider));
            solid.transform.SetParent(root, false);
            solid.transform.localPosition = center;
            solid.GetComponent<BoxCollider>().size = size;
        }

        /// <summary>Холст на доске, 1 единица — 2 мм. Лицом, как и знак, в −Z.</summary>
        private static RectTransform Canvas(Transform root, string name, Vector3 place, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(root, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one * 0.002f;
            rect.localPosition = place;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            return rect;
        }

        private static void Paint(RectTransform board, string name, Vector2 at, Vector2 size, int height, Color color, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(board, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            var text = go.GetComponent<Text>();
            text.font = font;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 30;
            text.resizeTextMaxSize = height;
            text.raycastTarget = false;
        }
    }
}
