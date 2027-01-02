using System.Collections.Generic;
using UnityEngine;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Куда человек положил руки поверх своего клипа: раненый сидит, зажимает бок, вторая рука на колене; или держится за поручень;
    /// или лезет по лестнице, перебирая руками и ногами.
    /// Плечи, локти и кисти ставит код после аниматора, остальное тело ведёт клип. Только для жителей (кости LeftArm, LeftForeArm…).
    /// </summary>
    public sealed class RestHands : MonoBehaviour
    {
        private const float Settle = 0.3f;   // за столько секунд руки ложатся на место
        private const float RiseTime = 1.3f; // раненый встаёт и опирается на колено: отпускает не сразу
        private const float Lean = 13f;      // над поручнем чуть наклоняется, иначе не достать
        private const float Wrist = 0.09f;   // от запястья до середины ладони
        private const float Palm = 0.035f;   // толщина ладони

        private Hand left, right;
        private Transform body, hips, spine, chest, knee;
        private Transform rail;
        private Vector3 railPoint, railOut;
        private float weight;
        private bool hurt, busy, hugs;
        private Transform load;
        private Vector3 loadFrom;
        private float loadHalf;
        private const float Rung = 0.32f; // между перекладинами
        private Leg leftLeg, rightLeg;
        private Vector3 ladder;
        private bool climbs, sits;
        private const float Stool = 0.5f, Table = 0.84f; // высота сиденья и стола

        /// <summary>null — у модели нет таких костей.</summary>
        public static RestHands Attach(CharacterVisual visual)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (Transform bone in visual.Model.GetComponentsInChildren<Transform>(true))
            {
                bones[bone.name] = bone;
            }
            var rest = new Dictionary<string, Quaternion>(); // поза покоя из файла: от неё считается кручение рукава
            foreach (Transform bone in visual.Skin.model.GetComponentsInChildren<Transform>(true))
            {
                rest[bone.name] = bone.localRotation;
            }
            Hand l = Hand.Find(bones, rest, "Left"), r = Hand.Find(bones, rest, "Right");
            if (l == null || r == null || !bones.ContainsKey("Hips") || !bones.ContainsKey("Spine") || !bones.ContainsKey("Spine2") || !bones.ContainsKey("LeftLeg"))
            {
                return null;
            }
            var hands = visual.gameObject.AddComponent<RestHands>();
            hands.left = l;
            hands.right = r;
            hands.body = visual.Model;
            hands.hips = bones["Hips"];
            hands.spine = bones["Spine"];
            hands.chest = bones["Spine2"];
            hands.knee = bones["LeftLeg"];
            hands.leftLeg = Leg.Find(bones, "Left");
            hands.rightLeg = Leg.Find(bones, "Right");
            return hands;
        }

        /// <summary>Сидит раненый: правая зажимает бок, левая на колене.</summary>
        public void Hurt()
        {
            hurt = busy = true;
            hugs = climbs = sits = false;
            rail = null;
        }

        /// <summary>Стоит у поручня и держится обеими руками. Точка и сторона наружу — в осях того, к чему поручень приделан.</summary>
        public void Hold(Transform owner, Vector3 point, Vector3 outward)
        {
            rail = owner;
            railPoint = point;
            railOut = outward;
            hurt = hugs = climbs = sits = false;
            busy = true;
        }

        /// <summary>Несёт вещь перед собой, обхватив с боков. half — половина её ширины; точка вещи — её середина.</summary>
        public void Carry(Transform thing, float half)
        {
            load = thing;
            loadFrom = thing.position;
            loadHalf = half;
            hurt = climbs = sits = false;
            hugs = busy = true;
            rail = null;
            weight = 0f;
        }

        /// <summary>Лезет по лестнице лицом к ней, звать каждый кадр. Точка — середина любой перекладины: руки и ноги сами берут следующие по высоте тела.</summary>
        public void Climb(Vector3 rung)
        {
            ladder = rung;
            hurt = hugs = sits = false;
            climbs = busy = true;
            rail = null;
        }

        /// <summary>Сидит на табурете лицом к столу, руки на столе. Звать каждый кадр.</summary>
        public void Desk()
        {
            hurt = hugs = climbs = false;
            sits = busy = true;
            rail = null;
        }

        /// <summary>Отпустил: руки опускаются, вещь дальше живёт сама.</summary>
        public void Release()
        {
            busy = false;
            load = null;
        }

        private void LateUpdate()
        {
            weight = Mathf.MoveTowards(weight, busy ? 1f : 0f, Time.deltaTime / (hurt && !busy ? RiseTime : Settle));
            if (weight > 0f)
            {
                Pose(Mathf.SmoothStep(0f, 1f, weight));
            }
        }

        /// <summary>Поставить руки поверх уже снятого кадра клипа.</summary>
        public void Pose(float share)
        {
            Vector3 up = body.up, ahead = body.forward, side = body.right;
            if (climbs)
            {
                foreach (Hand hand in new[] { left, right })
                {
                    float sign = hand == left ? -1f : 1f;
                    hand.Lay(Grip(1.92f, hand == left) + side * sign * 0.15f, (ahead * 0.85f + up * 0.3f - side * sign * 0.2f).normalized, -up, side * sign * 0.7f - up * 0.6f - ahead * 0.3f, share);
                }
                // Нога идёт вместе с рукой другой стороны
                leftLeg?.Step(Grip(0.46f, false) - side * 0.09f - ahead * 0.13f + up * 0.1f, ahead - side * 0.25f, share);
                rightLeg?.Step(Grip(0.46f, true) + side * 0.09f - ahead * 0.13f + up * 0.1f, ahead + side * 0.25f, share);
            }
            else if (sits)
            {
                // Таз ставим по высоте от пола, а не сдвигаем: кадр клипа мог и не обновиться
                Vector3 low = hips.position - up * (Vector3.Dot(hips.position - body.position, up) - Stool - 0.09f);
                hips.position = Vector3.Lerp(hips.position, low, share);
                spine.rotation = Quaternion.AngleAxis(6f * share, side) * spine.rotation;
                leftLeg?.Step(body.position - side * 0.13f + ahead * 0.42f + up * 0.09f, ahead + up * 0.6f - side * 0.12f, share);
                rightLeg?.Step(body.position + side * 0.15f + ahead * 0.34f + up * 0.09f, ahead + up * 0.6f + side * 0.12f, share);
                float turn = Mathf.Sin(Time.time * 1.3f) * 0.025f; // правая крутит ручку настройки
                left.Lay(body.position - side * 0.24f + ahead * 0.50f + up * Table, (ahead * 0.9f + side * 0.35f).normalized, -up, -side - up * 0.5f, share);
                right.Lay(body.position + side * (0.20f + turn) + ahead * 0.56f + up * (Table + 0.10f), (ahead * 0.95f - side * 0.15f).normalized, -up, side - up * 0.6f, share);
            }
            else if (hurt)
            {
                Vector3 trunk = (chest.position - hips.position).normalized;
                Vector3 front = Vector3.ProjectOnPlane(ahead, trunk).normalized;
                Vector3 wound = Vector3.Lerp(hips.position, chest.position, 0.42f) + front * 0.17f - side * 0.07f;
                right.Lay(wound, (-side * 0.9f + trunk * 0.25f + front * 0.1f).normalized, -front, side * 0.8f - trunk + front * 0.2f, share);
                Vector3 thigh = (knee.position - hips.position).normalized;
                Vector3 top = Vector3.ProjectOnPlane(up, thigh).normalized;
                left.Lay(knee.position + top * 0.07f + thigh * 0.02f, (thigh * 0.75f - up * 0.6f + side * 0.15f).normalized, -top, -side - up * 0.6f, share);
            }
            else if (hugs)
            {
                spine.rotation = Quaternion.AngleAxis(-5f * share, side) * spine.rotation; // откинулся под тяжестью
                Vector3 at = hips.position + up * 0.24f + ahead * (0.2f + loadHalf);
                if (load != null)
                {
                    load.SetPositionAndRotation(Vector3.Lerp(loadFrom, at, share), body.rotation);
                }
                foreach (Hand hand in new[] { left, right })
                {
                    float sign = hand == left ? -1f : 1f;
                    hand.Lay(at + side * sign * loadHalf * 0.94f + ahead * loadHalf * 0.3f - up * 0.08f, (ahead * 0.85f - side * sign * 0.45f - up * 0.25f).normalized,
                        -side * sign, side * sign * 0.8f - up - ahead * 0.3f, share);
                }
            }
            else if (rail != null)
            {
                spine.rotation = Quaternion.AngleAxis(Lean * share, side) * spine.rotation;
                Vector3 across = rail.TransformDirection(railOut).normalized, along = Vector3.Cross(up, across), at = rail.TransformPoint(railPoint);
                foreach (Hand hand in new[] { left, right })
                {
                    float sign = hand == left ? -1f : 1f;
                    float shift = Vector3.Dot(hand.upper.position - at, along) + sign * 0.1f;
                    hand.Lay(at + along * shift, (across * 0.85f - up * 0.35f - along * sign * 0.2f).normalized, -up, along * sign * 0.7f - across - up * 0.3f, share);
                }
            }
        }

        /// <summary>За какую перекладину держаться: пока тело проходит мимо, хват стоит на месте, потом перебирает на следующую через одну.</summary>
        private Vector3 Grip(float above, bool odd)
        {
            float half = odd ? 0.5f : 0f, t = (body.position.y + above - ladder.y) / (Rung * 2f) + half, whole = Mathf.Floor(t);
            float y = (whole + Mathf.SmoothStep(0f, 1f, (t - whole - 0.7f) / 0.3f) - half) * Rung * 2f;
            return new Vector3(ladder.x, ladder.y + y, ladder.z);
        }

        /// <summary>Согнуть руку или ногу так, чтобы конец встал в точку; pole — куда смотрит локоть или колено.</summary>
        private static void Bend(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
        {
            Vector3 origin = upper.position;
            float a = Vector3.Distance(origin, lower.position), b = Vector3.Distance(lower.position, end.position);
            Vector3 axis = (target - origin).normalized;
            float d = Mathf.Clamp(Vector3.Distance(origin, target), Mathf.Abs(a - b) + 0.001f, (a + b) * 0.985f);
            float x = (a * a + d * d - b * b) / (2f * d);
            Vector3 joint = origin + axis * x + Vector3.ProjectOnPlane(pole, axis).normalized * Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            upper.rotation = Quaternion.FromToRotation(lower.position - origin, joint - origin) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, origin + axis * d - lower.position) * lower.rotation;
        }

        private sealed class Leg
        {
            private Transform upper, lower, foot;

            public static Leg Find(Dictionary<string, Transform> bones, string side) =>
                bones.TryGetValue(side + "UpLeg", out Transform up) && bones.TryGetValue(side + "Leg", out Transform low) && bones.TryGetValue(side + "Foot", out Transform end)
                    ? new Leg { upper = up, lower = low, foot = end } : null;

            public void Step(Vector3 at, Vector3 knee, float share)
            {
                Quaternion upperWas = upper.localRotation, lowerWas = lower.localRotation, held = foot.rotation;
                Bend(upper, lower, foot, at, knee);
                upper.localRotation = Quaternion.Slerp(upperWas, upper.localRotation, share);
                lower.localRotation = Quaternion.Slerp(lowerWas, lower.localRotation, share);
                foot.rotation = held; // ступня остаётся ровной, как в клипе
            }
        }

        private sealed class Hand
        {
            public Transform upper;
            private Transform lower, hand, index, middle, pinky;
            private Quaternion upperRest, lowerRest, handRest;
            private float mirror;

            public static Hand Find(Dictionary<string, Transform> bones, Dictionary<string, Quaternion> rest, string side)
            {
                foreach (string part in new[] { "Arm", "ForeArm", "Hand", "Middle1", "Thumb1" })
                {
                    if (!bones.ContainsKey(side + part) || !rest.ContainsKey(side + part))
                    {
                        return null;
                    }
                }
                bool whole = bones.ContainsKey(side + "Index1") && bones.ContainsKey(side + "Pinky1"); // иначе рука-варежка: только большой и средний
                return new Hand
                {
                    upper = bones[side + "Arm"], lower = bones[side + "ForeArm"], hand = bones[side + "Hand"],
                    index = bones[side + (whole ? "Index1" : "Thumb1")], middle = bones[side + "Middle1"], pinky = bones[side + (whole ? "Pinky1" : "Middle1")],
                    upperRest = rest[side + "Arm"], lowerRest = rest[side + "ForeArm"], handRest = rest[side + "Hand"],
                    mirror = side == "Left" ? 1f : -1f,
                };
            }

            /// <summary>Ладонью на точку: fingers — куда пальцы, palm — куда смотрит ладонь, elbow — в какую сторону локоть.</summary>
            public void Lay(Vector3 at, Vector3 fingers, Vector3 palm, Vector3 elbow, float share)
            {
                Quaternion upperWas = upper.localRotation, lowerWas = lower.localRotation, handWas = hand.localRotation;
                upper.localRotation = upperRest;
                lower.localRotation = lowerRest;
                hand.localRotation = handRest;
                palm = Vector3.ProjectOnPlane(palm, fingers).normalized;
                Bend(upper, lower, hand, at - fingers * Wrist - palm * Palm, elbow);

                Vector3 ownFingers = middle.position - hand.position;
                Vector3 ownPalm = Vector3.Cross(index.position - hand.position, pinky.position - hand.position) * mirror;
                hand.rotation = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(ownFingers, ownPalm)) * hand.rotation;

                // Половину поворота кисти берёт предплечье: рукав не перекручен у запястья
                Vector3 axis = hand.localPosition.normalized;
                Quaternion bent = Quaternion.Inverse(handRest) * hand.localRotation;
                float twist = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(Vector3.Dot(new Vector3(bent.x, bent.y, bent.z), axis), bent.w) * Mathf.Rad2Deg);
                Quaternion held = hand.rotation;
                lower.localRotation *= Quaternion.AngleAxis(twist * 0.6f, axis);
                hand.rotation = held;

                upper.localRotation = Quaternion.Slerp(upperWas, upper.localRotation, share);
                lower.localRotation = Quaternion.Slerp(lowerWas, lower.localRotation, share);
                hand.localRotation = Quaternion.Slerp(handWas, hand.localRotation, share);
            }
        }
    }
}
