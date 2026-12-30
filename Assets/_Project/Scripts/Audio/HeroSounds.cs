using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Player;
using SurvivalLife.Raid;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Всё, что слышно от героя: выстрелы, перезарядка, смена оружия, броски, шаги, боль, лечение, сердце,
    /// обыск ящиков, находки, выход из рейда. Работает и в рейде, и на базе (там — в основном шаги).
    /// </summary>
    public class HeroSounds : MonoBehaviour
    {
        private const float SamePoint = 0.05f;
        private const float Teleport = 3f;

        private PlayerMovement movement;
        private PlayerShooter shooter;
        private GrenadeThrower thrower;
        private Health health;
        private Inventory inventory;
        private LootSearcher searcher;
        private ExtractionZone[] exits = new ExtractionZone[0];
        private HeroProgress progress;

        private Vector3 lastPosition;
        private float walked;
        private string steps = "step_dirt";
        private StepGround ground; // что под ногами в каждой точке сцены
        private Camp.LivingRooms rooms;
        private Camp.DayCycle day;

        private WeaponData lastWeapon;
        private int lastAmmo;
        private bool wasReloading;
        private ItemData lastThrowable;
        private int lastThrowableCount;
        private int lastItemCount;
        private int lastEquipped;
        private int lastLevel;
        private float quietUntil;
        private float nextHeartbeat;
        private float nextRummage;
        private float nextExitTick;
        private bool exitDone;
        private float nextLookup;

        private void Awake()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            NoiseEvents.NoiseMade += OnNoise;
            Adopt();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            NoiseEvents.NoiseMade -= OnNoise;
            Release();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Adopt();

        private void Release()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Healed -= OnHealed;
                health.Died -= OnDied;
            }
            if (inventory != null)
            {
                inventory.Changed -= OnInventoryChanged;
            }
            if (searcher != null)
            {
                searcher.ContainerOpened -= OnContainerOpened;
            }
        }

        /// <summary>Герой на сцене сменился (бой за базу): слушать нового.</summary>
        public void Adopt()
        {
            Release();
            shooter = null;
            thrower = null;
            health = null;
            inventory = null;
            searcher = null;
            exitDone = false;
            quietUntil = Time.time + 1.5f; // рюкзак и оружие раскладываются по местам — это не находки

            SceneKind scene = SoundScene.Current;
            movement = scene == SceneKind.Raid || scene == SceneKind.Base ? FindAnyObjectByType<PlayerMovement>() : null;
            day = scene == SceneKind.Base ? FindAnyObjectByType<Camp.DayCycle>() : null;
            exits = scene == SceneKind.Raid ? FindObjectsByType<ExtractionZone>() : new ExtractionZone[0];
            SoundLibrary library = SoundPlayer.Library;
            LocationSound place = library == null ? null
                : scene == SceneKind.Raid ? library.ForLocation(SoundScene.LocationId) : library.baseCamp;
            steps = place != null ? place.steps : "step_dirt";
            ground = movement != null ? StepGround.Load(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name) : null;
            rooms = scene == SceneKind.Base ? FindAnyObjectByType<Camp.LivingRooms>() : null;
            if (movement == null)
            {
                return;
            }

            movement.TryGetComponent(out shooter);
            movement.TryGetComponent(out thrower);
            movement.TryGetComponent(out health);
            movement.TryGetComponent(out inventory);
            movement.TryGetComponent(out searcher);
            lastPosition = movement.transform.position;
            lastWeapon = null;
            lastThrowable = null;
            wasReloading = false;
            if (health != null)
            {
                health.Damaged += OnDamaged;
                health.Healed += OnHealed;
                health.Died += OnDied;
            }
            if (inventory != null)
            {
                inventory.Changed += OnInventoryChanged;
                lastItemCount = CountItems();
                lastEquipped = CountEquipped();
            }
            if (searcher != null)
            {
                searcher.ContainerOpened += OnContainerOpened;
            }
        }

        private void LateUpdate()
        {
            CheckLevel();
            if (movement == null || Time.timeScale <= 0f)
            {
                return;
            }
            Walk();
            if (health != null && !health.IsAlive)
            {
                return;
            }
            Weapons();
            Throwables();
            Heart();
            Search();
            Exit();
        }

        // ---------- Шаги ----------

        private void Walk()
        {
            Vector3 position = movement.transform.position;
            Vector3 moved = position - lastPosition;
            moved.y = 0f;
            lastPosition = position;
            float distance = moved.magnitude;
            if (distance > Teleport)
            {
                return;
            }
            if (!movement.IsMoving)
            {
                walked = 0f;
                return;
            }
            walked += distance;
            float length = SoundPlayer.Library != null ? SoundPlayer.Library.heroStepLength : 1.9f;
            if (walked >= length)
            {
                walked -= length;
                Step(position);
            }
        }

        private void Step(Vector3 position)
        {
            if (rooms != null && rooms.HeroInside)
            {
                SoundPlayer.PlayAt("step_wood", position); // пол Дома — доски, в палатке — настил
                return;
            }
            if (day != null && day.WeatherAmount(Camp.SeasonWeather.Snow) > 0.5f)
            {
                SoundPlayer.PlayAt("step_snow", position);
                return;
            }
            if (FloodWater.IsWet(position))
            {
                SoundPlayer.PlayAt("step_water", position); // мелкая вода Затопленного города
                return;
            }
            if (ground == null || !ground.TryGet(position, out StepSurface surface, out bool roof))
            {
                SoundPlayer.PlayAt(steps, position);
                return;
            }
            SoundPlayer.PlayAt("step_" + StepGround.Names[(int)surface], position);
            if (day == null && RaidConditions.Current.Weather == RaidWeather.Rain && !roof && surface != StepSurface.Water)
            {
                SoundPlayer.PlayAt("step_water", position, 0.4f); // мокро: поверх обычного шага тихий всплеск
            }
        }

        // ---------- Оружие ----------

        /// <summary>Герой шумит ровно в своей точке и с радиусом оружия, а патронов стало меньше — значит, выстрелил.</summary>
        private void OnNoise(Vector3 position, float radius)
        {
            if (shooter == null || shooter.Weapon == null || shooter.AmmoInMagazine >= lastAmmo ||
                shooter.Weapon != lastWeapon || !Mathf.Approximately(radius, shooter.StatsOf(shooter.Weapon).Noise) ||
                (position - shooter.transform.position).sqrMagnitude > SamePoint * SamePoint)
            {
                return;
            }
            lastAmmo = shooter.AmmoInMagazine;
            if (SoundPlayer.Library != null)
            {
                SoundPlayer.PlayAt(SoundPlayer.Library.ForWeapon(shooter.Weapon).shot, position,
                    shooter.IsSilenced ? 0.4f : 1f, shooter.IsSilenced ? 1.25f : 1f);
            }
        }

        private void Weapons()
        {
            if (shooter == null || SoundPlayer.Library == null)
            {
                return;
            }
            WeaponData weapon = shooter.Weapon;
            if (weapon != lastWeapon)
            {
                if (lastWeapon != null && Time.time >= quietUntil)
                {
                    SoundPlayer.Play("weapon_swap");
                }
                lastWeapon = weapon;
                wasReloading = false;
            }
            if (shooter.IsReloading && !wasReloading)
            {
                SoundPlayer.Play(SoundPlayer.Library.ForWeapon(weapon).reload, 1f, 1f, 0.1f);
            }
            wasReloading = shooter.IsReloading;
            lastAmmo = shooter.AmmoInMagazine;

            if (lastAmmo <= 0 && !shooter.IsReloading && shooter.ReserveAmmo <= 0 && FirePressed())
            {
                SoundPlayer.Play("dry_fire");
            }
        }

        private static bool FirePressed()
        {
            if (Gamepad.current != null && Gamepad.current.rightTrigger.wasPressedThisFrame ||
                KeyBindings.WasPressed(KeyBindings.Fire))
            {
                return true; // экранная кнопка «Огонь» — это тоже правый курок
            }
            return !Application.isMobilePlatform && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
                   (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
        }

        private void Throwables()
        {
            if (thrower == null)
            {
                return;
            }
            ItemData item = thrower.SelectedItem;
            int count = thrower.SelectedCount;
            if (item != null && item == lastThrowable && count == lastThrowableCount - 1 && Time.time >= quietUntil)
            {
                SoundPlayer.Play("throw");
            }
            lastThrowable = item;
            lastThrowableCount = count;
        }

        // ---------- Здоровье ----------

        private void OnDamaged(float amount)
        {
            if (health.IsAlive && SoundPlayer.Library != null && amount >= SoundPlayer.Library.quietDamage)
            {
                SoundPlayer.PlayAt("punch", health.transform.position);
                SoundPlayer.Play("hero_hurt");
            }
        }

        private void OnHealed(float amount)
        {
            if (amount >= 5f) // понемногу лечит навык — без звука
            {
                SoundPlayer.Play("heal");
            }
        }

        private void OnDied() => SoundPlayer.Play("hero_death");

        private void Heart()
        {
            if (health == null || SoundPlayer.Library == null || Time.time < nextHeartbeat ||
                health.Current > health.Max * SoundPlayer.Library.heartbeatBelow)
            {
                return;
            }
            nextHeartbeat = Time.time + 1.05f;
            SoundPlayer.Play("heartbeat");
        }

        // ---------- Добыча ----------

        private void OnInventoryChanged()
        {
            int items = CountItems();
            int equipped = CountEquipped();
            if (Time.time >= quietUntil)
            {
                if (equipped != lastEquipped)
                {
                    SoundPlayer.PlayUi("ui_equip");
                }
                else if (items > lastItemCount)
                {
                    SoundPlayer.Play("pickup");
                }
            }
            lastItemCount = items;
            lastEquipped = equipped;
        }

        private int CountItems()
        {
            int total = 0;
            foreach (ItemStack stack in inventory.AllStacks)
            {
                if (stack != null && !stack.IsEmpty)
                {
                    total += stack.count;
                }
            }
            return total;
        }

        private int CountEquipped()
        {
            int total = 0;
            foreach (ItemStack stack in inventory.Equipped)
            {
                if (stack != null && !stack.IsEmpty)
                {
                    total++;
                }
            }
            return total;
        }

        private void Search()
        {
            if (searcher == null || searcher.Progress <= 0f || searcher.Progress >= 1f || Time.time < nextRummage)
            {
                return;
            }
            nextRummage = Time.time + Random.Range(0.45f, 0.7f);
            SoundPlayer.PlayAt("rummage", movement.transform.position);
        }

        private void OnContainerOpened(LootContainer container)
        {
            SoundPlayer.PlayAt("crate_open", container != null ? container.transform.position : movement.transform.position);
        }

        // ---------- Выход и уровень ----------

        private void Exit()
        {
            foreach (ExtractionZone exit in exits)
            {
                if (exit == null || exit.Progress <= 0f)
                {
                    continue;
                }
                if (exit.Progress >= 1f)
                {
                    if (!exitDone)
                    {
                        exitDone = true; // вышел: PlayerInside зона уже сбросила, смотрим только на время
                        SoundPlayer.PlayUi("exit_done");
                    }
                }
                else if (exit.PlayerInside && Time.time >= nextExitTick)
                {
                    exitDone = false; // в прошлый раз решил остаться
                    nextExitTick = Time.time + (exit.TimeLeft <= 3f ? 0.5f : 1f);
                    SoundPlayer.Play("exit_tick");
                }
                return;
            }
        }

        private void CheckLevel()
        {
            if (progress == null)
            {
                if (Time.unscaledTime >= nextLookup)
                {
                    nextLookup = Time.unscaledTime + 1f;
                    progress = FindAnyObjectByType<HeroProgress>();
                    lastLevel = progress != null ? progress.Level : 0;
                }
                return;
            }
            if (progress.Level > lastLevel)
            {
                SoundPlayer.PlayUi("ui_level_up");
            }
            lastLevel = progress.Level;
        }
    }
}
