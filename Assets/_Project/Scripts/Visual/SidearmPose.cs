using UnityEngine;

namespace SurvivalLife.Visual
{
    // Runs after locomotion. The animated lower body stays in control of the stride.
    public sealed class SidearmPose
    {
        private readonly Transform gun, chest, head, face;
        private readonly Arm right, left;
        private readonly SkinnedMeshRenderer body;
        private readonly Mesh relaxedMesh;
        private readonly int supportKey;
        public Transform Muzzle { get; }
        private float kick;

        public SidearmPose(Animator a, Transform gun, Transform muzzle, Mesh grip = null)
        {
            this.gun = gun;
            Muzzle = muzzle;
            chest = a.GetBoneTransform(HumanBodyBones.Chest) ?? a.GetBoneTransform(HumanBodyBones.Spine);
            head = a.GetBoneTransform(HumanBodyBones.Head);
            face = head ? head.Find("headfront") : null;
            right = new Arm(a, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            left = new Arm(a, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            if (!grip) return;
            int triggerKey = grip.GetBlendShapeIndex("RightGrip");
            supportKey = grip.GetBlendShapeIndex("LeftGrip");
            var renderer = a.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!renderer || !renderer.sharedMesh || triggerKey < 0 || supportKey < 0 ||
                renderer.sharedMesh.vertexCount != grip.vertexCount || renderer.bones.Length != grip.bindposeCount) return;
            body = renderer;
            relaxedMesh = body.sharedMesh;
            body.sharedMesh = grip;
            body.SetBlendShapeWeight(triggerKey, 100);
            body.SetBlendShapeWeight(supportKey, 100);
        }

        public void ReleaseGrip()
        {
            if (body) body.sharedMesh = relaxedMesh;
        }

        public void Present(Vector3 forward, bool raised, bool fired, float reload)
        {
            if (!gun || !chest || forward.sqrMagnitude < .001f) return;
            forward.Normalize();
            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up, forward);
            Vector3 shoulders = Vector3.ProjectOnPlane(right.upper.position - left.upper.position, up);
            float twist = Vector3.SignedAngle(shoulders, side, up);
            chest.rotation = Quaternion.AngleAxis(Mathf.Clamp(twist,-95,95),up) * chest.rotation;
            if (face)
            {
                Vector3 gaze = Vector3.ProjectOnPlane(face.position-head.position,up);
                head.rotation = Quaternion.FromToRotation(gaze, forward) * head.rotation;
            }

            float reach = right.Length;
            float dip = Mathf.Sin(Mathf.PI * reload);
            kick = fired ? 1 : Mathf.MoveTowards(kick,0,Time.deltaTime * 8);
            float lift = raised ? .03f : -.29f;
            var middle = (left.upper.position + right.upper.position) * .5f;
            var grip = middle + reach * (forward * ((raised ? .87f : .67f) - .34f*dip - .08f*kick)
                       + up * (lift - .17f*dip + .045f*kick) + side*.035f);
            Quaternion aim = Quaternion.LookRotation(forward,up) * Quaternion.Euler((raised ? 0 : 24) - 9*kick - 20*dip,0,-25*dip);
            var wrist = grip + aim * (body ? new Vector3(.045f,0,-.125f) : new Vector3(.061f,-.016f,-.123f));
            right.Solve(wrist, side*.52f-up);
            right.hand.rotation = aim * (body ? Quaternion.Euler(90,0,0) : Quaternion.LookRotation(Vector3.down, new Vector3(-.74f,-.07f,1)));
            gun.SetPositionAndRotation(right.hand.position + (grip-wrist),aim);
            var support = gun.position + aim * (body ? new Vector3(-.07f,-.016f,-.105f) : new Vector3(-.096f,-.058f,-.097f));
            left.Solve(support - reach*dip*(up*.35f+side*.1f),-side*.52f-up);
            left.hand.rotation = aim * (body ? Quaternion.Euler(90,0,0) : Quaternion.LookRotation(Vector3.down, new Vector3(.85f,-.06f,1)));
            if (body) body.SetBlendShapeWeight(supportKey,100f * (1 - dip));
        }

        private sealed class Arm
        {
            public readonly Transform upper, hand;
            private readonly Transform lower;
            public float Length => Vector3.Distance(upper.position,lower.position)+Vector3.Distance(lower.position,hand.position);

            public Arm(Animator a, HumanBodyBones shoulder, HumanBodyBones elbow, HumanBodyBones wrist)
            {
                upper = a.GetBoneTransform(shoulder);
                lower = a.GetBoneTransform(elbow);
                hand = a.GetBoneTransform(wrist);
            }

            public void Solve(Vector3 target, Vector3 pole)
            {
                Vector3 origin = upper.position;
                float a = Vector3.Distance(origin,lower.position);
                float b = Vector3.Distance(lower.position,hand.position);
                Vector3 axis = (target-origin).normalized;
                float d = Mathf.Clamp(Vector3.Distance(origin,target), Mathf.Abs(a-b)+.001f, a+b-.001f);
                float x = (a*a + d*d - b*b)/(2*d);
                float y = Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                Vector3 elbow = origin + axis*x + Vector3.ProjectOnPlane(pole,axis).normalized*y;
                upper.rotation = Quaternion.FromToRotation(lower.position-origin,elbow-origin)*upper.rotation;
                lower.rotation = Quaternion.FromToRotation(hand.position-lower.position,origin+axis*d-lower.position)*lower.rotation;
            }
        }
    }
}
