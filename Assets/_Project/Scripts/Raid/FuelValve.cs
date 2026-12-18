using System.Collections;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Вентиль на трубе (Нефтебаза). Подошёл вплотную — герой крутит штурвал. Два вида:
    /// • <see cref="Mode.OpenTrough"/> — топливо течёт по лотку (лужи <see cref="OilPuddle"/> появляются одна за другой).
    ///   Подожги (граната, Молотов, бочка) — огненная стена между тобой и толпой.
    /// • <see cref="Mode.CloseStashFire"/> — задвижка магистрали: огонь у бункера-тайника гаснет через
    ///   <see cref="fireOutDelay"/> с, тайник (<see cref="StashGate"/>) открывается.
    /// </summary>
    public class FuelValve : MonoBehaviour
    {
        public enum Mode { OpenTrough, CloseStashFire }

        [SerializeField] private Mode mode;
        [Tooltip("Штурвал — крутится")]
        [SerializeField] private Transform wheel;
        [SerializeField] private float useDistance = 2.6f;
        [Header("Лоток")]
        [Tooltip("Лужи по лотку (выключены до открытия)")]
        [SerializeField] private GameObject[] troughPuddles = new GameObject[0];
        [SerializeField] private float flowInterval = 0.25f;
        [Header("Тайник")]
        [SerializeField] private StashGate gate;
        [Tooltip("Огонь у ворот тайника (уничтожается, когда задвижка перекрыта)")]
        [SerializeField] private GameObject[] stashFires = new GameObject[0];
        [SerializeField] private float fireOutDelay = 10f;

        private Transform player;
        private bool used;

        public bool Used => used;

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;
            foreach (GameObject puddle in troughPuddles)
            {
                if (puddle != null)
                {
                    puddle.SetActive(false);
                }
            }
        }

        private void Update()
        {
            if (used || player == null)
            {
                return;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            if (d.magnitude <= useDistance)
            {
                used = true;
                StartCoroutine(Spin());
                StartCoroutine(mode == Mode.OpenTrough ? Flow() : CloseFire());
            }
        }

        private IEnumerator Spin()
        {
            NoiseEvents.Emit(transform.position, 8f); // скрип штурвала
            for (float t = 0f; t < 1.2f && wheel != null; t += Time.deltaTime)
            {
                wheel.Rotate(0f, 0f, 420f * Time.deltaTime, Space.Self);
                yield return null;
            }
        }

        private IEnumerator Flow()
        {
            RaidNotice.Show(Loc.Get("ui.raid.valve_trough"));
            foreach (GameObject puddle in troughPuddles)
            {
                if (puddle != null)
                {
                    puddle.SetActive(true);
                }
                yield return new WaitForSeconds(flowInterval);
            }
        }

        private IEnumerator CloseFire()
        {
            RaidNotice.Show(Loc.Get("ui.raid.valve_closed"));
            yield return new WaitForSeconds(fireOutDelay);
            foreach (GameObject fire in stashFires)
            {
                if (fire != null)
                {
                    Destroy(fire);
                }
            }
            if (gate != null)
            {
                gate.PowerOpen();
            }
            RaidNotice.Show(Loc.Get("ui.raid.stash_fire_out"));
        }

#if UNITY_EDITOR
        public void SetupTroughInEditor(Transform wheelTransform, GameObject[] puddles)
        {
            mode = Mode.OpenTrough;
            wheel = wheelTransform;
            troughPuddles = puddles;
        }

        public void SetupStashInEditor(Transform wheelTransform, StashGate stashGate, GameObject[] fires)
        {
            mode = Mode.CloseStashFire;
            wheel = wheelTransform;
            gate = stashGate;
            stashFires = fires;
        }
#endif
    }
}
