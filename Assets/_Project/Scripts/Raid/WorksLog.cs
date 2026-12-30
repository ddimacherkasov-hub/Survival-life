using SurvivalLife.Audio;
using SurvivalLife.Camp;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Страницы журнала смены на заводе (задание «Журнал смены»). Пока задание идёт, ненайденные страницы лежат на своих местах
    /// и отмечены на карте; подошёл — страница твоя, даже если герой потом не вернётся. Ставит себя сам, сцену пересоздавать не нужно.
    /// Префаб Resources/WorksLog собирает Survival Life → Raid → Build Works Log.
    /// </summary>
    public class WorksLog : MonoBehaviour
    {
        public const string QuestId = "works_log";
        /// <summary>Сколько страниц найдено. Какие именно — works_page:0..2. Ключи в сохранениях, не менять.</summary>
        public const string StatPages = "works_pages";
        private const string StatPage = "works_page:";
        private const string ResourcePath = "WorksLog";
        private const string SceneName = "Raid_Industrial";

        [SerializeField] private Vector3[] spots = new Vector3[0];
        [SerializeField] private GameObject page;
        [SerializeField] private float reach = 1.7f;
        [SerializeField] private string mapIcon = "page";

        private Transform[] pages = new Transform[0];
        private Transform hero;
        private RaidMap map;

        /// <summary>Где лежат ненайденные (для проверок); найденная — пусто.</summary>
        public Transform[] Pages => pages;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                Adopt(scene);
            }
        }

        private static void Adopt(Scene scene)
        {
            GameSession session = GameSession.Instance;
            if (scene.name != SceneName || session == null || GameObject.FindWithTag("Player") == null ||
                !session.Camp.quests.Exists(q => q.id == QuestId && q.status == QuestState.Active))
            {
                return;
            }
            var log = Resources.Load<WorksLog>(ResourcePath);
            if (log != null)
            {
                Instantiate(log).name = ResourcePath;
            }
        }

        private void Start()
        {
            hero = GameObject.FindWithTag("Player").transform;
            map = FindAnyObjectByType<RaidMap>();
            page.SetActive(false);
            pages = new Transform[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                if (GameSession.Instance.GetStat(StatPage + i) > 0)
                {
                    continue;
                }
                Vector3 at = NavMesh.SamplePosition(spots[i], out NavMeshHit hit, 6f, NavMesh.AllAreas) ? hit.position : spots[i];
                pages[i] = Instantiate(page, at, Quaternion.Euler(0f, 40f + i * 70f, 0f), transform).transform;
                pages[i].gameObject.SetActive(true);
                if (map != null)
                {
                    map.AddMark(pages[i], mapIcon, "ui.map.legend.page");
                }
            }
        }

        private void Update()
        {
            if (hero == null)
            {
                return;
            }
            for (int i = 0; i < pages.Length; i++)
            {
                if (pages[i] == null)
                {
                    continue;
                }
                Vector3 way = hero.position - pages[i].position;
                way.y = 0f;
                if (way.sqrMagnitude <= reach * reach)
                {
                    Take(i);
                }
            }
        }

        private void Take(int index)
        {
            GameSession session = GameSession.Instance;
            session.AddStat(StatPage + index, 1, false);
            session.AddStat(StatPages);
            SoundPlayer.PlayAt("pickup", pages[index].position);
            RaidNotice.Show(Loc.Format("ui.raid.works_page", session.GetStat(StatPages), spots.Length) + "\n" + Loc.Get("ui.raid.works_page_" + (index + 1)), 6f);
            if (map != null)
            {
                map.RemoveMark(pages[index]);
            }
            Destroy(pages[index].gameObject);
            pages[index] = null;
        }

#if UNITY_EDITOR
        public void SetupInEditor(Vector3[] at, GameObject template)
        {
            spots = at;
            page = template;
        }
#endif
    }
}
