using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Грузовой лифт в шлюзе «Карьера-4»: с картой Начальника охраны открывает окно с этажами (<see cref="LiftWindow"/>).
    /// Без карты только говорит, у кого она.
    /// </summary>
    [RequireComponent(typeof(HoldSpot))]
    public class LabLift : MonoBehaviour
    {
        private const float Near = 3.2f, Far = 6f;

        private HoldSpot spot;
        private LiftWindow window;
        private Transform hero;
        private RaidMap map;
        private bool told, marked, riding;

        public LiftWindow Window => window;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            window = gameObject.AddComponent<LiftWindow>();
            spot = GetComponent<HoldSpot>();
            spot.Allowed = () => LiftCard.Taken && !riding;
            spot.Done += () => window.Open(0, null, Ride, null);
        }

        private void Ride(int floor)
        {
            riding = true;
            StartCoroutine(LabFloors.Ride(floor));
        }

        private void Update()
        {
            if (!marked)
            {
                map = map != null ? map : FindAnyObjectByType<RaidMap>();
                if (map != null && map.IsReady)
                {
                    marked = true;
                    map.AddMark(transform, "lift", "ui.map.legend.lab_lift");
                }
            }
            if (hero == null || LiftCard.Taken)
            {
                return;
            }
            Vector3 d = hero.position - spot.Place;
            d.y = 0f;
            float away = d.magnitude;
            if (!told && away < Near)
            {
                told = true;
                RaidNotice.Show(Loc.Get("ui.raid.lift_no_card"), 5f);
            }
            else if (told && away > Far)
            {
                told = false;
            }
        }
    }
}
