using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Зона эвакуации: герой стоит внутри <see cref="extractTime"/> секунд — рейд успешен,
    /// всё из рюкзака уходит на склад базы. Вышел из зоны — таймер сбрасывается.
    /// </summary>
    public class ExtractionZone : MonoBehaviour
    {
        [SerializeField] private float radius = 3f;
        [SerializeField] private float extractTime = 5f;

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
        private Vector3 ringBaseScale;
        private ExitLook look;

        public bool PlayerInside { get; private set; }
        public float TimeLeft => Mathf.Max(0f, extractTime - elapsed);
        public float Progress => extractTime > 0f ? Mathf.Clamp01(elapsed / extractTime) : 1f;

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo != null)
            {
                player = playerGo.transform;
                playerHealth = playerGo.GetComponent<Health>();
                playerInventory = playerGo.GetComponent<Inventory>();
            }
            if (ring != null)
            {
                ringBaseScale = ring.localScale;
                look = ExitLook.Attach(transform, ring, radius);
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
            PlayerInside = offset.sqrMagnitude <= radius * radius && (playerHealth == null || playerHealth.IsAlive);

            elapsed = PlayerInside ? elapsed + Time.deltaTime : 0f;

            if (elapsed >= extractTime)
            {
                completed = true;
                PlayerInside = false;
                if (rescue != null)
                {
                    rescue.TryRescue(player.position); // до Commit: опыт за спасение входит в рейд
                }
                if (player.TryGetComponent(out SurvivalLife.Player.RaidXp raidXp))
                {
                    raidXp.Commit(); // опыт за рейд засчитывается только при выходе
                }
                GameSession.Instance.CompleteRaid(true, playerInventory);
                GameSession.Instance.ReturnToBase();
            }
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

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
