using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Радистка: стоит у достроенной радиовышки и говорит в рацию. Только вид — это не выживший: не ест, не занимает кровать,
    /// не работает, в сохранение не пишется. Нет вышки или модели — её нет.
    /// </summary>
    [DefaultExecutionOrder(30)] // после CampController
    public class RadioOperator : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private LivingRooms rooms;
        [SerializeField] private SurvivorLooks looks;
        [Tooltip("Где стоит относительно центра участка вышки: X — вбок, Z — к двору")]
        [SerializeField] private Vector2 place = new Vector2(1.1f, 2.1f);
        [Tooltip("Поворот от двора, градусы")]
        [SerializeField] private float turn = 25f;
        [SerializeField] private float checkInterval = 0.5f;

        private GameObject figure;
        private float nextCheck;

        /// <summary>Фигура радистки; null — ещё не появлялась.</summary>
        public GameObject Figure => figure;

        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + checkInterval;
            BuildingLot tower = FindTower();
            if (tower == null)
            {
                if (figure != null)
                {
                    figure.SetActive(false);
                }
                return;
            }
            if (figure == null)
            {
                CharacterSkin skin = looks != null ? looks.radioOperator : null;
                if (skin == null || skin.model == null)
                {
                    return;
                }
                figure = new GameObject("RadioOperator");
                figure.transform.SetParent(transform, false);
                CharacterVisual.Attach(figure, skin);
                // Рация в руке далеко от места, где она лежит в файле модели: без этого у края экрана она пропадала бы
                foreach (SkinnedMeshRenderer part in figure.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    part.updateWhenOffscreen = true;
                }
            }
            Vector3 door = rooms.DoorOutside(tower) - tower.Center;
            Quaternion toYard = Quaternion.LookRotation(new Vector3(door.x, 0f, door.z));
            figure.transform.SetPositionAndRotation(
                new Vector3(tower.Center.x, 0f, tower.Center.z) + toYard * new Vector3(place.x, 0f, place.y),
                toYard * Quaternion.Euler(0f, turn, 0f));
            figure.SetActive(true);
        }

        private BuildingLot FindTower()
        {
            if (camp == null || rooms == null)
            {
                return null;
            }
            foreach (BuildingLot lot in camp.Lots)
            {
                if (!lot.IsEmpty && lot.Level > 0 && camp.IsRadioTower(lot))
                {
                    return lot;
                }
            }
            return null;
        }

#if UNITY_EDITOR
        public void SetupInEditor(CampController controller, LivingRooms livingRooms, SurvivorLooks survivorLooks)
        {
            camp = controller;
            rooms = livingRooms;
            looks = survivorLooks;
        }
#endif
    }
}
