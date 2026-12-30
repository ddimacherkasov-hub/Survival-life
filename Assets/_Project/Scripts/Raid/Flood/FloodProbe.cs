using System.Collections;
using System.IO;
using SurvivalLife.Combat;
using SurvivalLife.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SurvivalLife.Raid
{
    /// <summary>
    /// Проба воды на телефоне (сцена Raid_FloodProbe, в игру не входит): сколько кадров в секунду, кнопка «Замер» сравнивает одно и то же
    /// место с водой и без неё. Надписи только на русском: это инструмент для команды, игрок его не увидит.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class FloodProbe : MonoBehaviour
    {
        private const float MeasureSeconds = 8f, WarmUp = 1f;

        [SerializeField] private GameObject water;

        private Text label;
        private string result = "";
        private float shown, spent, worst;
        private int frames;
        private bool measuring;

        /// <summary>Что показал последний замер. Для проверок.</summary>
        public string Result => result;

        private void Awake()
        {
            foreach (RaidTutorial lesson in FindObjectsByType<RaidTutorial>())
            {
                Destroy(lesson); // уроки рейда здесь только мешают
            }
            foreach (ExtractionZone exit in FindObjectsByType<ExtractionZone>())
            {
                exit.gameObject.SetActive(false); // уходить некуда
            }
            Build();
        }

        private void Start()
        {
            GameObject hero = GameObject.FindWithTag("Player");
            if (hero != null && hero.TryGetComponent(out Health health))
            {
                health.Died += () => Invoke(nameof(Again), 2f);
            }
        }

        private void Update()
        {
            frames++;
            spent += Time.unscaledDeltaTime;
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            if (Time.unscaledTime < shown || measuring)
            {
                return;
            }
            shown = Time.unscaledTime + 1f;
            label.text = $"Кадров в секунду: {frames / Mathf.Max(0.001f, spent):0}\nсамый долгий кадр: {worst * 1000f:0} мс\n{result}";
            frames = 0;
            spent = worst = 0f;
        }

        public void Measure()
        {
            if (!measuring)
            {
                StartCoroutine(Compare());
            }
        }

        private IEnumerator Compare()
        {
            measuring = true;
            int limit = Application.targetFrameRate, sync = QualitySettings.vSyncCount;
            Application.targetFrameRate = 240;
            QualitySettings.vSyncCount = 0;
            bool was = Showing;
            var ms = new float[2];
            for (int k = 0; k < 2; k++)
            {
                ShowWater(k == 0);
                label.text = k == 0 ? "Замер с водой… стой на месте" : "Замер без воды… стой на месте";
                yield return new WaitForSecondsRealtime(WarmUp);
                int count = 0;
                float time = 0f;
                while (time < MeasureSeconds)
                {
                    yield return null;
                    time += Time.unscaledDeltaTime;
                    count++;
                }
                ms[k] = time / count * 1000f;
            }
            ShowWater(was);
            Application.targetFrameRate = limit;
            QualitySettings.vSyncCount = sync;
            result = $"с водой {1000f / ms[0]:0} ({ms[0]:0.0} мс), без воды {1000f / ms[1]:0} ({ms[1]:0.0} мс)";
            Debug.Log("[FloodProbe] " + result);
            File.AppendAllText(Path.Combine(Application.persistentDataPath, "flood_probe.txt"), SystemInfo.deviceModel + ": " + result + "\n");
            measuring = false;
        }

        private bool Showing => water.GetComponentInChildren<Renderer>().enabled;

        private void ShowWater(bool show)
        {
            foreach (Renderer surface in water.GetComponentsInChildren<Renderer>())
            {
                surface.enabled = show;
            }
        }

        private void Again() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        private void Build()
        {
            var canvas = new GameObject("ProbeCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 50;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            label = Say(canvas.transform, new Vector2(40f, -330f), new Vector2(760f, 150f), TextAnchor.UpperLeft);
            Press(canvas.transform, "Замер", 0, Measure);
            Press(canvas.transform, "Вода", 1, () => ShowWater(!Showing));
            Press(canvas.transform, "Заново", 2, Again);
        }

        private static Text Say(Transform parent, Vector2 at, Vector2 size, TextAnchor align)
        {
            var text = new GameObject("Text", typeof(Text), typeof(Outline)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            var rect = (RectTransform)text.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 32;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }

        private static void Press(Transform parent, string title, int number, UnityEngine.Events.UnityAction act)
        {
            var button = new GameObject(title, typeof(Image), typeof(Button));
            button.transform.SetParent(parent, false);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(40f + number * 200f, -490f);
            rect.sizeDelta = new Vector2(185f, 75f);
            button.GetComponent<Image>().color = new Color(0.1f, 0.16f, 0.18f, 0.85f);
            button.GetComponent<Button>().onClick.AddListener(act);
            Say(button.transform, Vector2.zero, rect.sizeDelta, TextAnchor.MiddleCenter).text = title;
        }

#if UNITY_EDITOR
        public void SetupInEditor(GameObject flood) => water = flood;
#endif
    }
}
