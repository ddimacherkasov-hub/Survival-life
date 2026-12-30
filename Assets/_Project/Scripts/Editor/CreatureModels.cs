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
    /// фалдами на своих костях; boss_sorvanets — Сорванец: человек с оружием на своих костях и отдельным слоем для верха тела
    /// (<see cref="BuildGunman"/>); raider_shooter, raider_brawler, raider_sniper — рейдеры с оружием на своих костях
    /// (<see cref="BuildRaider"/>); grandpa, survivor_1…4 — дед и выжившие в лагере: люди с ружьём на своей кости (<see cref="BuildResident"/>); radio_operator — радистка: только стоит и ходит (Docs/02_Design/Models_Plan.md).
    /// </summary>
    [NoAutoStaticsCleanup] // только таблица настроек, между запусками не меняется
    public static class CreatureModels
    {
        public const string LarvaId = "larva";
        public const string MatriarchId = "boss_matriarch";
        public const string RingmasterId = "boss_ringmaster";
        public const string SorvanetsId = "boss_sorvanets";
        public const string GrandpaId = "grandpa";
        public const string RadioOperatorId = "radio_operator"; // без поста и сна: у неё нет таких клипов
        public const string TowerSniperId = "tower_sniper"; // с вышки не сходит: пост, прицел, выстрел и шаги на месте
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
            public float SilhouetteBias; // CharacterSkin.silhouetteBias: автомат далеко от тела
            public bool Raider;         // клипы ставит код (RaiderBody): ноги, верх тела, попадание
            public bool Resident;       // житель лагеря: покой, ходьба, пост, сон (ResidentFigure)
            public bool Post;           // снайпер на вышке (TowerSniper): пост, прицел, выстрел; ноги переступают отдельным слоем
            public bool Gunman;         // бежит в любую сторону, верх тела — отдельный слой, клипы ставит код (SorvanetsBody)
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
            // Размер 1.2: 2.7 м в высоту. RunSpeed — бег клипов: 3.8 м/с при этом размере, в ярости тот же клип в 1.35 раза быстрее
            [SorvanetsId] = new Creature { Height = 2.25f, RunSpeed = 3.8f / 1.2f, Controller = "AC_BossSorvanets", Gunman = true, SilhouetteBias = 2.2f },
            // Рост при размере 1; штурмовик и сам крупнее, и размер у него 1.1. Скорость клипов берёт RaiderBody из RaiderData
            ["raider_shooter"] = new Creature { Height = 2.35f, RunSpeed = 4.2f, Controller = "AC_RaiderShooter", Raider = true, SilhouetteBias = 2.2f },
            ["raider_brawler"] = new Creature { Height = 2.48f, RunSpeed = 4.55f, Controller = "AC_RaiderBrawler", Raider = true, SilhouetteBias = 2.2f },
            ["raider_sniper"] = new Creature { Height = 2.35f, RunSpeed = 3.79f, Controller = "AC_RaiderSniper", Raider = true, SilhouetteBias = 2.2f },
            // «Железная рота»: скелет, движения и оружие рейдеров (аниматор общий, клипов в файле нет), своя одежда и снаряжение
            ["company_shooter"] = new Creature { Height = 2.35f, RunSpeed = 4.2f, Controller = "AC_RaiderShooter", Raider = true, SilhouetteBias = 2.2f },
            ["company_brawler"] = new Creature { Height = 2.48f, RunSpeed = 4.55f, Controller = "AC_RaiderBrawler", Raider = true, SilhouetteBias = 2.2f },
            ["company_sapper"] = new Creature { Height = 2.35f, RunSpeed = 4.55f, Controller = "AC_RaiderBrawler", Raider = true, SilhouetteBias = 2.2f },
            ["company_shield"] = new Creature { Height = 2.48f, RunSpeed = 4.55f, Controller = "AC_RaiderBrawler", Raider = true, SilhouetteBias = 2.2f },
            ["company_officer"] = new Creature { Height = 2.38f, RunSpeed = 4.2f, Controller = "AC_RaiderShooter", Raider = true, SilhouetteBias = 2.2f },
            ["company_sniper"] = new Creature { Height = 2.35f, RunSpeed = 3.79f, Controller = "AC_RaiderSniper", Raider = true, SilhouetteBias = 2.2f },
            // Рост вместе со шляпой, как у Торговца. Клип ходьбы — ровно шаг жителей лагеря (CampLife.walkSpeed)
            [GrandpaId] = new Creature { Height = 2.3f, RunSpeed = 2.2f, Controller = "AC_Grandpa", Resident = true, SilhouetteBias = 2.2f },
            // Выжившие: механик, фермерша, парень в худи, медсестра (кто как выглядит — SurvivorLooks)
            ["survivor_1"] = new Creature { Height = 2.3f, RunSpeed = 2.2f, Controller = "AC_Survivor1", Resident = true, SilhouetteBias = 2.2f },
            ["survivor_2"] = new Creature { Height = 2.2f, RunSpeed = 2.2f, Controller = "AC_Survivor2", Resident = true, SilhouetteBias = 2.2f },
            ["survivor_3"] = new Creature { Height = 2.25f, RunSpeed = 2.2f, Controller = "AC_Survivor3", Resident = true, SilhouetteBias = 2.2f },
            ["survivor_4"] = new Creature { Height = 2.15f, RunSpeed = 2.2f, Controller = "AC_Survivor4", Resident = true, SilhouetteBias = 2.2f },
            // Бойцы: военный, военная, полицейский, полицейская. Ещё целятся и стреляют в ночном бою (Aim, Fire)
            ["nora_kane"] = new Creature { Height = 2.15f, RunSpeed = 2.2f, Controller = "AC_NoraKane", Resident = true, SilhouetteBias = 2.2f }, // Нора Кейн, Camp/NoraAtHome
            ["fighter_1"] = new Creature { Height = 2.35f, RunSpeed = 2.2f, Controller = "AC_Fighter1", Resident = true, SilhouetteBias = 2.2f },
            ["fighter_2"] = new Creature { Height = 2.2f, RunSpeed = 2.2f, Controller = "AC_Fighter2", Resident = true, SilhouetteBias = 2.2f },
            ["fighter_3"] = new Creature { Height = 2.32f, RunSpeed = 2.2f, Controller = "AC_Fighter3", Resident = true, SilhouetteBias = 2.2f },
            ["fighter_4"] = new Creature { Height = 2.2f, RunSpeed = 2.2f, Controller = "AC_Fighter4", Resident = true, SilhouetteBias = 2.2f },
            // Снайпер на сторожевой вышке (TowerSniper): только стоит, целится и стреляет
            [TowerSniperId] = new Creature { Height = 2.2f, RunSpeed = 2.2f, Controller = "AC_TowerSniper", Resident = true, Post = true, SilhouetteBias = 2.2f },
            [RadioOperatorId] = new Creature { Height = 2.2f, RunSpeed = 2.2f, Controller = "AC_RadioOperator", Resident = true, SilhouetteBias = 2.2f },
        };

        public static bool IsCreature(string id) => id != null && Defaults.ContainsKey(id.ToLowerInvariant());

        /// <summary>Житель лагеря (дед, выжившие, радистка): свой скин без данных зомби/рейдера.</summary>
        public static bool IsNpc(string id) => IsCreature(id) && Defaults[id.ToLowerInvariant()].Resident;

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
                clip.loopTime = lower.Contains("idle") || lower.Contains("crawl") || lower.Contains("run") ||
                                lower.EndsWith("_lounge") || lower.EndsWith("_level") || lower.EndsWith("_walk") ||
                                lower.EndsWith("_aim") || lower.EndsWith("_cover") ||
                                lower.EndsWith("_guard") || lower.EndsWith("_sleep") ||
                                lower.EndsWith("_step") || lower.EndsWith("_tied") ||
                                lower.EndsWith("_dig") || lower.EndsWith("_repair") || lower.EndsWith("_heal");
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
                skin.kind = c.Resident ? SkinKind.Human : SkinKind.Zombie;
                skin.height = c.Height;
                skin.runSpeed = c.RunSpeed;
                skin.fitStandingMesh = true;
                skin.silhouetteBias = c.SilhouetteBias;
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
            foreach (string role in c.Resident ? ResidentRoles(modelPath) : c.Raider ? RaiderClips : c.Gunman ? GunmanClips : c.Stands ? new[] { "idle", "death" } : new[] { "idle", "crawl", "death" })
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
            if (c.Gunman || c.Raider || c.Resident)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (c.Post) BuildPost(controller, clips, model);
                else if (c.Resident) BuildResident(controller, clips);
                else if (c.Raider) BuildRaider(controller, clips, model);
                else BuildGunman(controller, clips, model);
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
                report.Add("  аниматор " + controllerPath);
                return controller;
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

        private static readonly string[] ResidentClips = { "idle", "walk", "guard", "sleep" };

        private static string[] ResidentRoles(string modelPath) => Path.GetFileNameWithoutExtension(modelPath).ToLowerInvariant() switch
        {
            RadioOperatorId => new[] { "idle", "walk" },
            TowerSniperId => new[] { "guard", "aim", "fire", "step" },
            _ => ResidentClips,
        };

        /// <summary>
        /// Снайпер на вышке: пост ⇄ прицел (флаг Aim), выстрел с затвором (триггер Fire). Слой 1 — только ноги: переступает,
        /// когда поворачивается; его вес ставит <see cref="SurvivalLife.Camp.TowerSniper"/>.
        /// </summary>
        private static void BuildPost(AnimatorController controller, Dictionary<string, AnimationClip> clips, GameObject model)
        {
            controller.AddLayer("Base Layer");
            controller.AddLayer("Legs");
            AvatarMask mask = BodyMask(controller, model, "Legs", "LeftUpLeg", "RightUpLeg");
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].defaultWeight = 1f;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 0f;
            controller.layers = layers;
            AnimatorStateMachine body = controller.layers[0].stateMachine;
            AnimatorState guard = body.AddState("Guard");
            guard.motion = clips["guard"];
            body.defaultState = guard;
            AddShooting(controller, body, clips);
            controller.layers[1].stateMachine.AddState("Step").motion = clips["step"];
        }

        /// <summary>
        /// Житель лагеря: покой → ходьба по Speed; пост (Guard), сон (Sleep) и работа (Dig, Repair, Heal) держатся, пока поднят флаг
        /// (<see cref="SurvivalLife.Camp.ResidentFigure"/>).
        /// </summary>
        private static void BuildResident(AnimatorController controller, Dictionary<string, AnimationClip> clips)
        {
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddLayer("Base Layer");
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].defaultWeight = 1f;
            controller.layers = layers;
            AnimatorStateMachine body = controller.layers[0].stateMachine;
            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(clips["idle"], 0f);
            tree.AddChild(clips["walk"], 1f);
            if (clips.TryGetValue("run", out AnimationClip run))
            {
                tree.AddChild(run, RescueRunSpeed / ResidentWalkSpeed); // бежит за героем в рейде
            }
            body.defaultState = locomotion;
            if (clips.ContainsKey("tied") && clips.ContainsKey("rise") && clips.ContainsKey("death"))
            {
                AddRescue(controller, body, locomotion, clips);
            }
            foreach ((string flag, float blend) in new[] { ("Guard", 0.35f), ("Sleep", 0f), // ложится сразу: до кровати его не видно
                         ("Dig", 0.35f), ("Repair", 0.35f), ("Heal", 0.35f) }) // работа — только у моделей с такими клипами
            {
                if (!clips.ContainsKey(flag.ToLowerInvariant()))
                {
                    continue;
                }
                controller.AddParameter(flag, AnimatorControllerParameterType.Bool);
                AnimatorState state = body.AddState(flag);
                state.motion = clips[flag.ToLowerInvariant()];
                AnimatorStateTransition enter = locomotion.AddTransition(state);
                enter.AddCondition(AnimatorConditionMode.If, 0f, flag);
                enter.hasExitTime = false;
                enter.duration = blend;
                AnimatorStateTransition exit = state.AddTransition(locomotion);
                exit.AddCondition(AnimatorConditionMode.IfNot, 0f, flag);
                exit.hasExitTime = false;
                exit.duration = blend;
            }
            if (clips.ContainsKey("aim") && clips.ContainsKey("fire"))
            {
                AddShooting(controller, body, clips);
            }
        }

        private const float ResidentWalkSpeed = 2.2f; // CharacterSkin.runSpeed жителей: Speed = 1
        private const float RescueRunSpeed = 5.2f;    // RescueSpawner.moveSpeed, под неё снят клип Run

        /// <summary>Выживший в рейде: связан (Tied, пока поднят флаг), встаёт (Rise), погиб (Death, флаг Dead).</summary>
        private static void AddRescue(AnimatorController controller, AnimatorStateMachine body, AnimatorState locomotion,
            Dictionary<string, AnimationClip> clips)
        {
            controller.AddParameter("Tied", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            AnimatorState tied = body.AddState("Tied"); // сюда сажает ResidentFigure.Tie, перехода из покоя нет
            tied.motion = clips["tied"];
            AnimatorState rise = body.AddState("Rise");
            rise.motion = clips["rise"];
            AnimatorStateTransition up = tied.AddTransition(rise);
            up.AddCondition(AnimatorConditionMode.IfNot, 0f, "Tied");
            up.hasExitTime = false;
            up.duration = 0.12f;
            AnimatorStateTransition stand = rise.AddTransition(locomotion);
            stand.hasExitTime = true;
            stand.exitTime = 0.88f;
            stand.duration = 0.12f;
            AnimatorState death = body.AddState("Death");
            death.motion = clips["death"];
            AnimatorStateTransition fall = body.AddAnyStateTransition(death);
            fall.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            fall.duration = 0.12f;
            fall.canTransitionToSelf = false;
        }

        /// <summary>Боец или житель в бою: с поста вскидывает оружие (Aim, пока поднят флаг), каждый выстрел — триггер Fire.</summary>
        private static void AddShooting(AnimatorController controller, AnimatorStateMachine body, Dictionary<string, AnimationClip> clips)
        {
            controller.AddParameter("Aim", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            AnimatorState guard = System.Array.Find(body.states, s => s.state.name == "Guard").state;
            AnimatorState aim = body.AddState("Aim");
            aim.motion = clips["aim"];
            AnimatorState fire = body.AddState("Fire");
            fire.motion = clips["fire"];
            void Link(AnimatorState from, AnimatorState to, string parameter, AnimatorConditionMode mode, float blend)
            {
                AnimatorStateTransition link = from.AddTransition(to);
                link.AddCondition(mode, 0f, parameter);
                link.hasExitTime = false;
                link.duration = blend;
            }
            Link(guard, aim, "Aim", AnimatorConditionMode.If, 0.25f);
            Link(aim, fire, "Fire", AnimatorConditionMode.If, 0.02f);
            Link(fire, fire, "Fire", AnimatorConditionMode.If, 0.02f);
            Link(aim, guard, "Aim", AnimatorConditionMode.IfNot, 0.4f);
            AnimatorStateTransition back = fire.AddTransition(aim); // клип кончается той же позой, что и прицеливание
            back.hasExitTime = true;
            back.exitTime = 0.95f;
            back.duration = 0.05f;
            if (!clips.TryGetValue("load", out AnimationClip loading))
            {
                return;
            }
            // Зарядка — сразу после выстрела или между целями (триггер Load): патрон с пояса в ружьё, у автомата — смена магазина
            controller.AddParameter("Load", AnimatorControllerParameterType.Trigger);
            AnimatorState load = body.AddState("Load");
            load.motion = loading;
            controller.AddParameter(new AnimatorControllerParameter
                { name = "LoadRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            load.speedParameter = "LoadRate";
            load.speedParameterActive = true;
            Link(aim, load, "Load", AnimatorConditionMode.If, 0.03f);
            AnimatorStateTransition after = fire.AddTransition(load);
            after.AddCondition(AnimatorConditionMode.If, 0f, "Load");
            after.hasExitTime = true;
            after.exitTime = loading.length > 1f ? 0.6f : 0.95f; // смена магазина долгая: начинает её, как только прошла отдача
            after.duration = 0.03f;
            fire.transitions = new[] { fire.transitions[0], after, back }; // патрон — раньше, чем просто вернуться к прицелу
            Link(load, fire, "Fire", AnimatorConditionMode.If, 0.05f);
            Link(load, aim, "Aim", AnimatorConditionMode.IfNot, 0.1f);
            AnimatorStateTransition ready = load.AddTransition(aim);
            ready.hasExitTime = true;
            ready.exitTime = 0.95f;
            ready.duration = 0.05f;
        }

        private static readonly string[] GunmanClips =
        {
            "idle", "runforward", "runback", "runleft", "runright", "lounge", "smoke", "hurtrun", "draw", "level", "shot", "stow",
            "throw", "whistle", "burst", "hit",
        };

        /// <summary>
        /// Стрелок (Сорванец). Слой 0 — всё тело: ждёт (Lounge), бег в любую сторону по MoveX/MoveZ (Locomotion), дымовая шашка,
        /// бег раненого. Слой 1 — верх тела от Spine: обрез, граната, свист; вес и переходы ставит SorvanetsBody. Слои 2 и 3 —
        /// добавочные: отдача автомата и вздрагивание от попадания.
        /// </summary>
        private static void BuildGunman(AnimatorController controller, Dictionary<string, AnimationClip> clips, GameObject model)
        {
            foreach (string name in new[] { "Speed", "MoveX", "MoveZ" })
            {
                controller.AddParameter(name, AnimatorControllerParameterType.Float);
            }
            foreach (string name in new[] { "MoveRate", "BodyRate", "HandRate" })
            {
                controller.AddParameter(new AnimatorControllerParameter
                    { name = name, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            }
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            foreach (string name in new[] { "Base Layer", "Hands", "Burst", "Hit" })
            {
                controller.AddLayer(name);
            }
            AvatarMask mask = UpperBodyMask(controller, model);
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].defaultWeight = 1f;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 0f;
            layers[2].blendingMode = layers[3].blendingMode = AnimatorLayerBlendingMode.Additive;
            layers[2].defaultWeight = layers[3].defaultWeight = 1f;
            controller.layers = layers;

            AnimatorState State(int layer, string name, string clip, string rate = null)
            {
                AnimatorState state = controller.layers[layer].stateMachine.AddState(name);
                state.motion = clip != null ? clips[clip] : null;
                if (rate != null)
                {
                    state.speedParameter = rate;
                    state.speedParameterActive = true;
                }
                return state;
            }

            controller.layers[0].stateMachine.defaultState = State(0, "Lounge", "lounge");
            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            locomotion.speedParameter = "MoveRate";
            locomotion.speedParameterActive = true;
            tree.blendType = BlendTreeType.FreeformDirectional2D;
            tree.blendParameter = "MoveX";
            tree.blendParameterY = "MoveZ";
            tree.AddChild(clips["idle"], Vector2.zero);
            tree.AddChild(clips["runforward"], Vector2.up);
            tree.AddChild(clips["runback"], Vector2.down);
            tree.AddChild(clips["runleft"], Vector2.left);
            tree.AddChild(clips["runright"], Vector2.right);
            State(0, "Smoke", "smoke", "BodyRate");
            State(0, "HurtRun", "hurtrun", "BodyRate");

            foreach (string name in new[] { "Draw", "Level", "Shot", "Stow", "Throw", "Whistle" })
            {
                State(1, name, name.ToLowerInvariant(), "HandRate");
            }

            controller.layers[2].stateMachine.defaultState = State(2, "Rest", null);
            State(2, "Burst", "burst");
            BuildHitLayer(controller, 3, clips["hit"]);
        }

        private static readonly string[] RaiderClips =
        {
            "idle", "walk", "aim", "run", "hurtrun", "cover", "shot", "reload", "throw", "hit", "deathback", "deathfront",
        };

        /// <summary>
        /// Рейдер. Слой 0 — всё тело, слой 1 — верх тела от Spine (прицел, выстрел, перезарядка, граната): состояния, вес и
        /// скорость ставит RaiderBody. Слой 2 — добавочный: вздрагивает от попадания.
        /// </summary>
        private static void BuildRaider(AnimatorController controller, Dictionary<string, AnimationClip> clips, GameObject model)
        {
            foreach (string name in new[] { "BodyRate", "HandRate" })
            {
                controller.AddParameter(new AnimatorControllerParameter
                    { name = name, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            }
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            foreach (string name in new[] { "Base Layer", "Hands", "Hit" })
            {
                controller.AddLayer(name);
            }
            AvatarMask mask = UpperBodyMask(controller, model);
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].defaultWeight = 1f;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 0f;
            layers[2].blendingMode = AnimatorLayerBlendingMode.Additive;
            layers[2].defaultWeight = 1f;
            controller.layers = layers;

            void State(int layer, string name, string rate = null)
            {
                AnimatorState state = controller.layers[layer].stateMachine.AddState(name);
                state.motion = clips[name.ToLowerInvariant()];
                if (rate != null)
                {
                    state.speedParameter = rate;
                    state.speedParameterActive = true;
                }
            }
            State(0, "Idle"); // первое состояние — исходное
            State(0, "Aim");
            State(0, "Cover");
            State(0, "DeathBack");
            State(0, "DeathFront");
            State(0, "Walk", "BodyRate");
            State(0, "Run", "BodyRate");
            State(0, "HurtRun", "BodyRate");
            State(1, "Aim");
            State(1, "Shot");
            State(1, "Reload", "HandRate");
            State(1, "Throw", "HandRate");
            BuildHitLayer(controller, 2, clips["hit"]);
        }

        /// <summary>Маска верха тела: всё, что растёт из Spine.</summary>
        private static AvatarMask UpperBodyMask(AnimatorController controller, GameObject model) =>
            BodyMask(controller, model, "UpperBody", "Spine");

        /// <summary>Маска: названные кости и всё, что из них растёт.</summary>
        private static AvatarMask BodyMask(AnimatorController controller, GameObject model, string name, params string[] roots)
        {
            var mask = new AvatarMask { name = name };
            AssetDatabase.AddObjectToAsset(mask, controller);
            Transform[] bones = model.GetComponentsInChildren<Transform>(true);
            mask.transformCount = bones.Length;
            for (int i = 0; i < bones.Length; i++)
            {
                bool upper = false;
                for (Transform t = bones[i]; t != null; t = t.parent)
                {
                    upper |= System.Array.IndexOf(roots, t.name) >= 0;
                }
                mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(bones[i], model.transform));
                mask.SetTransformActive(i, upper);
            }
            EditorUtility.SetDirty(mask);
            return mask;
        }

        /// <summary>Добавочный слой: вздрагивает от попадания по триггеру Hit.</summary>
        private static void BuildHitLayer(AnimatorController controller, int layer, AnimationClip clip)
        {
            AnimatorStateMachine machine = controller.layers[layer].stateMachine;
            AnimatorState rest = machine.AddState("Rest");
            machine.defaultState = rest;
            AnimatorState hit = machine.AddState("Hit");
            hit.motion = clip;
            AnimatorStateTransition enter = rest.AddTransition(hit);
            enter.AddCondition(AnimatorConditionMode.If, 0f, "Hit");
            enter.duration = 0.03f;
            enter.hasExitTime = false;
            AnimatorStateTransition exit = hit.AddTransition(rest);
            exit.hasExitTime = true;
            exit.exitTime = 0.9f;
            exit.duration = 0.05f;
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
