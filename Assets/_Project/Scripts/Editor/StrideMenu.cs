using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Visual;
using UnityEditor;
using UnityEngine;

namespace SurvivalLife.EditorTools
{
    /// <summary>
    /// Меряет, на какой доле анимации ступня врага встаёт на землю, и пишет это в SoundLibrary.asset (strides):
    /// по этим числам <see cref="EnemyFeet"/> даёт звук шага. У личинки ноги мелкие, звук даёт рывок тела: один раз за круг
    /// анимации, когда хвост начинает мах. Поменяли анимацию ходьбы, бега или ползания — запустить ещё раз.
    /// </summary>
    public static class StrideMenu
    {
        private const string LibraryPath = "Assets/_Project/Resources/SoundLibrary.asset";
        private const string SkinFolder = "Assets/_Project/Data/Skins/Skin_";
        private const int Samples = 200;
        private const float OnGround = 0.15f; // носок ниже этой доли своего размаха — нога стоит

        [MenuItem("Survival Life/Sound/Measure Enemy Steps")]
        public static void Measure()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (library == null)
            {
                Debug.LogError("[Sound] Нет " + LibraryPath + " — сначала Survival Life → Sound → Build Sound Library.");
                return;
            }
            var result = new List<StrideSound>();
            // У всех обычных зомби один аниматор, поэтому хватает одной модели
            Add(result, "walker", ("Locomotion", 0.3f), ("Locomotion", 0.5f), ("Locomotion", 0.75f), ("Locomotion", 1f));
            foreach (string raider in new[] { "raider_shooter", "raider_brawler", "raider_sniper" })
            {
                Add(result, raider, ("Walk", 0f), ("Run", 0f), ("HurtRun", 0f));
            }
            // Личинка: Speed 0.36 — клип ползания в своём темпе, 1 — тот же клип быстрее (CreatureModels)
            Add(result, "larva", "Tail_4", "Tail_4", Swing, new[] { ("Locomotion", 0.36f), ("Locomotion", 1f) });
            library.strides = result;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            Debug.Log("[Sound] Шаги врагов измерены: анимаций " + result.Count, library);
        }

        private static void Add(List<StrideSound> result, string skinId, params (string state, float speed)[] states) =>
            Add(result, skinId, "LeftToeBase", "RightToeBase", Contact, states);

        private static void Add(List<StrideSound> result, string skinId, string leftBone, string rightBone,
            System.Func<Animator, Transform, string, float, float> contact, (string state, float speed)[] states)
        {
            var skin = AssetDatabase.LoadAssetAtPath<CharacterSkin>(SkinFolder + skinId + ".asset");
            if (skin == null || skin.model == null)
            {
                Debug.LogWarning("[Sound] Нет модели " + SkinFolder + skinId + ".asset");
                return;
            }
            GameObject model = Object.Instantiate(skin.model);
            try
            {
                Animator animator = model.GetComponentInChildren<Animator>();
                if (animator == null)
                {
                    animator = model.AddComponent<Animator>();
                }
                animator.runtimeAnimatorController = skin.controller != null
                    ? skin.controller
                    : Resources.Load<RuntimeAnimatorController>(CharacterVisual.ZombieControllerPath);
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Transform left = Bone(model, leftBone);
                Transform right = Bone(model, rightBone);
                if (left == null || right == null)
                {
                    Debug.LogWarning("[Sound] У модели " + skinId + " нет костей " + leftBone + " и " + rightBone);
                    return;
                }
                foreach ((string state, float speed) in states)
                {
                    var stride = new StrideSound
                    {
                        controller = animator.runtimeAnimatorController.name, state = state, speed = speed,
                        left = contact(animator, left, state, speed), right = contact(animator, right, state, speed),
                    };
                    result.Add(stride);
                    Debug.Log($"[Sound] {stride.controller} {state} {speed}: левая {stride.left:F3}, правая {stride.right:F3}");
                }
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        /// <summary>Имя кости бывает с приставкой (mixamorig:LeftToeBase).</summary>
        private static Transform Bone(GameObject model, string name)
        {
            foreach (Transform t in model.GetComponentsInChildren<Transform>())
            {
                if (t.name.EndsWith(name, System.StringComparison.Ordinal))
                {
                    return t;
                }
            }
            return null;
        }

        /// <summary>Доля анимации, на которой кончик хвоста дальше всего вбок: отсюда личинка рвётся вперёд.</summary>
        private static float Swing(Animator animator, Transform tail, string state, float speed)
        {
            animator.SetFloat("Speed", speed);
            int far = 0;
            float side = float.MinValue;
            for (int i = 0; i < Samples; i++)
            {
                animator.Play(state, 0, i / (float)Samples);
                animator.Update(0f);
                float x = animator.transform.InverseTransformPoint(tail.position).x;
                if (x > side)
                {
                    side = x;
                    far = i;
                }
            }
            return far / (float)Samples;
        }

        /// <summary>Доля анимации, на которой носок после самого высокого взмаха опустился до земли.</summary>
        private static float Contact(Animator animator, Transform toe, string state, float speed)
        {
            if (speed > 0f)
            {
                animator.SetFloat("Speed", speed);
            }
            var height = new float[Samples];
            int top = 0;
            float low = float.MaxValue;
            for (int i = 0; i < Samples; i++)
            {
                animator.Play(state, 0, i / (float)Samples);
                animator.Update(0f);
                height[i] = toe.position.y;
                low = Mathf.Min(low, height[i]);
                top = height[i] > height[top] ? i : top;
            }
            float ground = low + (height[top] - low) * OnGround;
            int at = top;
            while (height[at % Samples] > ground)
            {
                at++;
            }
            return at % Samples / (float)Samples;
        }
    }
}
