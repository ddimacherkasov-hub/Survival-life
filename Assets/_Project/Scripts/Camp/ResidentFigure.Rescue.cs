using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Тот же человек в рейде (<see cref="SurvivalLife.Raid.RescueSurvivor"/>): сидит связанный, встаёт, бежит за героем, падает.
    /// Верёвки — готовые кольца по телу каждой модели (Props/rescue_ropes.fbx), они сняты с первого кадра клипа Tied.
    /// </summary>
    public partial class ResidentFigure
    {
        private const string TiedState = "Tied";
        private const string LooseRope = "RopeCut"; // верёвка, которая остаётся на земле

        private Transform rope;
        private Transform looseRope;
        private RestHands hands;

        /// <summary>Посадить связанным. Звать один раз, сразу после <see cref="Attach"/>.</summary>
        public void Tie(GameObject ropes, Material material)
        {
            Show(false, false, false, WorkPose.None); // ставит модель на землю
            Animator body = visual.Animator;
            visual.SetFlag(TiedState, true);
            body.Play(TiedState, 0, 0f);
            body.Update(0f); // верёвки лежат по первому кадру
            if (ropes != null)
            {
                rope = Take(ropes, "Rope_" + visual.Skin.model.name, material);
                looseRope = Take(ropes, LooseRope, material);
            }
            foreach (Transform bone in look.GetComponentsInChildren<Transform>(true))
            {
                if (rope != null && bone.name == "Spine2")
                {
                    rope.SetParent(bone, true); // руки связаны вместе с грудью: дышит — и верёвки с ним
                    break;
                }
            }
            if (looseRope != null)
            {
                looseRope.gameObject.SetActive(false);
            }
            body.Play(TiedState, 0, Random.value);
        }

        /// <summary>Сесть на землю раненым, без верёвок: зажимает бок, вторая рука на колене. Встаёт — <see cref="Untie"/>.</summary>
        public void Sit()
        {
            visual.SetFlag(TiedState, true);
            visual.Animator.CrossFadeInFixedTime(TiedState, 0.25f, 0);
            Hands()?.Hurt();
        }

        /// <summary>Развязали: верёвка падает, человек встаёт (клип Rise, потом сам переходит в покой).</summary>
        public void Untie()
        {
            if (rope != null)
            {
                Destroy(rope.gameObject);
            }
            if (looseRope != null)
            {
                looseRope.SetParent(null, true);
                looseRope.gameObject.SetActive(true);
            }
            visual.SetFlag(TiedState, false);
            LetGo();
        }

        /// <summary>Держится обеими руками за поручень (<see cref="RestHands.Hold"/>), пока не позвали <see cref="LetGo"/>.</summary>
        public void HoldRail(Transform owner, Vector3 point, Vector3 outward) => Hands()?.Hold(owner, point, outward);

        public void LetGo()
        {
            if (hands != null)
            {
                hands.Release();
            }
        }

        private RestHands Hands() => hands != null ? hands : hands = RestHands.Attach(visual);

        /// <summary>Погиб: падает на спину. false — у модели нет такой анимации.</summary>
        public bool Fall()
        {
            LetGo();
            return visual.PlayDeath();
        }

        /// <summary>Одна деталь из файла верёвок на месте модели (файлы в одних осях и размерах).</summary>
        private Transform Take(GameObject ropes, string part, Material material)
        {
            Transform source = ropes.transform.Find(part);
            if (source == null)
            {
                return null;
            }
            Transform model = visual.Model;
            Transform copy = Instantiate(source.gameObject, model.parent).transform;
            copy.name = part;
            copy.localPosition = model.localPosition + model.localRotation * Vector3.Scale(model.localScale, source.localPosition);
            copy.localRotation = model.localRotation * source.localRotation;
            copy.localScale = Vector3.Scale(model.localScale, source.localScale);
            if (material != null)
            {
                copy.GetComponent<Renderer>().sharedMaterial = material;
            }
            return copy;
        }
    }
}
