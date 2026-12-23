using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// 3D-модель жителя лагеря вместо капсулы (<see cref="CampLife"/>): ходит и стоит, на посту держит ружьё, днём ружьё
    /// за спиной, спит на спине головой на подушке. Только вид: куда идти и что делать, решает CampLife.
    /// Так выглядят дед, выжившие (<see cref="SurvivorLooks"/>) и гости у ворот. Ружьё — часть модели (меш «Gun»).
    /// </summary>
    public class ResidentFigure : MonoBehaviour
    {
        private const string GunPart = "Gun";
        private const string GuardFlag = "Guard";
        private const string SleepFlag = "Sleep";
        private const float Ground = 0f;           // двор базы ровный; сетка ходьбы местами висит до 13 см над ним
        private const float PostStep = 0.05f;      // на посту он стоит у края настила
        private const float BedTop = -0.3f;        // верх кровати относительно места спящего (BedSlot.Position)
        private const float BackThickness = 0.2f;  // от оси тела до спины
        private const float FeetOnBed = -1.07f;    // ступни от середины кровати: голова ложится на подушку

        private Transform look;
        private CharacterVisual visual;
        private Renderer gun;
        private bool lies;

        /// <summary>null — модели нет, житель остаётся капсулой.</summary>
        public static ResidentFigure Attach(GameObject root, CharacterSkin skin)
        {
            if (skin == null || skin.model == null)
            {
                return null;
            }
            // Капсула уменьшена, поэтому модель живёт на своём объекте в настоящем размере
            var look = new GameObject("Look").transform;
            look.SetParent(root.transform, false);
            Vector3 scale = root.transform.lossyScale;
            look.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            CharacterVisual found = CharacterVisual.Attach(look.gameObject, skin);
            foreach (MeshRenderer part in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                part.enabled = part.transform.IsChildOf(look) && part.enabled;
            }
            var figure = root.AddComponent<ResidentFigure>();
            figure.look = look;
            figure.visual = found;
            foreach (Renderer part in look.GetComponentsInChildren<Renderer>(true))
            {
                if (part.name == GunPart)
                {
                    figure.gun = part;
                }
            }
            figure.Show(false, false, false);
            // Двое с одной моделью не должны двигаться в такт
            if (found.Animator != null)
            {
                found.Animator.Play("Locomotion", 0, Random.value);
            }
            return figure;
        }

        /// <summary>Каждый кадр: спит, стоит на посту, выдано ли оружие.</summary>
        public void Show(bool asleep, bool onPost, bool armed)
        {
            if (asleep)
            {
                Lie();
            }
            else
            {
                Stand(onPost);
            }
            visual.SetFlag(SleepFlag, asleep);
            visual.SetFlag(GuardFlag, onPost && armed && !asleep);
            if (gun != null)
            {
                gun.enabled = armed && !asleep;
            }
        }

        private void Stand(bool onPost)
        {
            Vector3 position = transform.position;
            position.y = onPost ? PostStep : Ground;
            look.SetPositionAndRotation(position, transform.rotation);
            lies = false;
        }

        /// <summary>Капсула лежит осью вдоль кровати, головой к подушке; модель — ещё и лицом вверх.</summary>
        private void Lie()
        {
            if (lies)
            {
                return;
            }
            lies = true;
            Vector3 head = transform.up;
            look.SetPositionAndRotation(transform.position + head * FeetOnBed + Vector3.up * (BedTop + BackThickness),
                Quaternion.LookRotation(Vector3.up, head));
        }
    }
}
