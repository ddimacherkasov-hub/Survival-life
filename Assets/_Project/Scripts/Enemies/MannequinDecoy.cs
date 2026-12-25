using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Visual;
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
        private RingmasterBody body;

        /// <summary>Лопнул от попадания (не когда его убрал босс). Точка — где стоял.</summary>
        public event System.Action<Vector3> Popped;

        private void Awake() => health = GetComponent<Health>();
        private void OnEnable() => health.Died += Pop;
        private void OnDisable() => health.Died -= Pop;

        /// <summary>
        /// Надеть модель босса (раз, до первого выхода). Теней у модели нет — по ним двойника и отличают.
        /// Аниматор настраивается только у включённого объекта, поэтому двойник на миг включается.
        /// </summary>
        public void Dress(CharacterSkin skin, float bodyScale, Material trailMaterial)
        {
            bool active = gameObject.activeSelf;
            gameObject.SetActive(true);
            body = RingmasterBody.Attach(CharacterVisual.Attach(gameObject, skin, bodyScale), trailMaterial);
            if (body != null)
            {
                body.CastNoShadows();
            }
            gameObject.SetActive(active);
        }

        /// <summary>Повторить жест босса: иначе настоящего выдало бы движение, а не тень.</summary>
        public void Perform(string action, float windup)
        {
            if (body != null && gameObject.activeSelf)
            {
                body.Perform(action, windup);
            }
        }

        /// <summary>Поставить на сцену и «оживить».</summary>
        /// <param name="delay">Через сколько секунд станет виден: отсюда только что прыгнул босс.</param>
        public void Show(Vector3 position, Transform faceTarget, float delay = 0f)
        {
            transform.position = position;
            lookTarget = faceTarget;
            gameObject.SetActive(true);
            health.ResetHealth();
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                c.enabled = true;
            }
            if (body != null)
            {
                if (lookTarget != null)
                {
                    body.LookAt(lookTarget.position);
                }
                body.Appear(delay);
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
            Popped?.Invoke(transform.position);
        }
    }
}
