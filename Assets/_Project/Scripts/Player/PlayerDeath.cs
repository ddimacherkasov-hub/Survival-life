using System.Collections;
using SurvivalLife.Combat;
using SurvivalLife.Items;
using SurvivalLife.Save;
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

            foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
            {
                if (behaviour != this && !(behaviour is Health) && !(behaviour is HitFlash))
                {
                    behaviour.enabled = false;
                }
            }

            var controller = GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }

            transform.rotation = Quaternion.Euler(-90f, transform.eulerAngles.y, 0f);
            transform.position = new Vector3(transform.position.x, 0.5f, transform.position.z);

            StartCoroutine(ReturnToBase());
        }

        private IEnumerator ReturnToBase()
        {
            yield return new WaitForSeconds(returnDelay);
            GameSession.Instance.ReturnToBase();
        }
    }
}
