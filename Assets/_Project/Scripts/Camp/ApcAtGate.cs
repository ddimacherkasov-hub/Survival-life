using SurvivalLife.Localization;
using SurvivalLife.Raid;
using SurvivalLife.Save;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Броневик за воротами фермы после «Переклички» (<see cref="SevenNames.StatRead"/>). Рядом стоит сержант Дойл; если у лагеря есть аванпост
    /// в Военском секторе, он живёт там, а броневик остаётся. Жителем Дойл не считается. Подошёл герой — говорит пару слов. Когда орда близко,
    /// броневик отгоняют: драться он не помогает. Ставит себя сам, в сцене его нет. Модель — Resources/ApcCall.asset.
    /// </summary>
    public class ApcAtGate : MonoBehaviour
    {
        private const string SectorId = "military_sector";
        private const float HearAt = 5.5f, SayEvery = 14f, SaySeconds = 6f;
        private const int Lines = 4;

        // Запад от площадки у ворот (BaseSceneBuilder: ограда z −22, площадка x ±9, z до −30), носом к дороге
        private static readonly Vector3 CarAt = new Vector3(-16.3f, 0f, -28.4f), DoyleAt = new Vector3(-12.6f, 0f, -27.4f);

        private ApcSettings look;
        private NightAttackController attacks;
        private GameObject car, doyle;
        private ResidentFigure figure;
        private SpeechBubbles speech;
        private Transform hero;
        private float nextCheck, nextWord;
        private int said;

        /// <summary>Для проверок.</summary>
        public GameObject Car => car;
        public GameObject Doyle => doyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<CampController>() != null)
            {
                new GameObject("ApcAtGate").AddComponent<ApcAtGate>();
            }
        }

        private void Start()
        {
            attacks = FindAnyObjectByType<NightAttackController>();
            speech = FindAnyObjectByType<SpeechBubbles>();
            GameObject player = GameObject.FindWithTag("Player");
            hero = player != null ? player.transform : null;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.5f;
                Check();
            }
            if (figure == null || !doyle.activeSelf)
            {
                return;
            }
            figure.Show(false, false, false, WorkPose.None);
            if (hero == null)
            {
                return;
            }
            Vector3 way = hero.position - doyle.transform.position;
            way.y = 0f;
            bool near = way.magnitude < HearAt;
            doyle.transform.rotation = Quaternion.RotateTowards(doyle.transform.rotation, near ? Quaternion.LookRotation(way) : Quaternion.Euler(0f, 130f, 0f), 200f * Time.deltaTime);
            if (near && Time.time >= nextWord && speech != null)
            {
                nextWord = Time.time + SayEvery;
                speech.Say(doyle.transform, Loc.Get("chatter.doyle." + (said++ % Lines + 1)), SaySeconds);
            }
        }

        private void Check()
        {
            GameSession session = GameSession.Instance;
            bool earned = session != null && session.GetStat(SevenNames.StatRead) > 0;
            if (!earned || look == null && (look = Resources.Load<ApcSettings>(ApcSettings.ResourcePath)) == null)
            {
                return;
            }
            bool quiet = attacks == null || !attacks.HoldsHero;
            if (car == null)
            {
                car = Instantiate(look.apc, CarAt, Quaternion.Euler(0f, 176f, 0f), transform);
                car.GetComponent<WorksTruck>().enabled = false; // стоит
            }
            if (doyle == null)
            {
                doyle = new GameObject("SergeantDoyle") { layer = 2 };
                doyle.transform.SetParent(transform, false);
                doyle.transform.position = DoyleAt + Vector3.up;
                figure = ResidentFigure.Attach(doyle, look.doyle);
            }
            Show(car, quiet);
            Show(doyle, quiet && !session.Camp.outposts.Exists(o => o.locationId == SectorId));
        }

        private static void Show(GameObject thing, bool on)
        {
            if (thing.activeSelf != on)
            {
                thing.SetActive(on);
            }
        }
    }
}
