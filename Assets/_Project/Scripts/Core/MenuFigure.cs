using SurvivalLife.Camp;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Core
{
    /// <summary>
    /// Главное меню: человек или зомби в кадре — та же модель, что в игре, но без логики. Житель стоит, работает или держит пост,
    /// зомби переминается у ограды и временами бьёт по ней.
    /// </summary>
    public class MenuFigure : MonoBehaviour
    {
        [SerializeField] private CharacterSkin skin;
        [SerializeField] private bool zombie;
        [SerializeField] private bool onPost;
        [SerializeField] private WorkPose work = WorkPose.None;
        [Tooltip("Зомби: раз в сколько секунд бьёт по ограде; 0 — просто стоит")]
        [SerializeField] private float clawEvery;

        private ResidentFigure resident;
        private CharacterVisual visual;
        private float nextClaw;

        private void Start()
        {
            if (!zombie)
            {
                resident = ResidentFigure.Attach(gameObject, skin);
                if (resident != null)
                {
                    resident.Show(false, onPost, onPost, work);
                }
                return;
            }
            visual = CharacterVisual.Attach(gameObject, skin);
            if (visual != null && visual.Animator != null)
            {
                visual.Animator.Play("Locomotion", 0, Random.value); // не в ногу
            }
            nextClaw = Time.time + Random.Range(1f, 1f + clawEvery);
        }

        private void Update()
        {
            if (visual == null || clawEvery <= 0f || Time.time < nextClaw)
            {
                return;
            }
            nextClaw = Time.time + clawEvery * Random.Range(0.7f, 1.4f);
            visual.Attack();
        }

#if UNITY_EDITOR
        public void SetupInEditor(CharacterSkin look, bool dead, bool guard, WorkPose job, float claw)
        {
            skin = look;
            zombie = dead;
            onPost = guard;
            work = job;
            clawEvery = claw;
        }
#endif
    }
}
