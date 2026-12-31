using System.Collections.Generic;
using SurvivalLife.Combat;
using SurvivalLife.Enemies;
using SurvivalLife.Localization;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Совет о боссе, которого не взять просто стрельбой (Мясник: броня и колонны). Первый бой: босс проснулся — игра
    /// замирает, на табличке обучения коротко, чем его бить, стрелка — на ближайшую колонну. Прочитал — дальше бой.
    /// Один раз; потом совет лежит в дневнике, а пока босс не побеждён, в начале боя короткая строка-напоминание.
    /// Есть у босса тексты <c>tutorial.tip_&lt;id врага&gt;.task</c> и <c>.hint</c> — есть и совет. id шага (в сохранении — не менять):
    /// tip_boss_butcher. Ставит <see cref="RaidTutorial"/>, в сцене его нет.
    /// </summary>
    public class BossTip : MonoBehaviour
    {
        private const float Delay = 0.35f; // камера ещё дрожит от рёва, но бить он не начал
        private const float CheckInterval = 0.15f;
        private const float BannerTop = 112f; // под шкалой босса
        private const float LeftEdge = 500f, RightEdge = 480f;
        private const float PillarArrow = 2.6f;
        private const float RemindSeconds = 5f, StunSeconds = 2f;

        private BossBase boss;
        private Transform hero;
        private Health body;
        private string id;
        private TutorialBanner banner;
        private TutorialFlow flow;
        private PauseMenu pause;
        private RaidInventoryScreen bag;
        private RaidMap map;
        private readonly List<Component> places = new List<Component>(); // куда ведёт стрелка: колонны, щитки
        private float showAt = -1f;
        private float nextCheck;
        private bool read;
        private bool frozen;
        private bool wasStunned;

        private static GameSession Session => GameSession.Instance;

        /// <summary>Совет на экране. Для тестов.</summary>
        public TutorialBanner Banner => banner;

        public static void Attach(Transform parent, Transform player)
        {
            BossBase found = FindAnyObjectByType<BossBase>();
            if (found == null || found.Data == null || Session.IsBossDefeated(found.LocationId)
                || TutorialFlow.TextOf(DiaryEntry.TipPrefix + found.Data.id, "task") == null)
            {
                return;
            }
            var go = new GameObject("BossTip");
            go.transform.SetParent(parent, false);
            go.AddComponent<BossTip>().Begin(found, player);
        }

        private void Begin(BossBase target, Transform player)
        {
            boss = target;
            hero = player;
            body = player.GetComponent<Health>();
            id = DiaryEntry.TipPrefix + target.Data.id;
            boss.Awakened += OnAwakened;
            boss.Joined += OnJoined;
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Awakened -= OnAwakened;
                boss.Joined -= OnJoined;
            }
            Unfreeze();
        }

        /// <summary>Вышел второй босс: у него свой совет.</summary>
        private void OnJoined(BossBase second)
        {
            if (second.Data == null || TutorialFlow.TextOf(DiaryEntry.TipPrefix + second.Data.id, "task") == null)
            {
                return;
            }
            var go = new GameObject("BossTip_" + second.Data.id);
            go.transform.SetParent(transform.parent, false);
            var tip = go.AddComponent<BossTip>();
            tip.Begin(second, hero);
            tip.OnAwakened(); // он уже проснулся
        }

        private void OnAwakened()
        {
            if (TutorialFlow.IsDone(TutorialFlow.HordeOff))
            {
                return;
            }
            if (TutorialFlow.IsDone(id))
            {
                RaidNotice.Show(TutorialFlow.TextOf(id, "remind"), RemindSeconds);
                return;
            }
            showAt = Time.time + Delay;
        }

        private void Show()
        {
            pause = FindAnyObjectByType<PauseMenu>();
            bag = FindAnyObjectByType<RaidInventoryScreen>();
            map = FindAnyObjectByType<RaidMap>();
            places.Clear();
            if (boss is BossCaptain) // ему страшны только проломы в настиле
            {
                places.AddRange(FindObjectsByType<FerryHole>());
            }
            foreach (StunPillar pillar in FindObjectsByType<StunPillar>())
            {
                places.Add(pillar);
            }
            foreach (ShockBreaker breaker in FindObjectsByType<ShockBreaker>())
            {
                places.Add(breaker);
            }
            if (boss is BossFerryman)
            {
                places.AddRange(FindObjectsByType<FerryValve>());
            }
            if (boss is BossEight) // колбы разбить важнее, чем найти колонну
            {
                places.Clear();
                places.AddRange(FindObjectsByType<SerumFlask>());
            }
            banner = TutorialBanner.Create(transform, 55, LeftEdge, RightEdge, BannerTop, hero);
            banner.Grow = true;
            banner.ReadDone += () =>
            {
                read = true;
                nextCheck = 0f;
            };
            flow = new TutorialFlow(banner, (step, where) => Busy || !body.IsAlive);
            flow.Add(new TutorialStep
            {
                Id = id, Start = () => true, Done = () => read || boss.IsDead, Target = NearestPillar, Horde = true, Silent = true,
            });
        }

        private TutorialTarget NearestPillar()
        {
            Vector3? best = null;
            float bestDistance = float.MaxValue;
            foreach (Component pillar in places)
            {
                if (pillar == null)
                {
                    continue;
                }
                Collider solid = pillar.GetComponentInChildren<Collider>();
                Vector3 at = solid != null ? solid.bounds.center : pillar.transform.position;
                float distance = (at - hero.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = new Vector3(at.x, PillarArrow, at.z);
                }
            }
            return best.HasValue ? TutorialTarget.Place(best.Value) : default;
        }

        /// <summary>Открыто своё окно с паузой: оно само вернёт ход времени.</summary>
        private bool Busy => pause != null && pause.IsOpen || bag != null && bag.IsOpen || map != null && map.IsOpen;

        private void Update()
        {
            TellStun();
            if (showAt < 0f || Time.time < showAt)
            {
                return;
            }
            if (banner == null)
            {
                Show();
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
            if (flow.Current == null) // прочитал или пропустил
            {
                showAt = -1f;
                Unfreeze();
                Destroy(banner.gameObject);
                return;
            }
            banner.Reading = banner.Visible;
            if (banner.Visible)
            {
                Time.timeScale = 0f; // босс ждёт, пока читают
                frozen = true;
            }
            else
            {
                Unfreeze();
            }
        }

        private void Unfreeze()
        {
            if (frozen)
            {
                frozen = false;
                Time.timeScale = 1f;
            }
        }

        /// <summary>Врезался в колонну: самое время стрелять.</summary>
        private void TellStun()
        {
            bool stunned = boss != null && boss.IsStunned;
            if (stunned && !wasStunned && !TutorialFlow.IsDone(TutorialFlow.HordeOff))
            {
                RaidNotice.Show(TutorialFlow.TextOf(id, "stunned"), StunSeconds);
            }
            wasStunned = stunned;
        }
    }
}
