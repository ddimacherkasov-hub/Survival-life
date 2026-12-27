using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Первый рейд на ферму — урок: мертвецы приходят по одному, когда до них дошло дело, слабые и медленные; погибнуть
    /// нельзя; в ящиках ровно то, что нужно для первых построек; выход открывается, когда всё показано.
    /// Шаги и тексты — <c>UI/RaidTutorial</c>, он и говорит, какой сейчас шаг (<see cref="Tick"/>). Урок идёт, пока с фермы ни разу
    /// не вернулись живым и обучение не выключено. Вернулся живым — ферма закрыта насовсем (<c>LocationData.oneTime</c>).
    /// </summary>
    [DefaultExecutionOrder(-50)] // решает раньше, чем спавнер, засада и выжившие начнут
    public class FarmLesson : MonoBehaviour
    {
        private const float SpawnNear = 12f, SpawnFar = 20f;
        private const float HuntSeconds = 3f;
        private const float ExitNotice = 1.5f; // за сколько метров до круга сказать, что закрыто

        [SerializeField] private FarmLessonSettings settings;
        [SerializeField] private ZombieSpawner spawner;
        [SerializeField] private RaiderAmbush ambush;
        [SerializeField] private RescueSpawner rescue;
        [SerializeField] private ExtractionZone exit;
        [SerializeField] private ZombieAI zombiePrefab;
        [Tooltip("Где бродят двое, пока герой обыскивает остальные ящики")]
        [SerializeField] private Vector3[] strollers = new Vector3[0];

        private Health hero;
        private ZombieAI pupil;     // мертвец, на котором учимся сейчас
        private float nextZombieAt = -1f;
        private bool strollersOut;
        private bool exitClosed;
        private bool walkedAway;    // урок начинается у выхода: подсказка — когда ушёл и вернулся
        private int kitsGiven;

        /// <summary>Идёт урок (не просто рейд на ферму).</summary>
        public bool On { get; private set; }

        public FarmLessonSettings Settings => settings;

        public RescueSurvivor Survivor => rescue != null ? rescue.Survivor : null;

        /// <summary>Мертвец урока, пока он жив.</summary>
        public ZombieAI Zombie => pupil != null && !pupil.IsDead ? pupil : null;

        /// <summary>Герой пришёл к выходу, а тот ещё закрыт.</summary>
        public bool AtClosedExit => exitClosed && walkedAway && HeroToExit <= exit.Radius + ExitNotice;

        private float HeroToExit
        {
            get
            {
                Vector3 way = hero != null ? hero.transform.position - exit.transform.position : Vector3.zero;
                way.y = 0f;
                return way.magnitude;
            }
        }

        private static bool Due
        {
            get
            {
                GameSession session = GameSession.Instance;
                TutorialState tutorial = session != null ? session.Camp.tutorial : null;
                return tutorial != null && !tutorial.skipped && session.RaidsSurvivedAt(RaidStats.CurrentLocationId()) == 0;
            }
        }

        private void Start()
        {
            if (settings == null || spawner == null || !Due)
            {
                return;
            }
            On = true;
            spawner.enabled = false;
            if (ambush != null)
            {
                ambush.enabled = false;
            }
            if (exit != null)
            {
                exit.SetClosed(true);
                exitClosed = true;
            }
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.GetComponent<Health>() : null;
            if (hero != null)
            {
                hero.Lowest = hero.Max * settings.lowestHealth;
            }
            foreach (LootContainer crate in FindObjectsByType<LootContainer>())
            {
                crate.Opening += FillCrate;
            }
            if (rescue != null)
            {
                rescue.Spawned += OnSurvivor;
            }
        }

        private void OnDestroy()
        {
            if (rescue != null)
            {
                rescue.Spawned -= OnSurvivor;
            }
        }

        private void OnSurvivor(RescueSurvivor survivor)
        {
            survivor.Quiet = true; // зовёт, когда до него дойдёт дело
            survivor.LowestHealth = settings.lowestHealth;
        }

        private void FillCrate(LootContainer crate)
        {
            if (On && kitsGiven < settings.kits.Length)
            {
                crate.Fill(settings.kits[kitsGiven++].items);
            }
        }

        // ---------- Ход урока ----------

        /// <summary>
        /// Раз в несколько кадров от обучения: needZombie — сейчас учимся на мертвеце, roam — пора выпускать двоих к ящикам,
        /// call — выживший зовёт, open — всё показано, выход открыт.
        /// </summary>
        public void Tick(bool needZombie, bool roam, bool call, bool open)
        {
            if (!On)
            {
                return;
            }
            if (GameSession.Instance.Camp.tutorial.skipped)
            {
                Finish();
                return;
            }
            walkedAway |= exitClosed && HeroToExit > exit.Radius + ExitNotice * 2f;
            if (needZombie)
            {
                BringZombie();
            }
            if (roam && !strollersOut)
            {
                strollersOut = true;
                foreach (Vector3 place in strollers)
                {
                    Spawn(place);
                }
            }
            if (call && Survivor != null)
            {
                Survivor.Quiet = false;
            }
            if (open)
            {
                OpenExit();
            }
        }

        /// <summary>Патронов нет совсем, а урок стрельбы не закончен — немного подкинуть.</summary>
        public void SpareAmmo(PlayerShooter shooter, Inventory inventory)
        {
            if (On && shooter != null && inventory != null && !shooter.IsReloading && shooter.AmmoInMagazine + shooter.ReserveAmmo == 0
                && shooter.Weapon != null && shooter.Weapon.ammoItem != null)
            {
                inventory.PickUp(shooter.Weapon.ammoItem, settings.spareAmmo);
            }
        }

        /// <summary>Обучение выключили посреди урока: дальше обычный рейд.</summary>
        private void Finish()
        {
            On = false;
            if (hero != null)
            {
                hero.Lowest = 0f;
            }
            if (Survivor != null)
            {
                Survivor.Quiet = false;
            }
            OpenExit();
            spawner.enabled = true;
        }

        private void OpenExit()
        {
            if (exitClosed)
            {
                exitClosed = false;
                exit.SetClosed(false);
            }
        }

        private void BringZombie()
        {
            if (Zombie != null)
            {
                Zombie.HuntPlayer(HuntSeconds); // идёт к герою, даже если не видит
                return;
            }
            if (nextZombieAt < 0f)
            {
                nextZombieAt = Time.time + settings.zombieDelay;
            }
            else if (Time.time >= nextZombieAt && TryFindPlace(out Vector3 place))
            {
                nextZombieAt = -1f;
                pupil = Spawn(place);
            }
        }

        private ZombieAI Spawn(Vector3 place)
        {
            Vector3 toHero = hero != null ? hero.transform.position - place : Vector3.back;
            toHero.y = 0f;
            ZombieAI zombie = Instantiate(zombiePrefab, place, Quaternion.LookRotation(toHero.sqrMagnitude > 0.01f ? toHero : Vector3.back));
            zombie.Weaken(settings.zombieHealth, settings.zombieSpeed, settings.zombieDamage);
            if (zombie.TryGetComponent(out LootDropOnDeath drop))
            {
                drop.enabled = false; // добыча урока — в ящиках
            }
            return zombie;
        }

        /// <summary>Ближайшее место за краем экрана, откуда можно дойти: на глазах мертвец не появляется.</summary>
        private bool TryFindPlace(out Vector3 place)
        {
            place = Vector3.zero;
            if (hero == null || !NavMesh.SamplePosition(hero.transform.position, out NavMeshHit from, 3f, NavMesh.AllAreas))
            {
                return false;
            }
            Camera view = Camera.main;
            var path = new NavMeshPath();
            bool found = false;
            for (float distance = SpawnNear; distance <= SpawnFar; distance += 2f)
            {
                int turn = Random.Range(0, 12);
                for (int i = 0; i < 12; i++)
                {
                    Vector3 side = Quaternion.Euler(0f, (i + turn) * 30f, 0f) * Vector3.forward;
                    if (!NavMesh.SamplePosition(from.position + side * distance, out NavMeshHit hit, 1f, NavMesh.AllAreas) ||
                        !NavMesh.CalculatePath(from.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                    {
                        continue;
                    }
                    place = hit.position;
                    found = true;
                    if (view == null || !Seen(view, hit.position + Vector3.up))
                    {
                        return true;
                    }
                }
            }
            return found; // всё на виду — тогда самое дальнее
        }

        private static bool Seen(Camera view, Vector3 point)
        {
            Vector3 p = view.WorldToViewportPoint(point);
            return p.z > 0f && p.x > -0.04f && p.x < 1.04f && p.y > -0.06f && p.y < 1.04f;
        }

#if UNITY_EDITOR
        public void SetupInEditor(FarmLessonSettings numbers, ZombieSpawner zombies, RaiderAmbush raiders, RescueSpawner people,
            ExtractionZone way, ZombieAI walker, Vector3[] strollerPlaces)
        {
            settings = numbers;
            spawner = zombies;
            ambush = raiders;
            rescue = people;
            exit = way;
            zombiePrefab = walker;
            strollers = strollerPlaces;
        }
#endif
    }
}
