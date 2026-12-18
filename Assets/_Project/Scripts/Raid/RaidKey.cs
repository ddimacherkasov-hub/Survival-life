using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>Ключ от тайника на земле: блестит и крутится; герой подошёл — ключ у него (<see cref="StashGate.GiveKey"/>).</summary>
    public class RaidKey : MonoBehaviour
    {
        [SerializeField] private StashGate gate;
        [SerializeField] private float pickupDistance = 1.6f;
        [SerializeField] private Transform spin;

        private Transform player;
        private Vector3 basePosition;

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;
            basePosition = spin != null ? spin.localPosition : Vector3.zero;
        }

        private void Update()
        {
            if (spin != null)
            {
                spin.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
                spin.localPosition = basePosition + Vector3.up * (Mathf.Sin(Time.time * 3f) * 0.08f);
            }
            if (player == null || gate == null)
            {
                return;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude <= pickupDistance * pickupDistance)
            {
                gate.GiveKey();
                gameObject.SetActive(false);
            }
        }

#if UNITY_EDITOR
        public void SetupInEditor(StashGate stashGate, Transform spinTransform)
        {
            gate = stashGate;
            spin = spinTransform;
        }
#endif
    }
}
