using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Ирэн, инженер плотины. Не дала роте открыть затворы и сидит у неё в клетке. Ключ у бойца: блестит над его головой и виден на карте,
    /// убили бойца — ключ падает. Открыл клетку — идёт за героем, как Марта: по дороге светит катер, южным краем плотины он не достаёт.
    /// Ключ живёт один рейд, бойцы в следующем снова на местах.
    /// </summary>
    public partial class CityList
    {
        private const float KeyReach = 1.9f, KeyAbove = 2.7f, HolderSearch = 60f, DoorTurn = 105f;

        [Header("Ирэн")]
        [SerializeField] private string ireneLook = "Emma";
        [SerializeField] private Transform irene;
        [SerializeField] private RoofCamp.Person ireneHome;
        [Tooltip("Дверь клетки: поворачивается вокруг своего края")]
        [SerializeField] private Transform cageDoor;
        [SerializeField] private HoldSpot cageLock;
        [SerializeField] private Transform key;
        [Tooltip("Ключ у ближайшего отсюда бойца. Никого нет — лежит здесь")]
        [SerializeField] private Vector3 keyPlace;

        private RaiderAI holder;
        private Health holderHealth;
        private bool haveKey, keyLoose;
        private float nextIreneTell;

        /// <summary>Для проверок.</summary>
        public Transform Key => key;
        public RaiderAI KeyHolder => holder;
        public bool HaveKey => haveKey;

        private void SeatIrene()
        {
            Seat("irene", ireneLook, irene, CityStory.StatIrene, ireneHome);
            cageLock.Allowed = () => haveKey;
            cageLock.Done += () => StartCoroutine(OpenCage());
            float nearest = HolderSearch * HolderSearch;
            foreach (RaiderAI raider in FindObjectsByType<RaiderAI>())
            {
                float far = Flat(raider.transform.position - keyPlace).sqrMagnitude;
                if (raider.Data != null && raider.Data.ownArmy && !raider.IsDead && far < nearest)
                {
                    nearest = far;
                    holder = raider;
                }
            }
            holderHealth = holder != null ? holder.GetComponent<Health>() : null;
            key.gameObject.SetActive(true);
            map.AddMark(key, "key", "ui.map.legend.cage_key");
            if (holder == null)
            {
                DropKey(keyPlace);
            }
        }

        private void DropKey(Vector3 at)
        {
            keyLoose = true;
            key.position = NavMesh.SamplePosition(new Vector3(at.x, 0f, at.z), out NavMeshHit hit, 5f, NavMesh.AllAreas) ? hit.position : new Vector3(at.x, 0f, at.z);
        }

        private void TickIrene()
        {
            Escort one = escorts.Find(e => e.id == "irene");
            if (one == null || !one.body.Locked)
            {
                return;
            }
            if (!haveKey)
            {
                TickKey();
                if (!busy && !speaking && Time.time >= nextIreneTell && Near(one.body.transform, TalkRadius + 3f))
                {
                    nextIreneTell = Time.time + TellEvery + LineSeconds;
                    StartCoroutine(Lines("ui.raid.irene_1", "ui.raid.irene_key"));
                }
            }
        }

        private void TickKey()
        {
            key.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
            if (keyLoose)
            {
                if (Near(key, KeyReach))
                {
                    haveKey = true;
                    SoundPlayer.PlayAt("pickup", key.position);
                    map.RemoveMark(key);
                    key.gameObject.SetActive(false);
                    RaidNotice.Show(Loc.Get("ui.raid.irene_key_have"), 6f);
                }
                return;
            }
            if (holder == null || holder.IsDead || !holderHealth.IsAlive)
            {
                DropKey(holder != null ? holder.transform.position : key.position);
                RaidNotice.Show(Loc.Get("ui.raid.irene_key_drop"), 5f);
                return;
            }
            key.position = holder.transform.position + Vector3.up * (KeyAbove - holder.Data.scale + Mathf.Sin(Time.time * 3f) * 0.1f);
        }

        private IEnumerator OpenCage()
        {
            SoundPlayer.PlayAt("switch_heavy", cageLock.transform.position);
            foreach (Collider solid in cageDoor.GetComponentsInChildren<Collider>())
            {
                solid.enabled = false; // открытая створка героя не держит
            }
            foreach (NavMeshObstacle hole in cageDoor.GetComponentsInChildren<NavMeshObstacle>())
            {
                hole.enabled = false;
            }
            Quaternion shut = cageDoor.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
            {
                cageDoor.rotation = shut * Quaternion.Euler(0f, DoorTurn * Mathf.SmoothStep(0f, 1f, t), 0f);
                yield return null;
            }
            Escort one = escorts.Find(e => e.id == "irene");
            while (busy)
            {
                yield return null;
            }
            yield return CityStory.IsDry ? Take(one, "ui.raid.irene_2") : Take(one, "ui.raid.irene_2", "ui.raid.irene_3");
        }

#if UNITY_EDITOR
        public void SetupDamInEditor(Transform place, RoofCamp.Person roof, Transform door, HoldSpot latch, Transform cageKey, Vector3 keyAt)
        {
            irene = place;
            ireneHome = roof;
            ireneHome.look = ireneLook;
            cageDoor = door;
            cageLock = latch;
            key = cageKey;
            keyPlace = keyAt;
        }
#endif
    }
}
