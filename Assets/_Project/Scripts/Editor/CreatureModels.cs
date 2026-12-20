using System.Collections.Generic;
using System.IO;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Не люди: модели Art/Models/Characters/&lt;id&gt;.fbx со своим скелетом (Generic, не Humanoid) и своими клипами
    /// внутри того же FBX (дубли «Armature|Matriarch_Idle» → клип Matriarch_Idle). Для них Setup Skins собирает свой
    /// аниматор (Data/Skins/AC_&lt;Имя&gt;.controller) и ставит в скин рост и скорость клипа ползания.
    /// Сейчас: boss_matriarch — Матка (Docs/02_Design/Models_Plan.md).
    /// </summary>
    public static class CreatureModels
    {
        public const string MatriarchId = "boss_matriarch";
        private const string SkinsFolder = "Assets/_Project/Data/Skins";

        /// <summary>Рост при размере 1 (×2.8 у Матки → 2.5 м, длина ~7 м — как её капсула) и скорость клипа ползания.</summary>
        private static readonly Dictionary<string, (float height, float runSpeed, string controller)> Defaults =
            new Dictionary<string, (float, float, string)>
            {
                // Ползёт 1.4 м/с (chaseSpeed) при размере 2.8: Speed = 1.4 / (0.5 × 2.8) = 1 — клип ползания целиком
                [MatriarchId] = (0.9f, 0.5f, "AC_BossMatriarch"),
            };

        public static bool IsCreature(string id) => id != null && Defaults.ContainsKey(id.ToLowerInvariant());

        public static bool IsCreaturePath(string assetPath) =>
            assetPath.StartsWith(ModelImportRules.CharactersFolder + "/") &&
            IsCreature(Path.GetFileNameWithoutExtension(assetPath));

        /// <summary>Импорт: свой скелет (Generic) и клипы из файла.</summary>
        public static void ConfigureModel(ModelImporter importer)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
        }

        /// <summary>Клипы: имя без «Armature|», покой и ползание — по кругу.</summary>
        public static ModelImporterClipAnimation[] ConfigureClips(ModelImporterClipAnimation[] clips)
        {
            foreach (ModelImporterClipAnimation clip in clips)
            {
                int bar = clip.name.LastIndexOf('|');
                if (bar >= 0)
                {
                    clip.name = clip.name.Substring(bar + 1);
                }
                string lower = clip.name.ToLowerInvariant();
                clip.loopTime = lower.Contains("idle") || lower.Contains("crawl");
            }
            return clips;
        }

        /// <summary>Модель уже лежала в проекте с другими настройками — перевести на Generic и клипы из файла.</summary>
        public static void EnsureImport(string modelPath)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer))
            {
                return;
            }
            if (importer.animationType != ModelImporterAnimationType.Generic || !importer.importAnimation)
            {
                ConfigureModel(importer);
                importer.SaveAndReimport();
            }
            bool named = importer.clipAnimations.Length > 0;
            foreach (ModelImporterClipAnimation clip in importer.clipAnimations)
            {
                named &= clip.name.IndexOf('|') < 0;
            }
            if (!named)
            {
                importer.clipAnimations = ConfigureClips(importer.defaultClipAnimations);
                importer.SaveAndReimport();
            }
        }

        /// <summary>
        /// Рост и скорость — только новому скину. Аниматор: Setup Skins собирает, если его ещё нет;
        /// Build Animators (rebuild) — пересобирает (после новых клипов в FBX).
        /// </summary>
        public static void SetupSkin(CharacterSkin skin, string id, string modelPath, bool created, List<string> report,
            bool rebuild = false)
        {
            id = id.ToLowerInvariant();
            (float height, float runSpeed, string controllerName) = Defaults[id];
            if (created)
            {
                skin.kind = SkinKind.Zombie;
                skin.height = height;
                skin.runSpeed = runSpeed;
                skin.fitStandingMesh = true;
            }
            EnsureImport(modelPath);
            string path = SkinsFolder + "/" + controllerName + ".controller";
            var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
            skin.controller = existing != null && !rebuild ? existing : BuildController(modelPath, path, report);
        }

        /// <summary>
        /// Аниматор Матки (Generic). Параметры — как у <see cref="CharacterVisual"/>: Speed (покой → ползание),
        /// Attack — плевок, Throw — сгустки на лужи, Scream + ScreamRate — выброс (пик клипа на 1 с, скорость = 1 / замах),
        /// Hit — вздрагивание отдельным добавочным слоем (не сбивает атаки), Dead — смерть.
        /// </summary>
        public static RuntimeAnimatorController BuildController(string modelPath, string controllerPath, List<string> report)
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    int cut = clip.name.LastIndexOf('_');
                    clips[(cut >= 0 ? clip.name.Substring(cut + 1) : clip.name).ToLowerInvariant()] = clip;
                }
            }
            string[] need = { "idle", "crawl", "spit", "lob", "burst", "hit", "death" };
            foreach (string role in need)
            {
                if (!clips.ContainsKey(role))
                {
                    report.Add("! " + Path.GetFileName(modelPath) + " — нет клипа *_" + role + " (аниматор не собран)");
                    return AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
                }
            }

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller != null)
            {
                // Пересобираем на месте — guid (и ссылка из скина) не меняется
                foreach (AnimatorControllerParameter p in controller.parameters)
                {
                    controller.RemoveParameter(p);
                }
                while (controller.layers.Length > 0)
                {
                    controller.RemoveLayer(0);
                }
                foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(controllerPath))
                {
                    if (sub != controller && !(sub is AnimatorController))
                    {
                        Object.DestroyImmediate(sub, true);
                    }
                }
            }
            else
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.RemoveLayer(0);
            }
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Scream", AnimatorControllerParameterType.Trigger);
            controller.AddParameter(new AnimatorControllerParameter
                { name = "ScreamRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            controller.AddLayer("Base Layer");
            AnimatorControllerLayer[] baseLayers = controller.layers;
            baseLayers[0].defaultWeight = 1f;
            controller.layers = baseLayers;
            AnimatorStateMachine body = controller.layers[0].stateMachine;
            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(clips["idle"], 0f);
            tree.AddChild(clips["crawl"], 1f);
            body.defaultState = locomotion;

            AddAction(body, locomotion, "Spit", clips["spit"], "Attack");
            AddAction(body, locomotion, "Lob", clips["lob"], "Throw");
            AnimatorState burst = AddAction(body, locomotion, "Burst", clips["burst"], "Scream");
            burst.speedParameter = "ScreamRate";
            burst.speedParameterActive = true;

            AnimatorState death = body.AddState("Death");
            death.motion = clips["death"];
            AnimatorStateTransition toDeath = body.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            toDeath.duration = 0.15f;
            toDeath.canTransitionToSelf = false;

            // Попадание — добавочный слой поверх всего: тело вздрагивает, а плевок или выброс идут дальше
            controller.AddLayer("Hit");
            AnimatorControllerLayer[] layers = controller.layers;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Additive;
            layers[1].defaultWeight = 1f;
            controller.layers = layers;
            AnimatorStateMachine hitMachine = controller.layers[1].stateMachine;
            AnimatorState rest = hitMachine.AddState("Rest"); // не «Empty»: CharacterVisual не гасит этот слой
            hitMachine.defaultState = rest;
            AnimatorState hit = hitMachine.AddState("Hit");
            hit.motion = clips["hit"];
            AnimatorStateTransition hitIn = rest.AddTransition(hit);
            hitIn.AddCondition(AnimatorConditionMode.If, 0f, "Hit");
            hitIn.duration = 0.03f;
            hitIn.hasExitTime = false;
            AnimatorStateTransition hitOut = hit.AddTransition(rest);
            hitOut.hasExitTime = true;
            hitOut.exitTime = 0.9f;
            hitOut.duration = 0.05f;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            report.Add("  аниматор " + controllerPath);
            return controller;
        }

        private static AnimatorState AddAction(AnimatorStateMachine machine, AnimatorState back, string name,
            AnimationClip clip, string trigger)
        {
            AnimatorState state = machine.AddState(name);
            state.motion = clip;
            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            enter.duration = 0.1f;
            enter.canTransitionToSelf = false;
            AnimatorStateTransition exit = state.AddTransition(back);
            exit.hasExitTime = true;
            exit.exitTime = 0.85f;
            exit.duration = 0.15f;
            return state;
        }
    }
}
