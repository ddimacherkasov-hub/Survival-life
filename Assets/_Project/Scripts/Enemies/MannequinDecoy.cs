using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Двойник-манекен Конферансье: выглядит как он, но **без тени**. Попал — лопается конфетти (1 HP).
    /// Огонь сжигает сразу. Включает и расставляет босс при каждом прыжке.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class MannequinDecoy : MonoBehaviour
    {
        [SerializeField] private Material confettiMaterial;

        private Health health;
        private Transform lookTarget;

        private void Awake() => health = GetComponent<Health>();
        private void OnEnable() => health.Died += Pop;
        private void OnDisable() => health.Died -= Pop;

        /// <summary>Поставить на сцену и «оживить».</summary>
        public void Show(Vector3 position, Transform faceTarget)
        {
            transform.position = position;
            lookTarget = faceTarget;
            gameObject.SetActive(true);
            health.ResetHealth();
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                c.enabled = true;
            }
        }

        /// <summary>Убрать без конфетти (босс прыгает).</summary>
        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (lookTarget == null)
            {
                return;
            }
            Vector3 d = lookTarget.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 200f * Time.deltaTime);
            }
        }

        private void Pop()
        {
            ConfettiBurst.Spawn(transform.position + Vector3.up, 30, confettiMaterial, 7f);
            NoiseEvents.Emit(transform.position, 8f);
            gameObject.SetActive(false);
        }
    }
}
