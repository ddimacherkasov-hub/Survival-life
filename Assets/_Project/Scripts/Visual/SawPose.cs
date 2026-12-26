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
        private const float CutBlend = 6f;
        private const float StrokeSeconds = 0.85f;
        private const float Push = 0.42f; // доля реза, пока давит вниз

        private readonly Transform saw;
        private readonly Transform trigger;
        private readonly Transform support;
        private readonly HandleGrip grip;
        private readonly MeleeTorso torso;
        private float weight;
        private float cut; // 0 — вхолостую, 1 — режет
        private float stroke; // 0..1 — один рез: вниз и обратно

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

            // Рез: из замаха справа сверху навалиться корпусом вниз и влево, вытащить и снова
            cut = Mathf.MoveTowards(cut, cutting ? 1f : 0f, Time.deltaTime * CutBlend);
            stroke = cut > 0f ? (stroke + Time.deltaTime * cut / StrokeSeconds) % 1f : 0f;
            float down = stroke < Push ? Mathf.SmoothStep(0f, 1f, stroke / Push) : Mathf.SmoothStep(1f, 0f, (stroke - Push) / (1f - Push));
            float sway = Mathf.Sin(Time.time * 2.6f) * (1f - cut); // вхолостую чуть покачивает
            torso.Turn(forward, Mathf.Lerp(24f + sway * 3f, Mathf.Lerp(40f, -8f, down), cut), Mathf.Lerp(9f, Mathf.Lerp(6f, 27f, down), cut));

            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up, forward);
            // Мотор трясёт всю пилу
            float shake = Mathf.Lerp(0.003f, 0.007f, cut);
            Vector3 jitter = new Vector3(Mathf.Sin(Time.time * 91f), Mathf.Sin(Time.time * 113f), Mathf.Sin(Time.time * 79f)) * shake;
            Vector3 turn = Vector3.Lerp(new Vector3(6f - sway * 2f, -8f + sway * 4f, -10f),
                Vector3.Lerp(new Vector3(-24f, 20f, -26f), new Vector3(22f, -24f, 8f), down), cut);
            Quaternion aim = Quaternion.LookRotation(forward, up) * Quaternion.Euler(turn);
            // В сторону, вниз от плеч, вперёд
            Vector3 place = Vector3.Lerp(new Vector3(0.15f, -0.38f, 0.16f),
                Vector3.Lerp(new Vector3(0.22f, -0.27f, 0.2f), new Vector3(0.02f, -0.36f, 0.34f), down), cut);
            Vector3 rear = torso.Shoulders + side * place.x + up * place.y + forward * place.z + jitter;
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
