using System.Collections;
using SurvivalLife.Audio;
using SurvivalLife.Core;
using SurvivalLife.Localization;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.Camp
{
    /// <summary>
    /// Знак поселения у ворот фермы: имя, которое дал игрок, сколько жителей, и флаг. Появляется, когда поселение основано
    /// (<see cref="CampController.IsSettlement"/>), флаг при этом поднимают на глазах у игрока. Ставит себя сам, в сцене его нет.
    /// Касание знака открывает окно поселения. Модель — Resources/Settlement.prefab.
    /// </summary>
    public class SettlementSign : MonoBehaviour
    {
        public const string ResourcePath = "Settlement";
        public const string FlagName = "Flag";
        /// <summary>Флагшток относительно знака и верх флага на нём.</summary>
        public static Vector3 PolePlace => new Vector3(2.75f, 0f, 0.8f);
        public const float FlagTop = 6.18f;

        // Слева от дороги за воротами: справа встаёт фургон торговца, у самого забора — мины
        private static Vector3 Place => new Vector3(-5.5f, 0f, -26.6f);
        private const float Turn = 24f; // немного к камере
        private const float FlagLow = 2.1f;
        private const float RaiseSeconds = 5f, HoldSeconds = 2.2f, FlySeconds = 1.3f;

        private CampController camp;
        private DayCycle dayCycle;
        private BaseCameraController view;
        private Transform sign;
        private Transform flag;
        private Text caption, title, people;
        private Color captionColor, titleColor, peopleColor;
        private float nextRefresh;
        private float flagHeight = FlagTop;

        /// <summary>Знак на сцене (null — поселения ещё нет).</summary>
        public Transform Sign => sign;
        public bool Raising { get; private set; }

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
                new GameObject("SettlementSign").AddComponent<SettlementSign>();
            }
        }

        private void Start()
        {
            camp = FindAnyObjectByType<CampController>();
            dayCycle = FindAnyObjectByType<DayCycle>();
            view = FindAnyObjectByType<BaseCameraController>();
            camp.SettlementChanged += Refresh;
            if (view != null)
            {
                view.Tapped += OnTapped;
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (camp != null)
            {
                camp.SettlementChanged -= Refresh;
            }
            if (view != null)
            {
                view.Tapped -= OnTapped;
            }
        }

        private void Update()
        {
            if (sign != null && Time.unscaledTime >= nextRefresh)
            {
                Refresh(); // жителей могло прибавиться, могла наступить ночь
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;
            if (!camp.IsSettlement)
            {
                return;
            }
            if (sign == null && !Put())
            {
                return;
            }
            caption.text = Loc.Get("ui.civ.sign_caption");
            title.text = camp.SettlementName;
            people.text = Loc.Format("ui.civ.sign_people", camp.Population);
            // Надпись — краска, а не экран: ночью темнеет вместе с досками
            float light = dayCycle != null && dayCycle.IsNight ? 0.62f : 0.94f;
            caption.color = Dim(captionColor, light);
            title.color = Dim(titleColor, light);
            people.color = Dim(peopleColor, light);
        }

        private static Color Dim(Color color, float light) => new Color(color.r * light, color.g * light, color.b * light, color.a);

        private bool Put()
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null)
            {
                return false;
            }
            sign = Instantiate(prefab, Place, Quaternion.Euler(0f, Turn, 0f), transform).transform;
            flag = sign.Find(FlagName);
            caption = sign.Find("Board/Caption").GetComponent<Text>();
            title = sign.Find("Board/Name").GetComponent<Text>();
            people = sign.Find("Plate/People").GetComponent<Text>();
            (captionColor, titleColor, peopleColor) = (caption.color, title.color, people.color);
            SetFlag(flagHeight);
            return true;
        }

        private void SetFlag(float height)
        {
            flagHeight = height;
            if (flag != null)
            {
                flag.localPosition = PolePlace + Vector3.up * height;
            }
        }

        private void OnTapped(Vector2 screen)
        {
            if (sign == null || Raising || view.Camera == null)
            {
                return;
            }
            if (Physics.Raycast(view.Camera.ScreenPointToRay(screen), out RaycastHit hit, 300f) && hit.transform.IsChildOf(sign))
            {
                CivilizationWindow.Show();
            }
        }

        // ---------- Основали ----------

        /// <summary>Показать знак и поднять флаг: камера подлетает к воротам и потом возвращается к Вилли.</summary>
        public void Celebrate() => StartCoroutine(Raise());

        private IEnumerator Raise()
        {
            Raising = true;
            SetFlag(FlagLow);
            Refresh();
            bool fly = view != null && !view.Combat;
            if (fly)
            {
                // Чуть «выше» знака, чтобы верх флагштока вошёл в кадр
                view.MoveTo(Place + new Vector3(3.2f, 0f, 3.2f));
            }
            yield return new WaitForSecondsRealtime(FlySeconds);
            SoundPlayer.PlayFirst("settlement_founded", "stand_victory", "quest_done");
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / RaiseSeconds)
            {
                // Тянут верёвку рывками: каждый перехват чуть быстрее и чуть медленнее
                float eased = t + Mathf.Sin(t * Mathf.PI * 2f * 7f) * 0.014f;
                SetFlag(Mathf.Lerp(FlagLow, FlagTop, Mathf.SmoothStep(0f, 1f, eased)));
                yield return null;
            }
            SetFlag(FlagTop);
            yield return new WaitForSecondsRealtime(HoldSeconds);
            Raising = false;
            if (fly && view.IsFreeLook)
            {
                view.ReturnToTarget();
            }
        }
    }
}
