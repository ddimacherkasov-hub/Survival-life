using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Ада Марш, старшая «Причала» (<see cref="SurvivalLife.Raid.RoofCamp"/>). Модель и скелет — Meshy: Art/Models/Characters/ada_marsh.fbx,
    /// движения отдельно: Art/Animations/Ada/Ada_Talk.fbx (Humanoid), стоит она на спокойном куске того же файла (Ada_Calm). Скин и аниматор ставит Setup Ada.
    /// </summary>
    public static class AdaModel
    {
        public const string Id = "ada_marsh";
        private const string CalmName = "Ada_Calm";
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
            if (skin == null)
            {
                return;
            }
            if (skin.controller is AnimatorController ready)
            {
                Stand(System.Array.Find(ready.layers[0].stateMachine.states, s => s.state.name == "Locomotion").state);
                EditorUtility.SetDirty(ready);
                AssetDatabase.SaveAssets();
                return;
            }
            skin.kind = SkinKind.Human;
            skin.height = 2.15f; // как Нора и другие женщины лагеря
            skin.yawOffset = 180f; // движения Meshy смотрят назад
            skin.runSpeed = 2.2f;
            skin.silhouetteBias = 2.2f;
            skin.controller = Build(Clip("Ada_Talk"));
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
        }

        private static AnimationClip Clip(string name)
        {
            string path = Clips + name + ".fbx";
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__") && clip.name != CalmName)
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

        /// <summary>
        /// Покой: руки опущены, чуть покачивается. Это конец клипа разговора, пущенный медленно; прежний Ada_Idle — боевая стойка,
        /// в ней она озиралась и крутилась всем телом.
        /// </summary>
        private static void Stand(AnimatorState state)
        {
            string path = Clips + "Ada_Talk.fbx";
            AnimationClip calm = Find(path, CalmName);
            if (calm == null)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                ModelImporterClipAnimation whole = importer.clipAnimations[0];
                var part = new ModelImporterClipAnimation // новый, а не копия: у копии тот же внутренний номер, и кусок теряется
                {
                    name = CalmName, takeName = whole.takeName, firstFrame = 78f, lastFrame = 117f, loopTime = true, loopPose = true,
                    lockRootRotation = true, keepOriginalOrientation = true, lockRootHeightY = true, keepOriginalPositionY = true,
                    lockRootPositionXZ = true, keepOriginalPositionXZ = true,
                };
                importer.clipAnimations = new[] { whole, part };
                importer.SaveAndReimport();
                calm = Find(path, CalmName);
            }
            state.motion = calm != null ? calm : throw new System.IO.FileNotFoundException("Нет куска " + CalmName + " в " + path);
            state.speed = 0.3f;
        }

        private static AnimationClip Find(string path, string name)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && clip.name == name)
                {
                    return clip;
                }
            }
            return null;
        }

        /// <summary>Стоит; пока говорит (флаг Talk) — разводит руками.</summary>
        private static AnimatorController Build(AnimationClip talk)
        {
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Talk", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine body = controller.layers[0].stateMachine;
            AnimatorState stand = body.AddState("Locomotion"), speak = body.AddState("Talk");
            Stand(stand);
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
