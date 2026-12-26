using SurvivalLife.Combat;
using SurvivalLife.Items;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Рейдовый Вилли для боя на базе: герой, прицел, HUD и экранные кнопки — те же объекты, что в сценах рейда.
    /// Префаб Resources/NightDefenseKit собирает меню Survival Life → Night Defense → Build Kit из Raid_Prototype,
    /// поэтому всё новое у героя рейда попадёт и сюда: пересобрать одной кнопкой.
    /// </summary>
    public class NightDefenseKit : MonoBehaviour
    {
        public const string ResourcePath = "NightDefenseKit";

        [SerializeField] private GameObject hero;
        [Tooltip("Холсты: HUD и экранные кнопки")]
        [SerializeField] private Canvas[] canvases = new Canvas[0];

        public GameObject Hero => hero;
        public Canvas[] Canvases => canvases;
        public Health Body => hero.GetComponent<Health>();
        public Inventory Pack => hero.GetComponent<Inventory>();

#if UNITY_EDITOR
        public void SetupInEditor(GameObject player, Canvas[] screens)
        {
            hero = player;
            canvases = screens;
        }
#endif
    }
}
