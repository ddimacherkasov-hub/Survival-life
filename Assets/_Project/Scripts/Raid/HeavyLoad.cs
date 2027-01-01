using System;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Player;
using SurvivalLife.Visual;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Тяжёлая вещь, которую носят в руках (аккумулятор грузовика). Постоял рядом — поднял; герой идёт медленно и не стреляет.
    /// Огонь, удар, бросок или смена ствола — вещь падает под ноги, оружие снова в руках. Поднять можно когда угодно.
    /// Отдельной кнопки нет: на телефоне и так тесно.
    /// </summary>
    public class HeavyLoad : MonoBehaviour
    {
        [SerializeField] private HoldSpot pick;
        [SerializeField] private Transform view;
        [Tooltip("Доля обычной скорости с вещью в руках")]
        [SerializeField, Range(0.2f, 1f)] private float pace = 0.55f;
        [Tooltip("От середины вещи до ручки")]
        [SerializeField] private float handleAt = 0.33f;
        [Tooltip("Высота середины вещи, когда она лежит на земле")]
        [SerializeField] private float lying = 0.3f;
        [Tooltip("Шум, когда её бросили")]
        [SerializeField] private float noise = 12f;

        private PlayerShooter shooter;
        private PlayerMovement movement;
        private Health health;
        private LoadHands hands;
        private bool given;

        public bool Held { get; private set; }
        public HoldSpot Pick => pick;
        public Transform View => view;

        public event Action Taken;
        public event Action Dropped;

        private void Start()
        {
            GameObject hero = GameObject.FindWithTag("Player");
            shooter = hero.GetComponent<PlayerShooter>();
            movement = hero.GetComponent<PlayerMovement>();
            health = hero.GetComponent<Health>();
            health.Died += OnHeroDied;
            pick.Allowed = () => !Held && health.IsAlive && !movement.CombatAim;
            pick.Done += Take;
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Died -= OnHeroDied;
            }
        }

        private void Update()
        {
            if (pick.Running && movement.CombatAim)
            {
                pick.Interrupt(); // отстреливается рядом с ней — не хватать посреди боя
            }
        }

        private void Take()
        {
            Held = true;
            movement.Burden = pace;
            shooter.TakeLoad(Drop);
            if (hands == null && !shooter.TryGetComponent(out hands))
            {
                hands = shooter.gameObject.AddComponent<LoadHands>();
            }
            hands.Take(view, handleAt);
            SoundPlayer.PlayAt("pickup", view.position, 1f, 0.7f);
            Taken?.Invoke();
        }

        private void OnHeroDied() => shooter.FreeHands();

        private void Drop()
        {
            Held = false;
            movement.Burden = 1f;
            hands.Free();
            if (given)
            {
                gameObject.SetActive(false);
                return;
            }
            Transform hero = shooter.transform;
            Vector3 at = NavMesh.SamplePosition(hero.position + hero.forward * 0.7f - Vector3.up, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) ? hit.position : hero.position;
            transform.SetPositionAndRotation(new Vector3(at.x, 0f, at.z), Quaternion.Euler(0f, hero.eulerAngles.y, 0f));
            view.localPosition = Vector3.up * lying;
            view.localRotation = Quaternion.identity;
            pick.Disarm(); // сначала отойти: иначе снова окажется в руках
            SoundPlayer.PlayAt("switch_heavy", at, 0.8f, 0.8f);
            NoiseEvents.Emit(at, noise);
            Dropped?.Invoke();
        }

        /// <summary>Донёс и отдал: руки свободны, вещи больше нет.</summary>
        public void Give()
        {
            given = true;
            shooter.FreeHands();
        }

#if UNITY_EDITOR
        public void SetupInEditor(HoldSpot spot, Transform model, float handles, float onGround)
        {
            pick = spot;
            view = model;
            handleAt = handles;
            lying = onGround;
        }
#endif
    }
}
