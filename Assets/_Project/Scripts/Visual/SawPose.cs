using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Работа бензопилой поверх ходьбы: задняя рукоять у правого бедра, левая рука сверху на дуге, шина вперёд.
    /// Модель: шина вдоль +Z, точки TriggerHand и Support — середины рукоятей, их +Y — к большому пальцу.
    /// Зовётся после позы оружия.
    /// </summary>
    internal sealed class SawPose
    {
        private const float BlendSpeed = 7f; // в секунду

        private readonly Transform saw;
        private readonly Transform trigger;
        private readonly Transform support;
        private readonly HandleGrip grip;
        private readonly MeleeTorso torso;
        private float weight;

        public SawPose(Animator animator, Transform saw, HandleGrip grip)
        {
            this.saw = saw;
            this.grip = grip;
            trigger = saw.Find("TriggerHand");
            support = saw.Find("Support");
            torso = new MeleeTorso(animator, grip);
        }

        /// <summary>Поставить руки и пилу. Возвращает, насколько поза включена (0..1).</summary>
        public float Apply(Vector3 forward, bool working, bool cutting)
        {
            weight = Mathf.MoveTowards(weight, working ? 1f : 0f, Time.deltaTime * BlendSpeed);
            if (trigger == null || support == null || weight <= 0f)
            {
                return 0f;
            }

            // Рез: пила ходит из стороны в сторону вместе с корпусом
            float swing = Mathf.Sin(Time.time * (cutting ? 7f : 3f));
            torso.Turn(forward, 26f + swing * (cutting ? 8f : 3f), cutting ? 14f : 8f);

            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up, forward);
            // Мотор трясёт всю пилу
            float shake = cutting ? 0.006f : 0.003f;
            Vector3 jitter = new Vector3(Mathf.Sin(Time.time * 91f), Mathf.Sin(Time.time * 113f), Mathf.Sin(Time.time * 79f)) * shake;
            Quaternion aim = Quaternion.LookRotation(forward, up) * Quaternion.Euler(cutting ? 2f : 8f, -8f + swing * (cutting ? 9f : 4f), -10f);
            Vector3 rear = torso.Shoulders + side * 0.15f + forward * (cutting ? 0.2f : 0.16f) - up * 0.37f + jitter;
            Vector3 toFront = aim * (support.localPosition - trigger.localPosition);
            rear = grip.WithinReach(rear, toFront);
            grip.Hold(true, rear, aim * trigger.localRotation * up, side * 0.5f - up * 0.5f - forward);
            grip.Hold(false, rear + toFront, aim * support.localRotation * up, -side - up * 0.6f);

            Quaternion held = Quaternion.Inverse(grip.right.hand.rotation) * aim;
            float blend = Mathf.SmoothStep(0f, 1f, weight);
            torso.Blend(blend);
            grip.Close(blend);
            aim = grip.right.hand.rotation * held;
            saw.SetPositionAndRotation(grip.RightHandle - aim * trigger.localPosition, aim);
            return blend;
        }
    }
}
