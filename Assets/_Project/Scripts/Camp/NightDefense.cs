using System.Collections;
using System.Collections.Generic;
using SurvivalLife.Audio;
using SurvivalLife.Combat;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Items;
using SurvivalLife.Localization;
using SurvivalLife.Player;
using SurvivalLife.Save;
using SurvivalLife.UI;
using SurvivalLife.Visual;
using UnityEngine;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Вилли отбивает ночную орду сам (26.12). Орда пошла (<see cref="NightAttackController.BattleStarted"/>) — экран темнеет,
    /// на место мирного героя базы встаёт рейдовый (<see cref="NightDefenseKit"/>: те же стволы, обвесы, патроны, прицел и
    /// кнопки), интерфейс базы уходит, наступает ночь, и <see cref="NightBattleView"/> выпускает орду.
    /// Кончилось — всё возвращается, а <see cref="NightAttackController"/> считает последствия.
    /// На сцену ставит себя сам.
    /// </summary>
    [DefaultExecutionOrder(30)]
    public class NightDefense : MonoBehaviour
    {
        private const float FadeSeconds = 0.45f;
        private const float FallSeconds = 2.8f;     // полежал — экран темнеет
        private const float VictorySeconds = 2.2f;
        private const float StandVictorySeconds = 4f;
        private const float RefillEvery = 3f;
        private const float RefillReach = 3f;       // так близко к стенам Склада — патроны под рукой
        private const string StorageId = "storage";

        private NightAttackController attacks;
        private CampController camp;
        private NightBattleView view;
        private DayCycle day;
        private CampLife life;
        private LivingRooms rooms;
        private BaseCameraController view3d;
        private PauseMenu pause;

        private NightDefenseKit kit;
        private Health body;
        private Inventory pack;
        private NightBattleHud hud;
        private NightBattleResult result;
        private float xp;
        private bool heroDown;
        private float nextSync;
        private float nextSave;
        private float nextRefill;
        private float nextLayers;
        private readonly List<GameObject> hidden = new List<GameObject>();
        private readonly List<(Transform part, int layer)> passed = new List<(Transform, int)>();
        private SpeechBubbles bubbles;
        private Transform bubblesHome;
        private int bubblesIndex;

        /// <summary>Вилли на базе с оружием в руках.</summary>
        public bool IsFighting => kit != null;
        public NightDefenseKit Kit => kit;
        public NightBattleView View => view;
        /// <summary>Скольких в этом бою уложил сам Вилли.</summary>
        public int HeroKills => result != null ? result.HeroKills : 0;

        private void Awake()
        {
            attacks = GetComponent<NightAttackController>();
            camp = GetComponent<CampController>();
        }

        private void OnEnable() => attacks.BattleStarted += OnBattleStarted;

        private void OnDisable() => attacks.BattleStarted -= OnBattleStarted;

        private void Start()
        {
            view = FindAnyObjectByType<NightBattleView>();
            day = FindAnyObjectByType<DayCycle>();
            life = FindAnyObjectByType<CampLife>();
            rooms = FindAnyObjectByType<LivingRooms>();
            view3d = FindAnyObjectByType<BaseCameraController>();
            pause = FindAnyObjectByType<PauseMenu>();
        }

        private void OnDestroy()
        {
            // Вышли в меню посреди боя: рюкзак и раны записаны, сам бой продолжится при возвращении
            if (kit != null)
            {
                GameSession.Instance.EndDefense(pack, body);
            }
        }

        private void OnBattleStarted() => StartCoroutine(Fight());

        // ---------- Ход боя ----------

        private IEnumerator Fight()
        {
            ScreenFade fade = ScreenFade.Create();
            yield return fade.To(1f, FadeSeconds);
            Enter();
            yield return null;
            yield return null; // герой и HUD проснулись
            Arm();
            yield return fade.To(0f, FadeSeconds);

            while (!view.IsWon && !heroDown)
            {
                yield return null;
            }
            if (heroDown)
            {
                if (attacks.IsLastStand)
                {
                    SoundPlayer.PlayFirst("stand_defeat", "boss_brute_rage");
                }
                RaidNotice.Show(Loc.Get(attacks.IsLastStand ? "ui.stand.fell" : "ui.defense.fell"), FallSeconds);
                yield return new WaitForSeconds(FallSeconds);
            }
            else if (attacks.IsLastStand)
            {
                SoundPlayer.PlayFirst("stand_victory", "quest_done");
                RaidNotice.Show(Loc.Get("ui.stand.won"), StandVictorySeconds);
                yield return new WaitForSeconds(StandVictorySeconds);
            }
            else
            {
                RaidNotice.Show(Loc.Get(attacks.YardSuffered ? "ui.defense.won_hard" : "ui.defense.won"), VictorySeconds);
                yield return new WaitForSeconds(VictorySeconds);
            }

            bool comic = attacks.IsLastStand && !heroDown && BossComic.IsNew(BossComic.LastStand);
            yield return fade.To(1f, FadeSeconds);
            Leave();
            yield return null;
            if (comic)
            {
                yield return BossComic.Play(BossComic.LastStand, transform); // победа уже записана, под темнотой ждёт отчёт
            }
            yield return fade.To(0f, FadeSeconds);
            Destroy(fade.gameObject);
        }

        /// <summary>Пока темно: база → поле боя.</summary>
        private void Enter()
        {
            if (rooms != null && rooms.HeroInside)
            {
                rooms.Exit();
            }
            CloseWindows();
            Transform baseHero = camp.Hero;
            Vector3 place = baseHero.position;
            Quaternion facing = baseHero.rotation;

            // Интерфейс базы молчит целиком, вместе со своими кнопками на клавиатуре. Реплики охраны остаются
            TakeBubbles();
            Hide(baseHero.gameObject);
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "BaseUI" || root.GetComponent<TouchControlsVisibility>() != null)
                {
                    Hide(root);
                }
            }

            GameSession.Instance.PrepareDefense();
            kit = Instantiate(Resources.Load<NightDefenseKit>(NightDefenseKit.ResourcePath));
            kit.name = "NightDefenseKit";
            Transform hero = kit.Hero.transform;
            var controller = kit.Hero.GetComponent<CharacterController>();
            controller.enabled = false;
            hero.SetPositionAndRotation(new Vector3(place.x, 1f, place.z), facing);
            controller.enabled = true;
            foreach (Canvas canvas in kit.Canvases)
            {
                UiSkin.Apply(canvas.transform);
            }
            PlaceBubbles();

            day.BattleNight = true;
            if (life != null)
            {
                life.BattleMode = true;
                life.KeepNavMesh = true;
            }
            LetShotsPass();
            if (view3d != null)
            {
                view3d.SetFollowTarget(hero);
                view3d.SetCombat(true, attacks.Numbers.combatZoom);
            }
            if (pause != null)
            {
                pause.Fighting = true;
            }
        }

        private void Arm()
        {
            body = kit.Body;
            pack = kit.Pack;
            GameSession.Instance.ArmDefense(pack, body);
            Resume();
            heroDown = false;
            body.Died += OnHeroDied;
            view.Slain += OnSlain;
            view.WaveCleared += OnWaveCleared;
            view.LayMines(attacks.BattleSlain > 0f ? 0f : attacks.MinesNow);
            view.BeginLive(body);
            hud = NightBattleHud.Create(kit.transform, attacks, view, kit.Hero.transform);
            if (attacks.IsLastStand)
            {
                LastStandHud.Create(kit.transform, attacks, view, camp, hud);
            }
            else
            {
                NightTutorial.Create(kit.transform, this, hud);
            }
            ReplaceHeroHelpers();
            nextSync = nextSave = nextRefill = 0f;
        }

        /// <summary>Счёт этого боя. Игру закрыли посреди него — продолжаем с убитыми, опытом и добычей, что уже были.</summary>
        private void Resume()
        {
            NightAttackReport draft = attacks.Draft;
            result = new NightBattleResult { HeroKills = draft.heroKills, CampKills = draft.campKills };
            xp = draft.xp;
            insideBefore = draft.inside;
            foreach (ItemCount saved in draft.loot)
            {
                ItemData item = GameSession.Instance.Items.GetById(saved.id);
                if (item != null && saved.count > 0)
                {
                    result.Loot.Add(new ItemStack(item, saved.count));
                }
            }
        }

        private int insideBefore;

        /// <summary>Записать счёт в отчёт, который сохраняется вместе с игрой.</summary>
        private void KeepProgress()
        {
            NightAttackReport draft = attacks.Draft;
            draft.heroKills = result.HeroKills;
            draft.campKills = result.CampKills;
            draft.xp = Mathf.RoundToInt(xp);
            draft.inside = insideBefore + view.EverInside;
            draft.loot.Clear();
            foreach (ItemStack stack in result.Loot)
            {
                draft.loot.Add(new ItemCount { id = stack.item.id, count = stack.count });
            }
        }

        private void Update()
        {
            if (kit == null || body == null)
            {
                return;
            }
            camp.Hero.position = kit.Hero.transform.position; // всё на базе, что спрашивает «где герой», — про настоящего
            float now = Time.unscaledTime;
            if (now >= nextSync)
            {
                nextSync = now + 1f;
                GameSession.Instance.SyncDefense(pack, body);
            }
            if (now >= nextSave && Time.timeScale > 0f)
            {
                nextSave = now + 10f;
                GameSession.Instance.Save();
            }
            if (now >= nextLayers)
            {
                nextLayers = now + 1f;
                LetShotsPass(); // постройки у ограды от ударов перерисовываются — новые детали тоже не мешают пулям
            }
            if (Time.time >= nextRefill && !heroDown)
            {
                nextRefill = Time.time + 0.5f;
                Refill();
            }
        }

        /// <summary>У Склада Вилли добирает патроны, бинты и гранаты до своего набора.</summary>
        private void Refill()
        {
            if (AtStorage && GameSession.Instance.RefillDefense(pack) > 0)
            {
                RaidNotice.Show(Loc.Get("ui.defense.refilled"), 2f);
                nextRefill = Time.time + RefillEvery;
            }
        }

        /// <summary>Вилли у стен Склада: здесь добирают патроны.</summary>
        public bool AtStorage => NearestStorage(out float distance) != null && distance <= RefillReach;

        /// <summary>Ближайший построенный Склад и сколько до его стены; null — Склада нет.</summary>
        public BuildingLot NearestStorage(out float distance)
        {
            BuildingLot best = null;
            distance = float.MaxValue;
            Vector3 at = kit.Hero.transform.position;
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot == null || lot.IsEmpty || lot.Level <= 0 || lot.Building == null || lot.Building.id != StorageId)
                {
                    continue;
                }
                Vector3 to = at - lot.Center;
                float x = Mathf.Max(0f, Mathf.Abs(to.x) - lot.Footprint.x / 2f), z = Mathf.Max(0f, Mathf.Abs(to.z) - lot.Footprint.y / 2f);
                float d = Mathf.Sqrt(x * x + z * z);
                if (d < distance)
                {
                    distance = d;
                    best = lot;
                }
            }
            return best;
        }

        private void OnSlain(ZombieAI zombie, bool byHero)
        {
            ZombieData data = zombie.Data;
            if (byHero)
            {
                result.HeroKills++;
                xp += data != null ? data.xpReward : 0f;
            }
            else
            {
                result.CampKills++;
            }
            if (data != null && data.lootTable != null && Random.value < data.dropChance * attacks.Numbers.lootShare)
            {
                foreach (ItemStack stack in data.lootTable.Roll())
                {
                    ItemStack have = result.Loot.Find(s => s.item == stack.item);
                    if (have != null)
                    {
                        have.count += stack.count;
                    }
                    else
                    {
                        result.Loot.Add(new ItemStack(stack.item, stack.count));
                    }
                }
            }
            if (!attacks.IsLastStand)
            {
                KeepProgress();
            }
        }

        /// <summary>«Последний рубеж» помнит счёт по целым волнам: закрыл игру посреди волны — начнёт её заново.</summary>
        private void OnWaveCleared(int wave)
        {
            KeepProgress();
            attacks.ReportWaveCleared(wave);
        }

        private void OnHeroDied()
        {
            heroDown = true;
            PlayerDeath.LayDown(kit.Hero);
        }

        /// <summary>Снова темно: поле боя → база, последствия и награда.</summary>
        private void Leave()
        {
            result.HeroFell = heroDown;
            result.Inside = insideBefore + view.EverInside;
            if (heroDown)
            {
                xp *= attacks.Numbers.fallXpShare;
                result.Loot.Clear(); // собирать было некому
            }
            result.Xp = Mathf.RoundToInt(xp);
            view.Slain -= OnSlain;
            view.WaveCleared -= OnWaveCleared;
            view.EndLive();
            body.Died -= OnHeroDied;
            GameSession.Instance.EndDefense(pack, body);

            Transform baseHero = camp.Hero;
            Vector3 at = kit.Hero.transform.position;
            baseHero.position = new Vector3(at.x, 1f, at.z);
            ReturnBubbles();
            kit.gameObject.SetActive(false);
            Destroy(kit.gameObject);
            kit = null;
            body = null;
            pack = null;
            hud = null;

            foreach ((Transform part, int layer) in passed)
            {
                if (part != null)
                {
                    part.gameObject.layer = layer;
                }
            }
            passed.Clear();
            day.BattleNight = false;
            if (life != null)
            {
                life.BattleMode = false;
                life.KeepNavMesh = false;
            }
            foreach (GameObject go in hidden)
            {
                if (go != null)
                {
                    go.SetActive(true);
                }
            }
            hidden.Clear();
            if (view3d != null)
            {
                view3d.SetCombat(false);
                view3d.SetFollowTarget(baseHero);
            }
            if (pause != null)
            {
                pause.Fighting = false;
            }
            ReplaceHeroHelpers();
            if (result.Xp > 0)
            {
                HeroProgress.Instance.AddXp(result.Xp);
            }
            attacks.FinishBattle(result);
        }

        // ---------- Мелочи перехода ----------

        private void Hide(GameObject go)
        {
            if (go.activeSelf)
            {
                hidden.Add(go);
                go.SetActive(false);
            }
        }

        private static void CloseWindows()
        {
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>())
            {
                if (behaviour is IEscapeWindow window && !(behaviour is PauseMenu))
                {
                    for (int i = 0; i < 3 && window.IsOpen; i++)
                    {
                        window.Escape(); // окно в окне закрывается по шагам
                    }
                }
            }
        }

        /// <summary>
        /// Ограда, ворота и постройки у неё герою по-прежнему преграда, а пулям, гранатам и прицелу — нет: слой Ignore Raycast.
        /// Забор низкий, стреляют поверх.
        /// </summary>
        private void LetShotsPass()
        {
            Transform farm = null;
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                farm = root.name == "Farm" ? root.transform : farm;
                if (root.name == "BaseGate" || root.name == "Gate")
                {
                    Pass(root.transform);
                }
            }
            if (farm != null)
            {
                foreach (Transform part in farm)
                {
                    if (part.name.StartsWith("Fence") || part.name.StartsWith("Barricade"))
                    {
                        Pass(part);
                    }
                }
            }
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot != null && lot.Size == LotSize.Perimeter)
                {
                    Pass(lot.transform);
                }
            }
        }

        private void Pass(Transform root)
        {
            foreach (Collider part in root.GetComponentsInChildren<Collider>(true))
            {
                if (part.gameObject.layer != IgnoreRaycast)
                {
                    passed.Add((part.transform, part.gameObject.layer));
                    part.gameObject.layer = IgnoreRaycast;
                }
            }
        }

        private const int IgnoreRaycast = 2;

        /// <summary>Звуки героя и просвет сквозь стены нашли прежнего героя — пусть найдут нынешнего.</summary>
        private void ReplaceHeroHelpers()
        {
            foreach (HeroSounds sounds in FindObjectsByType<HeroSounds>())
            {
                sounds.Adopt();
            }
            var see = FindAnyObjectByType<SeeThroughController>();
            if (see != null)
            {
                Destroy(see.gameObject);
            }
            StartCoroutine(NewSeeThrough());
        }

        private static IEnumerator NewSeeThrough()
        {
            yield return null; // прежний исчез и сбросил свою точку
            new GameObject("SeeThrough").AddComponent<SeeThroughController>();
        }

        private void TakeBubbles()
        {
            bubbles = FindAnyObjectByType<SpeechBubbles>();
            if (bubbles != null)
            {
                bubblesHome = bubbles.transform.parent;
                bubblesIndex = bubbles.transform.GetSiblingIndex();
                bubbles.transform.SetParent(null, false);
            }
        }

        private void PlaceBubbles()
        {
            if (bubbles != null && kit.Canvases.Length > 0)
            {
                bubbles.transform.SetParent(kit.Canvases[0].transform, false);
                bubbles.transform.SetAsFirstSibling();
            }
        }

        private void ReturnBubbles()
        {
            if (bubbles != null && bubblesHome != null)
            {
                bubbles.transform.SetParent(bubblesHome, false);
                bubbles.transform.SetSiblingIndex(bubblesIndex);
            }
        }
    }
}
