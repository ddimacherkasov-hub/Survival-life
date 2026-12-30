using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Красная карта: выпадает с офицера роты и открывает средний склад (<see cref="StashGate"/>), где лифт вниз.
    /// Лежит, пока не подберут, и видна на карте рейда.
    /// </summary>
    public class PassCard : MonoBehaviour
    {
        /// <summary>Сколько карт взято за всё время (задание «Красная карта»). Ключ в сохранениях, не менять.</summary>
        public const string StatCards = "red_cards";

        [SerializeField] private Health carrier;
        [SerializeField] private StashGate gate;
        [SerializeField] private GameObject look;
        [SerializeField] private float reach = 1.8f;

        private Transform hero;
        private bool dropped;

        public bool Dropped => dropped;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            look.SetActive(false);
            if (carrier != null)
            {
                carrier.Died += Drop;
            }
        }

        private void OnDestroy()
        {
            if (carrier != null)
            {
                carrier.Died -= Drop;
            }
        }

        private void Drop()
        {
            dropped = true;
            transform.position = new Vector3(carrier.transform.position.x, 0f, carrier.transform.position.z);
            look.SetActive(true);
            RaidNotice.Show(Loc.Get("ui.raid.card_dropped"), 5f);
            var map = FindAnyObjectByType<RaidMap>();
            if (map != null)
            {
                map.AddMark(transform, "card", "ui.map.legend.card");
            }
        }

        private void Update()
        {
            if (!dropped || hero == null)
            {
                return;
            }
            look.transform.localPosition = Vector3.up * (0.75f + Mathf.Sin(Time.time * 3f) * 0.08f);
            look.transform.Rotate(0f, 110f * Time.deltaTime, 0f, Space.World);
            Vector3 d = hero.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > reach * reach)
            {
                return;
            }
            GameSession.Instance.AddStat(StatCards);
            SoundPlayer.PlayAt("pickup", transform.position);
            if (gate != null)
            {
                gate.GiveKey();
            }
            Destroy(gameObject);
        }

#if UNITY_EDITOR
        public void SetupInEditor(Health officer, StashGate door, GameObject card)
        {
            carrier = officer;
            gate = door;
            look = card;
        }
#endif
    }
}
