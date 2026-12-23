using System.Collections.Generic;
using System.IO;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.Animations;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Не люди: модели Art/Models/Characters/&lt;id&gt;.fbx со своим скелетом (Generic, не Humanoid) и своими клипами
    /// внутри того же FBX (дубли «Armature|Larva_Idle» → клип Larva_Idle). Для них Setup Skins собирает свой
    /// аниматор (Data/Skins/AC_&lt;Имя&gt;.controller) и ставит в скин рост и скорость клипа ползания.
    /// Есть <see cref="Creature.Actions"/> — вместо атак по умолчанию свои действия, как у <see cref="BossModels"/> (триггер = окончание
    /// имени клипа, скорость — «&lt;имя&gt;Rate», пик клипа на 1 с).
    /// Сейчас: larva — Личинка, boss_matriarch — Матка, boss_ringmaster — Конферансье: человек, но с палочкой, челюстью и
    /// фалдами на своих костях (Docs/02_Design/Models_Plan.md).
    /// </summary>
    [NoAutoStaticsCleanup] // только таблица настроек, между запусками не меняется
    public static class CreatureModels
    {
        public const string LarvaId = "larva";
        public const string MatriarchId = "boss_matriarch";
        public const string RingmasterId = "boss_ringmaster";
        private const string SkinsFolder = "Assets/_Project/Data/Skins";

        private struct Creature
        {
            public float Height;        // рост при размере 1
            public float RunSpeed;      // скорость (при размере 1), на которой клип ползания идёт быстрее всего
            public string Controller;   // имя аниматора в Data/Skins
            public float CrawlAt;       // Speed, на которой клип ползания идёт в своём темпе
            public float FastCrawl;     // во сколько раз быстрее он идёт на Speed 1
            public bool Stands;         // не ходит: клипа ползания нет
            public string[] Actions;    // свои действия (CharacterVisual.Action)
            public string[] KeepParts;  // «кубики», которые остаются видны поверх модели
        }

        private static readonly Dictionary<string, Creature> Defaults = new Dictionary<string, Creature>
        {
            // Размер 0.55: 0.55 м в высоту, ~1.5 м в длину. Бродит 2 м/с (Speed 0.36 — клип в своём темпе),
            // догоняет 5.5 м/с (Speed 1 — тот же клип в 2.4 раза быстрее)
            [LarvaId] = new Creature { Height = 1f, RunSpeed = 10f, Controller = "AC_Larva", CrawlAt = 0.36f, FastCrawl = 2.4f },
            // Размер 2.8: 2.9 м в высоту, 6.7 м в длину. Ползёт 1.4 м/с (Speed 0.741 — клип в своём темпе), в ярости 1.89 (Speed 1)
            [MatriarchId] = new Creature { Height = 1.032f, RunSpeed = 0.675f, Controller = "AC_Matriarch", CrawlAt = 0.741f, FastCrawl = 1.35f },
            // Размер 1.5: 3.6 м вместе с цилиндром (капсула 3.3 м). Не ходит — прыгает между сценами. Пятно-тень отличает его
            // от двойников, поэтому остаётся.
            [RingmasterId] = new Creature
            {
                Height = 2.4f, RunSpeed = 10f, Controller = "AC_BossRingmaster", Stands = true,
                Actions = new[] { "Vanish", "Appear", "Throw", "Conduct", "Strike", "Sweep" },
                KeepParts = new[] { "Shadow" },
            },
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

        /// <summary>
        /// Модель уже лежала в проекте с другими настройками (или в FBX сменились дубли) — перевести на Generic
        /// и заново разложить клипы.
        /// </summary>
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
            var takes = new HashSet<string>();
            foreach (ModelImporterClipAnimation clip in importer.defaultClipAnimations)
            {
                takes.Add(clip.takeName);
            }
            bool ok = importer.clipAnimations.Length == takes.Count;
            foreach (ModelImporterClipAnimation clip in importer.clipAnimations)
            {
                ok &= clip.name.IndexOf('|') < 0 && takes.Contains(clip.takeName);
            }
            if (!ok)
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
            Creature c = Defaults[id.ToLowerInvariant()];
            if (created)
            {
                skin.kind = SkinKind.Zombie;
                skin.height = c.Height;
                skin.runSpeed = c.RunSpeed;
                skin.fitStandingMesh = true;
            }
            var keep = new List<string>(skin.keepParts ?? new string[0]);
            foreach (string part in c.KeepParts ?? new string[0])
            {
                if (!keep.Contains(part)) keep.Add(part);
            }
            skin.keepParts = keep.ToArray();
            EnsureImport(modelPath);
            string path = SkinsFolder + "/" + c.Controller + ".controller";
            var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
            skin.controller = existing != null && !rebuild ? existing : BuildController(modelPath, path, c, report);
        }

        /// <summary>
        /// Аниматор (Generic) из клипов модели — по окончанию имени. Параметры — как у <see cref="CharacterVisual"/>:
        /// Speed (покой → ползание), Attack (*_Bite / *_Spit / *_Attack), Throw (*_Lob), Scream + ScreamRate (*_Burst, пик
        /// клипа на 1 с), Birth (*_Birth — роды Матки), Hit (*_Hit — добавочный слой, не сбивает атаки), Dead (*_Death). Обязательны Idle, Crawl, Death.
        /// </summary>
        private static RuntimeAnimatorController BuildController(string modelPath, string controllerPath, Creature c,
            List<string> report)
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
            foreach (string role in c.Stands ? new[] { "idle", "death" } : new[] { "idle", "crawl", "death" })
            {
                if (!clips.ContainsKey(role))
                {
                    report.Add("! " + Path.GetFileName(modelPath) + " — нет клипа *_" + role + " (аниматор не собран)");
                    return AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
                }
            }
            AnimationClip Clip(params string[] roles)
            {
                foreach (string role in roles)
                {
                    if (clips.TryGetValue(role, out AnimationClip clip)) return clip;
                }
                return null;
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
            if (!c.Stands)
            {
                tree.AddChild(clips["crawl"], c.CrawlAt);
            }
            if (!c.Stands && c.FastCrawl > 1f && c.CrawlAt < 1f)
            {
                tree.AddChild(clips["crawl"], 1f);
                ChildMotion[] children = tree.children;
                children[2].timeScale = c.FastCrawl; // догоняет — тот же клип быстрее
                tree.children = children;
            }
            body.defaultState = locomotion;

            foreach (string action in c.Actions ?? new string[0])
            {
                if (!clips.TryGetValue(action.ToLowerInvariant(), out AnimationClip clip))
                {
                    report.Add("! " + Path.GetFileName(modelPath) + " — нет клипа *_" + action);
                    continue;
                }
                AnimatorState state = AddAction(controller, body, locomotion, action, clip, action);
                controller.AddParameter(new AnimatorControllerParameter
                    { name = action + "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                state.speedParameter = action + "Rate";
                state.speedParameterActive = true;
            }

            bool ownActions = c.Actions != null;
            if (!ownActions && Clip("bite", "spit", "attack") is AnimationClip attack)
            {
                AddAction(controller, body, locomotion, attack.name.Substring(attack.name.LastIndexOf('_') + 1), attack, "Attack");
            }
            if (!ownActions && Clip("lob", "throw") is AnimationClip lob)
            {
                AddAction(controller, body, locomotion, "Lob", lob, "Throw");
            }
            if (!ownActions && Clip("burst", "scream") is AnimationClip burstClip)
            {
                AnimatorState burst = AddAction(controller, body, locomotion, "Burst", burstClip, "Scream");
                controller.AddParameter(new AnimatorControllerParameter
                    { name = "ScreamRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                burst.speedParameter = "ScreamRate";
                burst.speedParameterActive = true;
            }

            if (Clip("birth") is AnimationClip birthClip)
            {
                AddAction(controller, body, locomotion, "Birth", birthClip, "Birth"); // Visual.Action("Birth")
            }

            AnimatorState death = body.AddState("Death");
            death.motion = clips["death"];
            AnimatorStateTransition toDeath = body.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            toDeath.duration = 0.15f;
            toDeath.canTransitionToSelf = false;

            // Попадание — добавочный слой поверх всего: тело вздрагивает, а атака идёт дальше
            if (Clip("hit") is AnimationClip hitClip)
            {
                controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
                controller.AddLayer("Hit");
                AnimatorControllerLayer[] layers = controller.layers;
                layers[1].blendingMode = AnimatorLayerBlendingMode.Additive;
                layers[1].defaultWeight = 1f;
                controller.layers = layers;
                AnimatorStateMachine hitMachine = controller.layers[1].stateMachine;
                AnimatorState rest = hitMachine.AddState("Rest"); // не «Empty»: CharacterVisual не гасит этот слой
                hitMachine.defaultState = rest;
                AnimatorState hit = hitMachine.AddState("Hit");
                hit.motion = hitClip;
                AnimatorStateTransition hitIn = rest.AddTransition(hit);
                hitIn.AddCondition(AnimatorConditionMode.If, 0f, "Hit");
                hitIn.duration = 0.03f;
                hitIn.hasExitTime = false;
                AnimatorStateTransition hitOut = hit.AddTransition(rest);
                hitOut.hasExitTime = true;
                hitOut.exitTime = 0.9f;
                hitOut.duration = 0.05f;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            report.Add("  аниматор " + controllerPath);
            return controller;
        }

        private static AnimatorState AddAction(AnimatorController controller, AnimatorStateMachine machine,
            AnimatorState back, string name, AnimationClip clip, string trigger)
        {
            controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
            AnimatorState state = machine.AddState(name);
            state.motion = clip;
            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            enter.duration = 0.08f;
            enter.canTransitionToSelf = false;
            AnimatorStateTransition exit = state.AddTransition(back);
            exit.hasExitTime = true;
            exit.exitTime = 0.85f;
            exit.duration = 0.12f;
            return state;
        }
    }
}
