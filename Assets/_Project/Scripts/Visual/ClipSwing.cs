using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace SurvivalLife.Visual
{
    /// <summary>
    /// Удары готовыми гуманоидными клипами: всё тело как в клипе. Код только кладёт рукоять в кулак (или в оба, если в клипе
    /// обе руки на рукояти). Клип играет невидимый двойник скелета, поэтому аниматор героя не трогаем;
    /// на ходу ноги остаются за ним. Модель: рукоять вдоль +Y, лезвие к +Z. Зовётся после аниматора, в LateUpdate.
    /// </summary>
    internal sealed class ClipSwing : IMeleeSwing, IDisposable
    {
        private const float BlendIn = 0.09f;
        private const float BlendOut = 0.2f;
        private const float FistGap = 0.09f; // кулаки ближе не сходятся

        private readonly Transform root;
        private readonly Transform weapon;
        private readonly MeleeWeaponData data;
        private readonly HandleGrip grip;
        private readonly GameObject ghost;
        private readonly HandleGrip ghostGrip;
        private readonly PlayableGraph graph;
        private readonly AnimationPlayableOutput output;
        private readonly Dictionary<MeleeAttack, (AnimationClipPlayable playable, Vector3 edge, Vector3 step, bool spins)> clips =
            new Dictionary<MeleeAttack, (AnimationClipPlayable, Vector3, Vector3, bool)>();
        private MeleeAttack attack;
        private AnimationClipPlayable playable;
        private readonly Transform hips, ghostHips;
        private readonly Transform spine, ghostSpine;
        private readonly Transform[] bones = new Transform[(int)HumanBodyBones.LastBone];
        private readonly Transform[] ghostBones = new Transform[(int)HumanBodyBones.LastBone];
        private readonly Quaternion[] before = new Quaternion[(int)HumanBodyBones.LastBone];
        private Vector3 edge = Vector3.up; // куда смотрит лезвие, оси правой кисти
        private Vector3 stepped; // насколько клип уходит вперёд за удар: героя двигает игра, поэтому шаг вычитаем
        private bool spins; // в клипе полный оборот
        private Vector3 lastRoot;
        private float still = 1f;

        public ClipSwing(Animator animator, Transform weapon, MeleeWeaponData data, HandleGrip grip)
        {
            root = animator.transform;
            this.weapon = weapon;
            this.data = data;
            this.grip = grip;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            ghost = Copy(animator);
            var actor = ghost.GetComponent<Animator>();
            ghostHips = actor.GetBoneTransform(HumanBodyBones.Hips);
            ghostSpine = actor.GetBoneTransform(HumanBodyBones.Spine);
            ghostGrip = new HandleGrip(actor);
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = animator.GetBoneTransform((HumanBodyBones)i);
                ghostBones[i] = bones[i] != null ? actor.GetBoneTransform((HumanBodyBones)i) : null;
            }
            graph = PlayableGraph.Create("MeleeSwing");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output = AnimationPlayableOutput.Create(graph, "Swing", actor);
            graph.Play();
            lastRoot = root.position;
        }

        /// <summary>Каким ударом бьём сейчас.</summary>
        public void Use(MeleeAttack now)
        {
            if (attack == now)
            {
                return;
            }
            attack = now;
            if (clips.TryGetValue(now, out var ready))
            {
                (playable, edge, stepped, spins) = ready;
                output.SetSourcePlayable(playable);
                return;
            }
            playable = AnimationClipPlayable.Create(graph, now.clip);
            playable.SetApplyFootIK(true);
            output.SetSourcePlayable(playable);

            // Лезвием туда, куда голова оружия летит в момент попадания
            const float step = 0.03f;
            Vector3 from = Head(now.clipHits[0] - step), to = Head(now.clipHits[0]);
            edge = Vector3.up;
            Vector3 way = Vector3.ProjectOnPlane(to - from, ghostGrip.HandleAxis(true));
            if (way.sqrMagnitude > 0.0001f)
            {
                edge = Quaternion.Inverse(ghostGrip.right.hand.rotation) * way.normalized;
            }
            Vector3 start = Hips(now.clipStart);
            stepped = Vector3.ProjectOnPlane(Hips(now.clipEnd) - start, Vector3.up);
            spins = false;
            for (float t = now.clipStart; t < now.clipEnd; t += 0.05f)
            {
                Sample(t);
                Vector3 across = ghostBones[(int)HumanBodyBones.RightUpperLeg].position - ghostBones[(int)HumanBodyBones.LeftUpperLeg].position;
                spins |= Vector3.Dot(across.normalized, ghost.transform.right) < -0.5f;
            }
            clips[now] = (playable, edge, stepped, spins);
        }

        public void Dispose()
        {
            if (graph.IsValid())
            {
                graph.Destroy();
            }
            if (ghost != null)
            {
                Object.Destroy(ghost);
            }
        }

        /// <summary>Скелет героя без моделей и скриптов.</summary>
        private static GameObject Copy(Animator animator)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform top = hips;
            while (top.parent != null && top.parent != animator.transform)
            {
                top = top.parent;
            }
            var copy = new GameObject("SwingGhost") { hideFlags = HideFlags.HideAndDontSave };
            copy.transform.SetPositionAndRotation(animator.transform.position, animator.transform.rotation);
            copy.transform.localScale = animator.transform.lossyScale;
            CopyBone(top, copy.transform);
            var actor = copy.AddComponent<Animator>();
            actor.avatar = animator.avatar;
            actor.applyRootMotion = false;
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return copy;
        }

        private static void CopyBone(Transform bone, Transform parent)
        {
            Transform copy = new GameObject(bone.name).transform;
            copy.SetParent(parent, false);
            copy.localPosition = bone.localPosition;
            copy.localRotation = bone.localRotation;
            copy.localScale = bone.localScale;
            foreach (Transform child in bone)
            {
                CopyBone(child, copy);
            }
        }

        private void Sample(float clipTime)
        {
            playable.SetTime(Mathf.Clamp(clipTime, 0f, attack.clip.length));
            graph.Evaluate();
        }

        private Vector3 Hips(float clipTime)
        {
            Sample(clipTime);
            return Quaternion.Inverse(ghost.transform.rotation) * (ghostHips.position - ghost.transform.position);
        }

        private Vector3 Head(float clipTime)
        {
            Sample(clipTime);
            Handle(ghostGrip, out Vector3 low, out _, out _, out Vector3 tip);
            return low + tip * 0.9f;
        }

        /// <summary>
        /// Где рукоять, если смотреть на кулаки: low — нижний кулак, slide — насколько верхний выше, tip — к голове оружия.
        /// both — насколько левая рука на рукояти (0 — удар одной правой).
        /// </summary>
        private void Handle(HandleGrip fists, out Vector3 low, out float slide, out float both, out Vector3 tip)
        {
            Vector3 r = fists.Handle(true), l = fists.Handle(false);
            tip = fists.HandleAxis(true);
            Vector3 line = r - l;
            both = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.3f, Vector3.ProjectOnPlane(line, tip).magnitude));
            float side = Vector3.Dot(line, tip) < 0f ? -1f : 1f; // −1 — левая рука выше правой
            Vector3 left = fists.HandleAxis(false);
            // Чем дальше руки друг от друга, тем точнее их линия; вплотную верим кулакам
            tip = (tip + (left * Mathf.Sign(Vector3.Dot(left, tip)) * 0.5f + line * (side * 8f)) * both).normalized;
            slide = side * Mathf.Max(FistGap, Mathf.Abs(Vector3.Dot(line, tip)));
            // Рукоять короче, чем разошлись руки, — сводим обе поровну
            float excess = Mathf.Max(0f, Mathf.Abs(slide) - data.maxHandGap);
            slide -= side * excess;
            r -= tip * (side * excess * 0.5f);
            low = Vector3.Lerp(fists.Handle(true), side > 0f ? r - tip * slide : r, both);
        }

        public float Apply(Vector3 forward, float time, float hitTime, float swingTime)
        {
            Vector3 moved = Vector3.ProjectOnPlane(root.position - lastRoot, Vector3.up);
            lastRoot = root.position;
            bool walking = Time.deltaTime > 0f && moved.magnitude / Time.deltaTime > 0.4f && moved.magnitude < 1f;
            still = Mathf.MoveTowards(still, walking ? 0f : 1f, Time.deltaTime * 6f);
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(time / BlendIn, (swingTime - time) / BlendOut));
            if (weight <= 0f)
            {
                return 0f;
            }
            ghost.transform.SetPositionAndRotation(root.position, Quaternion.LookRotation(forward, Vector3.up));
            float clipTime = attack.clipStart + time * attack.speed;
            Sample(clipTime);
            Vector3 body = ghostHips.position - ghost.transform.rotation * (stepped * Mathf.InverseLerp(attack.clipStart, attack.clipEnd, clipTime));

            // Тело. Стоит — всё как в клипе, идёт — таз и ноги за аниматором, поясница разворачивает корпус как в клипе
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null)
                {
                    before[i] = bones[i].localRotation;
                }
            }
            float soles = Lowest(bones, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot), toes = Lowest(bones, HumanBodyBones.LeftToes, HumanBodyBones.RightToes);
            hips.position = Vector3.Lerp(hips.position, body, weight * still);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && ghostBones[i] != null && bones[i] != hips && !IsLeg(i))
                {
                    bones[i].localRotation = ghostBones[i].localRotation;
                }
            }
            // В ударе с оборотом таз крутится и на ходу, иначе поясница скрутится жгутом
            hips.rotation = Quaternion.Slerp(hips.rotation, ghostHips.rotation, weight * (spins ? 1f : still));
            spine.rotation = ghostSpine.rotation;
            grip.Fit();

            // Рукоять ложится в кулаки, левый подтягивается к ней
            Handle(ghostGrip, out Vector3 low, out float slide, out float both, out Vector3 tip);
            Vector3 shift = grip.Handle(true) - ghostGrip.Handle(true);
            low += shift;
            Vector3 right = slide > 0f ? low + tip * (slide * both) : low;
            Vector3 left = slide > 0f ? low : low - tip * slide;
            if (both > 0f) // одной рукой — кисти как в клипе
            {
                Hold(true, right, tip, both);
                Hold(false, left, tip, both);
            }
            Vector3 blade = Vector3.ProjectOnPlane(ghostGrip.right.hand.rotation * edge, tip);
            Quaternion turn = blade.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(blade, tip) : Quaternion.FromToRotation(Vector3.up, tip);
            Transform palm = grip.right.hand;
            Vector3 heldAt = Quaternion.Inverse(palm.rotation) * (low - tip * Mathf.Lerp(data.oneHand, data.lowHand, both) - palm.position);
            Quaternion heldTurn = Quaternion.Inverse(palm.rotation) * turn;

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && bones[i] != hips)
                {
                    float part = IsLeg(i) ? weight * still : weight;
                    Quaternion now = IsLeg(i) && ghostBones[i] != null ? ghostBones[i].localRotation : bones[i].localRotation;
                    bones[i].localRotation = Quaternion.Slerp(before[i], now, part);
                }
            }
            // Подошвы не уходят в землю
            float sunk = Mathf.Max(soles - Lowest(bones, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot),
                toes - Lowest(bones, HumanBodyBones.LeftToes, HumanBodyBones.RightToes));
            hips.position += Vector3.up * (Mathf.Clamp(sunk, 0f, 0.15f) * still);
            grip.Close(weight);
            weapon.SetPositionAndRotation(palm.position + palm.rotation * heldAt, palm.rotation * heldTurn);
            return weight;
        }

        private void Hold(bool rightHand, Vector3 at, Vector3 tip, float weight)
        {
            SidearmPose.Arm arm = rightHand ? grip.right : grip.left;
            Quaternion upper = arm.upper.localRotation, lower = arm.lower.localRotation, hand = arm.hand.localRotation;
            grip.Hold(rightHand, at, tip, Elbow(arm));
            arm.upper.localRotation = Quaternion.Slerp(upper, arm.upper.localRotation, weight);
            arm.lower.localRotation = Quaternion.Slerp(lower, arm.lower.localRotation, weight);
            arm.hand.localRotation = Quaternion.Slerp(hand, arm.hand.localRotation, weight);
        }

        private static float Lowest(Transform[] set, HumanBodyBones a, HumanBodyBones b) =>
            set[(int)a] != null && set[(int)b] != null ? Mathf.Min(set[(int)a].position.y, set[(int)b].position.y) : 0f;

        private static bool IsLeg(int bone)
        {
            var id = (HumanBodyBones)bone;
            return id >= HumanBodyBones.LeftUpperLeg && id <= HumanBodyBones.RightFoot || id == HumanBodyBones.LeftToes || id == HumanBodyBones.RightToes;
        }

        /// <summary>Локоть остаётся там, где он в клипе.</summary>
        private static Vector3 Elbow(SidearmPose.Arm arm)
        {
            Vector3 line = arm.hand.position - arm.upper.position;
            Vector3 out_ = Vector3.ProjectOnPlane(arm.lower.position - arm.upper.position, line);
            return out_.sqrMagnitude > 0.0001f ? out_.normalized : Vector3.down;
        }
    }
}
