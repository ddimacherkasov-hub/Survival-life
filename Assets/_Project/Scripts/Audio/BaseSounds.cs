using System.Collections.Generic;
using SurvivalLife.Camp;
using SurvivalLife.Combat;
using SurvivalLife.Quests;
using SurvivalLife.Visual;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Audio
{
    /// <summary>
    /// Звуки базы: стройка, ворота, торговец, радио, задания, рассвет и ночная оборона.
    /// Только слушает события лагеря — код папки Camp из-за звука не меняется.
    /// </summary>
    public partial class BaseSounds : MonoBehaviour
    {
        private const float HammerDistance = 16f;
        private const float FiguresRefresh = 1f;

        /// <summary>Защитник с моделью (боец, снайпер): выстрел видно по аниматору.</summary>
        private class Fighter
        {
            public CharacterVisual Visual;
            public string Shot;
            public bool Firing;
        }

        [NoAutoStaticsCleanup] private static readonly int FireState = Animator.StringToHash("Fire");

        private CampController camp;
        private DayCycle day;
        private NightBattleView battle;
        private TraderController trader;
        private RadioEventController radio;
        private QuestController quests;
        private RaiderController raiders;
        private BaseGate gate;
        private BaseFence[] fences = new BaseFence[0];
        private readonly HashSet<string> building = new HashSet<string>();
        private readonly List<Fighter> fighters = new List<Fighter>();

        private float quietUntil;
        private float nextHammer;
        private float nextGroan;
        private bool wasBattle;
        private int shots;
        private int raiderShots;
        private int throws;
        private int flames;
        private float nextFigures;

        private void Awake()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            EffectPool.Played += OnEffect;
            Adopt();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            EffectPool.Played -= OnEffect;
            Release();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Release();
            Adopt();
        }

        private void Adopt()
        {
            building.Clear();
            fighters.Clear();
            wasBattle = false;
            if (SoundScene.Current != SceneKind.Base)
            {
                return;
            }
            quietUntil = Time.time + 2f; // база расставляет постройки и догоняет время — молча
            camp = FindAnyObjectByType<CampController>();
            day = FindAnyObjectByType<DayCycle>();
            battle = FindAnyObjectByType<NightBattleView>();
            trader = FindAnyObjectByType<TraderController>();
            radio = FindAnyObjectByType<RadioEventController>();
            quests = FindAnyObjectByType<QuestController>();
            raiders = FindAnyObjectByType<RaiderController>();
            gate = FindAnyObjectByType<BaseGate>();

            if (camp != null) { camp.LotChanged += OnLotChanged; camp.LotMoved += OnLotMoved; }
            if (day != null) day.NightChanged += OnNightChanged;
            if (trader != null) trader.Arrived += OnTrader;
            if (radio != null) radio.Signal += OnRadio;
            if (raiders != null) raiders.EnvoyArrived += OnEnvoy;
            if (gate != null) gate.Changed += OnGate;
            fences = FindObjectsByType<BaseFence>();
            foreach (BaseFence fence in fences)
            {
                fence.Broke += OnFenceBroke;
                fence.Mended += OnFenceMended;
            }
            if (quests != null)
            {
                quests.Started += OnQuestStarted;
                quests.Completed += OnQuestCompleted;
                quests.Claimed += OnQuestClaimed;
            }
        }

        private void Release()
        {
            if (camp != null) { camp.LotChanged -= OnLotChanged; camp.LotMoved -= OnLotMoved; }
            if (day != null) day.NightChanged -= OnNightChanged;
            if (trader != null) trader.Arrived -= OnTrader;
            if (radio != null) radio.Signal -= OnRadio;
            if (raiders != null) raiders.EnvoyArrived -= OnEnvoy;
            if (gate != null) gate.Changed -= OnGate;
            foreach (BaseFence fence in fences)
            {
                if (fence != null)
                {
                    fence.Broke -= OnFenceBroke;
                    fence.Mended -= OnFenceMended;
                }
            }
            fences = new BaseFence[0];
            if (quests != null)
            {
                quests.Started -= OnQuestStarted;
                quests.Completed -= OnQuestCompleted;
                quests.Claimed -= OnQuestClaimed;
            }
            camp = null;
            day = null;
            battle = null;
            trader = null;
            radio = null;
            quests = null;
            raiders = null;
            gate = null;
        }

        private bool Quiet => Time.time < quietUntil;

        private void OnTrader() => Say("trader");
        private void OnEnvoy() => Say("gate_wood");
        private void OnRadio(RadioEventData data) => Say("radio");
        private void OnGate(bool closed) => Say("gate_wood");
        private void OnQuestStarted(QuestData quest) => Say("quest_new");
        private void OnQuestCompleted(QuestData quest) => Say("quest_done");
        private void OnQuestClaimed(QuestData quest) => Say("ui_buy");

        private void OnNightChanged(bool night)
        {
            if (!night)
            {
                Say("dawn");
            }
        }

        private void Say(string cue)
        {
            if (!Quiet)
            {
                SoundPlayer.Play(cue);
            }
        }

        // ---------- Забор ----------

        /// <summary>Орда или рейдеры проломили пролёт: треск и доски.</summary>
        private void OnFenceBroke(Vector3 point) => SoundPlayer.PlayAt("fence_break", point);

        private void OnFenceMended(Vector3 point) => SoundPlayer.PlayAt("build_hammer", point);

        // ---------- Стройка ----------

        private void OnLotChanged(BuildingLot lot)
        {
            if (lot == null)
            {
                return;
            }
            bool was = building.Contains(lot.Id);
            if (lot.IsConstructing)
            {
                building.Add(lot.Id);
                if (!was && !Quiet)
                {
                    SoundPlayer.PlayAt("build_hammer", lot.Center);
                }
            }
            else if (was)
            {
                building.Remove(lot.Id);
                if (!Quiet && lot.Building != null) // отменили стройку — без победного звука
                {
                    SoundPlayer.PlayAt("build_done", lot.Center);
                }
            }
        }

        private void OnLotMoved(BuildingLot from, BuildingLot to) => SoundPlayer.PlayAt("build_done", to.Center);

        /// <summary>Рядом с камерой что-то строится — стучат молотки.</summary>
        private void Hammer()
        {
            if (camp == null || building.Count == 0 || Time.time < nextHammer || day != null && day.IsNight)
            {
                return;
            }
            nextHammer = Time.time + Random.Range(1.2f, 3.5f);
            foreach (BuildingLot lot in camp.Lots)
            {
                if (lot != null && lot.IsConstructing &&
                    (lot.Center - SoundPlayer.EarPosition).sqrMagnitude <= HammerDistance * HammerDistance)
                {
                    SoundPlayer.PlayAt("build_hammer", lot.Center, 0.7f);
                    return;
                }
            }
        }

        // ---------- Ночная оборона ----------

        /// <summary>Струя огнемёта шумит сама (WorldSounds), выстрела турели к ней не добавляем.</summary>
        private void OnEffect(string path, Vector3 point, float size, Collider surface)
        {
            if (path == EffectPool.FlameShotPath)
            {
                flames++;
            }
        }

        /// <summary>После всех Update и аниматоров: видно, сколько было выстрелов и кто из бойцов только что выстрелил.</summary>
        private void LateUpdate()
        {
            if (Time.timeScale <= 0f)
            {
                return;
            }
            Hammer();
            if (battle == null)
            {
                return;
            }
            bool active = battle.IsActive;
            if (active && !wasBattle)
            {
                SoundPlayer.PlayFirst(battle.IsStand ? "stand_siren" : "night_alarm", "night_alarm");
                nextGroan = Time.time + 1f;
                CountShots();
            }
            wasBattle = active;
            if (!active)
            {
                return;
            }

            // Бой базы — картинка без событий: счётчик выстрелов вырос — был выстрел. Кто из бойцов стрелял, видно
            // по модели, остальное — турели и охрана
            if (battle.ShotsFired - shots - flames - FighterShots() > 0)
            {
                SoundPlayer.PlayAt("shot_turret", Around(6f, 14f));
            }
            if (battle.RaiderShots != raiderShots)
            {
                SoundPlayer.PlayAt("shot_assault", Around(10f, 18f));
            }
            if (battle.RaiderThrows != throws)
            {
                SoundPlayer.PlayAt("throw", Around(8f, 14f));
            }
            CountShots();
            if (!battle.IsRaid && battle.ZombieCount > 0 && Time.time >= nextGroan)
            {
                nextGroan = Time.time + Random.Range(0.8f, 2.4f);
                SoundPlayer.PlayAt(Random.value < 0.3f ? "zombie_alert" : "zombie_idle", Around(8f, 18f));
            }
        }

        private void CountShots()
        {
            shots = battle.ShotsFired;
            raiderShots = battle.RaiderShots;
            throws = battle.RaiderThrows;
            flames = 0;
        }

        /// <summary>Сколько бойцов выстрелило в этом кадре; каждый звучит своим оружием со своего места.</summary>
        private int FighterShots()
        {
            if (Time.time >= nextFigures)
            {
                nextFigures = Time.time + FiguresRefresh;
                FindFighters();
            }
            int fired = 0;
            foreach (Fighter fighter in fighters)
            {
                Animator animator = fighter.Visual != null ? fighter.Visual.Animator : null;
                bool firing = animator != null && animator.isActiveAndEnabled &&
                              (animator.GetCurrentAnimatorStateInfo(0).shortNameHash == FireState && !animator.IsInTransition(0) ||
                               animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == FireState);
                if (firing && !fighter.Firing)
                {
                    fired++;
                    SoundPlayer.PlayAt(fighter.Shot, fighter.Visual.transform.position);
                }
                fighter.Firing = firing;
            }
            return fired;
        }

        private void FindFighters()
        {
            foreach (CharacterVisual visual in FindObjectsByType<CharacterVisual>())
            {
                string shot = SoundPlayer.Library.ForFigure(visual.Skin);
                if (shot != null && !fighters.Exists(f => f.Visual == visual))
                {
                    fighters.Add(new Fighter { Visual = visual, Shot = shot });
                }
            }
            fighters.RemoveAll(f => f.Visual == null);
        }

        private static Vector3 Around(float from, float to)
        {
            Vector2 side = Random.insideUnitCircle.normalized * Random.Range(from, to);
            return SoundPlayer.EarPosition + new Vector3(side.x, 0f, side.y);
        }
    }
}
