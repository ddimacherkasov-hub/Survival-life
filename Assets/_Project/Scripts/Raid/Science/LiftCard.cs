using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Карта от грузового лифта «Карьера-4»: выпадает с Начальника охраны, пока у героя её нет. Взял — она есть навсегда
    /// (счётчик <see cref="StatCard"/>, ключ не менять), и в следующих рейдах охранник её больше не роняет.
    /// </summary>
    public class LiftCard : MonoBehaviour
    {
        public const string StatCard = "lab_card";

        [SerializeField] private Health carrier;
        [SerializeField] private GameObject look;
        [SerializeField] private float reach = 1.8f;

        private Transform hero;

        public bool Dropped { get; private set; }
        public static bool Taken => GameSession.Instance.GetStat(StatCard) > 0;

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
            look.SetActive(false);
            carrier.Died += Drop;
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
            if (Taken)
            {
                return;
            }
            Dropped = true;
            transform.position = new Vector3(carrier.transform.position.x, 0f, carrier.transform.position.z);
            look.SetActive(true);
            RaidNotice.Show(Loc.Get("ui.raid.lift_card_dropped"), 6f);
            var map = FindAnyObjectByType<RaidMap>();
            if (map != null)
            {
                map.AddMark(transform, "card", "ui.map.legend.lift_card");
            }
        }

        private void Update()
        {
            if (!Dropped || hero == null)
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
            GameSession.Instance.AddStat(StatCard);
            SoundPlayer.PlayAt("pickup", transform.position);
            RaidNotice.Show(Loc.Get("ui.raid.lift_card_taken"), 6f);
            Destroy(gameObject);
        }

#if UNITY_EDITOR
        public void SetupInEditor(Health owner, GameObject card)
        {
            carrier = owner;
            look = card;
        }
#endif
    }
}
