using System.Collections;
using SurvivalLife.Camp;
using SurvivalLife.Enemies;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Какой город сегодня. Воду спустили (<see cref="CityStory.IsDry"/>) — все районы сухие с самого начала, открыты лишние ящики,
    /// ходячих больше. Здесь же значки сюжета на карте: Ада, приказ в щитовой. Сам спуск — <see cref="DrainAll"/>, зовёт главный затвор.
    /// </summary>
    [DefaultExecutionOrder(-40)] // раньше спавна зомби и карты рейда
    public class FloodCity : MonoBehaviour
    {
        private const int Newcomers = 3; // столько людей с крыш приходит к воротам фермы

        [SerializeField] private FloodWater[] waters = new FloodWater[0];
        [Tooltip("Ящики на дне: их видно, только когда город сухой")]
        [SerializeField] private GameObject dryOnly;
        [Tooltip("Записки, которые верны, пока вода стоит")]
        [SerializeField] private GameObject wetOnly;
        [Tooltip("Во сколько раз больше ходячих в сухом городе")]
        [SerializeField] private float dryCrowd = 1.35f;
        [SerializeField] private Transform order;
        [SerializeField] private SurvivorSettings people;

        private RaidMap map;
        private bool orderMarked;

        private IEnumerator Start()
        {
            bool dry = CityStory.IsDry;
            dryOnly.SetActive(dry);
            wetOnly.SetActive(!dry);
            if (dry)
            {
                foreach (FloodWater water in waters)
                {
                    water.Dry();
                }
                ZombieZoneSpawner spawner = FindAnyObjectByType<ZombieZoneSpawner>();
                if (spawner != null)
                {
                    spawner.Crowd(dryCrowd);
                }
            }
            yield return null; // карта рейда готова
            map = FindAnyObjectByType<RaidMap>();
            if (map != null && GameSession.Instance.GetStat(CityStory.StatOrder) == 0)
            {
                map.AddMark(order, "page", "ui.map.legend.city_order");
                orderMarked = true;
            }
        }

        private void Update()
        {
            if (orderMarked && GameSession.Instance.GetStat(CityStory.StatOrder) > 0)
            {
                orderMarked = false;
                map.RemoveMark(order);
            }
        }

        /// <summary>Главный затвор открыт: вода уходит отовсюду, трое с крыш собираются к нам.</summary>
        public void DrainAll(float seconds)
        {
            foreach (FloodWater water in waters)
            {
                water.Drain(seconds);
            }
            wetOnly.SetActive(false);
            GameSession session = GameSession.Instance;
            if (session.GetStat(CityStory.StatMarket) == 0)
            {
                session.AddStat(CityStory.StatMarket, 1, false); // рынок сухой и без своего шлюза: задание не застрянет
            }
            for (int i = 0; i < Newcomers; i++)
            {
                session.RegisterRescuedSurvivor(SurvivorMaker.Create(people, session.Camp));
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(FloodWater[] all, GameObject whenDry, GameObject whenWet, Transform page, SurvivorSettings survivors)
        {
            waters = all;
            dryOnly = whenDry;
            wetOnly = whenWet;
            order = page;
            people = survivors;
        }
#endif
    }
}
