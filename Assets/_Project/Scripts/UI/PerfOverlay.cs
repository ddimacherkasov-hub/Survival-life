using SurvivalLife.Enemies;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Счётчик производительности для проверки на телефоне: FPS (средний и худший за секунду), время кадра,
    /// зомби (активные / всего). Появляется сам только в сборке с галочкой Development Build
    /// (и в редакторе — по меню Survival Life → Debug → Perf Overlay in Editor). В обычной сборке его нет.
    /// </summary>
    public class PerfOverlay : MonoBehaviour
    {
        public const string EditorPrefKey = "debug.perf_overlay_in_editor";

        private Text label;
        private float windowStart;
        private int frames;
        private float worstFrame;
        private float nextZombieCount;
        private int awake;
        private int total;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            bool show = Application.isEditor ? PlayerPrefs.GetInt(EditorPrefKey, 0) == 1 : Debug.isDebugBuild;
            if (!show || FindAnyObjectByType<PerfOverlay>() != null)
            {
                return;
            }
            var go = new GameObject("PerfOverlay", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
            textGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)textGo.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -4f);
            rect.sizeDelta = new Vector2(900f, 34f);
            var text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 24;
            text.alignment = TextAnchor.UpperCenter;
            text.color = new Color(0.6f, 1f, 0.6f);
            text.raycastTarget = false;
            go.AddComponent<PerfOverlay>().label = text;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            frames++;
            worstFrame = Mathf.Max(worstFrame, dt);

            if (Time.unscaledTime >= nextZombieCount)
            {
                nextZombieCount = Time.unscaledTime + 1f;
                awake = 0;
                total = 0;
                foreach (ZombieAI zombie in FindObjectsByType<ZombieAI>())
                {
                    if (zombie.IsDead)
                    {
                        continue;
                    }
                    total++;
                    if (!zombie.IsDormant)
                    {
                        awake++;
                    }
                }
            }

            float elapsed = Time.unscaledTime - windowStart;
            if (elapsed < 1f)
            {
                return;
            }
            float fps = frames / elapsed;
            label.text = string.Format("FPS {0:0} (худший кадр {1:0} мс) · зомби {2}/{3} · {4}×{5}",
                fps, worstFrame * 1000f, awake, total, Screen.width, Screen.height);
            label.color = fps >= 50f ? new Color(0.6f, 1f, 0.6f) : fps >= 30f ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.45f, 0.4f);
            windowStart = Time.unscaledTime;
            frames = 0;
            worstFrame = 0f;
        }
    }
}
