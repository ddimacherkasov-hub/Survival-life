using System;
using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace SurvivalLife.Enemies
{
    /// <summary>
    /// Население больших карт по зонам (районам): у каждой зоны свой запас зомби, они стоят и бродят группами.
    /// • Вдали от героя (дальше <see cref="activeRadius"/>) зомби «спят» — не думают и не ходят; рядом — живые.
    ///   Так на карте 100+ зомби, а нагрузка как от 20–25.
    /// • Шум (стрельба, взрывы) будит спящих в округе и зовёт их на место шума.
    /// • Зачищенная зона со временем пополняется группой, пока герой далеко от неё.
    /// Ползунки плотности — в инспекторе этого объекта (генератор сцены задаёт их из описания локации).
    /// </summary>
    public class ZombieZoneSpawner : MonoBehaviour
    {
        [Serializable]
        public class Zone
        {
            public string name = "Zone";
            public Vector3 center;
            [Tooltip("Размер прямоугольника зоны (x — ширина, y — длина по z)")]
            public Vector2 size = new Vector2(40f, 40f);
            [Tooltip("Сколько зомби живёт в зоне")]
            [Min(0)] public int population = 8;
            [Tooltip("Размер группы (стайки)")]
            public Vector2Int groupSize = new Vector2Int(2, 4);
            [Tooltip("Только эти типы (id: armored, charred…); пусто — все типы локации. Охрана объекта и т. п.")]
            public string[] only = new string[0];
        }

        [SerializeField] private List<ZombieSpawner.Variant> variants = new List<ZombieSpawner.Variant>();
        [SerializeField] private Zone[] zones = new Zone[0];

        [Header("Плотность")]
        [Tooltip("Множитель населения всех зон (крутить для баланса: 1 — как задано)")]
        [Min(0f)] [SerializeField] private float populationMultiplier = 1f;
        [Tooltip("Ближе этого к герою зомби «живые», дальше — спят")]
        [SerializeField] private float activeRadius = 55f;
        [Tooltip("Через сколько секунд зачищенная зона получает новую группу")]
        [SerializeField] private float refillDelay = 60f;
        [Tooltip("Пополнять зону, только если герой дальше этого от её края")]
        [SerializeField] private float refillMinPlayerDistance = 30f;
        [Tooltip("Шум будит спящих в радиусе слышимости × это")]
        [SerializeField] private float noiseWakeMultiplier = 1.6f;
        [Tooltip("Разбуженный шумом не засыпает столько секунд")]
        [SerializeField] private float wakeHoldSeconds = 25f;
        [Tooltip("Не рожать ближе этого к герою")]
        [SerializeField] private float minSpawnDistance = 25f;
        [Tooltip("Предел зомби на карте")]
        [SerializeField] private int maxTotal = 160;

        private const float CheckInterval = 0.5f;
        private const int MaxGuests = 24;

        private List<ZombieAI>[] zoneAlive;
        private float[] nextRefill;
        private int[] crowd; // сколько зомби положено каждой зоне в этом рейде
        private readonly Dictionary<ZombieAI, float> awakeUntil = new Dictionary<ZombieAI, float>();
        private Transform player;
        private float nextCheck;

        /// <summary>Сколько зомби сейчас на карте (для отладки и тестов).</summary>
        public int Total
        {
            get
            {
                int total = 0;
                if (zoneAlive != null)
                {
                    foreach (List<ZombieAI> list in zoneAlive)
                    {
                        total += list.Count;
                    }
                }
                return total;
            }
        }

        private void OnEnable()
        {
            NoiseEvents.NoiseMade += OnNoise;
            NoiseEvents.AlarmRaised += OnAlarm;
        }

        private void OnDisable()
        {
            NoiseEvents.NoiseMade -= OnNoise;
            NoiseEvents.AlarmRaised -= OnAlarm;
        }

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            player = playerGo != null ? playerGo.transform : null;

            zoneAlive = new List<ZombieAI>[zones.Length + 1]; // последний — гости события, у них зоны нет
            zoneAlive[zones.Length] = new List<ZombieAI>();
            nextRefill = new float[zones.Length];
            crowd = Share(zones, populationMultiplier * RaidConditions.Zombies * RaidDanger.Zombies);
            for (int i = 0; i < zones.Length; i++)
            {
                zoneAlive[i] = new List<ZombieAI>();
                int target = crowd[i];
                int guard = 0;
                while (zoneAlive[i].Count < target && guard++ < 50)
                {
                    SpawnGroup(i, target - zoneAlive[i].Count, ignorePlayerDistance: false);
                }
                nextRefill[i] = Time.time + refillDelay;
            }
            UpdateDormancy();
        }

        private void Update()
        {
            if (Time.time < nextCheck || zoneAlive == null)
            {
                return;
            }
            nextCheck = Time.time + CheckInterval;

            for (int i = 0; i < zones.Length; i++)
            {
                zoneAlive[i].RemoveAll(z => z == null || z.IsDead);
                int missing = crowd[i] - zoneAlive[i].Count;
                if (missing <= 0)
                {
                    nextRefill[i] = Time.time + refillDelay;
                    continue;
                }
                if (Time.time >= nextRefill[i] && PlayerFarFrom(zones[i]) && Total < maxTotal)
                {
                    SpawnGroup(i, missing, ignorePlayerDistance: false);
                    nextRefill[i] = Time.time + refillDelay;
                }
            }
            zoneAlive[zones.Length].RemoveAll(z => z == null || z.IsDead);
            UpdateDormancy();
        }

        /// <summary>
        /// Зомби сверх населения зон — пришёл на шум события (<c>RaidEvents</c>). Предел карты его не касается: ночью на
        /// уровне III карта и так полная, а толпа всё равно должна прийти. null — гостей уже слишком много.
        /// </summary>
        public ZombieAI SpawnGuest(Vector3 position)
        {
            ZombieAI prefab = zoneAlive != null && zoneAlive[zones.Length].Count < MaxGuests ? PickPrefab(null) : null;
            if (prefab == null)
            {
                return null;
            }
            ZombieAI zombie = Instantiate(prefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            zombie.name = prefab.name + "_Guest_" + zoneAlive[zones.Length].Count;
            zoneAlive[zones.Length].Add(zombie);
            return zombie;
        }

        /// <summary>Здесь сегодня людно: во столько раз больше обычного. Звать до начала рейда (Awake или ранний Start).</summary>
        public void Crowd(float times) => populationMultiplier *= times;

        /// <summary>
        /// Сколько зомби в каждой зоне. Дробный остаток переходит в следующую: иначе прибавка ночи и уровня опасности
        /// в зонах по 1–3 зомби терялась бы при округлении (Научный комплекс на уровне II был так же пуст, как на I).
        /// </summary>
        public static int[] Share(Zone[] zones, float times)
        {
            var shares = new int[zones.Length];
            float want = 0f;
            int given = 0;
            for (int i = 0; i < zones.Length; i++)
            {
                want += zones[i].population * times;
                shares[i] = Mathf.Max(0, Mathf.FloorToInt(want + 0.5001f) - given);
                given += shares[i];
            }
            return shares;
        }

        private bool PlayerFarFrom(Zone zone)
        {
            if (player == null)
            {
                return true;
            }
            Vector3 p = player.position;
            float dx = Mathf.Max(0f, Mathf.Abs(p.x - zone.center.x) - zone.size.x * 0.5f);
            float dz = Mathf.Max(0f, Mathf.Abs(p.z - zone.center.z) - zone.size.y * 0.5f);
            return dx * dx + dz * dz >= refillMinPlayerDistance * refillMinPlayerDistance;
        }

        private void UpdateDormancy()
        {
            if (player == null)
            {
                return;
            }
            Vector3 p = player.position;
            float sleepSqr = (activeRadius + 5f) * (activeRadius + 5f); // запас, чтобы не дёргались на границе
            float wakeSqr = activeRadius * activeRadius;
            foreach (List<ZombieAI> list in zoneAlive)
            {
                foreach (ZombieAI zombie in list)
                {
                    if (zombie == null || zombie.IsDead)
                    {
                        continue;
                    }
                    Vector3 d = zombie.transform.position - p;
                    float sqr = d.x * d.x + d.z * d.z;
                    if (zombie.IsDormant)
                    {
                        if (sqr <= wakeSqr)
                        {
                            zombie.SetDormant(false);
                        }
                    }
                    else if (sqr > sleepSqr && !zombie.IsBusy &&
                             (!awakeUntil.TryGetValue(zombie, out float until) || Time.time >= until))
                    {
                        zombie.SetDormant(true);
                        awakeUntil.Remove(zombie);
                    }
                }
            }
        }

        private void OnNoise(Vector3 position, float radius) => WakeSleepers(position, radius * RaidConditions.EnemyHearing, 0f);

        /// <summary>Сигнализация: спящие в радиусе просыпаются и бегут к герою, а не к машине.</summary>
        private void OnAlarm(Vector3 position, float radius, float seconds) => WakeSleepers(position, radius, seconds);

        private void WakeSleepers(Vector3 position, float radius, float huntSeconds)
        {
            if (zoneAlive == null)
            {
                return;
            }
            float wakeRadius = radius * noiseWakeMultiplier;
            float sqr = wakeRadius * wakeRadius;
            foreach (List<ZombieAI> list in zoneAlive)
            {
                foreach (ZombieAI zombie in list)
                {
                    if (zombie == null || zombie.IsDead || !zombie.IsDormant)
                    {
                        continue;
                    }
                    Vector3 d = zombie.transform.position - position;
                    if (d.x * d.x + d.z * d.z <= sqr)
                    {
                        awakeUntil[zombie] = Time.time + wakeHoldSeconds;
                        if (huntSeconds > 0f)
                        {
                            zombie.HuntPlayer(huntSeconds);
                        }
                        else
                        {
                            zombie.WakeAndInvestigate(position);
                        }
                    }
                }
            }
        }

        private void SpawnGroup(int zoneIndex, int limit, bool ignorePlayerDistance)
        {
            Zone zone = zones[zoneIndex];
            int size = Mathf.Min(limit, Random.Range(zone.groupSize.x, zone.groupSize.y + 1));
            if (size <= 0)
            {
                return;
            }
            if (!TryPickPoint(zone, ignorePlayerDistance, out Vector3 center))
            {
                return;
            }
            for (int i = 0; i < size; i++)
            {
                ZombieAI prefab = PickPrefab(zone);
                if (prefab == null)
                {
                    return;
                }
                Vector3 offset = Random.insideUnitSphere * 2.5f;
                offset.y = 0f;
                Vector3 position = center + offset;
                // На крышу машины или ящика рядом не ставим: тогда в середину группы
                position = NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas) &&
                           Mathf.Abs(hit.position.y - center.y) < 0.8f ? hit.position : center;
                ZombieAI zombie = Instantiate(prefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                zombie.name = prefab.name + "_" + zone.name + "_" + zoneAlive[zoneIndex].Count;
                if (player != null && Vector3.Distance(position, player.position) > activeRadius)
                {
                    zombie.SetDormant(true); // далеко от героя — рождается спящим
                }
                zoneAlive[zoneIndex].Add(zombie);
            }
        }

        private bool TryPickPoint(Zone zone, bool ignorePlayerDistance, out Vector3 point)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var candidate = new Vector3(
                    zone.center.x + (Random.value - 0.5f) * zone.size.x,
                    0f,
                    zone.center.z + (Random.value - 0.5f) * zone.size.y);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 4f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y) > 1.2f)
                {
                    continue;
                }
                if (!ignorePlayerDistance && player != null &&
                    Vector3.Distance(hit.position, player.position) < minSpawnDistance)
                {
                    continue;
                }
                point = hit.position;
                return true;
            }
            point = zone.center;
            return false;
        }

        /// <summary>Подходит ли тип зомби зоне (поле only: id в конце имени префаба, P_Zombie_Armored → armored).</summary>
        private static bool Allowed(Zone zone, ZombieSpawner.Variant v)
        {
            if (v == null || v.prefab == null)
            {
                return false;
            }
            if (zone == null || zone.only == null || zone.only.Length == 0)
            {
                return true;
            }
            foreach (string id in zone.only)
            {
                if (!string.IsNullOrEmpty(id) && v.prefab.name.EndsWith(id, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private ZombieAI PickPrefab(Zone zone)
        {
            float total = 0f;
            foreach (ZombieSpawner.Variant v in variants)
            {
                if (Allowed(zone, v))
                {
                    total += v.weight;
                }
            }
            if (total <= 0f && zone != null && zone.only != null && zone.only.Length > 0)
            {
                return PickPrefab(null); // таких типов на локации нет — любой
            }
            if (total <= 0f)
            {
                return null;
            }
            float roll = Random.value * total;
            foreach (ZombieSpawner.Variant v in variants)
            {
                if (!Allowed(zone, v))
                {
                    continue;
                }
                roll -= v.weight;
                if (roll <= 0f)
                {
                    return v.prefab;
                }
            }
            return variants[variants.Count - 1].prefab;
        }

        private void OnDrawGizmos()
        {
            if (zones == null)
            {
                return;
            }
            foreach (Zone zone in zones)
            {
                Gizmos.color = new Color(0.4f, 0.9f, 0.3f, 0.6f);
                Gizmos.DrawWireCube(zone.center + Vector3.up, new Vector3(zone.size.x, 2f, zone.size.y));
            }
        }
    }
}
