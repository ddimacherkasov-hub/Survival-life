using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Меню Survival Life → Interface → Setup Skin: настройки импорта карты износа и логотипа, материалы плашек и экранных кнопок.
    /// Запускать после замены картинок в Resources/UI/Skin. Как это рисуется — Docs/02_Design/Interface.md.
    /// </summary>
    public static class UiSkinMenu
    {
        private const string Folder = "Assets/_Project/Resources/UI/Skin/";

        [MenuItem("Survival Life/Interface/Setup Skin")]
        public static void Setup()
        {
            var wear = (TextureImporter)AssetImporter.GetAtPath(Folder + "UiWear.png");
            wear.textureType = TextureImporterType.Default;
            wear.sRGBTexture = false; // четыре карты в каналах, не цвет
            wear.alphaIsTransparency = false;
            wear.wrapMode = TextureWrapMode.Repeat;
            wear.mipmapEnabled = true;
            wear.ignoreMipmapLimit = true;
            wear.textureCompression = TextureImporterCompression.CompressedHQ;
            wear.SaveAndReimport();

            if (AssetImporter.GetAtPath(Folder + "Logo.png") is TextureImporter logo)
            {
                logo.textureType = TextureImporterType.Sprite;
                logo.spriteImportMode = SpriteImportMode.Single;
                logo.alphaIsTransparency = true;
                logo.mipmapEnabled = true;
                logo.ignoreMipmapLimit = true;
                logo.npotScale = TextureImporterNPOTScale.None;
                logo.maxTextureSize = 2048;
                logo.textureCompression = TextureImporterCompression.CompressedHQ;
                logo.SaveAndReimport();
            }

            SetupMaterial("UiPlate");
            SetupMaterial("UiControls");
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Вид интерфейса настроен: " + Folder);
        }

        private static void SetupMaterial(string name)
        {
            string path = Folder + name + ".mat";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + name + ".shader");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_Wear", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "UiWear.png"));
            EditorUtility.SetDirty(material);
        }
    }
}
