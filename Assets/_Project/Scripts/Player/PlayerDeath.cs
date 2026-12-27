using System.Collections;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Save;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Player
{
    /// <summary>
    /// Смерть героя: добыча потеряна, броня, стволы, половина патронов и всё из сейв-слотов остаются (GameSession);
    /// через паузу — возврат на базу.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerDeath : MonoBehaviour
    {
        [SerializeField] private float returnDelay = 2.5f;

        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        private void OnEnable() => health.Died += OnDied;

        private void OnDisable() => health.Died -= OnDied;

        private void OnDied()
        {
            var inventory = GetComponent<Inventory>();
            if (TryGetComponent(out RaidXp raidXp))
            {
                raidXp.Discard(); // погиб — опыт за рейд пропал
            }
            GameSession.Instance.CompleteRaid(false, inventory);
            LayDown(gameObject);
            StartCoroutine(ReturnToBase());
        }

        /// <summary>
        /// Герой упал: больше не ходит и не стреляет, модель падает своей анимацией. Так же падает и в бою за базу.
        /// </summary>
        public static void LayDown(GameObject hero)
        {
            foreach (MonoBehaviour behaviour in hero.GetComponents<MonoBehaviour>())
            {
                if (!(behaviour is PlayerDeath) && !(behaviour is Health) && !(behaviour is HitFlash))
                {
                    behaviour.enabled = false;
                }
            }

            var controller = hero.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }

            // Аниматор сам не остановится: без смерти в нём ноги лежащего так и бежали бы дальше
            if (hero.TryGetComponent(out CharacterVisual visual) && visual.PlayDeath())
            {
                if (hero.TryGetComponent(out PlayerMelee melee))
                {
                    melee.FallWithBody();
                }
                return;
            }

            Transform body = hero.transform; // модели нет — кладём «кубики»
            body.rotation = Quaternion.Euler(-90f, body.eulerAngles.y, 0f);
            body.position = new Vector3(body.position.x, 0.5f, body.position.z);
        }

        private IEnumerator ReturnToBase()
        {
            yield return new WaitForSeconds(returnDelay);
            GameSession.Instance.ReturnToBase();
        }
    }
}
