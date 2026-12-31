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
    /// Боссы и мирные NPC со своими анимациями: модель Art/Models/Characters/&lt;id&gt;.fbx — Humanoid, клипы лежат в том же FBX
    /// (дубли «Armature|Butcher_Cleaver» → клип Butcher_Cleaver), а не в общих Art/Animations. Setup Skins собирает
    /// для них аниматор Data/Skins/AC_&lt;Имя&gt;.controller и ставит в скин рост и скорость.
    /// Роли клипов — по окончанию имени: _Idle, _Walk, _Run, _Death — обязательно (у NPC — только <see cref="Boss.Required"/>);
    /// _Hit — добавочный слой.
    /// Действия (<see cref="Boss.Actions"/>): триггер = окончание имени, скорость — параметр «&lt;имя&gt;Rate»
    /// (<see cref="CharacterVisual.Action"/>: пик клипа на 1 с совпадает с концом предупреждения в игре).
    /// Удержания (<see cref="Boss.Holds"/>): клип по кругу, пока поднят флаг с тем же именем (рывок, оглушение).
    /// Верх тела (<see cref="Boss.Upper"/>): действие только для рук и корпуса, ноги идут дальше (рёв).
    /// Чужие клипы (<see cref="Boss.Borrowed"/>): роли, которых в файле нет, берутся у других боссов — скелеты все Humanoid (Вахтёр).
    /// Сейчас: boss_butcher — Мясник; boss_brute — Бугай; boss_pyro — Пироман; boss_watchman — Вахтёр; NPC базы (только покой и ходьба, <see cref="IsNpc"/>): trader — Торговец у фургона,
    /// raider_envoy — гонец рейдеров у ворот
    /// (Docs/02_Design/Models_Plan.md).
    /// </summary>
    [NoAutoStaticsCleanup] // только таблица настроек, между запусками не меняется
    public static class BossModels
    {
        public const string ButcherId = "boss_butcher";
        public const string BruteId = "boss_brute";
        public const string PyroId = "boss_pyro";
        public const string WatchmanId = "boss_watchman";
        public const string SevenId = "boss_seven";
        public const string FerrymanId = "boss_ferryman";
        public const string CaptainId = "boss_captain";
        public const string ChiefId = "security_chief";
        public const string TraderId = "trader";
        public const string EnvoyId = "raider_envoy";
        private const string SkinsFolder = "Assets/_Project/Data/Skins";
        private const string UpperBodyMaskPath = "Assets/_Project/Resources/Animators/Mask_UpperBody.mask";

        private struct Boss
        {
            public float Height;        // рост при размере 1
            public float RunSpeed;      // скорость (при размере 1), на которой идёт клип бега (Speed 1)
            public float WalkAt;        // Speed, на котором клип ходьбы без примеси бега (0 — обычные 0.5)
            public float WalkRate, RunRate; // во сколько раз крутить клипы шага и бега (0 — как есть)
            public (string role, string model, string clip)[] Borrowed; // клипы других боссов вместо своих
            public (string role, string clip, float peak)[] Recorded; // удары из SwingClipsMenu: клип и на какой секунде сам удар
            public bool FixTPose;       // в файле руки согнуты: выпрямить в описании скелета, иначе чужие клипы ломают локти
            public string Controller;   // имя аниматора в Data/Skins
            public string[] Actions;
            public string[] Holds;
            public string[] Upper;
            public string[] KeepParts;  // «кубики», которые остаются видны поверх модели
            public string[] Required;   // без каких клипов аниматор не собрать (null — idle, walk, run, death)
            public bool Npc;            // не зомби и не рейдер: скин сам по себе (Data/Skins/Skin_<id>), его берёт генератор сцены
        }

        private static readonly Dictionary<string, Boss> Defaults = new Dictionary<string, Boss>
        {
            // Размер 2.3: 4.6 м — как капсула. Догоняет 2.5 м/с (Speed 0.5 — тяжёлый шаг), в ярости — быстрее.
            // Звёздочки оглушения над головой — кубики, их не прячем.
            [ButcherId] = new Boss
            {
                Height = 2f, RunSpeed = 2.2f, Controller = "AC_BossButcher",
                Actions = new[] { "Cleaver", "Hook", "ChargeWindup" },
                Holds = new[] { "Charge", "Stunned" },
                Upper = new[] { "Roar" },
                KeepParts = new[] { "Star_1", "Star_2", "Star_3" },
            },
            // Бугай, размер 2.2: 4.4 м — как капсула. Клип ходьбы — ровно его шаг 2.1 м/с, клип бега — тяжёлый шаг
            // в ярости 2.84 м/с (chaseSpeed × 1.35): ноги не скользят ни там, ни там.
            [BruteId] = new Boss
            {
                Height = 2f, RunSpeed = 1.289f, WalkAt = 0.741f, Controller = "AC_BossBrute",
                Actions = new[] { "Punch", "Stomp", "Throw" },
            },
            // Пироман, размер 2.4. Рост меряется вместе с трубами: 5.28 м по трубам — это 4.75 м по шлем. Клип ходьбы — его
            // шаг 2.6 м/с, клип бега — шаг в ярости 3.51 м/с (chaseSpeed × 1.35).
            [PyroId] = new Boss
            {
                Height = 2.2f, RunSpeed = 1.4625f, WalkAt = 0.741f, Controller = "AC_BossPyro",
                Actions = new[] { "Wave", "Throw", "Slam" },
            },
            // Вахтёр, размер 1.65: 3.3 м — в полтора раза выше зомби. Свои у него шаг и бег (Meshy), остальное — клипы других боссов.
            // Шаг чаще родного: 3.3 м/с, бег в ярости — тяжёлая трусца 4.5 м/с.
            [WatchmanId] = new Boss
            {
                Height = 2f, RunSpeed = 2.95f, WalkAt = 0.68f, WalkRate = 1.4f, RunRate = 0.6f, Controller = "AC_BossWatchman",
                Actions = new[] { "Punch", "Throw", "Roar", "ChargeWindup" },
                Holds = new[] { "Charge", "Stunned" },
                KeepParts = new[] { "Star_1", "Star_2", "Star_3" },
                Borrowed = new[]
                {
                    ("idle", BruteId, "Brute_Idle"), ("death", BruteId, "Brute_Death"), ("hit", ButcherId, "Butcher_Hit"),
                    ("punch", BruteId, "Brute_Punch"), ("throw", PyroId, "Pyro_Throw"), ("roar", ButcherId, "Butcher_Roar"),
                    ("chargewindup", ButcherId, "Butcher_ChargeWindup"), ("charge", ButcherId, "Butcher_Charge"), ("stunned", ButcherId, "Butcher_Stunned"),
                },
            },
            // Седьмой, размер 1.9: 3.8 м вместе с горбом. Свои шаг, бег и раскрутка (замах и круг), остальное — клипы других боссов.
            [SevenId] = new Boss
            {
                Height = 2f, RunSpeed = 2.95f, WalkAt = 0.68f, WalkRate = 1.3f, RunRate = 0.65f, Controller = "AC_BossSeven",
                Actions = new[] { "Punch", "Throw", "Roar", "Hook", "SpinWindup" },
                Holds = new[] { "Spin", "Stunned" },
                Borrowed = new[]
                {
                    ("idle", BruteId, "Brute_Idle"), ("death", BruteId, "Brute_Death"), ("hit", ButcherId, "Butcher_Hit"),
                    ("punch", BruteId, "Brute_Punch"), ("throw", BruteId, "Brute_Throw"), ("roar", "boss_screamer", "Scream"),
                    ("hook", ButcherId, "Butcher_Hook"), ("stunned", ButcherId, "Butcher_Stunned"),
                },
                Recorded = new[] { ("punch", "Seven_Slam", 0.5f), ("hook", "Seven_Lash", 0.7f) },
                FixTPose = true,
            },
            // Паромщик, размер 2.05: 4.1 м по капюшон. Своих клипов нет: шаг Вахтёра, удары веслом — записи Mixamo, остальное других боссов.
            // Весло в правой руке — FerrymanBoss.cs.
            [FerrymanId] = new Boss
            {
                Height = 2f, RunSpeed = 2.95f, WalkAt = 0.68f, WalkRate = 1.3f, RunRate = 0.6f, Controller = "AC_BossFerryman",
                Actions = new[] { "Sweep", "Slam", "Roar" },
                Holds = new[] { "Stunned" },
                Borrowed = new[]
                {
                    ("idle", BruteId, "Brute_Idle"), ("walk", WatchmanId, "Watchman_Walk"), ("run", WatchmanId, "Watchman_Run"),
                    ("death", BruteId, "Brute_Death"), ("hit", ButcherId, "Butcher_Hit"), ("sweep", ButcherId, "Butcher_Cleaver"),
                    ("slam", BruteId, "Brute_Punch"), ("roar", "boss_screamer", "Scream"),
                    ("stunned", ButcherId, "Butcher_Stunned"),
                },
                Recorded = new[] { ("sweep", "Ferry_Sweep", 0.68f), ("slam", "Ferry_Slam", 0.6f) },
                FixTPose = true,
            },
            // Капитан, размер 2.15: 4.3 м по кепку. Своих клипов нет: тяжёлый шаг Бугая, удар большой левой — та же запись, что у Седьмого.
            [CaptainId] = new Boss
            {
                Height = 2f, RunSpeed = 1.289f, WalkAt = 0.741f, Controller = "AC_BossCaptain",
                Actions = new[] { "Punch", "Throw", "Roar" },
                Holds = new[] { "Stunned" },
                Borrowed = new[]
                {
                    ("idle", BruteId, "Brute_Idle"), ("walk", BruteId, "Brute_Walk"), ("run", BruteId, "Brute_Run"),
                    ("death", BruteId, "Brute_Death"), ("hit", ButcherId, "Butcher_Hit"), ("punch", BruteId, "Brute_Punch"),
                    ("throw", PyroId, "Pyro_Throw"), ("roar", ButcherId, "Butcher_Roar"), ("stunned", ButcherId, "Butcher_Stunned"),
                },
                Recorded = new[] { ("punch", "Seven_Lash", 0.7f) },
                FixTPose = true,
            },
            // Начальник охраны «Карьера-4»: особый враг, а не босс. Своих клипов нет: тяжёлый шаг Вахтёра, рывок Мясника, удар Бугая.
            [ChiefId] = new Boss
            {
                Height = 2.3f, RunSpeed = 2.95f, WalkAt = 0.68f, WalkRate = 1.2f, RunRate = 0.75f, Controller = "AC_SecurityChief",
                Actions = new[] { "Attack", "Roar", "ChargeWindup" },
                Holds = new[] { "Charge", "Stunned" },
                Borrowed = new[]
                {
                    ("idle", BruteId, "Brute_Idle"), ("walk", WatchmanId, "Watchman_Walk"), ("run", WatchmanId, "Watchman_Run"),
                    ("death", BruteId, "Brute_Death"), ("hit", ButcherId, "Butcher_Hit"), ("attack", BruteId, "Brute_Punch"), ("roar", ButcherId, "Butcher_Roar"),
                    ("chargewindup", ButcherId, "Butcher_ChargeWindup"), ("charge", ButcherId, "Butcher_Charge"), ("stunned", ButcherId, "Butcher_Stunned"),
                },
                FixTPose = true,
            },
            // Торговец: рост 2.3 м — чуть ниже героя на базе (2.4); идёт 1.6 м/с (Speed 0.5 = клип ходьбы), бега нет.
            // Стоит и ждёт — покой без поворотов головы (ArrivingFigure не крутит его по сторонам).
            [TraderId] = new Boss
            {
                Height = 2.3f, RunSpeed = 3.2f, Controller = "AC_Trader",
                Required = new[] { "idle", "walk" },
                Npc = true,
            },
            // Гонец рейдеров: подходит с дороги к воротам и ждёт ответа. Рост и шаг — как у Торговца. Оружия пока нет
            // (моделей оружия в проекте ещё нет — кубик-винтовка прячется вместе с остальными кубиками).
            [EnvoyId] = new Boss
            {
                Height = 2.35f, RunSpeed = 3.2f, Controller = "AC_RaiderEnvoy",
                Required = new[] { "idle", "walk" },
                Npc = true,
            },
        };

        public static bool IsBoss(string id) => id != null && Defaults.ContainsKey(id.ToLowerInvariant());

        /// <summary>Мирный NPC (Торговец): свой скин без данных зомби/рейдера.</summary>
        public static bool IsNpc(string id) => IsBoss(id) && Defaults[id.ToLowerInvariant()].Npc;

        public static bool IsBossPath(string assetPath) =>
            assetPath.StartsWith(ModelImportRules.CharactersFolder + "/") &&
            IsBoss(Path.GetFileNameWithoutExtension(assetPath));

        /// <summary>Импорт: Humanoid и клипы из файла.</summary>
        public static void ConfigureModel(ModelImporter importer)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
        }

        /// <summary>
        /// Клипы: имя без «Armature|»; покой, ходьба, бег и удержания — по кругу; на месте, как общие.
        /// Дубль *_Bind (поза покоя первым дублем — от неё FBX берёт исходную позу модели) — не клип.
        /// </summary>
        public static ModelImporterClipAnimation[] ConfigureClips(string id, ModelImporterClipAnimation[] all)
        {
            var clips = new List<ModelImporterClipAnimation>();
            foreach (ModelImporterClipAnimation clip in all)
            {
                if (!IsBindTake(clip.takeName)) clips.Add(clip);
            }
            Defaults.TryGetValue(id.ToLowerInvariant(), out Boss boss);
            var loops = new HashSet<string> { "idle", "walk", "run" };
            foreach (string hold in boss.Holds ?? new string[0])
            {
                loops.Add(hold.ToLowerInvariant());
            }
            foreach (ModelImporterClipAnimation clip in clips)
            {
                int bar = clip.name.LastIndexOf('|');
                if (bar >= 0)
                {
                    clip.name = clip.name.Substring(bar + 1);
                }
                clip.loopTime = loops.Contains(Role(clip.name));
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionXZ = true;
            }
            return clips.ToArray();
        }

        private static bool IsBindTake(string takeName) => Role(takeName.Substring(takeName.LastIndexOf('|') + 1)) == "bind";

        /// <summary>«Butcher_ChargeWindup» → «chargewindup».</summary>
        private static string Role(string clipName)
        {
            int cut = clipName.IndexOf('_');
            return (cut >= 0 ? clipName.Substring(cut + 1) : clipName).ToLowerInvariant();
        }

        /// <summary>Модель уже лежала с другими настройками (или в FBX сменились дубли) — перенастроить.</summary>
        public static void EnsureImport(string id, string modelPath)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer))
            {
                return;
            }
            if (importer.animationType != ModelImporterAnimationType.Human || !importer.importAnimation)
            {
                ConfigureModel(importer);
                importer.SaveAndReimport();
            }
            var takes = new HashSet<string>();
            foreach (ModelImporterClipAnimation clip in importer.defaultClipAnimations)
            {
                if (!IsBindTake(clip.takeName)) takes.Add(clip.takeName);
            }
            bool ok = importer.clipAnimations.Length == takes.Count;
            foreach (ModelImporterClipAnimation clip in importer.clipAnimations)
            {
                ok &= clip.name.IndexOf('|') < 0 && takes.Contains(clip.takeName);
            }
            if (!ok)
            {
                importer.clipAnimations = ConfigureClips(id, importer.defaultClipAnimations);
                importer.SaveAndReimport();
            }
            if (Defaults[id.ToLowerInvariant()].FixTPose && TPose.Enforce(importer))
            {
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
            Boss b = Defaults[id.ToLowerInvariant()];
            if (created)
            {
                skin.kind = b.Npc ? SkinKind.Human : SkinKind.Zombie;
                skin.height = b.Height;
                skin.runSpeed = b.RunSpeed;
                skin.fitStandingMesh = true;
            }
            var keep = new List<string>(skin.keepParts ?? new string[0]);
            foreach (string part in b.KeepParts ?? new string[0])
            {
                if (!keep.Contains(part)) keep.Add(part);
            }
            skin.keepParts = keep.ToArray();
            EnsureImport(id, modelPath);
            string path = SkinsFolder + "/" + b.Controller + ".controller";
            var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
            skin.controller = existing != null && !rebuild ? existing : BuildController(modelPath, path, b, report);
        }

        private static RuntimeAnimatorController BuildController(string modelPath, string controllerPath, Boss b,
            List<string> report)
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    clips[Role(clip.name)] = clip;
                }
            }
            foreach (var (role, model, clipName) in b.Borrowed ?? new (string, string, string)[0])
            {
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ModelImportRules.CharactersFolder + "/" + model + ".fbx"))
                {
                    if (asset is AnimationClip clip && clip.name == clipName)
                    {
                        clips[role] = clip;
                    }
                }
            }
            var peaks = new Dictionary<string, float>(); // у обычных клипов удар на первой секунде
            foreach (var (role, clipName, peak) in b.Recorded ?? new (string, string, float)[0])
            {
                AnimationClip clip = SwingClipsMenu.BossClip(clipName);
                if (clip != null)
                {
                    clips[role] = clip;
                    peaks[role] = peak;
                }
            }
            foreach (string role in b.Required ?? new[] { "idle", "walk", "run", "death" })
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
            tree.AddChild(clips["walk"], b.WalkAt > 0f ? b.WalkAt : 0.5f);
            if (clips.TryGetValue("run", out AnimationClip run))
            {
                tree.AddChild(run, 1f); // нет бега (NPC) — быстрее ходьбы клип не ускоряется
            }
            if (b.WalkRate > 0f)
            {
                ChildMotion[] steps = tree.children;
                steps[1].timeScale = b.WalkRate;
                steps[steps.Length - 1].timeScale = b.RunRate;
                tree.children = steps;
            }
            body.defaultState = locomotion;

            foreach (string action in b.Actions ?? new string[0])
            {
                if (!clips.TryGetValue(action.ToLowerInvariant(), out AnimationClip clip))
                {
                    report.Add("! " + Path.GetFileName(modelPath) + " — нет клипа *_" + action);
                    continue;
                }
                controller.AddParameter(action, AnimatorControllerParameterType.Trigger);
                controller.AddParameter(new AnimatorControllerParameter
                    { name = action + "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                AnimatorState state = body.AddState(action);
                state.motion = clip;
                state.speed = peaks.TryGetValue(action.ToLowerInvariant(), out float peak) ? peak : 1f;
                state.speedParameter = action + "Rate";
                state.speedParameterActive = true;
                AnimatorStateTransition enter = body.AddAnyStateTransition(state);
                enter.AddCondition(AnimatorConditionMode.If, 0f, action);
                enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
                enter.duration = 0.08f;
                enter.canTransitionToSelf = false;
                AnimatorStateTransition exit = state.AddTransition(locomotion);
                exit.hasExitTime = true;
                exit.exitTime = 0.9f;
                exit.duration = 0.12f;
            }

            foreach (string hold in b.Holds ?? new string[0])
            {
                if (!clips.TryGetValue(hold.ToLowerInvariant(), out AnimationClip clip))
                {
                    report.Add("! " + Path.GetFileName(modelPath) + " — нет клипа *_" + hold);
                    continue;
                }
                controller.AddParameter(hold, AnimatorControllerParameterType.Bool);
                AnimatorState state = body.AddState(hold);
                state.motion = clip;
                AnimatorStateTransition enter = body.AddAnyStateTransition(state);
                enter.AddCondition(AnimatorConditionMode.If, 0f, hold);
                enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
                enter.duration = 0.1f;
                enter.canTransitionToSelf = false;
                AnimatorStateTransition exit = state.AddTransition(locomotion);
                exit.AddCondition(AnimatorConditionMode.IfNot, 0f, hold);
                exit.hasExitTime = false;
                exit.duration = 0.2f;
            }

            if (clips.TryGetValue("death", out AnimationClip deathClip))
            {
                AnimatorState death = body.AddState("Death");
                death.motion = deathClip;
                AnimatorStateTransition toDeath = body.AddAnyStateTransition(death);
                toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
                toDeath.duration = 0.15f;
                toDeath.canTransitionToSelf = false;
            }

            // Верх тела: пустой покой «Empty» — CharacterVisual держит слою вес 0 и поднимает его на время действия
            var upper = new List<(string, AnimationClip)>();
            foreach (string action in b.Upper ?? new string[0])
            {
                if (clips.TryGetValue(action.ToLowerInvariant(), out AnimationClip clip))
                {
                    upper.Add((action, clip));
                }
            }
            if (upper.Count > 0)
            {
                controller.AddLayer("UpperBody");
                AnimatorControllerLayer[] layers = controller.layers;
                int i = layers.Length - 1;
                layers[i].avatarMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
                layers[i].defaultWeight = 1f;
                controller.layers = layers;
                AnimatorStateMachine machine = controller.layers[i].stateMachine;
                AnimatorState empty = machine.AddState(CharacterVisual.EmptyActionState);
                machine.defaultState = empty;
                foreach ((string action, AnimationClip clip) in upper)
                {
                    controller.AddParameter(action, AnimatorControllerParameterType.Trigger);
                    controller.AddParameter(new AnimatorControllerParameter
                        { name = action + "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                    AnimatorState state = machine.AddState(action);
                    state.motion = clip;
                    state.speedParameter = action + "Rate";
                    state.speedParameterActive = true;
                    AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
                    enter.AddCondition(AnimatorConditionMode.If, 0f, action);
                    enter.duration = 0.1f;
                    enter.canTransitionToSelf = false;
                    AnimatorStateTransition exit = state.AddTransition(empty);
                    exit.hasExitTime = true;
                    exit.exitTime = 0.9f;
                    exit.duration = 0.15f;
                }
            }

            // Попадание — добавочный слой поверх всего: тело вздрагивает, а удар идёт дальше
            if (clips.TryGetValue("hit", out AnimationClip hitClip))
            {
                controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
                controller.AddLayer("Hit");
                AnimatorControllerLayer[] layers = controller.layers;
                int i = layers.Length - 1;
                layers[i].blendingMode = AnimatorLayerBlendingMode.Additive;
                layers[i].defaultWeight = 1f;
                controller.layers = layers;
                AnimatorStateMachine hitMachine = controller.layers[i].stateMachine;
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
    }
}
