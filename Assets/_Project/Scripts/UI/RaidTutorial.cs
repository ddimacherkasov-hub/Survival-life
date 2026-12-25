using System;
using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Обучение в рейде (10А, шаги 1–2): мысли Вилли на карточке, мигающая рамка вокруг экранной кнопки,
    /// стрелка над ящиком или выходом. Мягко — ничего не блокирует. Как на базе (<c>TutorialGuide</c> напарника):
    /// состояние общее — <c>CampState.tutorial</c> (пройденные шаги и «Пропустить обучение»).
    /// id шагов (в сохранении — не менять): raid_move, raid_shoot, raid_reload, raid_melee, raid_loot, raid_bag, raid_heal, raid_extract.
    /// Тексты — <c>tutorial.&lt;id&gt;.touch</c> (телефон) / <c>.pc</c>.
    /// </summary>
    public class RaidTutorial : MonoBehaviour
    {
        private const float CheckInterval = 0.25f;
        private const float MoveDistance = 5f;
        private const float EnemyNoticeRadius = 14f;
        private const float MeleeNoticeRadius = 4f;
        private const float CrateNoticeRadius = 12f;
        private const float ExtractAfterSeconds = 180f;

        private class Step
        {
            public string id;
            public Func<bool> start;
            public Func<bool> done;     // null — только «Понятно»
            public Func<RectTransform> ui;
            public Func<Transform> world;
        }

        private readonly List<Step> steps = new List<Step>();
        private readonly HashSet<string> shown = new HashSet<string>();
        private readonly Vector3[] corners = new Vector3[4];
        private readonly Collider[] overlap = new Collider[64];

        private RectTransform layer;
        private GameObject card;
        private Text body;
        private RectTransform highlight;
        private CanvasGroup highlightGroup;
        private RectTransform arrow;

        private Step current;
        private float nextCheck;
        private float startTime;

        private Transform player;
        private Health playerHealth;
        private PlayerShooter shooter;
        private LootSearcher searcher;
        private RaidInventoryScreen bag;
        private PauseMenu pause;
        private GameObject touchControls;
        private Vector3 startPosition;
        private int killsAtStart;
        private int lastAmmo = -1;
        private bool reloaded;
        private bool meleeUsed;
        private PlayerMelee melee;
        private bool openedCrate;
        private bool openedBag;
        private bool healed;
        private LootContainer nearbyCrate;
        private Inventory inventory;

        [Tooltip("Выходы рейда (стрелка «к выходу»), задаёт генератор")]
        [SerializeField] private ExtractionZone[] exits = new ExtractionZone[0];

        private GameSession Session => GameSession.Instance;
        private TutorialState State => Session.Camp.tutorial;
        private bool Touch => touchControls != null && touchControls.activeInHierarchy;

        /// <summary>id показанного шага (null — ничего). Для тестов.</summary>
        public string CurrentStep => current != null && card != null && card.activeSelf ? current.id : null;

        private void Start()
        {
            startTime = Time.time;
            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo != null)
            {
                player = playerGo.transform;
                startPosition = player.position;
                playerHealth = playerGo.GetComponent<Health>();
                shooter = playerGo.GetComponent<PlayerShooter>();
                melee = playerGo.GetComponent<PlayerMelee>();
                searcher = playerGo.GetComponent<LootSearcher>();
                inventory = playerGo.GetComponent<Inventory>();
            }
            bag = FindAnyObjectByType<RaidInventoryScreen>();
            pause = FindAnyObjectByType<PauseMenu>();
            touchControls = GameObject.Find("TouchControls");
            killsAtStart = Session.GetStat(RaidStats.Kills);

            if (searcher != null)
            {
                searcher.ContainerOpened += OnContainerOpened;
            }
            if (playerHealth != null)
            {
                playerHealth.Healed += OnHealed;
            }
            if (melee != null)
            {
                melee.Landed += OnMelee;
            }
            BuildUi();
            BuildSteps();
            Hide();
        }

        private void OnDestroy()
        {
            if (searcher != null)
            {
                searcher.ContainerOpened -= OnContainerOpened;
            }
            if (playerHealth != null)
            {
                playerHealth.Healed -= OnHealed;
            }
            if (melee != null)
            {
                melee.Landed -= OnMelee;
            }
        }

        private void OnMelee(int hits) => meleeUsed = true;

        private void OnContainerOpened(LootContainer container) => openedCrate = true;

        private void OnHealed(float amount) => healed = true;

        // ---------- Шаги ----------

        private void BuildSteps()
        {
            // 1. Управление и стрельба
            Add("raid_move", () => true, () => player != null && Flat(player.position - startPosition) >= MoveDistance,
                () => Touch ? FindRect("MoveStick_Background") : null, null);
            Add("raid_shoot", () => NearestEnemy(EnemyNoticeRadius) != null,
                () => Session.GetStat(RaidStats.Kills) > killsAtStart,
                () => Touch ? FindRect("FireButton") : null, null);
            Add("raid_reload", () => shooter != null && shooter.Weapon != null && shooter.Weapon.magazineSize > 4
                                     && shooter.AmmoInMagazine <= 3,
                () => reloaded, () => Touch ? FindRect("ReloadButton") : null, null);
            Add("raid_melee", () => melee != null && Session.GetStat(RaidStats.Kills) > killsAtStart && NearestEnemy(MeleeNoticeRadius) != null,
                () => meleeUsed, () => Touch ? FindRect("MeleeButton") : null, null);
            // 2. Зачистка, лут, рюкзак
            Add("raid_loot", () => (nearbyCrate = NearestCrate()) != null, () => openedCrate,
                null, () => nearbyCrate != null && !nearbyCrate.IsSearched ? nearbyCrate.transform : null);
            Add("raid_bag", () => openedCrate || State.done.Contains("raid_loot"), () => openedBag,
                () => Touch ? FindRect("BagButton") : null, null);
            Add("raid_heal", () => playerHealth != null && playerHealth.IsAlive && playerHealth.Current <= playerHealth.Max * 0.5f
                                   && HasHealItem(),
                () => healed, () => Touch ? FindRect("HealButton") : null, null);
            Add("raid_extract", () => State.done.Contains("raid_bag") || Time.time - startTime >= ExtractAfterSeconds,
                () => PlayerInExit(), null, NearestExit);
        }

        private void Add(string id, Func<bool> start, Func<bool> done, Func<RectTransform> ui, Func<Transform> world)
        {
            steps.Add(new Step { id = id, start = start, done = done, ui = ui, world = world });
        }

        private void Update()
        {
            TrackEvents();
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckInterval;
                Evaluate();
            }
            Follow();
        }

        /// <summary>То, что надо ловить каждый кадр: перезарядка (патронов в магазине стало больше), рюкзак открыт.</summary>
        private void TrackEvents()
        {
            if (shooter != null)
            {
                int ammo = shooter.AmmoInMagazine;
                if (lastAmmo >= 0 && ammo > lastAmmo)
                {
                    reloaded = true;
                }
                lastAmmo = ammo;
            }
            if (bag != null && bag.IsOpen)
            {
                openedBag = true;
            }
        }

        private void Evaluate()
        {
            if (Session == null || State == null || State.skipped)
            {
                current = null;
                Hide();
                return;
            }
            Step next = null;
            foreach (Step step in steps)
            {
                if (State.done.Contains(step.id) || !shown.Contains(step.id) && !step.start())
                {
                    continue;
                }
                if (step.done != null && step.done())
                {
                    MarkDone(step.id); // сделано — молча
                    continue;
                }
                next = step;
                break;
            }
            if (next != current)
            {
                current = next;
                if (current != null)
                {
                    shown.Add(current.id);
                    body.text = Loc.Get("tutorial." + current.id + (Touch ? ".touch" : ".pc"));
                }
            }
            bool blocked = (bag != null && bag.IsOpen) || (pause != null && pause.IsOpen);
            card.SetActive(current != null && !blocked);
        }

        private void MarkDone(string id)
        {
            if (!State.done.Contains(id))
            {
                State.done.Add(id);
                Session.Save();
            }
        }

        // ---------- Кнопки карточки ----------

        private void PressOk()
        {
            if (current != null)
            {
                MarkDone(current.id);
                current = null;
                Hide();
                Evaluate();
            }
        }

        private void PressSkip()
        {
            State.skipped = true; // выключает и обучение на базе
            Session.Save();
            current = null;
            Hide();
        }

        // ---------- Цели ----------

        private RectTransform FindRect(string name)
        {
            GameObject go = GameObject.Find(name);
            return go != null ? go.transform as RectTransform : null;
        }

        private bool HasHealItem()
        {
            if (inventory == null)
            {
                return false;
            }
            foreach (ItemStack stack in inventory.AllStacks)
            {
                if (stack != null && !stack.IsEmpty && stack.item != null && stack.item.healAmount > 0f)
                {
                    return true;
                }
            }
            return false;
        }

        private Health NearestEnemy(float radius)
        {
            if (player == null)
            {
                return null;
            }
            Health best = null;
            float bestDistance = radius;
            var all = Health.All;
            for (int i = 0; i < all.Count; i++)
            {
                Health h = all[i];
                if (h == null || !h.IsAlive || h.Team != Team.Enemy || !h.TryGetComponent(out SurvivalLife.Enemies.ZombieAI _))
                {
                    continue;
                }
                float d = Flat(h.transform.position - player.position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = h;
                }
            }
            return best;
        }

        private LootContainer NearestCrate()
        {
            if (player == null)
            {
                return null;
            }
            int count = Physics.OverlapSphereNonAlloc(player.position, CrateNoticeRadius, overlap, ~0, QueryTriggerInteraction.Collide);
            LootContainer best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                LootContainer c = overlap[i].GetComponentInParent<LootContainer>();
                if (c == null || c.IsSearched)
                {
                    continue;
                }
                float d = Flat(c.transform.position - player.position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = c;
                }
            }
            return best;
        }

        private Transform NearestExit()
        {
            Transform best = null;
            float bestDistance = float.MaxValue;
            foreach (ExtractionZone exit in exits)
            {
                if (exit == null || !exit.isActiveAndEnabled || player == null)
                {
                    continue;
                }
                float d = Flat(exit.transform.position - player.position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = exit.transform;
                }
            }
            return best;
        }

        private bool PlayerInExit()
        {
            foreach (ExtractionZone exit in exits)
            {
                if (exit != null && exit.PlayerInside)
                {
                    return true;
                }
            }
            return false;
        }

        private static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }

        // ---------- Карточка, рамка, стрелка ----------

        private void BuildUi()
        {
            Canvas canvas = MenuUi.CreateCanvas(transform, "RaidTutorialCanvas", 55);
            layer = (RectTransform)canvas.transform;

            // Карточка — внизу по центру: между стиком и кнопками огня, над слотами оружия
            card = MenuUi.Panel(layer, "TutorialCard", new Vector2(660f, 250f));
            MenuUi.Rect(card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 206f), new Vector2(660f, 250f));
            card.GetComponent<Image>().color = new Color(0.14f, 0.15f, 0.22f, 0.95f); // «мысль Вилли», как на базе
            Text title = MenuUi.Label(card.transform, "Title", Loc.Get("hero.name"), 28, TextAnchor.UpperLeft,
                new Vector2(8f, 84f), new Vector2(586f, 40f), new Color(1f, 0.8f, 0.45f));
            title.fontStyle = FontStyle.Bold;
            body = MenuUi.Label(card.transform, "Body", string.Empty, 26, TextAnchor.UpperLeft,
                new Vector2(8f, 8f), new Vector2(586f, 110f), new Color(0.92f, 0.92f, 0.96f));
            MenuUi.Button(card.transform, "SkipButton", Loc.Get("ui.tutorial.skip"), new Vector2(-160f, -88f),
                new Vector2(300f, 54f), PressSkip, new Color(0f, 0f, 0f, 0.25f), 22);
            MenuUi.Button(card.transform, "OkButton", Loc.Get("ui.tutorial.ok"), new Vector2(160f, -88f),
                new Vector2(300f, 54f), PressOk, new Color(0.3f, 0.45f, 0.3f, 0.95f), 26);

            // Рамка из четырёх полос, мигает; клики не ловит
            var frame = new GameObject("TutorialHighlight", typeof(RectTransform), typeof(CanvasGroup));
            frame.transform.SetParent(layer, false);
            highlight = (RectTransform)frame.transform;
            highlight.anchorMin = highlight.anchorMax = highlight.pivot = new Vector2(0.5f, 0.5f);
            highlightGroup = frame.GetComponent<CanvasGroup>();
            highlightGroup.blocksRaycasts = false;
            highlightGroup.interactable = false;
            foreach ((string name, Vector2 min, Vector2 max, Vector2 size) in new[]
                     {
                         ("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 6f)),
                         ("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 6f)),
                         ("Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(6f, 0f)),
                         ("Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(6f, 0f)),
                     })
            {
                var bar = new GameObject(name, typeof(RectTransform), typeof(Image));
                bar.transform.SetParent(frame.transform, false);
                var rect = (RectTransform)bar.transform;
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = size;
                var image = bar.GetComponent<Image>();
                image.color = new Color(1f, 0.85f, 0.2f, 1f);
                image.raycastTarget = false;
            }

            Text arrowText = MenuUi.Label(layer, "TutorialArrow", "▼", 80, TextAnchor.LowerCenter, Vector2.zero,
                new Vector2(120f, 100f), new Color(1f, 0.85f, 0.2f));
            arrowText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            arrow = arrowText.rectTransform;
            arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 0.5f);
            arrow.pivot = new Vector2(0.5f, 0f);
        }

        private void Hide()
        {
            if (card != null)
            {
                card.SetActive(false);
            }
            SetActive(highlight, false);
            SetActive(arrow, false);
        }

        /// <summary>Рамка и стрелка — каждый кадр за целью.</summary>
        private void Follow()
        {
            bool active = card != null && card.activeSelf && current != null;
            RectTransform ui = active && current.ui != null ? current.ui() : null;
            bool showHighlight = ui != null && ui.gameObject.activeInHierarchy;
            SetActive(highlight, showHighlight);
            if (showHighlight)
            {
                ui.GetWorldCorners(corners);
                Vector3 min = layer.InverseTransformPoint(corners[0]);
                Vector3 max = layer.InverseTransformPoint(corners[2]);
                float pad = 10f + 4f * Mathf.Sin(Time.unscaledTime * 5f);
                highlight.localPosition = (min + max) * 0.5f;
                highlight.sizeDelta = new Vector2(max.x - min.x + pad * 2f, max.y - min.y + pad * 2f);
                highlightGroup.alpha = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f);
            }

            Transform world = active && current.world != null ? current.world() : null;
            bool showArrow = false;
            if (world != null && Camera.main != null)
            {
                Vector3 screen = Camera.main.WorldToScreenPoint(world.position + Vector3.up * 2.2f);
                if (screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out Vector2 local))
                {
                    showArrow = true;
                    arrow.localPosition = local + Vector2.up * (18f + 12f * Mathf.Sin(Time.unscaledTime * 4f));
                }
            }
            SetActive(arrow, showArrow);
        }

        private static void SetActive(Component component, bool value)
        {
            if (component != null && component.gameObject.activeSelf != value)
            {
                component.gameObject.SetActive(value);
            }
        }
    }
}
