using SurvivalLife.Core;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Герой на базе: где появляется и привязка камеры.
    /// Вернулся из рейда — у ворот (лицом во двор); обычный заход в игру — у дома.
    /// Пока герой в рейде, на базе его нет (база и рейд — разные сцены).
    /// </summary>
    public class BaseHeroSpawn : MonoBehaviour
    {
        [SerializeField] private Transform hero;
        [SerializeField] private BaseCameraController cameraController;

        [Header("Точки появления (на земле)")]
        [Tooltip("После рейда — у ворот")]
        [SerializeField] private Vector3 gatePoint = new Vector3(0f, 0f, -14.5f);
        [SerializeField] private float gateFacing = 0f;
        [Tooltip("Обычный заход в игру — у дома")]
        [SerializeField] private Vector3 homePoint = new Vector3(-8f, 0f, 5f);
        [SerializeField] private float homeFacing = 180f;

        /// <summary>Герой пришёл из рейда (а не просто зашёл в игру).</summary>
        public bool CameFromRaid { get; private set; }

        public Transform Hero => hero;

        private void Start()
        {
            if (hero == null)
            {
                Debug.LogWarning("[Survival Life] BaseHeroSpawn: не задан герой.", this);
                return;
            }

            GameSession session = GameSession.Instance;
            CameFromRaid = session != null && session.LastRaid != null;
            Place(CameFromRaid ? gatePoint : HomePoint(session), CameFromRaid ? gateFacing : homeFacing);

            if (cameraController != null)
            {
                cameraController.SetFollowTarget(hero);
            }
        }

        /// <summary>Перед Домом, где бы он ни стоял: на стольких же метрах от его середины, что и на прежнем месте.</summary>
        private Vector3 HomePoint(GameSession session)
        {
            LotState house = session?.Camp.lots.Find(l => l.buildingId == CampController.HouseId);
            return house != null && house.placed ? new Vector3(house.x, 0f, house.z - houseStep) : homePoint;
        }

        [Tooltip("Насколько перед серединой Дома (к камере) появляется герой, м")]
        [SerializeField] private float houseStep = 4f;

        private void Place(Vector3 groundPoint, float facing)
        {
            // CharacterController перезаписывает позицию, если его не выключить на время телепорта
            var controller = hero.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }
            float halfHeight = controller != null ? controller.height * 0.5f : 1f;
            hero.SetPositionAndRotation(groundPoint + Vector3.up * (halfHeight + 0.05f), Quaternion.Euler(0f, facing, 0f));
            if (controller != null)
            {
                controller.enabled = true;
            }
        }

#if UNITY_EDITOR
        /// <summary>Для генератора сцены базы.</summary>
        public void SetupInEditor(Transform heroTransform, BaseCameraController cameraControl, Vector3 gate, Vector3 home)
        {
            hero = heroTransform;
            cameraController = cameraControl;
            gatePoint = gate;
            homePoint = home;
        }
#endif
    }
}
