using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ада Марш, старшая «Причала» (<see cref="SurvivalLife.Raid.RoofCamp"/>). Модель и скелет — Meshy: Art/Models/Characters/ada_marsh.fbx,
    /// движения отдельно: Art/Animations/Ada/Ada_Idle.fbx и Ada_Talk.fbx (Humanoid). Скин и аниматор ставит Setup Ada.
    /// </summary>
    public static class AdaModel
    {
        public const string Id = "ada_marsh";
        private const string Clips = ModelImportRules.AnimationsRoot + "Ada/";
        private const string SkinPath = "Assets/_Project/Data/Skins/Skin_ada_marsh.asset", ControllerPath = "Assets/_Project/Data/Skins/AC_AdaMarsh.controller";
        private const string Skin = ModelImportRules.CharactersFolder + "/Textures/ada_marsh/ada_marsh_baseColor.png";

        [MenuItem("Survival Life/Models/Setup Ada")]
        public static void Setup()
        {
            if (AssetImporter.GetAtPath(Skin) is TextureImporter importer && !importer.GetPlatformTextureSettings("Android").overridden)
            {
                importer.maxTextureSize = 1024;
                foreach (string platform in new[] { "Android", "iPhone" })
                {
                    TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
                    settings.overridden = true;
                    settings.maxTextureSize = 1024;
                    settings.format = TextureImporterFormat.ASTC_6x6;
                    importer.SetPlatformTextureSettings(settings);
                }
                importer.SaveAndReimport();
            }
            if (AssetDatabase.LoadAssetAtPath<CharacterSkin>(SkinPath) == null)
            {
                ModelsMenu.SetupSkins();
            }
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(SkinPath);
            if (skin == null || skin.controller != null)
            {
                return;
            }
            skin.kind = SkinKind.Human;
            skin.height = 2.15f; // как Нора и другие женщины лагеря
            skin.yawOffset = 180f; // движения Meshy смотрят назад
            skin.runSpeed = 2.2f;
            skin.silhouetteBias = 2.2f;
            skin.controller = Build(Clip("Ada_Idle"), Clip("Ada_Talk"));
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
        }

        private static AnimationClip Clip(string name)
        {
            string path = Clips + name + ".fbx";
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    if (!clip.isLooping && AssetImporter.GetAtPath(path) is ModelImporter importer)
                    {
                        ModelImporterClipAnimation[] all = importer.clipAnimations;
                        foreach (ModelImporterClipAnimation one in all)
                        {
                            one.loopTime = true;
                        }
                        importer.clipAnimations = all;
                        importer.SaveAndReimport();
                        return Clip(name);
                    }
                    return clip;
                }
            }
            throw new System.IO.FileNotFoundException("Нет движения " + path);
        }

        /// <summary>Стоит; пока говорит (флаг Talk) — разводит руками.</summary>
        private static AnimatorController Build(AnimationClip idle, AnimationClip talk)
        {
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Talk", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine body = controller.layers[0].stateMachine;
            AnimatorState stand = body.AddState("Locomotion"), speak = body.AddState("Talk");
            stand.motion = idle;
            speak.motion = talk;
            body.defaultState = stand;
            foreach (var (from, to, mode) in new[] { (stand, speak, AnimatorConditionMode.If), (speak, stand, AnimatorConditionMode.IfNot) })
            {
                AnimatorStateTransition way = from.AddTransition(to);
                way.AddCondition(mode, 0f, "Talk");
                way.hasExitTime = false;
                way.duration = 0.35f;
            }
            return controller;
        }
    }
}
