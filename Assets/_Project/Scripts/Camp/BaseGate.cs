using System;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Ворота базы (юг). Пока тихо — открыты: герой выходит на площадку перед базой (торговец, гонец, гости).
    /// Начался бой — ночная орда или налёт рейдеров — створки закрываются, а герой, если был снаружи,
    /// забегает во двор. Бой кончился — ворота снова открыты.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public class BaseGate : MonoBehaviour
    {
        [SerializeField] private CampController camp;
        [SerializeField] private NightAttackController night;
        [SerializeField] private RaiderController raiders;
        [Tooltip("Створки: пивот — на петле, закрыто = поворот 0")]
        [SerializeField] private Transform leftLeaf;
        [SerializeField] private Transform rightLeaf;
        [Tooltip("Невидимая стенка в проёме — включена, пока ворота закрыты")]
        [SerializeField] private Collider blocker;
        [Tooltip("Линия ограды по Z: герой южнее — снаружи")]
        [SerializeField] private float fenceZ = -16f;
        [Tooltip("Куда забегает герой, если ворота закрылись, а он снаружи")]
        [SerializeField] private Vector3 insidePoint = new Vector3(0f, 0f, -14f);
        [SerializeField] private float openAngle = 95f;
        [SerializeField] private float swingSpeed = 160f;

        private bool initialized;
        private NightBattleView battle;

        public bool IsClosed { get; private set; }

        /// <summary>Ворота закрылись (true) / открылись (false).</summary>
        public event Action<bool> Changed;

        /// <summary>Бой на базе — ворота должны быть закрыты.</summary>
        public bool ShouldBeClosed => night != null && night.HoldsHero || raiders != null && raiders.IsBattle ||
                                      battle != null && battle.IsActive; // прорыв: лезут через пролом, а не в ворота

        /// <summary>Герой за оградой, на площадке перед воротами.</summary>
        public bool HeroOutside => camp != null && camp.Hero != null && camp.Hero.position.z < fenceZ;

        private void Start()
        {
            battle = FindAnyObjectByType<NightBattleView>();
            SetClosed(ShouldBeClosed, instant: true);
        }

        private void Update()
        {
            bool closed = ShouldBeClosed;
            if (closed != IsClosed || !initialized)
            {
                SetClosed(closed, instant: false);
            }
            float target = IsClosed ? 0f : openAngle;
            Swing(leftLeaf, target, Time.deltaTime);
            Swing(rightLeaf, -target, Time.deltaTime);
        }

        private void SetClosed(bool closed, bool instant)
        {
            bool changed = initialized && closed != IsClosed;
            initialized = true;
            IsClosed = closed;
            if (blocker != null)
            {
                blocker.enabled = closed;
            }
            if (closed && HeroOutside)
            {
                BringHeroInside();
            }
            if (instant)
            {
                Swing(leftLeaf, closed ? 0f : openAngle, float.MaxValue);
                Swing(rightLeaf, closed ? 0f : -openAngle, float.MaxValue);
            }
            if (changed)
            {
                Changed?.Invoke(closed);
            }
        }

        private void Swing(Transform leaf, float angle, float dt)
        {
            if (leaf == null)
            {
                return;
            }
            float current = leaf.localEulerAngles.y;
            float next = Mathf.MoveTowardsAngle(current, angle, swingSpeed * dt);
            leaf.localRotation = Quaternion.Euler(0f, next, 0f);
        }

        private void BringHeroInside()
        {
            Transform hero = camp.Hero;
            var controller = hero.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
            }
            hero.position = insidePoint + Vector3.up; // центр капсулы — на 1 м над землёй
            hero.rotation = Quaternion.identity;
            if (controller != null)
            {
                controller.enabled = true;
            }
        }

        public void SetupInEditor(CampController campController, NightAttackController nightAttacks,
            RaiderController raiderController, Transform left, Transform right, Collider gateBlocker, float fence,
            Vector3 inside)
        {
            camp = campController;
            night = nightAttacks;
            raiders = raiderController;
            leftLeaf = left;
            rightLeaf = right;
            blocker = gateBlocker;
            fenceZ = fence;
            insidePoint = inside;
        }
    }
}
