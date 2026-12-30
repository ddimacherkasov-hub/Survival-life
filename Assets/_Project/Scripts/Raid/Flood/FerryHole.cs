using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Пролом в настиле, где всплыл Паромщик: до конца боя там вода и ходить нельзя. Закрывается для ходьбы, только когда в нём никого нет:
    /// иначе герой или боссы застряли бы. Капитана у края доски не держат (<see cref="FerryPier.WeakPlanks"/>).
    /// </summary>
    public class FerryHole : MonoBehaviour
    {
        [SerializeField] private float radius = 1.5f;
        [SerializeField] private Collider block;
        [SerializeField] private NavMeshObstacle carve;
        [SerializeField] private ParticleSystem splash;

        private Transform hero;
        private Transform[] bosses = new Transform[0];
        private float opened;

        public float Radius => radius;
        public bool Closed => block != null && block.enabled;

        /// <summary>С этого мгновения Капитан может провалиться сюда снова.</summary>
        public float TrapReadyAt { get; set; }

        public void Open(Transform player, params Transform[] who)
        {
            hero = player;
            bosses = who;
            opened = Time.time;
            if (splash != null)
            {
                splash.Play();
            }
        }

        private void Update()
        {
            transform.localScale = Vector3.one * Mathf.SmoothStep(0.2f, 1f, Mathf.Clamp01((Time.time - opened) / 0.18f));
            if (Time.time - opened > 0.4f && Away(hero, 0.9f) && System.Array.TrueForAll(bosses, b => Away(b, 2f)))
            {
                transform.localScale = Vector3.one;
                block.enabled = true;
                carve.enabled = true;
                enabled = false;
            }
        }

        private bool Away(Transform who, float spare)
        {
            if (who == null)
            {
                return true;
            }
            Vector3 d = who.position - transform.position;
            d.y = 0f;
            return d.magnitude > radius + spare;
        }

#if UNITY_EDITOR
        public void SetupInEditor(float size, Collider wall, NavMeshObstacle hole, ParticleSystem burst)
        {
            radius = size;
            block = wall;
            carve = hole;
            splash = burst;
        }
#endif
    }
}
