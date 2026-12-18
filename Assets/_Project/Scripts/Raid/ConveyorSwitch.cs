using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Рубильник ленты: герой подошёл вплотную или попал в него — лента встаёт (насовсем).
    /// Лампа на рубильнике: зелёная — работает, красная — выключено.
    /// </summary>
    public class ConveyorSwitch : MonoBehaviour
    {
        [SerializeField] private ConveyorBelt belt;
        [SerializeField] private Renderer lamp;
        [SerializeField] private Material offMaterial;
        [SerializeField] private float touchDistance = 1.8f;

        private Transform player;
        private Health health;

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;
            if (TryGetComponent(out health))
            {
                health.Damaged += OnHit;
            }
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnHit;
            }
        }

        private void OnHit(float amount) => TurnOff();

        private void Update()
        {
            if (belt == null || !belt.IsRunning || player == null)
            {
                return;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude <= touchDistance * touchDistance)
            {
                TurnOff();
            }
        }

        private void TurnOff()
        {
            if (belt == null || !belt.IsRunning)
            {
                return;
            }
            belt.Stop();
            if (lamp != null && offMaterial != null)
            {
                lamp.sharedMaterial = offMaterial;
            }
            NoiseEvents.Emit(transform.position, 8f); // лязг рубильника
            RaidNotice.Show(Loc.Get("ui.raid.conveyor_off"));
        }

#if UNITY_EDITOR
        public void SetupInEditor(ConveyorBelt target, Renderer lampRenderer, Material off)
        {
            belt = target;
            lamp = lampRenderer;
            offMaterial = off;
        }
#endif
    }
}
