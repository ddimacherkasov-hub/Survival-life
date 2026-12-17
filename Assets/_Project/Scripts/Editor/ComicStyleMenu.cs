using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Стиль графической новеллы (комикс): мультяшный свет <c>SurvivalLife/Toon</c> на материалах и контуры «тушью»
    /// экранным проходом <c>SurvivalLife/ComicOutline</c> во всех рендерерах URP (ПК и телефон).
    /// • Setup Comic Style — поставить всё (повторный запуск ничего не дублирует, новые материалы тоже переводит);
    /// • Revert to URP Lit — вернуть материалы на обычный URP/Lit и убрать контуры.
    /// Материалы эффектов (частицы) и UI не трогаются.
    /// </summary>
    public static class ComicStyleMenu
    {
        public const string ToonShaderName = "SurvivalLife/Toon";
        private const string OutlineShaderName = "SurvivalLife/ComicOutline";
        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private const string OutlineMaterialPath = "Assets/_Project/Art/Shaders/M_ComicOutline.mat";
        private const string OutlineFeatureName = "ComicOutline";

        private static string[] MaterialFolders => new[] { "Assets/_Project/Art/Materials", "Assets/_Project/Art/Models" };

        [MenuItem("Survival Life/Graphics/Setup Comic Style")]
        public static void Setup()
        {
            Shader toon = Shader.Find(ToonShaderName);
            Shader outline = Shader.Find(OutlineShaderName);
            if (toon == null || outline == null)
            {
                Debug.LogError("[Survival Life] Нет шейдеров SurvivalLife/Toon или ComicOutline — дождись компиляции и проверь консоль.");
                return;
            }

            int converted = 0;
            foreach (Material material in ProjectMaterials())
            {
                if (IsLit(material.shader) && ToToon(material, toon))
                {
                    converted++;
                }
            }

            var outlineMaterial = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
            if (outlineMaterial == null)
            {
                outlineMaterial = new Material(outline);
                AssetDatabase.CreateAsset(outlineMaterial, OutlineMaterialPath);
            }

            var renderers = new List<string>();
            foreach (UniversalRendererData data in LoadAll<UniversalRendererData>())
            {
                if (AddOutline(data, outlineMaterial))
                {
                    renderers.Add(data.name);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Комикс-стиль: материалов переведено на Toon — " + converted +
                      ", контуры добавлены в рендереры: " + (renderers.Count > 0 ? string.Join(", ", renderers) : "уже были") +
                      ". Толщина/цвет линий — Art/Shaders/M_ComicOutline.mat. Вернуть как было — Graphics → Revert to URP Lit.");
        }

        [MenuItem("Survival Life/Graphics/Revert to URP Lit")]
        public static void Revert()
        {
            Shader lit = Shader.Find(LitShaderName);
            int reverted = 0;
            foreach (Material material in ProjectMaterials())
            {
                if (material.shader != null && material.shader.name == ToonShaderName && lit != null)
                {
                    Texture baseMap = material.GetTexture("_BaseMap");
                    Color color = material.GetColor("_BaseColor");
                    Texture normal = material.GetTexture("_BumpMap");
                    material.shader = lit;
                    material.SetTexture("_BaseMap", baseMap);
                    material.SetColor("_BaseColor", color);
                    material.SetTexture("_BumpMap", normal);
                    EditorUtility.SetDirty(material);
                    reverted++;
                }
            }
            int removed = 0;
            foreach (UniversalRendererData data in LoadAll<UniversalRendererData>())
            {
                removed += RemoveOutline(data);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Обычный URP: материалов — " + reverted + ", контуров убрано — " + removed + ".");
        }

        /// <summary>Перевести материал на Toon с сохранением текстуры, цвета и карты нормалей.</summary>
        public static bool ToToon(Material material, Shader toon)
        {
            if (material == null || toon == null || material.shader == toon)
            {
                return false;
            }
            Texture baseMap = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap")
                : material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
            Vector2 scale = material.HasProperty("_BaseMap") ? material.GetTextureScale("_BaseMap") : Vector2.one;
            Vector2 offset = material.HasProperty("_BaseMap") ? material.GetTextureOffset("_BaseMap") : Vector2.zero;
            Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                : material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
            Texture normal = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;

            material.shader = toon;
            material.SetTexture("_BaseMap", baseMap);
            material.SetTextureScale("_BaseMap", scale);
            material.SetTextureOffset("_BaseMap", offset);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BumpMap", normal);
            if (normal != null)
            {
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.DisableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(material);
            return true;
        }

        private static bool IsLit(Shader shader) =>
            shader != null && (shader.name == LitShaderName || shader.name == "Universal Render Pipeline/Simple Lit" ||
                               shader.name == "Universal Render Pipeline/Baked Lit" || shader.name == "Standard");

        private static IEnumerable<Material> ProjectMaterials()
        {
            foreach (string folder in MaterialFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    continue;
                }
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".mat"))
                    {
                        continue; // встроенные в FBX — переводит ModelImportRules при импорте
                    }
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material != null)
                    {
                        yield return material;
                    }
                }
            }
        }

        private static bool HasOutline(UniversalRendererData data)
        {
            foreach (ScriptableRendererFeature feature in data.rendererFeatures)
            {
                if (feature != null && feature.name == OutlineFeatureName)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool AddOutline(UniversalRendererData data, Material material)
        {
            if (HasOutline(data))
            {
                return false;
            }
            var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            feature.name = OutlineFeatureName;
            feature.passMaterial = material;
            feature.passIndex = 0;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
            feature.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
            feature.fetchColorBuffer = true;
            AssetDatabase.AddObjectToAsset(feature, data);

            // Как делает инспектор рендерера: список фич + карта их id в файле
            var so = new SerializedObject(data);
            SerializedProperty features = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            if (map != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId))
            {
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(data);
            return true;
        }

        private static int RemoveOutline(UniversalRendererData data)
        {
            var so = new SerializedObject(data);
            SerializedProperty features = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            int removed = 0;
            for (int i = features.arraySize - 1; i >= 0; i--)
            {
                Object feature = features.GetArrayElementAtIndex(i).objectReferenceValue;
                if (feature == null || feature.name != OutlineFeatureName)
                {
                    continue;
                }
                features.GetArrayElementAtIndex(i).objectReferenceValue = null;
                features.DeleteArrayElementAtIndex(i);
                if (map != null && i < map.arraySize)
                {
                    map.DeleteArrayElementAtIndex(i);
                }
                Object.DestroyImmediate(feature, true);
                removed++;
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(data);
            return removed;
        }

        private static List<T> LoadAll<T>() where T : Object
        {
            var list = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null)
                {
                    list.Add(asset);
                }
            }
            return list;
        }
    }
}
