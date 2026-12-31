using SurvivalLife.Audio;
using SurvivalLife.Localization;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Журнал доктора Хейла (задание «Журнал Хейла»): на этажах −1…−4 лежит по странице, пока её не нашли. Отмечена на карте;
    /// подошёл — страница твоя, даже если герой потом не вернётся. Ставит себя сам, сцены пересоздавать не нужно.
    /// Префаб Resources/HaleLog собирает Survival Life → Science → Build Story.
    /// </summary>
    public class HaleLog : MonoBehaviour
    {
        private const string ResourcePath = "HaleLog", MapIcon = "page";

        [Tooltip("Где лежит страница на каждом этаже, начиная с −1")]
        [SerializeField] private Vector3[] spots = new Vector3[0];
        [SerializeField] private Transform page;
        [SerializeField] private float reach = 1.7f;

        private Transform hero;
        private RaidMap map;
        private int floor;
        private bool marked;

        /// <summary>Где лежит страница этого этажа (для проверок).</summary>
        public Transform Page => page;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Adopt();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                Adopt();
            }
        }

        private static void Adopt()
        {
            LabFloor here = FindAnyObjectByType<LabFloor>();
            if (here == null || here.Number > LabStory.Pages || GameSession.Instance.GetStat(LabStory.StatPage + here.Number) > 0)
            {
                return;
            }
            var log = Resources.Load<HaleLog>(ResourcePath);
            if (log != null)
            {
                Instantiate(log).floor = here.Number;
            }
        }

        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null || floor < 1 || floor > spots.Length)
            {
                Destroy(gameObject);
                return;
            }
            hero = player.transform;
            Vector3 spot = spots[floor - 1];
            page.position = NavMesh.SamplePosition(spot, out NavMeshHit hit, 4f, NavMesh.AllAreas) ? hit.position : spot;
        }

        private void Update()
        {
            if (hero == null)
            {
                return;
            }
            if (!marked)
            {
                map = map != null ? map : FindAnyObjectByType<RaidMap>();
                if (map != null && map.IsReady)
                {
                    marked = true;
                    map.AddMark(page, MapIcon, "ui.map.legend.page");
                }
            }
            Vector3 way = hero.position - page.position;
            way.y = 0f;
            if (way.sqrMagnitude <= reach * reach)
            {
                Take();
            }
        }

        private void Take()
        {
            GameSession session = GameSession.Instance;
            session.AddStat(LabStory.StatPage + floor, 1, false);
            session.AddStat(LabStory.StatPages);
            SoundPlayer.PlayAt("pickup", page.position);
            RaidNotice.Show(Loc.Format("ui.raid.hale_page", session.GetStat(LabStory.StatPages), LabStory.Pages) +
                            "\n<size=28>" + Loc.Get("ui.raid.hale_page_" + floor) + "</size>", 9f);
            if (marked)
            {
                map.RemoveMark(page);
            }
            Destroy(gameObject);
        }

#if UNITY_EDITOR
        public void SetupInEditor(Vector3[] at, Transform look)
        {
            spots = at;
            page = look;
        }
#endif
    }
}
