using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Руки Начальника охраны поверх клипов. Клипы чужие, в них левая рука машет сама по себе, поэтому она всегда держит щит за
    /// ручку, куда бы щит ни повело. Правой он по команде <see cref="Bang"/> бьёт дубинкой по краю щита. Щит бросил — руки
    /// снова ведёт клип.
    /// </summary>
    [DefaultExecutionOrder(50)] // после RiotShield: он уже поставил щит на место
    public sealed class ShieldArms : MonoBehaviour
    {
        private Transform shield;
        private Vector3 handle;      // ручка в осях щита
        private HandleGrip grip;
        private Transform[] bones;   // левая рука, потом правая
        private Quaternion[] clip;
        private float hold = 1f, strike, ready = 1f;
        private Animator animator;
        private Transform chest;
        private float hitAt = -10f, period = 0.4f, bangUntil = -10f;

        /// <param name="centre">Рукоять в правом кулаке, оси кисти: середина; along — к большому пальцу.</param>
        public static ShieldArms Take(GameObject body, Animator animator, Transform shield, Vector3 handle, Vector3 centre, Vector3 along)
        {
            if (animator == null || shield == null || !animator.isHuman)
            {
                return null;
            }
            var arms = body.AddComponent<ShieldArms>();
            arms.shield = shield;
            arms.handle = handle;
            arms.grip = new HandleGrip(animator, centre, along);
            arms.animator = animator;
            arms.chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            arms.bones = new[] { arms.grip.left.upper, arms.grip.left.lower, arms.grip.left.hand, arms.grip.right.upper, arms.grip.right.lower, arms.grip.right.hand };
            arms.clip = new Quaternion[arms.bones.Length];
            return arms;
        }

        /// <summary>Дубинка сейчас ударила по щиту; следующий удар — через <paramref name="next"/> секунд.</summary>
        public void Bang(float next)
        {
            hitAt = Time.time;
            period = next;
            bangUntil = Time.time + next;
        }

        /// <summary>Поднять дубинку: первый удар через <paramref name="seconds"/> секунд.</summary>
        public void Raise(float seconds)
        {
            period = seconds * 2f;
            hitAt = Time.time - seconds;
            bangUntil = Time.time + seconds + 0.05f;
        }

        /// <summary>Щит выпал: руки отпускают его.</summary>
        public void LetGo() => shield = null;

        private void LateUpdate() => Pose(Time.time, Time.deltaTime, OnGuard());

        /// <summary>Стоит, идёт или таранит: дубинка наготове. Удар, оглушение и падение ведёт клип.</summary>
        private bool OnGuard()
        {
            AnimatorStateInfo state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            return state.IsName("Locomotion") || state.IsName("ChargeWindup") || state.IsName("Charge");
        }

        public void Pose(float now, float step, bool guard)
        {
            ready = Mathf.MoveTowards(ready, guard && shield != null ? 1f : 0f, step * (guard ? 3f : 7f));
            hold = Mathf.MoveTowards(hold, shield != null ? 1f : 0f, step * 4f);
            strike = Mathf.MoveTowards(strike, shield != null && now < bangUntil ? 1f : 0f, step * 6f);
            if (shield == null)
            {
                return;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                clip[i] = bones[i].localRotation;
            }
            Transform body = transform;
            DrawIn();
            // Ручка стоит торчком: большой палец вверх, предплечье лежит вдоль щита, локоть наружу
            grip.Hold(false, shield.TransformPoint(handle), shield.up, body.TransformDirection(new Vector3(-1f, -0.55f, 0.1f)));
            Blend(0, hold);
            if (ready > 0f)
            {
                // Стойка: кулак у пояса справа от щита, дубинка смотрит вверх и чуть вперёд; ходит вместе с корпусом
                Vector3 along = body.TransformDirection(new Vector3(0.22f, 0.86f, 0.46f)).normalized;
                Vector3 fist = grip.right.upper.position * 0.5f + chest.position * 0.5f + body.TransformDirection(new Vector3(0.36f, -0.42f, 0.42f));
                grip.Hold(true, grip.RightReach(fist), along, body.TransformDirection(new Vector3(0.75f, -0.6f, -0.45f)));
                Blend(3, Mathf.SmoothStep(0f, 1f, ready));
            }
            KeepClear(body);
            if (strike > 0f)
            {
                for (int i = 3; i < bones.Length; i++)
                {
                    clip[i] = bones[i].localRotation;
                }
                float t = Mathf.Repeat((now - hitAt) / period, 1f), away = Mathf.Sin(t * Mathf.PI); // 0 — дубинка на щите, 1 — отведена
                away = Mathf.Pow(away, 0.7f);
                Vector3 edge = shield.TransformPoint(new Vector3(0.36f, 0.16f, 0.02f));
                Vector3 along = body.TransformDirection(Vector3.Lerp(new Vector3(-0.5f, 0.3f, 0.8f), new Vector3(0.45f, 0.75f, 0.5f), away)).normalized;
                Vector3 fist = edge - along * 0.48f + body.TransformDirection(new Vector3(0.24f, 0.10f, -0.04f)) * away;
                grip.Hold(true, grip.RightReach(fist), along, body.TransformDirection(new Vector3(0.8f, -0.7f, -0.2f)));
                Blend(3, Mathf.SmoothStep(0f, 1f, strike));
            }
        }

        /// <summary>Клип отвёл плечо, и до ручки не дотянуться: щит идёт за рукой, а не висит в воздухе.</summary>
        private void DrawIn()
        {
            SidearmPose.Arm arm = grip.left;
            Vector3 toHandle = shield.TransformPoint(handle) - arm.upper.position;
            float reach = arm.Length * 0.96f + 0.12f; // рука и полкулака
            if (toHandle.magnitude > reach)
            {
                shield.position -= Vector3.ClampMagnitude(toHandle.normalized * (toHandle.magnitude - reach), 0.4f) * hold;
            }
        }

        /// <summary>Клип ведёт дубинку прямо сквозь щит: кулак и конец палки отодвигаются вправо, мимо его края.</summary>
        private void KeepClear(Transform body)
        {
            const float stick = 0.95f; // от кулака до конца палки, метры
            SidearmPose.Arm arm = grip.right;
            Vector3 fist = grip.Handle(true), along = grip.HandleAxis(true), wrist = arm.hand.position;
            Quaternion hand = arm.hand.rotation;
            float size = shield.lossyScale.x;
            Vector3 aside = shield.right * size;
            float push = Aside(shield.InverseTransformPoint(fist), 0.45f, 0.1f);
            Vector3 fistTo = fist + aside * push;
            Vector3 tip = fistTo + along * stick;
            float swing = Aside(shield.InverseTransformPoint(tip), 0.40f, 0f);
            if (push + swing < 0.001f)
            {
                return;
            }
            Quaternion turn = Quaternion.FromToRotation(along, tip + aside * swing - fistTo);
            Vector3 elbow = arm.lower.position - (arm.upper.position + wrist) * 0.5f;
            arm.Solve(fistTo - turn * (fist - wrist), elbow + body.right * 0.05f);
            arm.hand.rotation = turn * hand;
        }

        /// <summary>На сколько отодвинуть точку вправо (в осях щита), чтобы она прошла мимо края <paramref name="edge"/>.</summary>
        private static float Aside(Vector3 point, float edge, float thick)
        {
            float reaches = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.30f, -0.08f, point.z + thick));
            float beside = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.60f, 0.80f, Mathf.Abs(point.y)));
            return Mathf.Max(0f, edge - point.x) * reaches * beside;
        }

        private void Blend(int first, float weight)
        {
            for (int i = first; i < first + 3; i++)
            {
                bones[i].localRotation = Quaternion.Slerp(clip[i], bones[i].localRotation, weight);
            }
        }
    }
}
