using System;
using SurvivalLife.Visual;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Зомби ночной орды (<see cref="NightBattleView"/>) — модель из рейдов вместо кубиков: бредёт, бьёт ограду руками,
    /// вздрагивает от пуль, падает. Только вид: ходом боя заведует NightBattleView, исходом — NightAttackController.
    /// </summary>
    public class HordeFigure : BattleFigure
    {
        /// <summary>Вид зомби в орде: модель, размер и как часто встречается (заполняет BaseSceneBuilder по Data/Enemies).</summary>
        [Serializable]
        public struct Look
        {
            public CharacterSkin skin;
            public float scale;
            public float weight;
        }

        /// <summary>За сколько секунд до удара по ограде начинать замах: столько в клипе Zombie_Attack до касания.</summary>
        public const float WindUp = 0.38f;
        private const float FallTime = 3f; // клип падения точно кончился: лежащее тело больше не анимируем
        private const float FireOnBody = 0.35f; // насколько выше таза горит упавший

        private static readonly int LocomotionId = Animator.StringToHash("Locomotion");

        private CharacterVisual visual;
        private Transform hips;
        private bool swung;
        private bool dead;
        private float freezeAt;

        /// <summary>null — модели нет, зомби остаётся на кубиках.</summary>
        public static HordeFigure Attach(GameObject root, Look look)
        {
            CharacterVisual found = CharacterVisual.Attach(root, look.skin, look.scale > 0f ? look.scale : 1f);
            if (found == null)
            {
                return null;
            }
            var figure = root.AddComponent<HordeFigure>();
            figure.visual = found;
            figure.hips = found.Animator.isHuman ? found.Animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            found.Animator.Play(LocomotionId, 0, Random.value); // не в ногу
            return figure;
        }

        public override void Walk() => swung = false; // шаг по скорости ведёт CharacterVisual

        public override void Run(bool retreat) => swung = false;

        /// <summary>У ограды: до удара осталось столько секунд — пора замахнуться.</summary>
        public void Claw(float left)
        {
            if (left > WindUp)
            {
                swung = false;
            }
            else if (!swung)
            {
                swung = true;
                visual.Attack();
            }
        }

        public override void Flinch() => visual.Flinch();

        public override void Die(Vector3 from)
        {
            dead = visual.PlayDeath();
            freezeAt = Time.time + FallTime;
        }

        /// <summary>Горящий упал — пламя опускается вместе с телом.</summary>
        public void KeepFire(Transform fire)
        {
            if (hips != null)
            {
                fire.position = hips.position + Vector3.up * FireOnBody;
            }
        }

        private void LateUpdate()
        {
            if (dead && Time.time >= freezeAt)
            {
                dead = false;
                visual.Animator.enabled = false;
            }
        }
    }
}
