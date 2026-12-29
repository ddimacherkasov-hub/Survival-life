using SurvivalLife.Combat;
using SurvivalLife.Quests;
using SurvivalLife.Raid;
using UnityEngine;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Совет о ядовитых лужах завода: герой впервые подошёл к луже — игра замирает, на табличке обучения коротко, чем она опасна,
    /// стрелка — на саму лужу. Прочитал — дальше рейд. Один раз; кто отключил обучение, увидит одну короткую строку.
    /// id шага (в сохранении — не менять): tip_toxic_puddle. Ставит <see cref="RaidTutorial"/>, в сцене его нет.
    /// </summary>
    public class ToxicTip : MonoBehaviour
    {
        private const string Id = DiaryEntry.TipPrefix + "toxic_puddle";
        private const float Near = 6.5f; // метров до края: лужа уже на экране, но герой ещё не в ней
        private const float CheckInterval = 0.2f;
        private const float BannerTop = 112f, LeftEdge = 500f, RightEdge = 480f;
        private const float ArrowHeight = 0.6f, RemindSeconds = 5f;

        private Transform hero;
        private Health body;
        private ToxicPuddle[] puddles;
        private ToxicPuddle close;
        private TutorialBanner banner;
        private TutorialFlow flow;
        private PauseMenu pause;
        private RaidInventoryScreen bag;
        private RaidMap map;
        private float nextCheck;
        private bool read;
        private bool frozen;

        /// <summary>Совет на экране. Для тестов.</summary>
        public TutorialBanner Banner => banner;

        public static void Attach(Transform parent, Transform player)
        {
            if (TutorialFlow.IsDone(Id))
            {
                return;
            }
            ToxicPuddle[] found = FindObjectsByType<ToxicPuddle>();
            if (found.Length == 0)
            {
                return;
            }
            var go = new GameObject("ToxicTip");
            go.transform.SetParent(parent, false);
            var tip = go.AddComponent<ToxicTip>();
            tip.puddles = found;
            tip.hero = player;
            tip.body = player.GetComponent<Health>();
        }

        private void OnDestroy() => Unfreeze();

        private bool Busy => pause != null && pause.IsOpen || bag != null && bag.IsOpen || map != null && map.IsOpen;

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckInterval;
                if (banner == null)
                {
                    Look();
                }
                flow?.Evaluate();
            }
            if (banner == null || Busy || banner.DialogOpen)
            {
                return;
            }
            if (flow.Current == null) // прочитал или пропустил
            {
                Unfreeze();
                Destroy(banner.gameObject);
                Destroy(gameObject);
                return;
            }
            banner.Reading = banner.Visible;
            if (banner.Visible)
            {
                Time.timeScale = 0f;
                frozen = true;
            }
            else
            {
                Unfreeze();
            }
        }

        private void Look()
        {
            if (!body.IsAlive || Time.timeScale < 0.5f) // читает другой совет или открыто окно
            {
                return;
            }
            float best = -Near;
            foreach (ToxicPuddle puddle in puddles)
            {
                float depth = puddle != null ? puddle.Depth(hero.position) : float.MinValue;
                if (depth > best)
                {
                    best = depth;
                    close = puddle;
                }
            }
            if (close == null)
            {
                return;
            }
            if (TutorialFlow.IsDone(TutorialFlow.HordeOff))
            {
                TutorialFlow.MarkDone(Id);
                RaidNotice.Show(TutorialFlow.TextOf(Id, "remind"), RemindSeconds);
                Destroy(gameObject);
                return;
            }
            pause = FindAnyObjectByType<PauseMenu>();
            bag = FindAnyObjectByType<RaidInventoryScreen>();
            map = FindAnyObjectByType<RaidMap>();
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
                Id = Id, Start = () => true, Done = () => read, Target = Puddle, Horde = true, Silent = true,
            });
        }

        private TutorialTarget Puddle()
        {
            Vector3 at = close.transform.position;
            float best = float.MaxValue;
            Vector3 place = at;
            foreach (Vector3 blob in close.Blobs)
            {
                var middle = new Vector3(at.x + blob.x, ArrowHeight, at.z + blob.z);
                float distance = (middle - hero.position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    place = middle;
                }
            }
            return TutorialTarget.Place(place);
        }

        private void Unfreeze()
        {
            if (frozen)
            {
                frozen = false;
                Time.timeScale = 1f;
            }
        }
    }
}
