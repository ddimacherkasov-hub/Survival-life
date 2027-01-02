using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Герой несёт тяжёлую вещь перед собой за две боковые ручки (аккумулятор «Ночной смены»): кулаки на ручках, вещь
    /// покачивается вместе с телом. Руки ставит код после аниматора, ноги ведёт клип ходьбы. Только вид.
    /// </summary>
    [DefaultExecutionOrder(60)] // после оружия и биты
    public sealed class LoadHands : MonoBehaviour
    {
        private const float Settle = 0.3f; // за столько секунд вещь поднимается в руки

        private CharacterVisual visual;
        private HandleGrip grip;
        private Transform hips, load;
        private Vector3 from;
        private float half, share;

        /// <summary>Взять вещь. half — от её середины до ручки; точка вещи — посередине между ручками.</summary>
        public void Take(Transform thing, float handleAt)
        {
            if (grip == null && TryGetComponent(out visual) && visual.Animator != null && visual.Animator.isHuman)
            {
                grip = new HandleGrip(visual.Animator, visual.Hands);
                hips = visual.Animator.GetBoneTransform(HumanBodyBones.Hips);
            }
            load = thing;
            from = thing.position;
            half = handleAt;
            share = 0f;
        }

        public void Free()
        {
            load = null;
            grip?.Close(0f);
        }

        private void LateUpdate()
        {
            if (load == null)
            {
                return;
            }
            share = Mathf.MoveTowards(share, 1f, Time.deltaTime / Settle);
            Vector3 up = Vector3.up, ahead = transform.forward, side = transform.right;
            Vector3 at = (hips != null ? hips.position : transform.position) + up * 0.1f + ahead * 0.38f;
            at = Vector3.Lerp(from, at, Mathf.SmoothStep(0f, 1f, share));
            if (grip != null && !visual.IsDead)
            {
                Vector3 right = grip.WithinReach(at + side * half, -side * (half * 2f));
                at = right - side * half;
                grip.Hold(true, right, ahead, side * 0.6f - up - ahead * 0.5f);
                grip.Hold(false, at - side * half, ahead, -side * 0.6f - up - ahead * 0.5f);
                grip.Close(1f);
            }
            load.SetPositionAndRotation(at, transform.rotation);
        }
    }
}
