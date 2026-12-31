using System;
using System.Collections.Generic;
using System.IO;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// 3D-модели (Docs/02_Design/Models_Plan.md):
    /// • Create Model Folders — папки, куда класть FBX;
    /// • Build Animators — аниматоры зомби и людей из клипов Art/Animations/Zombie и Human (Resources/Animators);
    /// • Setup Skins — скины по файлам Art/Models/Characters/&lt;id&gt;.fbx и привязка к зомби, рейдерам, герою;
    ///   модели оружия Art/Models/Weapons/&lt;Имя&gt;.fbx → W_&lt;Имя&gt;;
    /// • Extract Materials (URP) — достать материалы выбранных FBX и перевести на URP/Lit, если пришли серыми.
    /// </summary>
    public static class ModelsMenu
    {
        private const string ResourcesAnimators = "Assets/_Project/Resources/Animators";
        private const string ResourcesSkins = "Assets/_Project/Resources/Skins";
        private const string SkinsFolder = "Assets/_Project/Data/Skins";
        private const string HeroId = "hero";
        private const string SkinMaterialsFolder = SkinsFolder + "/Materials";
        // Общие клипы зомби (Art/Animations/Zombie) сделаны под рост 2.3 м и бег 4 м/с (шаг — 2 м/с): с этими
        // значениями новых скинов ноги не скользят. Уже созданные скины не трогаем — крутятся в Skin_<id>.
        private const float ZombieSkinHeight = 2.3f;
        private const float ZombieClipRunSpeed = 4f;

        private const string SkinShader = "SurvivalLife/Lab/Studio";

        /// <summary>Роли клипов. Порядок — приоритет при разборе имени файла (AimIdle — это Aim, а не Idle).</summary>
        public enum Role
        {
            None,
            Death,
            Reload,
            Throw,
            Shoot,
            Hit,
            Attack,
            Aim,
            StrafeLeft,
            StrafeRight,
            WalkBack,
            Run,
            Walk,
            Idle,
        }

        private static string[] Aliases(Role role)
        {
            switch (role)
            {
                case Role.Death: return new[] { "death", "dying", "dead" };
                case Role.Reload: return new[] { "reload" };
                case Role.Throw: return new[] { "throw", "toss" };
                case Role.Shoot: return new[] { "shoot", "firing", "fire" };
                case Role.Hit: return new[] { "hit", "impact", "damage" };
                case Role.Attack: return new[] { "attack", "punch", "bite", "swipe", "melee" };
                case Role.Aim: return new[] { "aim" };
                case Role.StrafeLeft: return new[] { "strafeleft", "leftstrafe", "walkleft" };
                case Role.StrafeRight: return new[] { "straferight", "rightstrafe", "walkright" };
                case Role.WalkBack: return new[] { "walkback", "backward" };
                case Role.Run: return new[] { "run", "sprint" };
                case Role.Walk: return new[] { "walk" };
                case Role.Idle: return new[] { "idle" };
                default: return new string[0];
            }
        }

        /// <summary>Роль клипа по имени файла: «Zombie Walk», «zombie_walk_inplace», «Walk» → Walk.</summary>
        public static Role RoleOf(string fileName)
        {
            string name = fileName.ToLowerInvariant().Replace(" ", string.Empty).Replace("_", string.Empty)
                .Replace("-", string.Empty);
            foreach (Role role in (Role[])Enum.GetValues(typeof(Role)))
            {
                foreach (string alias in Aliases(role))
                {
                    if (name.Contains(alias))
                    {
                        return role;
                    }
                }
            }
            return Role.None;
        }

        public static bool IsLoopRole(Role role) =>
            role == Role.Idle || role == Role.Walk || role == Role.Run || role == Role.WalkBack ||
            role == Role.StrafeLeft || role == Role.StrafeRight || role == Role.Aim;

        // ---------- Папки ----------

        [MenuItem("Survival Life/Models/Create Model Folders")]
        public static void CreateFolders()
        {
            EnsureFolderPath(ModelImportRules.CharactersFolder);
            EnsureFolderPath(ModelImportRules.WeaponsFolder);
            EnsureFolderPath(ModelImportRules.PropsFolder);
            EnsureFolderPath(ModelImportRules.AnimationsRoot + "Zombie");
            EnsureFolderPath(ModelImportRules.AnimationsRoot + "Human");
            AssetDatabase.Refresh();
            Debug.Log("[Survival Life] Папки моделей: Art/Models/Characters (<id>.fbx: hero, walker, raider_shooter, boss_brute...), " +
                      "Art/Models/Weapons (<Имя>.fbx: Pistol, Shotgun...), Art/Models/Props, Art/Animations/Zombie и Human. " +
                      "Подробно — Docs/02_Design/Models_Plan.md");
        }

        // ---------- Аниматоры ----------

        [MenuItem("Survival Life/Models/Build Animators")]
        public static void BuildAnimators()
        {
            EnsureFolderPath(ResourcesAnimators);
            AvatarMask upper = UpperBodyMask();
            string zombie = BuildController("Zombie", false, upper);
            string human = BuildController("Human", true, upper);
            AssetDatabase.SaveAssets();
            var creatures = new List<string>();
            foreach (string path in ModelFiles(ModelImportRules.CharactersFolder))
            {
                string id = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(SkinsFolder + "/Skin_" + id + ".asset");
                if (CreatureModels.IsCreature(id) && skin != null)
                {
                    CreatureModels.SetupSkin(skin, id, path, false, creatures, rebuild: true); // свой аниматор (Личинка)
                    EditorUtility.SetDirty(skin);
                }
                else if (BossModels.IsBoss(id) && skin != null)
                {
                    BossModels.SetupSkin(skin, id, path, false, creatures, rebuild: true); // свои анимации босса
                    EditorUtility.SetDirty(skin);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Аниматоры:\n" + zombie + "\n" + human +
                      (creatures.Count > 0 ? "\n" + string.Join("\n", creatures) : string.Empty));
        }

        private static Dictionary<Role, AnimationClip> FindClips(string folder)
        {
            var clips = new Dictionary<Role, AnimationClip>();
            if (!AssetDatabase.IsValidFolder(folder))
            {
                return clips;
            }
            foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Role role = RoleOf(Path.GetFileNameWithoutExtension(path));
                if (role == Role.None || clips.ContainsKey(role))
                {
                    continue;
                }
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    {
                        clips[role] = clip;
                        break;
                    }
                }
            }
            return clips;
        }

        private static string BuildController(string kind, bool human, AvatarMask upper)
        {
            string folder = ModelImportRules.AnimationsRoot + kind;
            Dictionary<Role, AnimationClip> clips = FindClips(folder);
            if (!clips.TryGetValue(Role.Idle, out AnimationClip idle))
            {
                return kind + ": нет клипа Idle в " + folder + " — аниматор не собран (модели будут стоять в T-позе).";
            }
            AnimationClip Get(Role role) => clips.TryGetValue(role, out AnimationClip c) ? c : null;
            AnimationClip walk = Get(Role.Walk) ?? idle;
            AnimationClip run = Get(Role.Run) ?? walk;

            string path = ResourcesAnimators + "/AC_" + kind + ".controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            if (human)
            {
                controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
                controller.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
                controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            }

            // Слой 0: ходьба/бег (+ смерть)
            AnimatorStateMachine body = controller.layers[0].stateMachine;
            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            if (human)
            {
                // Герой ходит боком и спиной, пока целится: направление движения относительно взгляда
                tree.blendType = BlendTreeType.FreeformDirectional2D;
                tree.blendParameter = "MoveX";
                tree.blendParameterY = "MoveZ";
                tree.AddChild(idle, Vector2.zero);
                tree.AddChild(walk, new Vector2(0f, 0.5f));
                tree.AddChild(run, new Vector2(0f, 1f));
                AnimationClip back = Get(Role.WalkBack);
                tree.AddChild(back ?? walk, new Vector2(0f, -0.5f));
                AnimationClip left = Get(Role.StrafeLeft);
                AnimationClip right = Get(Role.StrafeRight);
                tree.AddChild(left ?? right ?? walk, new Vector2(-0.5f, 0f));
                tree.AddChild(right ?? left ?? walk, new Vector2(0.5f, 0f));
                ChildMotion[] children = tree.children;
                if (back == null)
                {
                    children[3].timeScale = -1f; // нет ходьбы назад — ходьба задом наперёд
                }
                if (left == null && right != null)
                {
                    children[4].mirror = true;
                }
                if (right == null && left != null)
                {
                    children[5].mirror = true;
                }
                tree.children = children;
            }
            else
            {
                tree.blendType = BlendTreeType.Simple1D;
                tree.blendParameter = "Speed";
                tree.useAutomaticThresholds = false;
                tree.AddChild(idle, 0f);
                tree.AddChild(walk, 0.5f);
                tree.AddChild(run, 1f);
                // Быстрее клипа бега (Бегун 6 м/с) — клип быстрее, а не скольжение ногами
                controller.AddParameter(new AnimatorControllerParameter
                {
                    name = "MoveRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f,
                });
                locomotion.speedParameter = "MoveRate";
                locomotion.speedParameterActive = true;
            }
            body.defaultState = locomotion;

            var found = new List<string> { "Idle" };
            AnimationClip death = Get(Role.Death);
            if (death != null)
            {
                AnimatorState dying = body.AddState("Death");
                dying.motion = death;
                AnimatorStateTransition toDeath = body.AddAnyStateTransition(dying);
                toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
                toDeath.hasExitTime = false;
                toDeath.duration = 0.1f;
                toDeath.canTransitionToSelf = false;
                found.Add("Death");
            }

            // Слой 1: действия верхом тела (ноги продолжают идти)
            controller.AddLayer("Actions");
            AnimationClip aim = human ? Get(Role.Aim) : null;
            AnimatorControllerLayer[] layers = controller.layers;
            layers[1].avatarMask = upper;
            // У Humanoid пустое состояние на перекрывающем слое с весом 1 не пропускает нижний слой, а ставит верх тела
            // в нейтральную позу мышц (руки вперёд, без наклона). Поэтому без Aim вес слоя 0: CharacterVisual сам
            // поднимает его на время удара/попадания и снимает к концу клипа.
            layers[1].defaultWeight = aim != null ? 1f : 0f;
            controller.layers = layers;
            AnimatorStateMachine actions = controller.layers[1].stateMachine;
            AnimatorState rest = actions.AddState(aim != null ? "Aim" : CharacterVisual.EmptyActionState);
            rest.motion = aim; // герой и рейдеры держат оружие наготове; пусто — руки как у ходьбы
            rest.writeDefaultValues = false; // пустое состояние не трогает позу нижнего слоя
            actions.defaultState = rest;
            if (aim != null)
            {
                found.Add("Aim");
            }

            // Без Aim — входим в действие сразу (вес слоя нарастает в CharacterVisual), иначе пустое состояние мелькнёт
            float enterBlend = aim != null ? 0.05f : 0f;
            AddAction(actions, rest, "Attack", Get(Role.Attack), false, found, enterBlend);
            AddAction(actions, rest, "Hit", Get(Role.Hit), false, found, enterBlend);
            if (human)
            {
                AddAction(actions, rest, "Shoot", Get(Role.Shoot), true, found, enterBlend);
                AddAction(actions, rest, "Reload", Get(Role.Reload), false, found, enterBlend);
                AddAction(actions, rest, "Throw", Get(Role.Throw), false, found, enterBlend);
            }
            if (clips.ContainsKey(Role.Walk))
            {
                found.Add("Walk");
            }
            if (clips.ContainsKey(Role.Run))
            {
                found.Add("Run");
            }
            foreach (Role extra in new[] { Role.WalkBack, Role.StrafeLeft, Role.StrafeRight })
            {
                if (human && clips.ContainsKey(extra))
                {
                    found.Add(extra.ToString());
                }
            }
            EditorUtility.SetDirty(controller);
            return kind + ": " + path + " — клипы: " + string.Join(", ", found);
        }

        private static void AddAction(AnimatorStateMachine machine, AnimatorState rest, string name, AnimationClip clip,
            bool restartable, List<string> found, float enterBlend)
        {
            if (clip == null)
            {
                return;
            }
            found.Add(name);
            AnimatorState state = machine.AddState(name);
            state.motion = clip;
            state.writeDefaultValues = false;
            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, name);
            enter.hasExitTime = false;
            enter.duration = enterBlend;
            enter.canTransitionToSelf = restartable; // очередь — каждый выстрел заново
            AnimatorStateTransition back = state.AddTransition(rest);
            back.hasExitTime = true;
            back.exitTime = 0.9f;
            back.duration = 0.15f;
        }

        private static AvatarMask UpperBodyMask()
        {
            string path = ResourcesAnimators + "/Mask_UpperBody.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, path);
            }
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
            {
                bool on = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head ||
                          part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                          part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers ||
                          part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK;
                mask.SetHumanoidBodyPartActive(part, on);
            }
            EditorUtility.SetDirty(mask);
            return mask;
        }

        // ---------- Скины ----------

        [MenuItem("Survival Life/Models/Setup Skins")]
        public static void SetupSkins()
        {
            EnsureFolderPath(SkinsFolder);
            EnsureFolderPath(ResourcesSkins);
            var zombies = new Dictionary<string, ZombieData>();
            foreach (ZombieData z in LoadAll<ZombieData>())
            {
                zombies[z.id] = z;
            }
            var raiders = new Dictionary<string, RaiderData>();
            foreach (RaiderData r in LoadAll<RaiderData>())
            {
                raiders[r.id] = r;
            }
            var weapons = new Dictionary<string, WeaponData>();
            foreach (WeaponData w in LoadAll<WeaponData>())
            {
                weapons[w.name.StartsWith("W_") ? w.name.Substring(2).ToLowerInvariant() : w.name.ToLowerInvariant()] = w;
            }

            var report = new List<string>();
            foreach (string path in ModelFiles(ModelImportRules.CharactersFolder))
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null)
                {
                    continue;
                }
                string id = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool isHero = id == HeroId;
                bool isZombie = zombies.TryGetValue(id, out ZombieData zombie);
                bool isRaider = raiders.TryGetValue(id, out RaiderData raider);
                // charred_2.fbx, charred_3.fbx… — другие виды зомби charred (случайный при появлении)
                bool isVariant = false;
                if (!isHero && !isZombie && !isRaider && VariantBaseId(id) is string baseId &&
                    zombies.TryGetValue(baseId, out zombie))
                {
                    isZombie = isVariant = true;
                }
                // nurse.fbx, nurse_2.fbx… — модели зомби только на одной локации (медсёстры-ходоки в Больнице)
                string localId = LocationVariant(id) ?? (VariantBaseId(id) is string localBase ? LocationVariant(localBase) : null);
                string localLocation = null;
                if (!isHero && !isZombie && !isRaider && localId != null)
                {
                    string[] parts = localId.Split('@');
                    string[] kinds = parts[0].Split(','); // первый — основной, остальным тот же вид добавим ниже
                    if (zombies.TryGetValue(kinds[0], out zombie))
                    {
                        isZombie = true;
                        localLocation = parts[1];
                    }
                }
                bool isNpc = BossModels.IsNpc(id) || CreatureModels.IsNpc(id) || id == AdaModel.Id; // Торговец, гонец, дед, выжившие, радистка: свой скин, его берёт генератор базы
                if (!isHero && !isZombie && !isRaider && !isNpc)
                {
                    report.Add("? " + id + " — нет такого зомби/рейдера/NPC (имя файла = id: walker, raider_shooter, boss_brute, hero, trader, raider_envoy, grandpa, survivor_1; " +
                               "другой вид зомби — <id>_2: charred_2)");
                    continue;
                }

                string skinPath = isHero ? ResourcesSkins + "/Skin_Hero.asset" : SkinsFolder + "/Skin_" + id + ".asset";
                var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(skinPath);
                bool created = skin == null;
                if (skin == null)
                {
                    skin = ScriptableObject.CreateInstance<CharacterSkin>();
                    // Люди: герой, рейдеры, главарь рейдеров; остальные — зомби
                    skin.kind = isHero || isRaider || id == "boss_sorvanets" ? SkinKind.Human : SkinKind.Zombie;
                    skin.runSpeed = skin.kind == SkinKind.Human ? 5f : ZombieClipRunSpeed;
                    if (skin.kind == SkinKind.Zombie)
                    {
                        skin.height = ZombieSkinHeight;
                    }
                    AssetDatabase.CreateAsset(skin, skinPath);
                }
                if (skin.model != model)
                {
                    skin.materials = new CharacterSkin.MaterialOverride[0]; // модель заменили — материалы от старой не подойдут
                }
                skin.model = model;
                if (CreatureModels.IsCreature(id))
                {
                    CreatureModels.SetupSkin(skin, id, path, created, report); // свой скелет и аниматор (Личинка)
                }
                else if (BossModels.IsBoss(id))
                {
                    BossModels.SetupSkin(skin, id, path, created, report); // свои анимации босса (Мясник) или NPC (Торговец)
                }
                CreateSkinMaterials(skin, id, model, report);
                FillMissingTextures(skin, id, path, report);
                FillGlow(skin, id, path, report);
                EditorUtility.SetDirty(skin);

                if (isZombie)
                {
                    if (localLocation != null)
                    {
                        foreach (string kind in localId.Split('@')[0].Split(','))
                        {
                            AddLocationSkin(zombies[kind], localLocation, skin);
                            EditorUtility.SetDirty(zombies[kind]);
                        }
                    }
                    else if (isVariant)
                    {
                        var variants = new List<CharacterSkin>();
                        foreach (CharacterSkin v in zombie.skinVariants ?? new CharacterSkin[0])
                        {
                            if (v != null && !variants.Contains(v))
                            {
                                variants.Add(v);
                            }
                        }
                        if (!variants.Contains(skin))
                        {
                            variants.Add(skin);
                        }
                        zombie.skinVariants = variants.ToArray();
                    }
                    else
                    {
                        zombie.skin = skin;
                    }
                    EditorUtility.SetDirty(zombie);
                }
                if (isRaider)
                {
                    raider.skin = skin;
                    if (CreatureModels.IsCreature(id))
                    {
                        SetRaiderEffects(raider); // оружие уже в модели, на своих костях
                    }
                    else if (raider.heldWeapon == null)
                    {
                        string weaponId = raider.role == RaiderRole.Sniper ? "rifle"
                            : raider.role == RaiderRole.Brawler ? "shotgun" : "pistol";
                        weapons.TryGetValue(weaponId, out WeaponData held);
                        raider.heldWeapon = held;
                    }
                    EditorUtility.SetDirty(raider);
                }
                report.Add("✓ " + id + " → " + skinPath + (localLocation != null ? " (" + zombie.id + " на локации " + localLocation + ")"
                    : isVariant ? " (вид зомби " + zombie.id + ")" : string.Empty));
            }

            foreach (string path in ModelFiles(ModelImportRules.WeaponsFolder))
            {
                string id = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (!weapons.TryGetValue(id, out WeaponData weapon))
                {
                    report.Add("? оружие " + id + " — нет W_" + id + " (имя файла = имя без W_: Pistol, Shotgun, AssaultRifle)");
                    continue;
                }
                weapon.model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                EditorUtility.SetDirty(weapon);
                report.Add("✓ оружие " + id + " → " + weapon.name);
            }

            AssetDatabase.SaveAssets();
            if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ResourcesAnimators + "/AC_Zombie.controller") == null &&
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ResourcesAnimators + "/AC_Human.controller") == null)
            {
                report.Add("! Аниматоров ещё нет — Survival Life → Models → Build Animators (иначе модели в T-позе)");
            }
            Debug.Log("[Survival Life] Скины (" + report.Count + "):\n" + string.Join("\n", report) +
                      "\nСцены пересоздавать не нужно — модели подхватятся при запуске.");
        }

        private static void SetRaiderEffects(RaiderData raider)
        {
            string gun = raider.role == RaiderRole.Sniper ? "Rifle" : raider.role == RaiderRole.Brawler ? "Shotgun" : "Auto";
            const string folder = "Assets/_Project/Prefabs/Effects/";
            if (raider.muzzleFlash == null)
            {
                raider.muzzleFlash = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "FX_Muzzle_" + gun + ".prefab");
            }
            if (raider.shellEject == null)
            {
                raider.shellEject = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "FX_Shell_" + (gun == "Auto" ? "Rifle" : gun) + ".prefab");
            }
        }

        // ---------- Материалы ----------

        [MenuItem("Survival Life/Models/Extract Materials (URP) for Selected")]
        public static void ExtractMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            int done = 0;
            foreach (Object selected in Selection.objects)
            {
                string path = AssetDatabase.GetAssetPath(selected);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
                {
                    continue;
                }
                string folder = Path.GetDirectoryName(path)?.Replace('\\', '/') + "/Materials";
                EnsureFolderPath(folder);
                importer.ExtractTextures(folder);
                AssetDatabase.Refresh();
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(asset is Material material))
                    {
                        continue;
                    }
                    string target = folder + "/" + material.name + ".mat";
                    if (string.IsNullOrEmpty(AssetDatabase.ExtractAsset(material, target)))
                    {
                        AssetDatabase.WriteImportSettingsIfDirty(path);
                    }
                }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
                {
                    var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (material == null || lit == null || material.shader == lit)
                    {
                        continue;
                    }
                    Texture baseMap = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap")
                        : material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
                    Texture normal = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
                    Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                        : material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                    material.shader = lit;
                    material.SetTexture("_BaseMap", baseMap);
                    material.SetColor("_BaseColor", color);
                    if (normal != null)
                    {
                        material.SetTexture("_BumpMap", normal);
                        material.EnableKeyword("_NORMALMAP");
                    }
                    EditorUtility.SetDirty(material);
                }
                done++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] Материалы достаны и переведены на URP/Lit: " + done + " моделей " +
                      "(выдели FBX в Project перед командой).");
        }

        // ---------- Вспомогательное ----------

        /// <summary>«charred_2» → «charred»; без числового хвоста — null.</summary>
        /// <summary>
        /// Модели зомби только для одной локации: id модели → «id зомби@id локации» (несколько видов — через запятую). Там они заменяют обычные виды
        /// (ZombieData.locationSkins); _2, _3… — ещё виды того же. Новую пару — сюда.
        /// </summary>
        private static string LocationVariant(string id)
        {
            switch (id)
            {
                case "nurse": return "walker@hospital"; // медсёстры — ходоки Больницы
                case "lab_tech": return "walker@science_complex"; // лаборанты «Карьера-4»
                case "quarry_worker": return "walker,runner@science_complex"; // рабочие карьера: и ходоки, и бегуны
                default: return null;
            }
        }

        private static void AddLocationSkin(ZombieData zombie, string locationId, CharacterSkin skin)
        {
            var entries = new List<ZombieData.LocationSkins>(zombie.locationSkins ?? new ZombieData.LocationSkins[0]);
            ZombieData.LocationSkins entry = entries.Find(e => e != null && e.locationId == locationId);
            if (entry == null)
            {
                entry = new ZombieData.LocationSkins { locationId = locationId };
                entries.Add(entry);
            }
            var skins = new List<CharacterSkin>();
            foreach (CharacterSkin s in entry.skins ?? new CharacterSkin[0])
            {
                if (s != null && !skins.Contains(s))
                {
                    skins.Add(s);
                }
            }
            if (!skins.Contains(skin))
            {
                skins.Add(skin);
            }
            skins.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            entry.skins = skins.ToArray();
            zombie.locationSkins = entries.ToArray();
        }

        private static string VariantBaseId(string id)
        {
            int cut = id.LastIndexOf('_');
            if (cut <= 0 || cut == id.Length - 1)
            {
                return null;
            }
            for (int i = cut + 1; i < id.Length; i++)
            {
                if (!char.IsDigit(id[i]))
                {
                    return null;
                }
            }
            return id.Substring(0, cut);
        }

        private static IEnumerable<string> ModelFiles(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                yield break;
            }
            foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string extension = Path.GetExtension(path).ToLowerInvariant();
                // Только сами модели в папке (не во вложенных Materials и т. п.)
                if ((extension == ".fbx" || extension == ".prefab" || extension == ".obj") &&
                    Path.GetDirectoryName(path)?.Replace('\\', '/') == folder)
                {
                    yield return path;
                }
            }
        }

        /// <summary>
        /// Материалы Studio (Data/Skins/Materials/M_&lt;id&gt;) со светом героя — один раз: уже созданные
        /// (и подправленные вручную) не трогаем. Пересоздать — очистить список materials в скине.
        /// </summary>
        private static void CreateSkinMaterials(CharacterSkin skin, string id, GameObject model, List<string> report)
        {
            if (skin.materials != null && skin.materials.Length > 0)
            {
                return;
            }
            Shader studio = Shader.Find(SkinShader);
            if (studio == null)
            {
                report.Add("! " + id + " — нет шейдера " + SkinShader + ", материалы оставлены из FBX");
                return;
            }
            var overrides = new List<CharacterSkin.MaterialOverride>();
            var seen = new HashSet<Material>();
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material source in r.sharedMaterials)
                {
                    if (source == null || !seen.Add(source))
                    {
                        continue;
                    }
                    // Как у M_RaidStudio: после экранной обводки окружения, с записью глубины.
                    // Трафарет видимости героя зарезервирован за его игровым материалом.
                    var material = new Material(source) { shader = studio, renderQueue = 2501 };
                    material.SetFloat("_HeroMask", 0f);
                    if (material.GetTexture("_BumpMap") != null) material.EnableKeyword("_NORMALMAP");
                    if (material.GetTexture("_EmissionMap") != null) material.EnableKeyword("_EMISSION");
                    EnsureFolderPath(SkinMaterialsFolder);
                    string suffix = overrides.Count == 0 ? string.Empty : "_" + overrides.Count;
                    string path = AssetDatabase.GenerateUniqueAssetPath(SkinMaterialsFolder + "/M_" + id + suffix + ".mat");
                    material.name = Path.GetFileNameWithoutExtension(path);
                    AssetDatabase.CreateAsset(material, path);
                    overrides.Add(new CharacterSkin.MaterialOverride { source = source, material = material });
                }
            }
            skin.materials = overrides.ToArray();
            if (overrides.Count > 0)
            {
                report.Add("  материалы " + id + " → " + SkinMaterialsFolder + "/M_" + id + " (свет и тени — там)");
            }
        }

        /// <summary>
        /// Текстура не подцепилась из FBX (у Meshy она вшита в файл, а Unity её не назначает) — достаём вшитые текстуры
        /// в Art/Models/Characters/Textures/&lt;id&gt; и ставим в материалы скина. Уже назначенные не трогаем.
        /// Свои текстуры можно положить в ту же папку заранее — тогда возьмутся они.
        /// </summary>
        private static void FillMissingTextures(CharacterSkin skin, string id, string modelPath, List<string> report)
        {
            if (skin.materials == null)
            {
                return;
            }
            bool missing = false;
            foreach (CharacterSkin.MaterialOverride o in skin.materials)
            {
                if (o.material != null && o.material.HasProperty("_BaseMap") && o.material.GetTexture("_BaseMap") == null)
                {
                    missing = true;
                }
            }
            if (!missing)
            {
                return;
            }

            string folder = Path.GetDirectoryName(modelPath)?.Replace('\\', '/') + "/Textures/" + id;
            List<Texture2D> textures = TexturesIn(folder);
            if (textures.Count == 0 && AssetImporter.GetAtPath(modelPath) is ModelImporter importer)
            {
                EnsureFolderPath(folder);
                importer.ExtractTextures(folder);
                AssetDatabase.Refresh();
                textures = TexturesIn(folder);
            }
            Texture2D baseMap = null;
            Texture2D normal = null;
            foreach (Texture2D texture in textures)
            {
                string name = texture.name.ToLowerInvariant();
                if (IsGlowTexture(name))
                {
                    continue; // карта свечения — FillGlow
                }
                if (name.Contains("normal") || name.Contains("nrm") || name.EndsWith("_n"))
                {
                    normal = normal != null ? normal : texture;
                }
                else if (name.Contains("basecolor") || name.Contains("albedo") || name.Contains("diffuse") || name.Contains("color"))
                {
                    baseMap = texture;
                }
                else if (baseMap == null && !name.Contains("metal") && !name.Contains("rough") && !name.Contains("occlusion") &&
                         !name.EndsWith("_ao"))
                {
                    baseMap = texture;
                }
            }
            if (baseMap == null)
            {
                report.Add("! " + id + " — текстура не нашлась ни в FBX, ни в " + folder +
                           " (положи туда <id>_baseColor.png и снова Setup Skins) — модель будет белой");
                return;
            }
            foreach (CharacterSkin.MaterialOverride o in skin.materials)
            {
                if (o.material == null || !o.material.HasProperty("_BaseMap") || o.material.GetTexture("_BaseMap") != null)
                {
                    continue;
                }
                o.material.SetTexture("_BaseMap", baseMap);
                if (normal != null && o.material.GetTexture("_BumpMap") == null)
                {
                    o.material.SetTexture("_BumpMap", normal);
                    o.material.EnableKeyword("_NORMALMAP");
                }
                EditorUtility.SetDirty(o.material);
            }
            report.Add("  текстура " + id + " → " + AssetDatabase.GetAssetPath(baseMap));
        }

        private static bool IsGlowTexture(string lowerName) =>
            lowerName.Contains("emission") || lowerName.Contains("emissive") || lowerName.Contains("glow");

        /// <summary>
        /// Свечение: в Textures/&lt;id&gt; лежит &lt;id&gt;_emission.png (кислотные наросты Матки) — ставим в материалы скина
        /// как Glow Map шейдера Studio. Уже назначенное не трогаем; яркость — Glow Color в M_&lt;id&gt;.
        /// </summary>
        private static void FillGlow(CharacterSkin skin, string id, string modelPath, List<string> report)
        {
            if (skin.materials == null)
            {
                return;
            }
            string folder = Path.GetDirectoryName(modelPath)?.Replace('\\', '/') + "/Textures/" + id;
            Texture2D glow = TexturesIn(folder).Find(t => IsGlowTexture(t.name.ToLowerInvariant()));
            if (glow == null)
            {
                return;
            }
            foreach (CharacterSkin.MaterialOverride o in skin.materials)
            {
                if (o.material == null || !o.material.HasProperty("_EmissionMap") || o.material.GetTexture("_EmissionMap") != null)
                {
                    continue;
                }
                o.material.SetTexture("_EmissionMap", glow);
                o.material.SetColor("_EmissionColor", new Color(1.1f, 1.25f, 1f, 1f));
                o.material.EnableKeyword("_EMISSION");
                EditorUtility.SetDirty(o.material);
                report.Add("  свечение " + id + " → " + AssetDatabase.GetAssetPath(glow));
            }
        }

        private static List<Texture2D> TexturesIn(string folder)
        {
            var list = new List<Texture2D>();
            if (!AssetDatabase.IsValidFolder(folder))
            {
                return list;
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
                if (texture != null)
                {
                    list.Add(texture);
                }
            }
            return list;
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

        private static void EnsureFolderPath(string path)
        {
            path = path.TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolderPath(parent);
            }
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
