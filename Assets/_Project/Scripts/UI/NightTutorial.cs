using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Уроки первой ночной орды (26.12): сколько её, откуда идёт, как стрелять, лечиться, где добрать патроны, кто помогает.
    /// Вид и ход — общие с рейдом (<see cref="TutorialBanner"/>, <see cref="TutorialFlow"/>), но каждую подсказку сначала
    /// читают: игра стоит, пока не нажали «Понятно» или саму подсвеченную кнопку. Сборы до боя — в <see cref="TutorialGuide"/>.
    /// Показывается один раз, и старым играм тоже. Ставит <see cref="NightDefense"/>. id шагов (в сохранении — не менять):
    /// horde_refill, horde_ready, horde_bar, horde_sides, horde_shoot, horde_yard, horde_heal, horde_helpers, horde_storage.
    /// </summary>
    public class NightTutorial : MonoBehaviour
    {
        private const float CheckInterval = 0.15f;
        private const float StartDelay = 0.8f;     // экран уже посветлел
        private const float Gap = 1.2f;            // между подсказками хоть секунда игры
        private const float ShootRadius = 14f;
        private const float CalmRadius = 9f;
        private const float CalmAfter = 25f;       // волна одна или тянется — помощники и Склад и без передышки
        private const float BannerTop = 112f;      // под шкалой орды
        private const float LeftEdge = 500f, RightEdge = 480f;

        private NightDefense defense;
        private NightBattleView view;
        private NightBattleHud hud;
        private Transform hero;
        private Health body;
        private Inventory pack;
        private PlayerShooter shooter;
        private TutorialBanner banner;
        private TutorialFlow flow;
        private RaidNotice notice;
        private PauseMenu pause;
        private RaidInventoryScreen bag;
        private RaidMap map;
        private ItemBarHud itemBar;
        private GameObject touchControls;
        private readonly HashSet<string> read = new HashSet<string>();
        private float bornAt;
        private float readAt = -100f;
        private float nextCheck;
        private bool healed;
        private bool frozen;

        private bool Touch => touchControls != null && touchControls.activeInHierarchy;

        /// <summary>id показанного шага (null — ничего). Для тестов.</summary>
        public string CurrentStep => banner != null && banner.Visible ? flow.Current?.Id : null;
        public TutorialBanner Banner => banner;

        public static NightTutorial Create(Transform kit, NightDefense defense, NightBattleHud hud)
        {
            var go = new GameObject("NightTutorial");
            go.transform.SetParent(kit, false);
            var tutorial = go.AddComponent<NightTutorial>();
            tutorial.Begin(defense, hud);
            return tutorial;
        }

        private void Begin(NightDefense director, NightBattleHud battleHud)
        {
            defense = director;
            view = director.View;
            hud = battleHud;
            hero = director.Kit.Hero.transform;
            body = director.Kit.Body;
            pack = director.Kit.Pack;
            shooter = director.Kit.Hero.GetComponent<PlayerShooter>();
            pause = FindAnyObjectByType<PauseMenu>();
            bag = FindAnyObjectByType<RaidInventoryScreen>();
            map = FindAnyObjectByType<RaidMap>();
            itemBar = FindAnyObjectByType<ItemBarHud>();
            touchControls = GameObject.Find("TouchControls");
            body.Healed += OnHealed;
            bornAt = Time.time;

            banner = TutorialBanner.Create(transform, 55, LeftEdge, RightEdge, BannerTop, hero);
            banner.ReadDone += OnRead;
            flow = new TutorialFlow(banner, (step, where) => Busy || !body.IsAlive || view.IsWon);
            BuildSteps();
        }

        private void OnDestroy()
        {
            if (body != null)
            {
                body.Healed -= OnHealed;
            }
            if (notice != null)
            {
                notice.KeepBelow(0f);
            }
            if (frozen)
            {
                Time.timeScale = 1f;
            }
        }

        private void OnHealed(float amount) => healed = true;

        private void OnRead()
        {
            if (flow.Current != null)
            {
                read.Add(flow.Current.Id);
                readAt = Time.time;
                nextCheck = 0f;
            }
        }

        // ---------- Шаги ----------

        private void BuildSteps()
        {
            // Срочное — выше
            TutorialStep heal = Add("horde_heal", () => body.Current <= body.Max * 0.5f && HealItem() != null, () => healed,
                () => Touch ? Button("HealButton") : TutorialTarget.Button(itemBar != null ? itemBar.CellOf(HealItem()) : null), "heal");
            heal.Sticky = false;
            heal.Hint = () => Loc.Get(Touch ? "tutorial.horde_heal.hint.touch" : "tutorial.horde_heal.hint.pc");

            Note("horde_bar", () => true, () => TutorialTarget.Button(hud.Bar));
            Note("horde_yard", () => Rested && view.InsideCount > 0, () => Place(view.NearestZombie(hero.position, true), 2.2f));
            Note("horde_sides", () => Rested && hud.SideArrow != null, SideTarget);

            TutorialStep shoot = Add("horde_shoot", () => Rested && ZombieWithin(ShootRadius), () => defense.HeroKills > 0,
                () => Touch ? Button("FireButton") : Place(view.NearestZombie(hero.position), 2.2f), null);
            shoot.Key = () => Touch ? null : Loc.Get("ui.tutorial.mouse_left");
            shoot.Hint = () => Loc.Get(Touch ? "tutorial.horde_shoot.hint.touch" : "tutorial.horde_shoot.hint.pc");

            TutorialStep helpers = Note("horde_helpers", () => Calm, () => Place(view.NearestHelper(hero.position), 2.6f));
            helpers.Task = () => Loc.Get(HasHelpers ? "tutorial.horde_helpers.task" : "tutorial.horde_alone.task");
            helpers.Hint = () => Loc.Get(HasHelpers ? "tutorial.horde_helpers.hint" : "tutorial.horde_alone.hint");

            // Патроны на исходе, а на складе есть — стрелка остаётся, пока не добежит
            TutorialStep storage = Add("horde_storage", () => (Calm || LowAmmo) && defense.NearestStorage(out _) != null,
                () => read.Contains("horde_storage") && (!LowAmmo || defense.AtStorage), StorageTarget, null);
            storage.Silent = true;
        }

        private TutorialStep Add(string id, Func<bool> start, Func<bool> done, Func<TutorialTarget> target, string key)
        {
            var step = new TutorialStep
            {
                Id = id, Start = start, Done = done, Target = target, Horde = true,
                Key = () => Touch || key == null ? null : KeyBindings.Label(key),
            };
            flow.Add(step);
            return step;
        }

        /// <summary>Подсказка без задания: прочитал — и дальше.</summary>
        private TutorialStep Note(string id, Func<bool> start, Func<TutorialTarget> target)
        {
            TutorialStep step = Add(id, start, () => read.Contains(id), target, null);
            step.Silent = true;
            return step;
        }

        private bool Rested => Time.time - readAt >= Gap;

        private bool Calm => Rested && view.WaveNumber > 0 && (Time.time - bornAt > CalmAfter * 2f ||
            !ZombieWithin(CalmRadius) && (view.BetweenWaves || Time.time - bornAt > CalmAfter));

        private bool HasHelpers => view.NearestHelper(hero.position) != null;

        private bool LowAmmo => shooter != null && shooter.Weapon != null && shooter.CurrentAmmoItem != null &&
            shooter.AmmoInMagazine + shooter.ReserveAmmo <= shooter.StatsOf(shooter.Weapon).Magazine &&
            GameSession.Instance.CountInStash(shooter.CurrentAmmoItem) > 0;

        private bool ZombieWithin(float radius)
        {
            Vector3? near = view.NearestZombie(hero.position);
            if (near == null)
            {
                return false;
            }
            Vector3 to = near.Value - hero.position;
            to.y = 0f;
            return to.sqrMagnitude < radius * radius;
        }

        private ItemData HealItem()
        {
            foreach (ItemStack stack in pack.AllStacks)
            {
                if (stack != null && !stack.IsEmpty && stack.item.category == ItemCategory.Medical && stack.item.healAmount > 0f)
                {
                    return stack.item;
                }
            }
            return null;
        }

        private static TutorialTarget Place(Vector3? at, float height) =>
            at != null ? TutorialTarget.Place(new Vector3(at.Value.x, height, at.Value.z)) : default;

        private TutorialTarget StorageTarget()
        {
            BuildingLot lot = defense.NearestStorage(out _);
            return Place(lot != null ? lot.Center : (Vector3?)null, 3.4f);
        }

        /// <summary>Стрелка обучения — со стороны середины экрана: у краёв таблички и кнопки.</summary>
        private TutorialTarget SideTarget()
        {
            RectTransform arrow = hud.SideArrow;
            return new TutorialTarget
            {
                Ui = arrow,
                Side = arrow != null && arrow.anchoredPosition.x > 60f ? Vector2.left : Vector2.right,
            };
        }

        private static TutorialTarget Button(string name)
        {
            GameObject go = GameObject.Find(name);
            return TutorialTarget.Button(go != null ? go.transform as RectTransform : null);
        }

        // ---------- Каждый кадр ----------

        /// <summary>Открыто своё окно с паузой: оно само вернёт ход времени.</summary>
        private bool Busy => pause != null && pause.IsOpen || bag != null && bag.IsOpen || map != null && map.IsOpen;

        private void Update()
        {
            if (Time.time - bornAt < StartDelay)
            {
                return;
            }
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckInterval;
                flow.Evaluate();
            }
            if (Busy || banner.DialogOpen)
            {
                return;
            }
            bool reading = banner.Visible && !banner.Celebrating && flow.Current != null && !read.Contains(flow.Current.Id);
            banner.Reading = reading;
            if (reading)
            {
                Time.timeScale = 0f; // орда ждёт, пока читают
                frozen = true;
            }
            else if (frozen)
            {
                Time.timeScale = 1f;
                frozen = false;
            }
        }

        private void LateUpdate()
        {
            // Пока читают, под «Понятно» ещё и надпись о волне
            hud.TaughtTop = banner.Visible ? banner.Bottom + (banner.Reading ? 140f : 75f) : 0f;
            if (notice == null)
            {
                notice = FindAnyObjectByType<RaidNotice>();
            }
            if (notice != null)
            {
                notice.KeepBelow(banner.Visible ? banner.Bottom + 14f : 0f);
            }
        }
    }
}
