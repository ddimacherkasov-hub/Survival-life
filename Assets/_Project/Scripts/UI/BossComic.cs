using System.Collections;
using SurvivalLife.Core;
using SurvivalLife.Enemies;
using SurvivalLife.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalLife.UI
{
    /// <summary>
    /// Комикс после первой победы над боссом локации: Resources/Comics/&lt;id локации&gt;. Нет такого — ничего не происходит.
    /// Ставит себя сам при загрузке рейда, сцены пересоздавать не нужно. Рейд на время показа стоит на паузе и идёт дальше после него.
    /// </summary>
    public class BossComic : MonoBehaviour
    {
        /// <summary>Дать боссу упасть, а игроку — увидеть «ПОВЕРЖЕН».</summary>
        private const float Delay = 2.6f;

        private BossBase boss;
        private string locationId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (BossBase found in FindObjectsByType<BossBase>())
            {
                if (!string.IsNullOrEmpty(found.LocationId) && !GameSession.Instance.IsBossDefeated(found.LocationId))
                {
                    var comic = new GameObject("BossComic").AddComponent<BossComic>();
                    comic.boss = found;
                    comic.locationId = found.LocationId;
                    found.Defeated += comic.OnDefeated;
                }
            }
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.Defeated -= OnDefeated;
            }
        }

        private void OnDefeated() => StartCoroutine(Show());

        private IEnumerator Show()
        {
            // Картинки подгружаются, пока босс падает: держать их в памяти весь рейд незачем
            ResourceRequest load = Resources.LoadAsync<ComicData>(ComicData.Folder + locationId);
            yield return new WaitForSeconds(Delay); // игровое время: пауза, рюкзак и карта его держат
            yield return load;
            var data = load.asset as ComicData;
            if (data == null || data.pages.Count == 0)
            {
                yield break;
            }

            var pause = FindAnyObjectByType<PauseMenu>();
            if (pause != null)
            {
                pause.enabled = false; // Esc здесь — «Пропустить»
            }
            float timeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Behaviour[] hero = PauseMenu.DisableHero();
            Canvas canvas = MenuUi.CreateCanvas(transform, "ComicCanvas", 90);
            yield return null; // размеры холста известны со следующего кадра
            bool done = false;
            ComicScreen.Play(canvas.transform, data, () => done = true);
            while (!done)
            {
                yield return null;
            }

            Destroy(canvas.gameObject);
            Time.timeScale = timeScale;
            AudioListener.pause = false;
            PauseMenu.EnableHero(hero);
            yield return null; // тем же нажатием Esc паузу не открыть
            if (pause != null)
            {
                pause.enabled = true;
            }
            load = null;
            data = null;
            Resources.UnloadUnusedAssets();
        }
    }
}
