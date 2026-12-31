using System.IO;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Настройки импорта 3D-моделей и анимаций — сами, при первом импорте файла (ручные правки потом не затираются):
    /// • Art/Models/** — FBX: оси и масштаб (Bake Axis Conversion), без камер и света, материалы через URP;
    ///   Characters/ — скелет Humanoid (не люди — Generic с клипами в том же файле, <see cref="CreatureModels"/>;
    ///   боссы со своими анимациями — Humanoid с клипами в том же файле, <see cref="BossModels"/>);
    ///   Wear/ — вещи жителей на их скелете; Weapons/, Props/ — без скелета и анимаций.
    /// • Art/Animations/** — Humanoid, клипы на месте (корень не уезжает), Idle/Walk/Run/Aim — по кругу.
    /// • Текстуры персонажей до 2048, детализация по пресету графики. Остальные до 1024
    ///   (оружие и пропы на телефоне до 512), карты металла/шероховатости/AO — линейные.
    /// </summary>
    public class ModelImportRules : AssetPostprocessor
    {
        public const string ModelsRoot = "Assets/_Project/Art/Models/";
        public const string CharactersFolder = ModelsRoot + "Characters";
        public const string WeaponsFolder = ModelsRoot + "Weapons";
        public const string PropsFolder = ModelsRoot + "Props";
        public const string WearFolder = ModelsRoot + "Wear";
        public const string AnimationsRoot = "Assets/_Project/Art/Animations/";

        private void OnPreprocessModel()
        {
            bool character = assetPath.StartsWith(CharactersFolder + "/");
            bool animation = assetPath.StartsWith(AnimationsRoot);
            if (!animation && !assetPath.StartsWith(ModelsRoot))
            {
                return;
            }
            var importer = (ModelImporter)assetImporter;
            if (!importer.importSettingsMissing)
            {
                return; // уже настроен (в .meta) — не трогаем
            }

            importer.bakeAxisConversion = true;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Low;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            if (assetPath.StartsWith(WearFolder + "/"))
            {
                // Вещи жителей: скелет как у самих жителей (Generic), материалы — свои (Wardrobe)
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                importer.importAnimation = false;
                importer.optimizeGameObjects = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
            }
            else if (character && CreatureModels.IsCreaturePath(assetPath))
            {
                CreatureModels.ConfigureModel(importer);
            }
            else if (character && BossModels.IsBossPath(assetPath))
            {
                BossModels.ConfigureModel(importer); // Humanoid со своими клипами в том же файле
            }
            else if (character || animation)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = animation; // анимации — только из Art/Animations
            }
            else
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
            }
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (assetPath.EndsWith(FerryFists.Model))
            {
                FerryFists.Add(root);
            }
            if (assetPath.EndsWith(ChiefFists.Model))
            {
                ChiefFists.Close(root);
            }
        }

        /// <summary>Материалы моделей — сразу в комикс-стиль (Toon), с той же текстурой и нормалями.</summary>
        private void OnPostprocessMaterial(Material material)
        {
            if (assetPath.StartsWith(ModelsRoot))
            {
                ComicStyleMenu.ToToon(material, Shader.Find(ComicStyleMenu.ToonShaderName));
            }
        }

        private void OnPreprocessAnimation()
        {
            var importer = (ModelImporter)assetImporter;
            if (CreatureModels.IsCreaturePath(assetPath))
            {
                if (importer.importSettingsMissing)
                {
                    importer.clipAnimations = CreatureModels.ConfigureClips(importer.defaultClipAnimations);
                }
                return;
            }
            if (BossModels.IsBossPath(assetPath))
            {
                if (importer.importSettingsMissing)
                {
                    importer.clipAnimations = BossModels.ConfigureClips(Path.GetFileNameWithoutExtension(assetPath),
                        importer.defaultClipAnimations);
                }
                return;
            }
            if (!assetPath.StartsWith(AnimationsRoot))
            {
                return;
            }
            if (!importer.importSettingsMissing)
            {
                return;
            }
            bool loop = ModelsMenu.IsLoopRole(ModelsMenu.RoleOf(Path.GetFileNameWithoutExtension(assetPath)));
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].loopTime = loop;
                // На месте: двигают NavMesh и контроллер, а не анимация. Высота — как в клипе (смерть падает на землю)
                clips[i].lockRootRotation = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].lockRootHeightY = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].lockRootPositionXZ = true;
                clips[i].keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ModelsRoot))
            {
                return;
            }
            var importer = (TextureImporter)assetImporter;
            if (!importer.importSettingsMissing)
            {
                return;
            }
            string name = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (name.Contains("normal") || name.Contains("nrm") || name.EndsWith("_n"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (name.Contains("metal") || name.Contains("rough") || name.Contains("occlusion") ||
                     name.EndsWith("_ao") || name.Contains("mask"))
            {
                importer.sRGBTexture = false;
            }

            bool small = assetPath.StartsWith(WeaponsFolder + "/") || assetPath.StartsWith(PropsFolder + "/");
            bool character = assetPath.StartsWith(CharactersFolder + "/") || assetPath.StartsWith(WearFolder + "/");
            importer.maxTextureSize = character ? 2048 : 1024;
            if (character)
            {
                importer.mipmapEnabled = true;
                importer.mipmapLimitGroupName = SurvivalLife.Core.GameSettings.CharacterTextures;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            foreach (string platform in new[] { "Android", "iPhone" })
            {
                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
                settings.overridden = true;
                settings.maxTextureSize = small ? 512 : importer.maxTextureSize;
                settings.format = TextureImporterFormat.ASTC_6x6;
                importer.SetPlatformTextureSettings(settings);
            }
        }
    }
}
