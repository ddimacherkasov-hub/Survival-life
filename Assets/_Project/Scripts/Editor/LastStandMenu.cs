using System.Collections.Generic;
using System.IO;
using System.Linq;
using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Survival Life → Last Stand → Build: «Последний рубеж» — Resources/LastStand.asset (волны, передышка, готовность), Таран
    /// (данные, скин с навесным железом, аниматор из готовых клипов, префаб) и задание. Числа готовых ассетов не переписывает.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const string LastStandArt = ModelImportRules.PropsFolder + "/LastStand/";
        private const string LastStandPath = "Assets/_Project/Resources/" + LastStandSettings.ResourcePath + ".asset";
        private const string RamController = "Assets/_Project/Data/Skins/AC_Ram.controller";
        private const float RamModelHeight = 1.901f; // рост толстяка в Blender: железо сделано прямо по нему

        [MenuItem("Survival Life/Last Stand/Build")]
        public static void BuildLastStand()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LastStandSettings>(LastStandPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LastStandSettings>();
                AssetDatabase.CreateAsset(settings, LastStandPath);
            }
            if (settings.waves.Count == 0)
            {
                void Wave(float strength, float heavy, bool boss, params int[] sides) =>
                    settings.waves.Add(new LastStandWave { strength = strength, heavy = heavy, boss = boss, sides = sides });
                Wave(30f, 0.1f, false, 0);
                Wave(44f, 0.35f, false, 1, 0);
                Wave(54f, 0.5f, false, 2);
                Wave(62f, 0.65f, false, 3, 1);
                Wave(55f, 0.8f, true, 0, 1, 2, 3);
            }
            settings.boss = BuildRam();
            EditorUtility.SetDirty(settings);
            QuestsMenu.GetOrCreateDatabase();
            AssetDatabase.SaveAssets();
            Debug.Log("[Survival Life] «Последний рубеж»: волн " + settings.waves.Count + ", Таран " + (settings.boss != null ? "готов" : "НЕ СОБРАН"));
        }

        private static GameObject BuildRam()
        {
            var items = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Project/Data/Items/ItemDatabase.asset");
            var pickup = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/P_ItemPickup.prefab").GetComponent<ItemPickup>();
            const string dataPath = ZombieDataFolder + "/Z_Ram.asset";
            var data = AssetDatabase.LoadAssetAtPath<ZombieData>(dataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ZombieData>();
                data.id = "ram";
                data.devName = "Таран";
                data.nameKey = "enemy.ram.name";
                data.maxHealth = 2400f;
                data.aimPriority = 1.6f;
                data.armor = 0.3f;
                data.explosiveMultiplier = 1f;
                data.wanderSpeed = 1.6f;
                data.investigateSpeed = 2.4f;
                data.chaseSpeed = 2.7f;
                data.sightDistance = 30f;
                data.sightAngle = 200f;
                data.hearingMultiplier = 1.5f;
                data.attackRange = 3f;
                data.attackDamage = 38f;
                data.attackCooldown = 2f;
                data.attackWindup = 0.55f;
                data.lootTable = SaveLootTable("LT_Ram", 5, 6, items,
                    ("assault_rifle_fragment", 2, 3, 0.8f), ("armor_plate", 2, 3, 0.8f), ("serum", 1, 1, 0.8f), ("medkit", 1, 2, 0.8f),
                    ("parts", 10, 16, 1f), ("metal", 12, 20, 1f), ("fuel", 4, 8, 0.6f), ("ammo_rifle_ap", 20, 30, 0.8f), ("grenade", 1, 2, 0.6f));
                data.dropChance = 1f;
                data.xpReward = 300;
                data.spawnWeight = 0f; // только «Последний рубеж»
                data.scale = 1.9f;
                data.bodyColor = new Color(0.45f, 0.14f, 0.1f);
                data.armColor = new Color(0.36f, 0.36f, 0.34f);
                AssetDatabase.CreateAsset(data, dataPath);
            }
            data.skin = RamSkin(data.scale);
            EditorUtility.SetDirty(data);

            string path = AssetDatabase.GetAssetPath(CreateZombiePrefab(data, pickup, null));
            GameObject prefab = PrefabUtility.LoadPrefabContents(path);
            prefab.AddComponent<StandBoss>();
            PrefabUtility.SaveAsPrefabAsset(prefab, path);
            PrefabUtility.UnloadPrefabContents(prefab);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Модель — толстяк, на костях — железо. Каждая деталь сделана на месте, поэтому её начало — между ступней модели.</summary>
        private static CharacterSkin RamSkin(float bodyScale)
        {
            const string path = "Assets/_Project/Data/Skins/Skin_ram.asset";
            var source = AssetDatabase.LoadAssetAtPath<CharacterSkin>("Assets/_Project/Data/Skins/Skin_brute.asset");
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(path);
            if (skin == null)
            {
                skin = ScriptableObject.CreateInstance<CharacterSkin>();
                skin.height = 2.1f;
                skin.runSpeed = 1.4f; // клип бега — тяжёлый шаг 2.7 м/с при росте 4 м
                AssetDatabase.CreateAsset(skin, path);
            }
            skin.model = source.model;
            skin.kind = source.kind;
            skin.materials = source.materials;
            skin.fitStandingMesh = true;
            skin.silhouetteBias = 2.8f;
            skin.controller = BuildRamAnimator();

            Material metal = ShaderMaterial(LastStandArt + "M_StandGear.mat", ModelImportRules.PropsFolder + "/ChainFence/ChainFence.shader");
            metal.SetTexture("_BaseMap", GroundTexture(LastStandArt + "StandGear.png", true, TextureWrapMode.Clamp, 2048));
            metal.SetFloat("_Exposure", 1.35f);
            metal.SetFloat("_Rim", 0.04f);
            metal.SetFloat("_Wrap", 0.4f);
            metal.SetFloat("_Snow", 0f);
            metal.SetFloat("_Cull", (float)CullMode.Back);
            metal.renderQueue = 2501;

            var pose = (GameObject)Object.Instantiate(source.model);
            pose.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = pose.GetComponentInChildren<Animator>();
            float worldScale = skin.height * bodyScale / RamModelHeight; // метр игры в метре модели
            CharacterSkin.Attachment Gear(string name, HumanBodyBones bone)
            {
                Transform to = animator.GetBoneTransform(bone);
                return new CharacterSkin.Attachment
                {
                    prefab = StandGear(name, metal), bone = bone, scale = worldScale,
                    position = Quaternion.Inverse(to.rotation) * (pose.transform.position - to.position) * worldScale,
                    rotation = Quaternion.Inverse(to.rotation).eulerAngles,
                };
            }
            HumanBodyBones chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
            skin.attachments = new[]
            {
                Gear("RamHelmet", HumanBodyBones.Head), Gear("RamChest", chest), Gear("RamShoulder", HumanBodyBones.LeftUpperArm),
                Gear("RamFist", HumanBodyBones.RightLowerArm), Gear("RamArm", HumanBodyBones.LeftLowerArm),
                Gear("RamShoulderR", HumanBodyBones.RightUpperArm), Gear("RamBelly", HumanBodyBones.Spine),
            };
            Object.DestroyImmediate(pose);
            EditorUtility.SetDirty(skin);
            return skin;
        }

        private static GameObject StandGear(string name, Material material)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LastStandArt + name + ".fbx"));
            var root = new GameObject(name);
            model.transform.SetParent(root.transform, false); // у модели свой поворот осей, на кость ставим чистый корень
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                part.sharedMaterial = material;
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, LastStandArt + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Клипы Бугая (шаг, бег, удар правой, падение) и рёв Мясника — всё Humanoid. Пик удара и рёва — на первой секунде клипа.</summary>
        private static RuntimeAnimatorController BuildRamAnimator()
        {
            var ready = AssetDatabase.LoadAssetAtPath<AnimatorController>(RamController);
            if (ready != null)
            {
                return ready;
            }
            AnimationClip Clip(string model, string name) => AssetDatabase.LoadAllAssetsAtPath(ModelImportRules.CharactersFolder + "/" + model + ".fbx")
                .OfType<AnimationClip>().First(c => c.name == name);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(RamController);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine body = controller.layers[0].stateMachine;
            AnimatorState move = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("boss_brute", "Brute_Idle"), 0f);
            tree.AddChild(Clip("boss_brute", "Brute_Walk"), 0.741f);
            tree.AddChild(Clip("boss_brute", "Brute_Run"), 1f);
            body.defaultState = move;
            void Act(string name, AnimationClip clip, float speed, bool rated)
            {
                controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
                AnimatorState state = body.AddState(name);
                state.motion = clip;
                state.speed = speed;
                if (rated)
                {
                    controller.AddParameter(new AnimatorControllerParameter { name = name + "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                    state.speedParameter = name + "Rate";
                    state.speedParameterActive = true;
                }
                AnimatorStateTransition enter = body.AddAnyStateTransition(state);
                enter.AddCondition(AnimatorConditionMode.If, 0f, name);
                enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
                enter.duration = 0.08f;
                enter.canTransitionToSelf = false;
                AnimatorStateTransition exit = state.AddTransition(move);
                exit.hasExitTime = true;
                exit.exitTime = 0.9f;
                exit.duration = 0.15f;
            }
            Act("Attack", Clip("boss_brute", "Brute_Punch"), 1f / 0.55f, false);
            Act("Roar", Clip("boss_butcher", "Butcher_Roar"), 1f, true);
            AnimatorState death = body.AddState("Death");
            death.motion = Clip("boss_brute", "Brute_Death");
            AnimatorStateTransition fall = body.AddAnyStateTransition(death);
            fall.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            fall.duration = 0.15f;
            fall.canTransitionToSelf = false;
            AssetDatabase.SaveAssets();
            return controller;
        }
    }
}
