using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Зона эвакуации: герой стоит внутри <see cref="extractTime"/> секунд — уходит домой, рейд успешен. С зачищенной
    /// локации можно уйти и на другую зачищенную (<see cref="RaidExits"/>). Вышел из зоны — таймер сбрасывается.
    /// </summary>
    public class ExtractionZone : MonoBehaviour
    {
        [SerializeField] private float radius = 3f;
        [SerializeField] private float extractTime = 5f;

        [Tooltip("Что писать, пока герой ждёт")]
        [SerializeField] private string waitKey = "ui.raid.extracting";
        [Tooltip("Без флажка и дымовой шашки: выход под крышей (кабина лифта)")]
        [SerializeField] private bool indoors;

        [Tooltip("Выживший этого рейда: идёт за героем и рядом — выходит вместе с ним (база получает его)")]
        [SerializeField] private RescueSpawner rescue;

        [Header("Пульсация кольца")]
        [SerializeField] private Transform ring;
        [SerializeField] private float pulseSpeed = 2f;
        [SerializeField] private float pulseAmount = 0.06f;

        private Transform player;
        private Health playerHealth;
        private Inventory playerInventory;
        private float elapsed;
        private bool completed;
        private bool waitForLeave;
        private Vector3 ringBaseScale;
        private ExitLook look;
        private bool dressed;

        /// <summary>Отсюда только домой, на другую локацию не увезёт (броневик).</summary>
        public bool HomeOnly { get; private set; }

        public bool PlayerInside { get; private set; }
        public float TimeLeft => Mathf.Max(0f, extractTime - elapsed);
        public float Progress => extractTime > 0f ? Mathf.Clamp01(elapsed / extractTime) : 1f;

        public string WaitKey => waitKey;

        /// <summary>Радиус круга на земле.</summary>
        public float Radius => radius;

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo != null)
            {
                player = playerGo.transform;
                playerHealth = playerGo.GetComponent<Health>();
                playerInventory = playerGo.GetComponent<Inventory>();
            }
            Dress();
        }

        private void Dress()
        {
            if (ring != null && !dressed)
            {
                dressed = true;
                ringBaseScale = ring.localScale;
                look = ExitLook.Attach(transform, ring, radius);
                if (indoors && look != null)
                {
                    look.gameObject.SetActive(false); // остаётся метка на полу
                }
            }
        }

        private void Update()
        {
            AnimateRing();

            if (completed || player == null)
            {
                return;
            }

            Vector3 offset = player.position - transform.position;
            offset.y = 0f;
            bool inside = offset.sqrMagnitude <= radius * radius && (playerHealth == null || playerHealth.IsAlive);
            waitForLeave = waitForLeave && inside; // решил остаться — спросим снова, когда выйдет и вернётся
            PlayerInside = inside && !waitForLeave;

            elapsed = PlayerInside ? elapsed + Time.deltaTime : 0f;

            if (elapsed >= extractTime)
            {
                completed = true;
                PlayerInside = false;
                RaidExits.Leave(this);
            }
        }

        /// <summary>
        /// Выход пока закрыт и не работает: круг красный, дыма нет (урок на ферме). Почему закрыт, говорит обучение.
        /// </summary>
        public void SetClosed(bool closed)
        {
            Dress();
            if (look != null)
            {
                look.SetClosed(closed);
            }
            PlayerInside = false;
            elapsed = 0f;
            enabled = !closed;
        }

        /// <summary>Выход, который приехал посреди рейда: размер круга, сколько ждать, что писать.</summary>
        public void SetupRide(float size, float seconds, string text, Transform disc)
        {
            radius = size;
            extractTime = seconds;
            waitKey = text;
            ring = disc;
            HomeOnly = true;
            rescue = FindAnyObjectByType<RescueSpawner>();
        }

        /// <summary>Домой: рейд успешен, всё из рюкзака остаётся у героя.</summary>
        public void GoHome()
        {
            TakeSurvivor();
            if (player.TryGetComponent(out SurvivalLife.Player.RaidXp raidXp))
            {
                raidXp.Commit(); // опыт за рейд засчитывается только дома
            }
            GameSession.Instance.CompleteRaid(true, playerInventory);
            GameSession.Instance.ReturnToBase();
        }

        /// <summary>На другую зачищенную локацию: рейд продолжается с тем же рюкзаком, патронами и здоровьем.</summary>
        public void GoTo(LocationData location)
        {
            TakeSurvivor();
            if (!GameSession.Instance.Travel(location, new RaidTrip(player.gameObject)))
            {
                Stay();
            }
        }

        /// <summary>Остаться: выход сработает снова, когда герой отойдёт и вернётся.</summary>
        public void Stay()
        {
            completed = false;
            elapsed = 0f;
            waitForLeave = true;
        }

        private void TakeSurvivor()
        {
            if (rescue != null)
            {
                rescue.TryRescue(player.position); // раньше опыта: награда за спасение входит в рейд
            }
            FindAnyObjectByType<NoraRescue>()?.Leave();
            FindAnyObjectByType<CityList>()?.Leave(player.position);
            FindAnyObjectByType<NightShift>()?.Leave(player.position);
        }

        private void AnimateRing()
        {
            if (look != null)
            {
                look.Show(Progress);
                return;
            }
            if (ring == null)
            {
                return;
            }
            float k = 1f + Mathf.Sin(Time.time * pulseSpeed * (PlayerInside ? 3f : 1f)) * pulseAmount;
            ring.localScale = new Vector3(ringBaseScale.x * k, ringBaseScale.y, ringBaseScale.z * k);
        }

#if UNITY_EDITOR
        /// <summary>Кабина лифта вместо выхода наружу.</summary>
        public void SetupLiftInEditor(float size, float seconds, string text)
        {
            radius = size;
            extractTime = seconds;
            waitKey = text;
            indoors = true;
        }
#endif

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
