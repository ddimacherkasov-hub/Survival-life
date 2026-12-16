using System.Collections;
using SurvivalLife.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Player
{
    /// <summary>
    /// Смерть героя. Пока базы нет — после паузы просто перезапускаем рейд.
    /// Позже здесь будет «возврат на базу без лута».
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerDeath : MonoBehaviour
    {
        [SerializeField] private float restartDelay = 2.5f;

        private Health health;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        private void OnEnable() => health.Died += OnDied;

        private void OnDisable() => health.Died -= OnDied;

        private void OnDied()
        {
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

            StartCoroutine(Restart());
        }

        private IEnumerator Restart()
        {
            yield return new WaitForSeconds(restartDelay);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
